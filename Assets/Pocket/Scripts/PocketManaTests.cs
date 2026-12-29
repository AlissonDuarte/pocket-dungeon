using System;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        void TestCreatureVoices(Action<bool, string> check)
        {
            string[] ids = { "sapo", "lodo", "lodinho", "lodao", "escorpiao", "rato", "morcego", "cobra", "lobo", "lobisomem", "goblin", "bombeiro", "golem", "mumia", "yeti", "mago_gelo", "fantasma", "ent", "diabrete", "salamandra", "automato", "livro" };
            string[] evs = { "attack", "hurt", "death" };
            var missing = new System.Collections.Generic.List<string>();
            foreach (var id in ids) foreach (var ev in evs) if (ResolveVoiceClip(id, ev) == null) missing.Add(id + "_" + ev);
            check(missing.Count == 0, "Toda criatura tem voz própria de ataque, dor e morte" + (missing.Count > 0 ? " (faltam: " + string.Join(",", missing) + ")" : ""));
            var seen = new System.Collections.Generic.HashSet<string>();
            bool distinct = true;
            foreach (var id in new[] { "sapo", "lodo", "escorpiao", "rato", "morcego", "cobra", "lobo" })
                if (!seen.Add(ResolveVoiceClip(id, "attack"))) distinct = false;
            check(distinct, "Sapo, lodo, escorpião, rato, morcego, cobra e lobo não dividem o mesmo som de ataque");
        }

        void TestInteractPrompts(Action<bool, string> check)
        {
            journal = new Journal(); OpenBook(0);
            Complete(book.quests[0].source);
            var relic = items.Find(x => x.kind == "relíquia" && x.id == 0);
            var altar = items.Find(x => x.kind == "pedestal" && x.id == 0);
            check(relic != null && altar != null, "Relíquia e pedestal existem depois de vencer a sala");
            if (relic == null || altar == null) return;
            hero.position = relic.position;
            check(ItemPrompt().StartsWith("Pegar"), "Botão Interagir aparece perto da relíquia (" + ItemPrompt() + ")");
            UseNearest();
            hero.position = altar.position;
            check(ItemPrompt().StartsWith("Encaixar"), "Botão Interagir aparece no pedestal com a relíquia (" + ItemPrompt() + ")");
        }

        void TestQuestHelpNoSpoilers(Action<bool, string> check)
        {
            journal = new Journal(); OpenBook(0); FinishFirstLeaf();
            var bells = missions.Find(m => m.id == "1.4");
            var stone = bells?.props.Find(p => p.tag == "lápide musical");
            check(bells != null && stone != null, "Missão dos sinos existe");
            if (bells == null || stone == null) return;
            bells.found = true; stone.use?.Invoke();
            var bellProps = bells.props.FindAll(p => p.tag.StartsWith("sino "));
            var h = NextHint(bells);
            check(bellProps.TrueForAll(b => Distance(h.at, b.position) > 1.5f) || Distance(h.at, stone.position) < 1.5f, "Quest Help dos sinos não aponta o sino certo (" + h.line + ")");
            foreach (var m in missions.FindAll(x => x.rank == MissionRank.Secret && x.props.Count > 0 && !x.foes.Exists(f => f.hp > 0)))
            {
                m.found = true; var s = NextHint(m);
                if (s.wide) { check(Distance(s.at, m.props[0].position) < SecretRadius + 4f, "Círculo do segredo " + m.id + " cobre a área"); break; }
            }
            check(missions.FindAll(x => x.rank == MissionRank.Secret).Exists(x => NextHint(x).wide), "Segredos mostram a interrogação em área ampla");
            // Em combate de sala, o Quest Help não pula entre os monstros: mantém o centro da sala.
            fighting = 1; cleared.Remove(1);
            Vector3 c1 = ZoneCenter(1);
            Spawn("rato", c1 + new Vector3(4f, 0f, 0f));
            Spawn("rato", c1 + new Vector3(-4f, 0f, 0f));
            var fHint = NextHint(mandatory);
            check(Distance(fHint.at, c1) < 0.2f, "Quest Help em combate aponta o centro da sala, sem pular entre monstros");
            fighting = -1; foes.Clear();
        }

        void TestLeafSize(Action<bool, string> check)
        {
            var holder = new GameObject("TesteFolha"); var page = Model("worlds/tower_page", Vector3.zero, holder.transform, 1.1f, 25, true, 1.3f);
            Bounds pb = default; bool pbInit = false;
            if (page) foreach (var r in page.GetComponentsInChildren<Renderer>()) { if (!pbInit) { pb = r.bounds; pbInit = true; } else pb.Encapsulate(r.bounds); }
            check(page && pb.size.x <= 1.5f && pb.size.y <= 1.5f && pb.size.z <= 1.5f, "A folha dourada da primeira quest tem tamanho de folha (" + (page ? pb.size.ToString("F2") : "sem modelo") + ")");
            Destroy(holder);
        }

        void TestMana(Action<bool, string> check)
        {
            journal = new Journal(); OpenBook(0);
            journal.attributes = new int[PocketTree.AttrCount];
            journal.build = new[] { "raio", "meteoro" };
            journal.attributes[PocketTree.Nat] = 30; journal.attributes[PocketTree.Fog] = 30; journal.attributes[PocketTree.Int] = 15; journal.level = PocketTree.MaxLevel;
            SyncRunSpellSlots(); ResetSpellSlotCooldowns();

            var raio = FindSpellEntry(runSpellSlots[0]);
            var meteoro = FindSpellEntry(runSpellSlots[1]);
            check(raio != null && meteoro != null, "As duas magias de teste estão equipadas");
            check(Near(mana, MaxMana, .01f) && MaxMana >= 100f, $"Começa com a mana cheia ({mana:0}/{MaxMana:0})");
            check(SpellManaCost(raio) < SpellManaCost(meteoro) && SpellManaCost(raio) > 0, $"Magia mais forte custa mais ({SpellManaCost(raio)} x {SpellManaCost(meteoro)})");

            float before = mana;
            CastSpellSlot(0, Vector3.zero);
            check(Near(before - mana, SpellManaCost(raio), .05f) && slotCd[0] > 0f, "Conjurar gasta o custo e entra em recarga");

            // Sem mana: não conjura, não gasta recarga.
            mana = SpellManaCost(meteoro) - 1f;
            check(!CanCastSpellSlot(1) && SlotLacksMana(1), "Sem mana suficiente a magia não sai");
            CastSpellSlot(1, Vector3.zero);
            check(slotCd[1] <= 0f && Near(mana, SpellManaCost(meteoro) - 1f, .05f), "Tentativa sem mana não gasta nada nem entra em recarga");

            // Regeneração e teto.
            mana = 0f;
            for (int i = 0; i < 40; i++) TickMana(.25f);
            check(mana > 20f && mana <= MaxMana, $"Regenera com o tempo ({mana:0} em 10 s)");
            for (int i = 0; i < 400; i++) TickMana(.25f);
            check(Near(mana, MaxMana, .01f), "A regeneração para no máximo");
            GainMana(50f);
            check(mana <= MaxMana, "Ganho de mana não passa do máximo");

            // Inteligência aumenta o tanque.
            float low = MaxMana;
            journal.attributes[PocketTree.Int] = 30;
            check(MaxMana > low, "Inteligência aumenta a mana máxima");

            // Salvar e carregar a corrida.
            mana = 37f;
            var save = Capture();
            check(Near(save.mana, 37f, .01f), "A mana entra no save da corrida");
            check(new RunSave().mana < 0f, "Save antigo sem mana volta cheio");

            // Barra do HUD.
            BuildPlayUI(); DrawPlayStatus();
            check(manaBar != null && manaText != null && manaText.text.StartsWith("Mana 37"), "HUD mostra a barra de mana");

            // Guerreiro: golpes marciais não gastam mana e a barra some.
            journal.build = new[] { "investida", "golpeamplo" };
            journal.attributes[PocketTree.For] = 30; journal.attributes[PocketTree.Int] = 0;
            SyncRunSpellSlots(); ResetSpellSlotCooldowns();
            var charge = FindSpellEntry(runSpellSlots[0]);
            check(charge != null && charge.martial && SpellManaCost(charge) == 0 && !UsesMana, "Golpe marcial não custa mana e o guerreiro não usa mana");
            float warriorMana = mana; CastSpellSlot(0, Vector3.zero);
            check(Near(mana, warriorMana, .01f) && slotCd[0] > 0f, "Conjurar golpe marcial não gasta mana");
            DrawPlayStatus();
            check(manaRoomRect != null && !manaRoomRect.gameObject.activeSelf, "Barra de mana some para o guerreiro");

            // Conjurador: sem Inteligência o tanque é curto; com ela, cresce.
            journal.build = new[] { "bola" }; journal.attributes[PocketTree.Fog] = 30;
            SyncRunSpellSlots(); ResetSpellSlotCooldowns();
            float noInt = MaxMana, regenNoInt = ManaRegen;
            journal.attributes[PocketTree.Int] = 12;
            check(UsesMana && MaxMana >= noInt + 50f && ManaRegen > regenNoInt * 1.8f, $"Inteligência dá mana e regeneração ao conjurador ({noInt:0} -> {MaxMana:0})");
            DrawPlayStatus();
            check(manaRoomRect.gameObject.activeSelf, "Barra de mana aparece para o conjurador");
        }

        void TestBossCamera(Action<bool, string> check)
        {
            journal = new Journal(); OpenBook(0);
            int bossArea = Array.FindIndex(book.areas, a => a.type == "chefe");
            check(bossArea >= 0, "Arena do chefe existe na Cripta");
            if (bossArea < 0) return;

            var bossCells = book.cells.Where(t => t.area == bossArea && t.c != "o").ToArray();
            Vector3 center = ZoneCenter(bossArea);
            // Coloca o herói encostado numa borda da arena olhando para o centro (onde está o chefe).
            var edgeCell = bossCells.OrderByDescending(t => Distance(board.Center(t), center)).First();
            Vector3 edgePos = board.Center(edgeCell);

            fighting = bossArea;
            cleared.Remove(bossArea);
            foes.Clear();
            Spawn(book.boss, center, true);
            var bossFoe = foes.Find(e => e.boss && e.hp > 0);
            check(bossFoe != null, "Chefe nasceu na arena para teste de câmera");
            if (bossFoe == null) return;

            hero.position = edgePos;
            Vector3 toBoss = Flat(bossFoe.body.position - hero.position);
            camYaw = Mathf.Atan2(toBoss.x, toBoss.z) * Mathf.Rad2Deg;
            CameraFollow(true);

            Vector3 camPos = view.transform.position;
            float horizDist = Flat(camPos - hero.position).magnitude;
            check(horizDist < BossCamMaxDist - 0.5f && horizDist >= BossCamMinDist - 0.1f,
                $"Câmera do chefe retrai perto da borda da arena (dist={horizDist:0.00}m)");
            check(camPos.y > hero.position.y + BossCamBaseHeight + 0.15f,
                $"Câmera do chefe sobe ao retrair (y={camPos.y - hero.position.y:0.00}m)");

            // Coloca um pilar sintético exatamente entre a câmera e o herói e garante que ele fica oculto.
            Vector3 mid = Vector3.Lerp(camPos, hero.position + Vector3.up * 1.15f, 0.5f);
            var pillar = Box("PilarTesteCam", new Vector3(mid.x, hero.position.y + 1.5f, mid.z), new Vector3(1.2f, 3.0f, 1.2f), Color.gray, world);
            var pr = pillar.GetComponent<Renderer>();
            bossOccluderArea = -1; // força recoleta incluindo o pilar de teste
            CameraFollow(true);
            bool hidden = !pr.enabled || pr.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            check(hidden, "Obstáculo entre a câmera do chefe e o herói fica oculto/transparente");

            // Opção "De cima": mantém a câmera aérea durante o chefe e restaura obstáculos.
            journal.bossTopCam = true;
            CameraFollow(true);
            check(camChase <= 0.001f && view.transform.position.y > hero.position.y + 12f,
                $"Modo de cima mantém câmera aérea no chefe (y={view.transform.position.y - hero.position.y:0.0}m)");
            bool restoredTop = pr.enabled && pr.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            check(restoredTop, "Obstáculo volta ao normal ao trocar para câmera de cima");
            journal.bossTopCam = false;

            // Ao encerrar o duelo, o obstáculo volta ao normal.
            foes.Clear(); fighting = -1;
            CameraFollow(true);
            bool restored = pr.enabled && pr.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            check(restored, "Obstáculo volta ao normal quando sai da câmera do chefe");
            Destroy(pillar);
        }

        void TestForestScenery(Action<bool, string> check)
        {
            journal = new Journal(); OpenBook(5);
            var root = world.Find("Geometria modular/CenarioFlorestaAmaldicoada");
            check(root != null, "Cenário da Floresta Amaldiçoada foi gerado");
            if (!root) return;
            const string kit = "arco_pedra arvore_morta boca_toca carroca corvo fungos_prateleira gaiola grade_funeraria jazigo_aberto laje_runica mausoleu moita_seca mureta portao_selos raiz_alvenaria raiz_anciao raiz_rasteira samambaia tapete_musgo tronco_oco";
            var names = world.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToHashSet();
            var missing = kit.Split(' ').Where(id => !names.Contains(id)).ToArray();
            check(missing.Length == 0, "Kit da Floresta aplicado: " + (missing.Length == 0 ? "20/20" : string.Join(", ", missing)));
            var trails = root.Find("TrilhasDePedra");
            var ground = root.Find("DetalhesChaoFloresta");
            var circles = root.Find("CirculosRunicos");
            var clusters = root.Find("ClustersFloresta");
            var story = root.Find("NarrativaFloresta");
            var vfx = world.Find("VFXFlorestaAmaldicoada");
            var sun = world.Find("Luz principal")?.GetComponent<Light>();

            check(trails != null && trails.childCount >= 10, $"Trilhas de pedra criadas ({(trails ? trails.childCount : 0)})");
            check(ground != null && ground.childCount >= 10, $"Decals e poças de chão criados ({(ground ? ground.childCount : 0)})");
            check(circles != null && circles.childCount > 0, $"Círculos rúnicos reforçados ({(circles ? circles.childCount : 0)})");
            check(clusters != null && clusters.childCount >= 15, $"Clusters de vegetação e props criados ({(clusters ? clusters.childCount : 0)})");
            check(story != null && story.childCount > 0, $"Cenas de narrativa ambiental criadas ({(story ? story.childCount : 0)})");
            check(vfx != null && vfx.childCount > 0, $"Névoa rasteira e espíritos criados ({(vfx ? vfx.childCount : 0)})");
            check(sun != null && sun.cookie != null, "Sombra de copa (Light Cookie) aplicada no sol da Floresta");
            check(root.GetComponentsInChildren<Collider>(true).Length == 0, "Detalhes visuais da Floresta não adicionam colisores bloqueando a movimentação");
            check(forestLightZones.Count > 0, $"Zonas de luz da Floresta registradas ({forestLightZones.Count})");
            var cemetery = root.Find("Cemitério do Círculo das Almas");
            var center = ZoneCenter(ForestRitualArea);
            var doorway = center + CemeteryArch;
            var forward = Quaternion.Euler(0f, 22f, 0f) * Vector3.forward;
            var fence = center + new Vector3(-11.1f, 0f, -.25f);
            var fenceRun = cemetery ? cemetery.Find("Grade de ferro do cemitério") : null;
            check(fenceRun && fenceRun.Find("Mureta da grade") &&
                fenceRun.Find("Capeamento de pedra") && fenceRun.Find("Barras de ferro 3D"),
                "Cerca do cemitério tem base de alvenaria, capeamento e barras com volume");
            check(fenceRun &&
                ConstructionBlocks(fence - Vector3.forward, fence + Vector3.forward) &&
                !ConstructionBlocks(doorway - forward, doorway + forward),
                "A grade bloqueia nas barras e deixa livre a passagem do arco");
            var reachable = MacroWalkable(Board.Key(hero.position), null);
            check(book.cells.Where(t => t.area == ForestRitualArea && t.c == "L")
                .All(t => reachable.Contains(t.Key)), "As quatro placas do Círculo das Almas são alcançáveis");

            // Testa Frenesi: Cheiro de Sangue no Lobisomem Alfa
            Spawn("*lobisomem", ZoneCenter(1));
            var wolf = foes.LastOrDefault();
            check(wolf != null && IsMiniBoss(wolf), "Lobisomem Alfa reconhecido como mini-chefe");
            if (wolf != null)
            {
                float dmgFull = EnemyPassiveDamageMult(wolf);
                float spdFull = EnemyPassiveSpeedMult(wolf);
                wolf.hp = wolf.max * 0.2f;
                float dmgLow = EnemyPassiveDamageMult(wolf);
                float spdLow = EnemyPassiveSpeedMult(wolf);
                check(dmgLow > dmgFull + 0.35f, $"Frenesi do Lobisomem escala dano com vida baixa ({dmgFull:F2} -> {dmgLow:F2})");
                check(spdLow > spdFull + 0.20f, $"Frenesi do Lobisomem escala velocidade com vida baixa ({spdFull:F2} -> {spdLow:F2})");
            }
        }

        void TestMineScenery(Action<bool, string> check)
        {
            journal = new Journal(); OpenBook(2);
            var root = world.Find("Geometria modular/CenarioMinasGoblins");
            check(root != null, "Cenário das Minas dos Goblins foi gerado");
            if (!root) return;
            var ground = root.Find("ChaoEPassarelasMina");
            var rails = root.Find("TrilhosESustentacaoMina");
            var lights = root.Find("CristaisEBraseirosMina");
            var goblins = root.Find("GaleriaDosGoblins");
            var vfx = world.Find("VFXMinasGoblins");

            check(ground != null && ground.childCount >= 15, $"Chão variado e passarelas de madeira criados ({(ground ? ground.childCount : 0)})");
            check(rails != null && rails.childCount >= 10, $"Carrinhos tombados, minérios e vigas criados ({(rails ? rails.childCount : 0)})");
            check(lights != null && lights.childCount >= 10, $"Cristais azuis e braseiros quentes criados ({(lights ? lights.childCount : 0)})");
            check(goblins != null && goblins.childCount >= 10, $"Clusters da Galeria dos Goblins criados ({(goblins ? goblins.childCount : 0)})");
            check(vfx != null && vfx.childCount > 0, $"Partículas atmosféricas das Minas criadas ({(vfx ? vfx.childCount : 0)})");
            check(root.GetComponentsInChildren<Collider>(true).Length == 0, "Detalhes visuais das Minas não adicionam colisores bloqueando a movimentação");
            var vert = root.Find("VerticalidadeAndaimesMina");
            check(vert != null && vert.childCount >= 10, $"Andaimes, pórticos e Altar do Posto do Golem criados ({(vert ? vert.childCount : 0)})");
            check(mineBarrels.Count >= 4, $"Barris explosivos interativos gerados nas Minas ({mineBarrels.Count})");

            // Testa Couraça frontal do Guardião do Posto (*golem)
            Spawn("*golem", ZoneCenter(5));
            var golem = foes.LastOrDefault();
            if (golem != null && golem.body)
            {
                golem.body.rotation = Quaternion.identity;
                float frontMult = EnemyPassiveDefenseMult(golem, golem.body.position + Vector3.forward * 2f, false);
                float backMult = EnemyPassiveDefenseMult(golem, golem.body.position - Vector3.forward * 2f, false);
                check(frontMult < 0.75f && backMult > 0.95f, $"Couraça frontal do Golem reduz dano na frente ({frontMult:F2}) e não nas costas ({backMult:F2})");
            }
        }
    }
}
