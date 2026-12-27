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
                check(fades.Count >= fades0 + 4, $"{rangedId}: clarão direcional de disparo em camadas");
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
        }
    }
}
