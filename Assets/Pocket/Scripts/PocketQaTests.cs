using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        const string DefaultQaDir = @"C:\Users\alisson\OpenBot\Shared\GameLab\06_qa\pocket_dungeon";

        IEnumerator RunPdTests(string scenarioArg, string customOutDir)
        {
            captureMode = true;
            string outDir = !string.IsNullOrWhiteSpace(customOutDir) ? customOutDir : DefaultQaDir;
            Directory.CreateDirectory(outDir);
            string tmpDir = Path.Combine(outDir, "_tmp_isolated");
            Directory.CreateDirectory(tmpDir);

            string norm = (scenarioArg ?? "all").Trim().ToLowerInvariant();
            string[] allScenarios = { "build_points", "respec", "forge", "dlc_mock", "save_load", "death_return", "loot_pickup", "wardrobe_equip", "crystals_split_save", "sustain", "swamp_water", "v18", "v19", "v20", "v21", "v22", "v23", "v24", "weapon_grip", "cave_music", "cripta_sfx", "missions", "mana", "voices", "perf" };
            string[] fastScenarios = { "build_points", "respec", "forge", "dlc_mock", "save_load", "death_return", "loot_pickup", "wardrobe_equip", "crystals_split_save", "sustain", "swamp_water", "v18", "v19", "v20", "v21", "v22", "v23", "v24", "cave_music", "cripta_sfx", "mana", "voices" };
            string[] toRun = norm == "all" ? allScenarios
                : norm == "fast" ? fastScenarios
                : new[] { norm };

            var suiteLog = new StringBuilder();
            suiteLog.AppendLine($"# Pocket Dungeon Unity - Automated QA Run (-pdtest {norm})");
            suiteLog.AppendLine($"Timestamp: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            suiteLog.AppendLine($"Unity: {Application.unityVersion} | Graphics: {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType})");
            suiteLog.AppendLine();

            int passCount = 0, failCount = 0;

            foreach (string sc in toRun)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"=== SCENARIO: {sc} ===");
                sb.AppendLine($"Started: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

                string jPath = Path.Combine(tmpDir, $"journal_{sc}.json");
                string ePath = Path.Combine(tmpDir, $"entitlements_{sc}.json");
                CleanTestFiles(jPath, ePath);
                Journal.OverrideFilePath = jPath;
                MockPocketStore.OverrideFilePath = ePath;

                bool ok = true;
                void Check(bool cond, string detail)
                {
                    sb.AppendLine((cond ? "[PASS] " : "[FAIL] ") + detail);
                    if (!cond) ok = false;
                }

                if (sc == "perf")
                {
                    yield return RunPerfScenario(sb, Check);
                }
                else
                {
                    try
                    {
                        switch (sc)
                        {
                            case "build_points": TestBuildPoints(Check); break;
                            case "respec": TestRespec(Check); break;
                            case "forge": TestForge(Check); break;
                            case "dlc_mock": TestDlcMock(Check); break;
                            case "save_load": TestSaveLoad(Check); break;
                            case "death_return": TestDeathReturn(Check); break;
                            case "loot_pickup": TestLootPickup(Check); break;
                            case "wardrobe_equip": TestWardrobeEquip(Check); break;
                            case "crystals_split_save": TestCrystalsSplitSave(Check); break;
                            case "missions": TestMissions(Check); break;
                            case "mana": TestMana(Check); break;
                            case "voices": TestCreatureVoices(Check); TestLeafSize(Check); TestInteractPrompts(Check); TestQuestHelpNoSpoilers(Check); TestBossCamera(Check); TestForestScenery(Check); TestMineScenery(Check); break;
                            case "sustain": TestSustain(Check); break;
                            case "swamp_water": TestSwampWater(Check); break;
                            case "v18": TestV18(Check); break;
                            case "v19": TestV19(Check); break;
                            case "v20": TestV20(Check); break;
                            case "v21": TestV21(Check); break;
                            case "v22": TestV22(Check); break;
                            case "v23": TestV23(Check); break;
                            case "v24": TestV24(Check); break;
                            case "weapon_grip": TestWeaponGrip(Check); break;
                            case "boss_anims": TestBossAnimations(Check); break;
                            case "cave_music": TestCaveMusic(Check); break;
                            case "cripta_sfx": TestCriptaSfx(Check); break;
                            default:
                                Check(false, $"Cenário desconhecido: '{sc}'. Opções: build_points, respec, forge, dlc_mock, save_load, death_return, loot_pickup, wardrobe_equip, crystals_split_save, sustain, swamp_water, missions, perf, fast, all.");
                                break;
                        }
                    }
                    catch (Exception ex)
                    {
                        Check(false, $"Exception em {sc}: {ex}");
                    }
                    yield return null;
                }

                sb.AppendLine($"RESULT: {(ok ? "PASS" : "FAIL")} ({sc})");
                string logFile = Path.Combine(outDir, $"pdtest_{sc}.log");
                File.WriteAllText(logFile, sb.ToString(), Encoding.UTF8);
                UnityEngine.Debug.Log($"[PDTEST] {sc} => {(ok ? "PASS" : "FAIL")} ({logFile})");

                suiteLog.Append(sb);
                suiteLog.AppendLine();
                if (ok) passCount++; else failCount++;
            }

            Journal.OverrideFilePath = null;
            MockPocketStore.OverrideFilePath = null;
            try { if (Directory.Exists(tmpDir)) Directory.Delete(tmpDir, true); } catch { }

            suiteLog.AppendLine($"=== SUMMARY: {passCount} PASS, {failCount} FAIL ===");
            suiteLog.AppendLine($"OVERALL: {(failCount == 0 ? "PASS" : "FAIL")}");
            if (toRun.Length > 1)
                File.WriteAllText(Path.Combine(outDir, $"pdtest_{norm}.log"), suiteLog.ToString(), Encoding.UTF8);

            Application.Quit(failCount == 0 ? 0 : 1);
        }

        static void CleanTestFiles(params string[] paths)
        {
            foreach (string p in paths)
            {
                foreach (string sfx in new[] { "", ".bak", ".new" })
                    if (File.Exists(p + sfx)) File.Delete(p + sfx);
            }
        }

        static bool Near(float a, float b, float eps = 0.01f) => Mathf.Abs(a - b) <= eps;

        void TestBuildPoints(Action<bool, string> Check)
        {
            journal = new Journal { attributesFree = 12, ink = 200 };
            Check(Near(journal.MaxHealth, 100f) && Near(journal.Damage, 12f) && Near(journal.Crit, 0.05f),
                $"Stats iniciais (0 pts): HP={journal.MaxHealth:0.0} Dmg={journal.Damage:0.00} Crit={journal.Crit:P1}");

            // Comprar 4 PT com Tinta (15 + 20 + 25 + 35 = 95 Tinta)
            for (int i = 0; i < 4; i++)
            {
                int price = Journal.Prices[journal.purchased];
                journal.ink -= price;
                journal.purchased++;
                journal.talentsFree++;
            }
            Check(journal.ink == 105 && journal.talentsFree == 4 && journal.purchased == 4,
                $"Compra de 4 PT com Tinta: ink={journal.ink} (esperado 105), PT livres={journal.talentsFree}");

            // Gastar 12 PA: 5 STR, 4 VIT, 3 SPD
            journal.attributes[0] = 5;
            journal.attributes[PocketTree.Vid] = 4;
            journal.attributes[PocketTree.Vel] = 3;
            journal.attributesFree -= 12;
            journal.Write();

            Check(journal.attributesFree == 0, $"PA restantes após investir 5 STR + 4 VIT + 3 SPD: {journal.attributesFree}");
            Check(Near(EffMaxHealth(true), 112f), $"Vida com VID=4: {EffMaxHealth(true):0.0} (esperado 112.0)");
            Check(Near(Scale(PocketTree.For, true), 1.1f), $"Dano físico com FOR=5: {Scale(PocketTree.For, true):0.00}x (1.10)");
            Check(Near(journal.Move, 5.356f), $"Move={journal.Move:0.000} (5.356)");

            // Gastar 3 PT na Escola da Luz (índice 3: D1, D2, D3) -> destrava Sinergia 1 (Veredito Solar: STR>=5 + LUZ>=3)
            Check(!journal.BuyNode(3, 3), "Trava de Ápice (D4) bloqueia compra antes de ter 3 PT na escola");
            Check(journal.BuyNode(3, 0) && journal.BuyNode(3, 1) && journal.BuyNode(3, 2),
                $"Compra de 3 nós em Luz (D1, D2, D3): School(Luz)={journal.School(3)}, PT livres={journal.talentsFree}");

            journal.attributes[PocketTree.For] = 10;
            Check(SealUnlocked(1) && !SealUnlocked(2), "Sinergia 'Veredito Solar' (FOR 10 + LUZ 3) desbloqueada e 'Raízes Sagradas' bloqueada");
            OpenHub();
            DrawBuild();
            CycleSeal();
            Check(journal.synergy == 1, $"CycleSeal ativou 'Veredito Solar' (synergy={journal.synergy} · {Seals[journal.synergy]})");

            CycleSlot(0); // Arma -> Lâmina Consagrada (Luz=4)
            CycleSlot(1); // Skill -> Martelo da Aurora (Luz=4)
            Check(journal.weapon == 4 && journal.skill == 4, $"Slots equipados na UI Build: arma={SlotName(0, journal.weapon)}, skill={SlotName(1, journal.skill)}");

            OpenBook(0);
            Check(Near(maxHealth, 112f) && Near(health, 112f), $"Stats aplicados ao entrar no Livro 1: health={health:0}/{maxHealth:0}");
        }

        void TestRespec(Action<bool, string> Check)
        {
            // Caso 1: Nível <= 5 -> Respec gratuito
            journal = new Journal { level = 4, gold = 30, ink = 100, attributesFree = 9 };
            for (int i = 0; i < 3; i++) { journal.ink -= Journal.Prices[journal.purchased++]; journal.talentsFree++; } // gasta 60 tinta
            journal.attributes[0] = 5; journal.attributes[1] = 4; journal.attributesFree = 0;
            journal.BuyNode(0, 0); journal.BuyNode(0, 1); journal.BuyNode(0, 2);
            journal.weapon = 1; journal.skill = 1;

            bool freeOk = journal.Respec();
            Check(freeOk && journal.gold == 30, $"Respec grátis no nível 4 não cobrou ouro (ouro={journal.gold})");
            Check(journal.attributesFree == 9 && journal.attributes.All(a => a == 0),
                $"Respec devolveu 100% dos PA ({journal.attributesFree} PA) e zerou atributos");
            Check(journal.ink == 100 && journal.purchased == 0 && journal.talentsFree == 0 && journal.nodes.All(n => n == 0),
                $"Respec devolveu 100% da Tinta ({journal.ink}) e limpou todos os 20 nós de magia");
            Check(journal.weapon == 0 && journal.skill == 0 && journal.special == 0 && journal.synergy == 0,
                "Respec resetou slots equipados e selo ativo para o kit base");

            // Caso 2: Nível > 5 e > 4 PT gastos -> custa 50 ouro (bloqueia com 40, aprova com 120)
            journal = new Journal { level = 8, gold = 40, ink = 250, attributesFree = 10 };
            for (int i = 0; i < 5; i++) { journal.ink -= Journal.Prices[journal.purchased++]; journal.talentsFree++; } // 15+20+25+35+45 = 140 tinta
            journal.attributes[0] = 6; journal.attributes[3] = 4; journal.attributesFree = 0;
            journal.BuyNode(0, 0); journal.BuyNode(0, 0); journal.BuyNode(0, 1); journal.BuyNode(0, 3); // 5 PT em Elemental
            journal.synergy = 5;

            Check(!journal.Respec() && journal.gold == 40 && journal.School(0) == 5,
                "Respec pago bloqueou corretamente quando ouro < 50 (40 ouro)");

            journal.gold = 120;
            bool paidOk = journal.Respec();
            Check(paidOk && journal.gold == 70 && journal.ink == 250 && journal.attributesFree == 10 && journal.School(0) == 0 && journal.synergy == 0,
                $"Respec pago no nível 8 cobrou 50 ouro (120->70) e devolveu 10 PA e 250 Tinta");
        }

        void TestForge(Action<bool, string> Check)
        {
            journal = new Journal { gold = 330 };
            OpenHub();
            DrawForge();

            // Melhorar arma (slot 0), armadura (slot 1), amuleto (slot 2) no nível 0->1 (custo 20 cada)
            float dmg0 = journal.Damage, hp0 = journal.MaxHealth, crit0 = journal.Crit;
            for (int slot = 0; slot < 3; slot++)
            {
                int cost = 20 + journal.forge[slot] * 20;
                journal.gold -= cost;
                journal.forge[slot]++;
            }
            journal.Write();
            Check(journal.gold == 270 && journal.forge[0] == 1 && journal.forge[1] == 1 && journal.forge[2] == 1,
                $"Forja nv 1 nos 3 slots cobrou 60 ouro (330->270)");
            Check(Near(journal.Damage, 13.44f) && Near(journal.MaxHealth, 112f) && Near(journal.Crit, 0.09f),
                $"Bônus aplicados: Dmg {dmg0:0.0}->13.44 ({journal.Damage:0.00}), HP {hp0:0}->112 ({journal.MaxHealth:0}), Crit {crit0:P0}->9% ({journal.Crit:P0})");

            // Subir arma até o teto 5/5 (custos restantes: 40 + 60 + 80 + 100 = 280; com 270 deve parar no nv 4 com 90 restantes!)
            while (journal.forge[0] < 5)
            {
                int cost = 20 + journal.forge[0] * 20;
                if (journal.gold < cost) break;
                journal.gold -= cost;
                journal.forge[0]++;
            }
            Check(journal.forge[0] == 4 && journal.gold == 90,
                $"Trava de ouro na Forja: parou em nv {journal.forge[0]}/5 com {journal.gold} ouro quando custo era 100");

            journal.gold += 10; // agora 100 ouro exatos para nv 5
            int finalCost = 20 + journal.forge[0] * 20;
            journal.gold -= finalCost;
            journal.forge[0]++;
            Check(journal.forge[0] == 5 && journal.gold == 0 && Near(journal.Damage, 19.2f),
                $"Forja atingiu teto 5/5: ouro=0, Damage={journal.Damage:0.00} (esperado 19.20)");
        }

        void TestDlcMock(Action<bool, string> Check)
        {
            journal = new Journal { gold = 175, ink = 45, level = 3, unlocked = 2 };
            journal.Write();

            var manifest = JsonUtility.FromJson<PocketManifest>(Resources.Load<TextAsset>("Pocket/dlc_manifest").text);
            Check(manifest != null && manifest.packages != null && manifest.packages.Length >= 2,
                $"dlc_manifest carregado com {manifest?.packages?.Length ?? 0} pacotes");

            const string skinId = "dlc.skin.capas_biblioteca";
            const string bookId = "dlc.book.catacumbas_relogio";

            var store = new MockPocketStore(true);
            Check(!store.Owns(skinId) && !store.Unlocked(skinId) && !store.Owns(bookId),
                "Estado inicial sem licenças em entitlements.json");

            // Ligar skin DLC e equipar
            Check(store.SimulatePurchase(skinId, true) && store.Owns(skinId) && store.Unlocked(skinId),
                "Simulação de compra ativou owned=true, unlocked=true para pacote de skin");
            journal.skin = 1;
            journal.Write();
            OpenBook(0);
            bool cloakOn = hero.Find("Capa cosmética") != null;
            Check(cloakOn, "Skin DLC equipada aparece no Viajante quando licença está ativa");

            // Ligar livro extra com owned=true, unlocked=false (distinção posse vs desbloqueio) e depois unlocked=true
            Check(store.SimulatePurchase(bookId, false) && store.Owns(bookId) && !store.Unlocked(bookId),
                "Livro extra DLC diferencia posse (owned=true) de desbloqueio em jogo (unlocked=false)");
            store.SetEntitlement(bookId, true, true);
            Check(new MockPocketStore(false).Unlocked(bookId), "Livro extra DLC persiste unlocked=true ao recarregar loja");

            // Desligar licença da skin com skin=1 salva -> fallback seguro sem corromper journal.json!
            store.SetEntitlement(skinId, false, false);
            var reloaded = Journal.Read();
            OpenBook(0);
            bool cloakAfterRevoke = hero.Find("Capa cosmética") != null;
            Check(!cloakAfterRevoke, "Fallback offline: remover licença desativa visual da skin sem crash");
            Check(reloaded.gold == 175 && reloaded.ink == 45 && reloaded.level == 3 && reloaded.unlocked == 2 && reloaded.skin == 1,
                "Integridade do save: journal.json permaneceu intacto (gold=175, level=3, skin=1 preservada) após alternar entitlements.json");
        }

        void TestSaveLoad(Action<bool, string> Check)
        {
            var src = new Journal
            {
                unlocked = 6, gold = 412, ink = 88, xp = 135, level = 7,
                attributesFree = 2, talentsFree = 1, purchased = 5,
                weapon = 2, skill = 4, special = 1, synergy = 5, skin = 1,
                treeVersion = 4, build = new[] { "mortal", "bola", "raio" },
                books = new[] { "mortal", "mortal+", "bola" }
            };
            src.best = new[] { 95, 142, 188, 210, 265, 0, 0, 0 };
            src.attributes = new[] { 6, 4, 5, 7, 3, 2, 1, 9 };
            src.nodes[0] = 2; src.nodes[1] = 1; src.nodes[3] = 1; src.nodes[12] = 1;
            src.forge = new[] { 3, 2, 4 };
            src.AwardGear(0, 2, 1);
            src.AwardGear(1, 2, 2);
            src.Write();
            // Segunda gravação valida escrita atômica com .bak
            src.gold = 425;
            src.Write();

            var dst = Journal.Read();
            Check(dst.gold == 425 && dst.ink == 88 && dst.xp == 135 && dst.level == 7 && dst.unlocked == 6,
                $"Campos escalares preservados: gold={dst.gold}, ink={dst.ink}, xp={dst.xp}, lv={dst.level}, unlocked={dst.unlocked}");
            Check(dst.attributes.SequenceEqual(src.attributes) && dst.best.SequenceEqual(src.best) && dst.forge.SequenceEqual(src.forge),
                "Vetores attributes[8], best[8] e forge[3] idênticos após save/load");
            Check(dst.books.SequenceEqual(src.books), "Grimórios comprados preservados após save/load");
            Check(dst.nodes.SequenceEqual(src.nodes) && dst.build.SequenceEqual(src.build), "Build da árvore idêntica após save/load");
            Check(dst.weapon == 2 && dst.skill == 4 && dst.special == 1 && dst.synergy == 5 && dst.SetBook == 2,
                $"Loadout e conjunto de 2 peças preservados (weapon={dst.weapon}, skill={dst.skill}, special={dst.special}, synergy={dst.synergy}, SetBook={dst.SetBook})");
            Check(File.Exists(Journal.OverrideFilePath + ".bak"), "Arquivo de backup atômico (.bak) gerado na atualização do save");

            var old = new Journal { level = 6, treeVersion = 3, attributesFree = 1, attributes = new[] { 6, 4, 5, 7, 3 }, build = new[] { "mortal" } };
            old.Write();
            var migrated = Journal.Read();
            Check(migrated.treeVersion == 4 && migrated.attributes.Length == 8 && migrated.attributes.All(a => a == 0)
                && migrated.attributesFree == PocketTree.StartPoints + PocketTree.PointsPerLevel * 5 && migrated.build.Length == 0,
                $"Save antigo devolve os pontos ({migrated.attributesFree}) e zera a build");
        }

        void TestDeathReturn(Action<bool, string> Check)
        {
            journal = new Journal { unlocked = 3, gold = 140, ink = 65, level = 4, attributesFree = 1 };
            journal.attributes[0] = 4;
            journal.attributes[PocketTree.Vid] = 2;
            journal.forge[0] = 2;
            journal.best[0] = 110;
            journal.best[1] = 145;
            journal.Write();

            // Entrar no Livro 3 (índice 2), simular combate e morte real (com gravação ativa no save isolado)
            OpenBook(2);
            Check(mode == 1 && hero != null, $"Entrou no Livro 3 ({book.title}) com HP={health:0}/{maxHealth:0}");
            journal.gold += 12; // ouro ganho antes de cair

            bool prevCapture = captureMode;
            captureMode = false;
            invincible = 0f;
            action = 0;
            Receive(9999f, hero.position + Vector3.forward);
            if (health <= 0f && mode == 1) Finish(false);
            captureMode = prevCapture;

            Check(mode == 4 && !won, $"Morte detectada corretamente (mode={mode}, won={won})");

            // Retornar ao Hub como o botão "Voltar à Biblioteca" faz
            OpenHub();
            Check(mode == 0 && book == null, "Retornou à Biblioteca (Hub, mode=0) após a derrota");

            var after = Journal.Read();
            Check(after.unlocked == 3 && after.best[2] == 0 && after.best[0] == 110 && after.best[1] == 145,
                $"Progresso de livros intacto (unlocked={after.unlocked}, Livro 3 não foi selado indevidamente)");
            Check(after.level == 4 && after.ink == 65 && after.gold >= 140 && after.attributes[0] == 4 && after.forge[0] == 2,
                $"Nenhum progresso perdido na morte (gold={after.gold}, ink={after.ink}, lv={after.level}, STR={after.attributes[0]}, forja={after.forge[0]})");
        }

        void TestLootPickup(Action<bool, string> check)
        {
            journal = new Journal();
            OpenBook(0);
            var start = hero.position;
            Spawn(atlas.enemies[0].id, start);
            var enemy = foes.Last();
            Damage(enemy, enemy.hp + 1);
            check(journal.gold == 0 && loot.Exists(item => item.kind == LootKind.Coins), "Inimigo deixa moeda vis?vel antes da coleta");
            var home = hero.position;
            hero.position += Vector3.forward * 10;
            UpdateLoot(.02f);
            check(journal.gold == 0, "Moeda permanece distante");
            hero.position = home;
            DropChestLoot(home, true);
            var bossId = book.boss;
            Spawn(bossId, start, true);
            var boss = foes.Last();
            if (boss.boss) Damage(boss, boss.hp + 1);
            check(boss.boss && loot.Exists(item => item.kind == LootKind.Crystals && item.quantity >= 4), "Chefe sempre deixa cristais");
            UpdateLoot(.02f);
            var saved = Journal.Read();
            check(loot.Count == 0 && journal.gold >= 95 && journal.earnedCrystals >= 6 &&
                saved.gold == journal.gold && saved.earnedCrystals == journal.earnedCrystals, "Proximidade recolhe e grava as duas moedas");
            CheckConstructionRoutes(check);
        }

        void TestWardrobeEquip(Action<bool, string> check)
        {
            journal = new Journal();
            var store = new MockPocketStore(true);
            var drop = Outfits.First(item => item.source == OutfitSource.Drop);
            var shop = Outfits.First(item => item.source == OutfitSource.Store);
            check(!EquipOutfit(drop.id, store) && !EquipOutfit(shop.id, store), "Bloqueia roupas sem drop ou licen?a");
            OpenBook(0);
            SpawnLoot(LootKind.Outfit, hero.position, 1, drop.id);
            UpdateLoot(.02f);
            float hp = journal.MaxHealth, damage = journal.Damage;
            check(EquipOutfit(drop.id, store), "Traje recolhido pode ser vestido");
            journal = Journal.Read();
            OpenBook(0);
            check(hero.Find("Traje " + drop.id) && journal.MaxHealth == hp && journal.Damage == damage, "Traje aparece ap?s recarga e tem zero efeito em vida/dano");
            OpenHub();
            DrawWardrobe();
            check(hubHero.Find("Traje " + drop.id), "Guarda-roupa veste o her?i da biblioteca");
            store.SetEntitlement(shop.entitlementId, true, true);
            check(EquipOutfit(shop.id, store) && EquippedOutfit() == shop, "Licen?a libera roupa de loja");
            store.SetEntitlement(shop.entitlementId, false, false);
            check(EquippedOutfit() == null, "Revoga??o aplica o traje inicial");
        }

        void TestCrystalsSplitSave(Action<bool, string> check)
        {
            journal = new Journal { earnedCrystals = 7 };
            journal.Write();
            var store = new MockPocketStore(true);
            check(store.CreditMockCrystals(12) && !new MockPocketStore(false).CreditMockCrystals(9), "Cr?dito comprado s? no simulador");
            check(Journal.Read().earnedCrystals == 7 && new MockPocketStore(false).PurchasedCrystals == 12,
                "Saldos sobrevivem ? recarga em arquivos distintos");
            journal.earnedCrystals += 2;
            journal.Write();
            check(Journal.Read().earnedCrystals == 9 && new MockPocketStore(false).PurchasedCrystals == 12,
                "Drop s? altera os cristais ganhos");
        }

        IEnumerator RunPerfScenario(StringBuilder sb, Action<bool, string> Check)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                Check(false, "Dispositivo gráfico Null (-nographics). Rode 'perf' com '-batchmode -force-d3d11' (sem -nographics) para medir FPS real na GPU.");
                yield break;
            }

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            const int width = 1600, height = 900;
            const double secondsPerBook = 20.0;
            bool offscreenBatch = Application.isBatchMode;
            RenderTexture rt = null;
            Texture2D syncTex = null;
            if (offscreenBatch)
            {
                rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
                syncTex = new Texture2D(1, 1, TextureFormat.RGB24, false);
            }

            sb.AppendLine($"Mode: {(offscreenBatch ? "Batch Offscreen D3D11 1600x900 + GPU 1x1 sync" : "Windowed 1600x900")} | Duration: {secondsPerBook:0}s/book");
            sb.AppendLine("Book | Theme | Avg FPS | Min FPS (1% low) | Raw Min FPS | Frames");

            var sw = new Stopwatch();
            var frameMs = new List<double>(4096);

            for (int i = 0; i < atlas.books.Length; i++)
            {
                OpenBook(i);
                CheckConstructionRoutes(Check);
                int zone = Array.FindIndex(book.areas, x => x.key == (i is 1 or 7 ? "hub" : "sala1"));
                currentArea = Mathf.Max(0, zone);
                visited.Add(currentArea);
                Vector3 center = ZoneCenter(currentArea);
                hero.position = center;
                CameraFollow(true);
                UpdateProgress(0.04f);

                if (offscreenBatch)
                {
                    view.targetTexture = rt;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = view;
                    canvas.planeDistance = 1f;
                }

                // Warmup de 15 quadros (compilação de shaders/upload de malhas do livro)
                for (int w = 0; w < 15; w++)
                {
                    RenderBenchmarkStep(0.016f, center, w * 0.1f, offscreenBatch, rt, syncTex);
                    if (!offscreenBatch) yield return null;
                }

                frameMs.Clear();
                var totalSw = Stopwatch.StartNew();
                int frames = 0;
                while (totalSw.Elapsed.TotalSeconds < secondsPerBook)
                {
                    sw.Restart();
                    float t = (float)totalSw.Elapsed.TotalSeconds;
                    RenderBenchmarkStep(0.016f, center, t, offscreenBatch, rt, syncTex);
                    if (!offscreenBatch) yield return null;
                    sw.Stop();
                    frameMs.Add(Math.Max(0.05, sw.Elapsed.TotalMilliseconds));
                    frames++;
                    if (offscreenBatch && (frames % 120 == 0)) yield return null;
                }
                totalSw.Stop();

                double avgFps = frames / Math.Max(0.001, frameMs.Sum() / 1000.0);
                var sorted = frameMs.OrderByDescending(x => x).ToArray();
                int onePctCount = Mathf.Max(1, sorted.Length / 100);
                double worst1PctMs = sorted.Take(onePctCount).Average();
                double low1PctFps = 1000.0 / worst1PctMs;
                double rawMinFps = 1000.0 / sorted[0];

                sb.AppendLine($"L{i + 1:00} | {book.theme,-9} | {avgFps,7:0.0} | {low1PctFps,16:0.0} | {rawMinFps,11:0.0} | {frames}");
                Check(avgFps >= 30.0 && (i != 2 || low1PctFps >= 45.0), $"Livro {i + 1} ({book.title}): média {avgFps:0.0} FPS, mín (1% low) {low1PctFps:0.0} FPS, mín bruto {rawMinFps:0.0} FPS ({frames} quadros em 20s)");
            }

            if (offscreenBatch)
            {
                view.targetTexture = null;
                Destroy(rt);
                Destroy(syncTex);
            }
        }

        void CheckConstructionRoutes(Action<bool, string> check)
        {
            var playable = book.cells.Where(cell => cell.area >= 0 && cell.c != "o").ToArray();
            int[] roomCounts = new int[book.areas.Length];
            foreach (var pair in constructionColliders)
                roomCounts[board.Tiles[pair.Key].area]++;
            int least = roomCounts.Min(), most = roomCounts.Max();
            check(constructionColliders.Count > 0 && (HasMacroTerrain || least >= 1) &&
                constructionColliders.All(pair => board.Tiles[pair.Key].c == "." &&
                    ConstructionBlocks(pair.Value.center + new Vector3(-2f, -.8f, 0),
                        pair.Value.center + new Vector3(2f, -.8f, 0))),
                $"{book.theme}: {constructionColliders.Count} bloqueios reais, {least} a {most} estruturas por sala");

            if (HasMacroTerrain)
            {
                var reachable = MacroWalkable(Board.Key(hero.position), null);
                bool allDoorways = book.areas.All(zone => reachable.Contains(zone.anchor.Key)) &&
                    items.All(item => reachable.Contains(Board.Key(item.position)));
                check(allDoorways, $"{book.theme}: rotas reais entre spawn, encontros e interações ({reachable.Count} células)");
                return;
            }

            bool connected = true;
            foreach (var room in playable.GroupBy(cell => cell.area))
            {
                int area = room.Key;
                var doors = book.joins.SelectMany(join => new[] { join.a.Key, join.b.Key })
                    .Where(key => board.Tiles[key].area == area).Distinct();
                var routes = BuildDoorRoutes(room.ToArray(), doors, Board.Key(ZoneCenter(area)));
                connected &= routes.All(point => !constructionColliders.Values.Any(bounds =>
                    bounds.Contains(point + Vector3.up * .28f)));
            }
            check(connected, $"{book.theme}: as constru??es preservam as rotas entre as portas");
        }

        HashSet<Vector2Int> MacroWalkable(Vector2Int start, Func<int, bool> allowed)
        {
            var reachable = new HashSet<Vector2Int> { start };
            var frontier = new Queue<Vector2Int>();
            frontier.Enqueue(start);
            while (frontier.Count > 0)
            {
                Vector2Int key = frontier.Dequeue();
                Vector3 center = board.Center(board.Tiles[key]);
                foreach (var delta in Board.Directions)
                {
                    Vector2Int next = key + delta;
                    if (reachable.Contains(next) || !board.Tiles.TryGetValue(next, out var tile) ||
                        tile.c == "o" || !board.Connected(key, next, allowed) ||
                        ConstructionBlocks(center, board.Center(tile))) continue;
                    reachable.Add(next);
                    frontier.Enqueue(next);
                }
            }
            return reachable;
        }

        void RenderBenchmarkStep(float dt, Vector3 roomCenter, float elapsed, bool offscreenBatch, RenderTexture rt, Texture2D syncTex)
        {
            Vector3 desired = roomCenter + new Vector3(Mathf.Cos(elapsed * 1.3f) * 2.2f, 0f, Mathf.Sin(elapsed * 1.3f) * 2.2f);
            Vector3 step = Flat(desired - hero.position);
            if (step.sqrMagnitude > 0.001f)
            {
                forward = step.normalized;
                hero.rotation = Quaternion.LookRotation(forward);
                hero.position = Move(hero.position, forward * Mathf.Min(step.magnitude, 4.5f * dt));
            }
            PlayHero("Running_A");
            UpdateFoes(dt);
            CameraFollow(true);
            DrawPlayStatus();
            if (offscreenBatch)
            {
                Canvas.ForceUpdateCanvases();
                RefreshSwampReflection();
                view.Render();
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                syncTex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0, false);
                RenderTexture.active = prev;
            }
        }
    }
}
