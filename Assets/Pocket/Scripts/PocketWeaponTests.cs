using System;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        void TestWeaponGrip(Action<bool, string> check)
        {
            journal = new Journal(); OpenBook(0);
            runArm = ""; runShield = "10:Escudo de Torre";
            foreach (int index in new[] { 6, 7, 8, 11, 14, 15, 17, 20, 22, 23 })
            {
                journal.equippedBook[0] = index / 3; journal.equippedTier[0] = index % 3;
                RefreshHeroWeapons();
                check(RunShield == null && costume.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh == shieldlessHero,
                    $"{atlas.gear[index/3].arma[index%3]}: sem escudo visual nem bônus");
                check(runWeapon.GetComponent<PocketSupportGrip>() is { shoulder: not null, elbow: not null, hand: not null }, "Mão de apoio encontra os ossos");
                check(Arm.damage == 1f && ArmBonus == 1f, "Dano e comportamento do equipamento preservados");
            }
            journal.equippedBook[0] = 0; journal.equippedTier[0] = 0;
            RefreshHeroWeapons();
            check(RunShield != null && costume.GetComponentsInChildren<Transform>().Any(t => t.name == "ArmaEsq"), "Troca para uma mão restaura escudo equipado");
            runShield = ""; RefreshHeroWeapons();
            check(costume.GetComponentInChildren<SkinnedMeshRenderer>().sharedMesh == swordlessHero, "Escudo básico restaurado com uma mão");
            runShield = "10:Escudo de Torre";
            foreach (var ware in Wares.Where(w => w.kind < ShieldTab))
            {
                runArm = ware.id; RefreshHeroWeapons();
                check((RunShield != null) == ArmTypes[ware.kind].oneHand, $"Loja: {ware.name}, escudo coerente");
                check(runWeapon != null && runWeapon.gameObject.activeInHierarchy, $"Loja: {ware.name} montada na mão");
                var wrs = runWeapon ? runWeapon.GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>();
                bool validVisual = wrs.Length > 0 && wrs.Any(r => r.enabled && r.sharedMaterial && r.sharedMaterial.shader && r.sharedMaterial.shader.name != "Hidden/InternalErrorShader");
                check(validVisual && LocalBounds(runWeapon, runWeapon).size.magnitude > .05f, $"Loja: {ware.name} visível com malha e material válidos");
            }
            foreach (var sh in Wares.Where(w => w.kind == ShieldTab))
            {
                runArm = "1:Machado de Lenha"; runShield = sh.id; RefreshHeroWeapons();
                var left = costume.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "ArmaEsq");
                check(left != null && left.GetComponentsInChildren<Renderer>().Length > 0, $"Escudo {sh.name} visível na mão esquerda com machado");
            }
            for (int index = 0; index < WeaponLooks.Length; index++)
            {
                var fallback = BuildWeapon(index, world, false);
                check(fallback && fallback.GetComponentsInChildren<Renderer>().Length > 0 && LocalBounds(fallback, fallback).size.magnitude > .2f,
                    $"Arma {index}: modelo presente sem Asset Store");
                if (fallback) Destroy(fallback.gameObject);
            }
            // Regressão iPhone: equipar machado no Arsenal e retomar partida salva mantém o machado visível na mão.
            journal.arm = ""; journal.shield = "";
            runArm = ""; runShield = ""; RefreshHeroWeapons();
            var savedBeforeAxe = Capture();
            journal.arm = "1:Machado de Lenha";
            Restore(savedBeforeAxe);
            check(runArm == "1:Machado de Lenha" && Kind == ArmKind.Axe && runWeapon != null && runWeapon.GetComponentsInChildren<Renderer>().Length > 0,
                "Retomar partida após equipar machado no Arsenal mantém machado na mão");
            journal.arm = ""; runArm = ""; RefreshHeroWeapons();

            // Números de dano contidos na tela (inclusive de perto) + Espada de Brasa com arco, explosão e queimadura visível.
            runArm = ""; runShield = ""; RefreshHeroWeapons();
            CameraFollow(true);
            var homePos = view.transform.position;
            PopNumber(hero.position + Vector3.up * 1.8f, 12f, Color.white, .11f);
            check(popups.Count > 0, "PopNumber cria popup de dano");
            view.transform.position = Vector3.Lerp(homePos, hero.position, .55f);
            RefreshPopups();
            var pop = popups[popups.Count - 1];
            float dClose = Mathf.Max(1.2f, Vector3.Dot(pop.text.transform.position - view.transform.position, view.transform.forward));
            float frustumClose = 2f * dClose * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            float glyphClose = 4.8f * pop.size * pop.text.transform.localScale.x;
            check(glyphClose <= frustumClose * .045f, $"Número de dano limitado de perto ({glyphClose / frustumClose:P1} da altura da tela)");
            view.transform.position = homePos;
            RefreshPopups();

            spell = SpellBlade;
            Spawn("guerreiro", hero.position + forward * 1.6f);
            var dummy = foes[foes.Count - 1];
            dummy.hp = dummy.max = 500f;
            int fadesBefore = fades.Count;
            BladeSwing(2.5f, 140f);
            check(fades.Count >= fadesBefore + 5, "Espada de Brasa gera arco de fogo em múltiplas camadas");
            int fadesMid = fades.Count;
            VfxFireBladeHit(dummy.body.position, true);
            check(fades.Count >= fadesMid + 4, "Espada de Brasa gera explosão de impacto em camadas");
            ApplyFoeBurn(dummy, 3f);
            UpdateBurnRigs(.05f);
            check(burnRigs.Any(r => r.foe == dummy && r.ring != null && r.flames != null && r.tongues != null && r.smoke != null),
                "Inimigo queimando exibe coroa de brasa, labaredas, fumaça de contraste e fagulhas");

            // Golpes à distância e leves com VFX em camadas (núcleo, gêmeo escuro, rastro triplo preservado, clarão e explosão).
            spell = 0;
            foreach (string rangedId in new[] { "6:Arco Longo", "7:Cajado do Bosque", "8:Varinha Gélida" })
            {
                runArm = rangedId; RefreshHeroWeapons();
                int fades0 = fades.Count, shots0 = shots.Count;
                combo = 0; HeroHit();
                check(shots.Count == shots0 + 1, $"{rangedId}: projétil disparado");
                var shot = shots[shots.Count - 1];
                check(shot.head != null && shot.coreTrail != null && shot.wideTrail != null && shot.darkTrail != null,
                    $"{rangedId}: projétil possui cabeça brilhante + rastro triplo (sombra, energia e núcleo)");
                int expectedMuzzleFades = rangedId.StartsWith("6:") ? 1 : 4;
                check(fades.Count >= fades0 + expectedMuzzleFades, $"{rangedId}: clarão direcional de disparo em camadas");
                var trailGo = shot.body.gameObject;
                dummy.body.position = hero.position + forward * 1.6f;
                for (int step = 0; step < 6 && shots.Contains(shot); step++) UpdateShots(.04f);
                check(trailGo != null && !shot.head.gameObject.activeSelf && !shot.wideTrail.emitting,
                    $"{rangedId}: rastro permanece visível no impacto sem sumir instantaneamente");
            }

            foreach (string meleeId in new[] { "3:Adagas de Prata", "4:Lança Gélida", "9:Garras de Ferro" })
            {
                runArm = meleeId; RefreshHeroWeapons();
                int fadesM = fades.Count;
                combo = 2; HeroHit();
                check(fades.Count >= fadesM + 5, $"{meleeId}: golpe leve/estocada gera camadas AAA legíveis");
            }

            // ---------- v26: Arco (sem e com brasa), poses por arma, atributos reais, grimórios ativos e Explosão Arcana ----------
            check(SlotName(3, 6) == "Explosão Arcana", "Terremoto renomeado para Explosão Arcana");

            // Poses de ataque distintas por família
            for (int k = 0; k < 10; k++)
            {
                PlayWeaponAttackAnimation((ArmKind)k, k % 3, 1f, .45f, .18f);
                check(heroPose != null && heroPose.active && heroPose.kind == k, $"Pose de ataque ativa para ArmKind {(ArmKind)k}");
            }

            // Arco SEM brasa: flecha 3D horizontal (+Z), sem orbe, crava no alvo
            spell = 0; blessings.Clear(); anvilBurn = false; journal.weapon = 0;
            runArm = "6:Arco Longo"; RefreshHeroWeapons();
            ResetStuckArrows();
            shots.Clear();
            dummy.hp = dummy.max = 500f; dummy.burn = 0f;
            dummy.body.position = hero.position + forward * 2.2f;
            combo = 0; HeroHit();
            check(shots.Count == 1 && shots[0].look == ShotLook.Arrow && shots[0].arrowEnchant == ArrowEnchant.None, "Arco sem brasa dispara ShotLook.Arrow sem encantamento");
            var bowShot = shots[0];
            var arrowNode = bowShot.head.Find("Flecha3D");
            var arrowSize = arrowNode ? LocalBounds(arrowNode, bowShot.body).size : Vector3.zero;
            check(arrowNode != null && arrowSize.z > arrowSize.y && arrowSize.z > arrowSize.x, $"Flecha 3D alinhada na direção do voo (+Z): {arrowSize}");
            check(bowShot.head.Find("OrbeSombra") == null && bowShot.head.Find("PontaEnergia") == null, "Flecha sem orbe nem quad gigante cobrindo");
            for (int step = 0; step < 12 && shots.Contains(bowShot); step++) UpdateShots(.03f);
            check(stuckArrows.Count > 0, "Flecha 3D crava no alvo ao acertar");

            // Arco COM Espada de Brasa: flecha 3D em chamas horizontal, sem orbe no arco nem no tiro, queima o inimigo
            spell = SpellBlade;
            UpdateBlade(.05f);
            check(bladeCore != null && !bladeCore.enabled, "Arco com Brasa não gera barra/orbe de fogo cobrindo o arco");
            ResetStuckArrows();
            shots.Clear();
            dummy.hp = dummy.max = 500f; dummy.burn = 0f;
            dummy.body.position = hero.position + forward * 2.2f;
            combo = 0; HeroHit();
            check(shots.Count == 1 && shots[0].arrowEnchant == ArrowEnchant.Fire && shots[0].flames != null, "Arco com Brasa dispara flecha em chamas");
            var fireArrow = shots[0];
            var fireArrowNode = fireArrow.head.Find("Flecha3D");
            var fireSize = fireArrowNode ? LocalBounds(fireArrowNode, fireArrow.body).size : Vector3.zero;
            check(fireArrowNode != null && fireSize.z > fireSize.y * 1.4f && fireSize.z > fireSize.x * 1.4f, $"Flecha em chamas alinhada no voo (+Z, sem orbe): {fireSize}");
            check(fireArrowNode != null && fireArrowNode.Find("PontaChamaLinguaH") != null && fireArrowNode.Find("PontaNucleoBranco") != null,
                "Flecha em chamas exibe línguas de fogo e núcleo incandescente na ponta");
            for (int step = 0; step < 12 && shots.Contains(fireArrow); step++) UpdateShots(.03f);
            check(dummy.burn > 0f && stuckArrows.Count > 0, "Flecha em chamas queima o alvo e crava");
            spell = 0;

            // Marcador de quest na tela fora de todos os botões (incluindo Grimório) e do joystick em 360°
            runGrimoire = "11:Lança do Alvorecer";
            BuildPlayUI();
            Canvas.ForceUpdateCanvases();
            var markTest = MarkAt(0);
            int hudOverlaps = 0;
            for (int deg = 0; deg < 360; deg += 15)
            {
                float rad = deg * Mathf.Deg2Rad;
                Vector3 farTarget = hero.position + new Vector3(Mathf.Cos(rad) * 35f, 0f, Mathf.Sin(rad) * 35f);
                PlaceMark(markTest, farTarget, 1.8f, true);
                if (QuestMarkOverlapsTouchHud(markTest)) hudOverlaps++;
            }
            check(hudOverlaps == 0, $"Marcador de quest fora de todos os botões e do joystick em 360° (sobreposições={hudOverlaps})");

            // Atributos reais de armas e escudos
            runArm = "0:Espada de Aço"; runShield = "";
            float swordDmg = EffDamage(), swordCrit = EffCrit(), swordMagic = EffMagic(), swordCdr = EffCooldownMult(), swordHp = EffMaxHealth();
            runArm = "1:Machado de Brasa";
            check(EffDamage() > swordDmg && EquipAttr(0) >= 3, $"Machado de Brasa dá Força e aumenta dano real ({swordDmg:0.0} -> {EffDamage():0.0})");
            runArm = "6:Arco Dourado";
            check(EffCrit() > swordCrit && EquipAttr(1) >= 3, $"Arco Dourado dá Destreza e aumenta crítico ({swordCrit:P0} -> {EffCrit():P0})");
            runArm = "7:Cajado Astral";
            check(EffMagic() > swordMagic && EffCooldownMult() < swordCdr && EquipAttr(4) >= 4, $"Cajado Astral dá Inteligência e reduz recarga ({swordMagic:0.00}x -> {EffMagic():0.00}x)");
            runArm = "0:Espada de Aço"; runShield = "10:Égide Espelhada";
            check(EffMaxHealth() > swordHp && EquipAttr(3) >= 3, $"Escudo com 1 mão dá Vigor e aumenta vida máxima ({swordHp:0} -> {EffMaxHealth():0})");
            runArm = "2:Martelo Solar"; runShield = "10:Égide Espelhada";
            check(RunShield == null && EquipAttr(3) == 2, "Arma de 2 mãos ignora bônus de Vigor do escudo");

            // Grimórios ativos estilo Frieren + migração de saves antigos
            check(MigrateGrimoireId("11:Grimório das Brasas") == "11:Lança do Alvorecer"
                && MigrateGrimoireId("11:Grimório do Inverno") == "11:Correntes do Selo"
                && MigrateGrimoireId("11:Grimório do Jardineiro") == "11:Jardim das Flores"
                && MigrateGrimoireId("11:Grimório do Vigia") == "11:Muralha de Prisma"
                && MigrateGrimoireId("11:Grimório do Ladrão") == "11:Eco de Luz"
                && MigrateGrimoireId("11:Grimório da Margem") == "11:Passo de Pluma",
                "Migração de todos os 6 grimórios antigos preservada");

            var grimList = Wares.Where(w => w.kind == GrimoireTab).ToList();
            check(grimList.Count >= 6, $"Pelo menos 6 grimórios ativos disponíveis ({grimList.Count})");
            foreach (var g in grimList)
            {
                ResetActiveGrimoires();
                runGrimoire = g.id;
                BuildPlayUI();
                check(spellButtons.All(sb => sb != null && sb.root && sb.root.gameObject.activeSelf), $"4 botões de magia em arco visíveis no HUD ({g.name})");
                dummy.hp = dummy.max = 500f; dummy.stun = 0f;
                dummy.body.position = hero.position + forward * 2.5f;
                health = maxHealth * .5f;
                CastActiveGrimoire();
                check(grimoireCd > 0f, $"Grimório {g.name} entra em recarga ({grimoireCd:0.0}s) ao conjurar");
                if (g.grimoireKey == "lance") check(dummy.hp < 500f, "Lança do Alvorecer causa dano perfurante");
                else if (g.grimoireKey == "barrier") check(barrier >= 28f && grimoireBarrierTime > 0f && prismBarrierRoot != null, "Muralha de Prisma ergue barreira hexagonal");
                else if (g.grimoireKey == "flowers") { UpdateActiveGrimoires(.2f); check(flowerFields.Count > 0 && health > maxHealth * .5f, "Jardim das Flores cria campo e cura o herói"); }
                else if (g.grimoireKey == "chains") check(dummy.stun > 0f && chainBinds.Count > 0, "Correntes do Selo prendem e atordoam o inimigo");
                else if (g.grimoireKey == "echo") check(lightEchoes.Count > 0, "Eco de Luz cria clone luminoso");
                else if (g.grimoireKey == "feather") check(grimoireBuffTime > 0f && EffMove > 6.5f, "Passo de Pluma aumenta velocidade");
            }

            // ---------- v27: 4 espaços de magia em arco, migração de save, sem repetição, Interagir condicional ----------
            var legacy = new Journal
            {
                grimoire = "11:Grimório do Jardineiro", // antigo -> Jardim das Flores (g:flowers)
                skill = 0,
                special = 6, // Explosão Arcana (desbloqueada com Força >= 7)
                attributes = new[] { 7, 0, 0, 0, 0 },
                spellSlots = Array.Empty<string>()
            };
            EnsureSpellLoadout(legacy);
            check(legacy.spellSlots.Length == 4 && legacy.spellSlots.Distinct().Count() == 4,
                $"Migração preenche 4 espaços sem repetição ({string.Join(", ", legacy.spellSlots)})");
            check(legacy.spellSlots.Contains("g:flowers") && legacy.spellSlots.Contains("sk:0") && legacy.spellSlots.Contains("sp:6"),
                "Migração preserva grimório antigo (Jardim das Flores), skill (Guarda de Escudo) e especial (Explosão Arcana)");

            // Escolha sem repetir: colocar uma magia já equipada em outro slot troca os dois sem duplicar
            string s0Before = legacy.spellSlots[0], s2Before = legacy.spellSlots[2];
            SetSpellSlot(legacy, 0, s2Before);
            check(legacy.spellSlots[0] == s2Before && legacy.spellSlots[2] == s0Before && legacy.spellSlots.Distinct().Count() == 4,
                "Trocar magia já equipada permuta os slots sem duplicar");

            // Em combate: os 4 slots conjuram com recarga própria e Interagir só aparece perto de interagível
            journal.spellSlots = new[] { "g:lance", "g:flowers", "sk:0", "sp:0" };
            SyncRunSpellSlots();
            ResetSpellSlotCooldowns();
            missionPrompt = "";
            BuildPlayUI();
            DrawTouchControls();
            check(useButton != null && !useButton.root.gameObject.activeSelf, "Botão Interagir oculto quando não há interagível perto");
            missionPrompt = "Alavanca";
            DrawTouchControls();
            check(useButton != null && useButton.root.gameObject.activeSelf, "Botão Interagir aparece quando há interagível perto");
            missionPrompt = "";

            for (int i = 0; i < SpellSlotCount; i++)
            {
                check(spellButtons[i] != null && spellButtons[i].icon != null && spellButtons[i].icon.sprite != null,
                    $"Botão do arco {i + 1} tem ícone próprio legível");
                CastSpellSlot(i, Vector3.zero);
                check(slotCd[i] > 0f, $"Espaço {i + 1} ({runSpellSlots[i]}) conjura e entra em recarga ({slotCd[i]:0.0}s)");
            }
            // Geometria do arco: nenhum botão do arco sobrepõe o botão grande de ataque nem a Esquiva
            Canvas.ForceUpdateCanvases();
            bool arcClean = true;
            for (int i = 0; i < SpellSlotCount; i++)
            {
                float dAtk = Vector2.Distance(spellButtons[i].root.anchoredPosition, attackButton.root.anchoredPosition);
                if (dAtk < 166f) arcClean = false;
                for (int j = i + 1; j < SpellSlotCount; j++)
                    if (Vector2.Distance(spellButtons[i].root.anchoredPosition, spellButtons[j].root.anchoredPosition) < 124f) arcClean = false;
            }
            check(arcClean, "Botões do arco não se sobrepõem nem invadem o botão de ataque");
        }
    }
}
