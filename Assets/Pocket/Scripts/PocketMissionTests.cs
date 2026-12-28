using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        void TestMissions(Action<bool, string> check)
        {
            int totalTested = 0;
            for (int b = 0; b < atlas.books.Length; b++)
                totalTested += TestBookMissions(b, check);
            check(totalTested == 55, $"Total de missões verificadas nos 8 livros: {totalTested} (esperado 55)");
        }

        int TestBookMissions(int bookIndex, Action<bool, string> check)
        {
            journal = new Journal { gold = 200, earnedCrystals = 10, unlocked = 8 };
            OpenBook(bookIndex);
            check(Opening && !mandatory.found && !JournalQuests().Any() && ActiveTrackedMission() == null,
                $"Livro {bookIndex+1}: nenhuma missão no ponto de entrada");
            check(Distance(arrival,firstLeaf.origin) >= 10 && RouteOpen(firstLeaf.origin),
                $"Livro {bookIndex+1}: folha acessível a {Distance(arrival,firstLeaf.origin):F1} m");
            var saved = hero.position;
            hero.position = firstLeaf.origin;
            time = 4; CheckFirstLeaf();
            check(firstLeaf.done && ActiveTrackedMission() == mandatory, "Leitura sem luta libera a missão principal");
            hero.position = saved; time = 0;

            // Regra: obrigatória descoberta depois da folha e bloqueia o chefe; demais começam ocultas.
            int bossIdx = Array.FindIndex(book.areas, a => a.type == "chefe");
            check(mandatory != null && mandatory.found && !MandatoryDone && !GateOpen(bossIdx),
                $"L{bookIndex + 1} regras: obrigatória '{mandatory?.id}' descoberta e bloqueia o chefe");
            bool nonMandatoryHidden = missions.Where(m => m.rank != MissionRank.Mandatory).All(m => !m.found);
            check(nonMandatoryHidden,
                $"L{bookIndex + 1} regras: {missions.Count(m => m.rank != MissionRank.Mandatory)} missões não-obrigatórias começam ocultas");

            int count = 0;
            foreach (var mission in missions.ToArray())
            {
                bool ok = RunMissionTest(bookIndex, mission, check);
                check(ok && mission.done, $"Missão {mission.id} ({mission.title}): gatilho -> conclusão -> recompensa");
                count++;
            }
            return count;
        }

        Trigger FindProp(Mission m, string prefix) =>
            m.props.FirstOrDefault(p => p.tag.StartsWith(prefix, StringComparison.Ordinal));

        void StepTicks(float totalSeconds, float dt = 0.05f, Action beforeEach = null)
        {
            int steps = Mathf.CeilToInt(totalSeconds / dt);
            for (int i = 0; i < steps; i++)
            {
                time += dt;
                beforeEach?.Invoke();
                UpdateMissions(dt);
                UpdateFoes(dt);
            }
        }

        void ClearMissionFoes(Mission m)
        {
            foreach (var f in m.foes.ToArray())
                if (f != null && f.hp > 0) Damage(f, f.hp + 999f);
            foes.RemoveAll(f => f.hp <= 0);
        }

        void UseProp(Trigger p)
        {
            if (p == null) return;
            hero.position = p.position;
            p.use?.Invoke();
        }

        void HitProp(Trigger p)
        {
            if (p == null) return;
            hero.position = p.position;
            p.hit?.Invoke();
        }

        void StepOn(Trigger p)
        {
            if (p == null) return;
            hero.position = p.position;
            p.step?.Invoke();
        }

        void WinActiveBar()
        {
            int safety = 20;
            while (bar != null && safety-- > 0)
            {
                bar.at = bar.centre;
                TapBar();
            }
        }

        void SettleActiveDice()
        {
            if (dice != null) { SettleDice(); SettleDice(); }
        }

        void ClearAllFoes()
        {
            foreach (var f in foes.ToArray())
                if (f != null && f.hp > 0) Damage(f, f.hp + 999f);
            foes.RemoveAll(f => f.hp <= 0);
        }

        void WalkGuideToEnd(Mission m, Trigger actor, float maxSeconds = 60f)
        {
            var g = guides.FirstOrDefault(x => x.prop == actor);
            if (g == null) return;
            for (int i = 0; i < Mathf.CeilToInt(maxSeconds / 0.1f) && !g.ended && m.Active; i++)
            {
                hero.position = actor.position;
                ClearAllFoes();
                time += 0.1f;
                UpdateMissions(0.1f);
            }
        }

        void SolveSequenceByTrial(Mission m, string prefix, bool byStep, Trigger triggerFirst = null)
        {
            if (triggerFirst != null) UseProp(triggerFirst);
            // Move hero away briefly so stillTime doesn't re-trigger auto-play while waiting
            Vector3 savedPos = hero.position;
            hero.position = new Vector3(999f, 0f, 999f);
            moveInput = 1f;
            StepTicks(4.5f, 0.1f);
            moveInput = 0f;
            hero.position = savedPos;

            var keys = m.props.Where(p => p.tag.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
            var foundOrder = new List<int>();
            bool needsPrefix = false;
            while (!m.done && foundOrder.Count < keys.Length)
            {
                bool advanced = false;
                for (int cand = 0; cand < keys.Length; cand++)
                {
                    if (foundOrder.Contains(cand)) continue;
                    if (needsPrefix)
                    {
                        foreach (int k in foundOrder)
                            if (byStep) StepOn(keys[k]); else UseProp(keys[k]);
                        needsPrefix = false;
                    }
                    int stepBefore = m.step;
                    if (byStep) StepOn(keys[cand]); else UseProp(keys[cand]);
                    if (m.done || m.step > stepBefore)
                    {
                        foundOrder.Add(cand);
                        advanced = true;
                        break;
                    }
                    // Wrong candidate reset the sequence to 0; next candidate must re-enter foundOrder
                    needsPrefix = foundOrder.Count > 0;
                }
                if (!advanced) break;
            }
        }

        bool RunMissionTest(int b, Mission m, Action<bool, string> check)
        {
            int goldBefore = journal.gold;
            int crysBefore = journal.earnedCrystals;
            switch (m.id)
            {
                // --- Livro 1: Cripta ---
                case "1.1":
                {
                    UseProp(FindProp(m, "chave"));
                    UseProp(FindProp(m, "portão"));
                    return m.done && journal.gold >= goldBefore + 35 && MandatoryDone;
                }
                case "1.2":
                {
                    var pad = FindProp(m, "cadeado");
                    var boy = FindProp(m, "escudeiro");
                    HitProp(pad); HitProp(pad);
                    WalkGuideToEnd(m, boy);
                    ChooseDialog(1); // Escudo +20
                    return m.done && squireGift == 2;
                }
                case "1.3":
                {
                    var ghost = FindProp(m, "fantasma");
                    UseProp(ghost);
                    UseProp(FindProp(m, "caixão certo"));
                    UseProp(ghost);
                    var dummy = new Opponent { data = new Foe { id = "minion" } };
                    bool bal = Near(MissionDamage(dummy), 1.15f, 0.02f);
                    check(bal, "Ajuste 1.3: Lembrança do Aprendiz soma +15% contra mortos-vivos");
                    return m.done && undeadBonus && bal;
                }
                case "1.4":
                {
                    SolveSequenceByTrial(m, "sino ", false, FindProp(m, "lápide musical"));
                    return m.done && journal.gold >= goldBefore + 50 && journal.earnedCrystals >= crysBefore + 12;
                }
                case "1.5":
                {
                    moveInput = 0.2f; action = 0;
                    UseProp(FindProp(m, "baú vigiado"));
                    return m.done;
                }
                case "1.6":
                {
                    UseProp(FindProp(m, "caixão dourado"));
                    ClearMissionFoes(m);
                    StepTicks(0.15f);
                    return m.done;
                }
                case "1.7":
                {
                    var beetle = FindProp(m, "escaravelho 0");
                    hero.position = beetle.position;
                    StepTicks(0.2f);
                    WalkGuideToEnd(m, beetle);
                    HitProp(FindProp(m, "rachadura"));
                    return m.done && journal.earnedCrystals >= crysBefore + 25;
                }
                case "1.8":
                {
                    var tomb = FindProp(m, "lápide do dado");
                    HitProp(tomb); HitProp(tomb); HitProp(tomb);
                    return m.done && Unlocked("capa_quadriculada");
                }

                // --- Livro 2: Pântano ---
                case "2.1":
                {
                    UseProp(FindProp(m, "Selo de Musgo"));
                    UseProp(FindProp(m, "Selo de Âmbar"));
                    UseProp(FindProp(m, "pedestal 0"));
                    UseProp(FindProp(m, "pedestal 1"));
                    return m.done && journal.gold >= goldBefore + 45 && MandatoryDone;
                }
                case "2.2":
                {
                    var herb = FindProp(m, "herborista");
                    UseProp(herb);
                    for (int i = 0; i < 3; i++) UseProp(FindProp(m, "erva " + i));
                    UseProp(herb);
                    return m.done && acidFlask && journal.earnedCrystals >= crysBefore + 18;
                }
                case "2.3":
                {
                    UseProp(FindProp(m, "alavanca das pontes"));
                    for (int i = 0; i < 3; i++) StepOn(FindProp(m, "ponte " + i));
                    UseProp(FindProp(m, "baú das pontes"));
                    return m.done && journal.gold >= goldBefore + 65 && journal.earnedCrystals >= crysBefore + 15;
                }
                case "2.4":
                {
                    cleared.Add(7);
                    forcedRolls.Enqueue(1); // +30% atk 90s
                    UseProp(FindProp(m, "caldeirão"));
                    bool bal = attackTime90 >= 89f;
                    check(bal, "Ajuste 2.4: Caldeirão Selvagem concede +30% ataque por 90s");
                    return m.done && bal;
                }
                case "2.5":
                {
                    forcedRolls.Enqueue(3); // 20 cristais
                    UseProp(FindProp(m, "poça"));
                    WinActiveBar();
                    return m.done && mudFish && journal.earnedCrystals >= crysBefore + 20;
                }
                case "2.6":
                {
                    var flies = FindProp(m, "libélulas");
                    hero.position = flies.position;
                    StepTicks(0.2f);
                    WalkGuideToEnd(m, flies);
                    UseProp(FindProp(m, "baú das libélulas"));
                    mudFish = true;
                    UseProp(FindProp(m, "toco"));
                    return m.done && Unlocked("sapo_cavalheiro");
                }

                // --- Livro 3: Minas ---
                case "3.1":
                {
                    UseProp(FindProp(m, "alavanca do desvio"));
                    var wagon = FindProp(m, "vagonete");
                    UseProp(wagon);
                    WalkGuideToEnd(m, wagon, 40f);
                    return m.done && journal.gold >= goldBefore + 50 && MandatoryDone;
                }
                case "3.2":
                {
                    UseProp(FindProp(m, "prospector"));
                    var ore = FindProp(m, "carrinho de minério");
                    UseProp(ore);
                    WalkGuideToEnd(m, ore, 40f);
                    return m.done && stoneBonus && journal.gold >= goldBefore + 50;
                }
                case "3.3":
                {
                    journal.gold = Mathf.Max(journal.gold, 100);
                    forcedRolls.Enqueue(20);
                    UseProp(FindProp(m, "goblin mascarado"));
                    ChooseDialog(0);
                    SettleActiveDice();
                    return m.done;
                }
                case "3.4":
                {
                    var keg = FindProp(m, "barril aceso");
                    UseProp(keg);
                    WalkGuideToEnd(m, keg, 20f);
                    return m.done && journal.gold >= goldBefore + 40;
                }
                case "3.5":
                {
                    UseProp(FindProp(m, "canário"));
                    HitProp(FindProp(m, "parede falsa"));
                    return m.done && journal.earnedCrystals >= crysBefore + 20;
                }
                case "3.6":
                {
                    var snail = FindProp(m, "lesma");
                    hero.position = snail.position;
                    StepTicks(0.2f);
                    WalkGuideToEnd(m, snail, 40f);
                    UseProp(FindProp(m, "veia"));
                    return m.done && journal.earnedCrystals >= crysBefore + 30;
                }
                case "3.7":
                {
                    UseProp(FindProp(m, "rocha brilhante"));
                    WinActiveBar();
                    return m.done && Unlocked("picareta_cristal");
                }

                // --- Livro 4: Areias ---
                case "4.1":
                {
                    for (int i = 0; i < 3; i++)
                    {
                        var mir = FindProp(m, "espelho " + i);
                        int safety = 6;
                        while (mir.live && safety-- > 0) UseProp(mir);
                    }
                    return m.done && journal.gold >= goldBefore + 55 && MandatoryDone;
                }
                case "4.2":
                {
                    var scholar = FindProp(m, "explorador");
                    UseProp(scholar);
                    WalkGuideToEnd(m, scholar, 150f);
                    var pharaoh = new Opponent { data = new Foe { id = "farao" } };
                    var other = new Opponent { data = new Foe { id = "cobra" } };
                    bool bal = Near(MissionCrit(pharaoh), 0.20f, 0.01f) && Near(MissionCrit(other), 0f, 0.01f);
                    check(bal, "Ajuste 4.2: Diário do Explorador dá +20% crítico apenas no Faraó");
                    return m.done && pharaohBonus && bal;
                }
                case "4.3":
                {
                    UseProp(FindProp(m, "esfinge"));
                    ChooseDialog(riddleAnswer);
                    return m.done && journal.earnedCrystals >= crysBefore + 20;
                }
                case "4.4":
                {
                    var balProp = FindProp(m, "balança");
                    int savedGold = journal.gold;
                    journal.gold = 30;
                    UseProp(balProp);
                    bool blockedUnder40 = dialog == null && !m.done;
                    journal.gold = Mathf.Max(savedGold, 80);
                    UseProp(balProp);
                    ChooseDialog(0);
                    check(blockedUnder40 && sandHits == 3, "Ajuste 4.4: Balança de Anúbis exige mínimo de 40 moedas e dá escudo de 3 golpes");
                    return m.done && blockedUnder40 && sandHits == 3;
                }
                case "4.5":
                {
                    var beetle = FindProp(m, "rola-ouro");
                    hero.position = beetle.position;
                    StepTicks(0.2f);
                    WalkGuideToEnd(m, beetle, 40f);
                    UseProp(FindProp(m, "baú enterrado"));
                    return m.done && journal.gold >= goldBefore + 85 && journal.earnedCrystals >= crysBefore + 15;
                }
                case "4.6":
                {
                    moveInput = 0.2f; action = 0;
                    var gecko = FindProp(m, "calango");
                    hero.position = gecko.position;
                    StepTicks(1.5f);
                    WalkGuideToEnd(m, gecko, 25f);
                    return m.done && journal.earnedCrystals >= crysBefore + 25;
                }
                case "4.7":
                {
                    foreach (var p in m.props.Where(x => x.tag.StartsWith("fragmento ")).ToArray())
                        UseProp(p);
                    UseProp(FindProp(m, "gato dourado"));
                    return m.done && Unlocked("orelhas_bastet");
                }

                // --- Livro 5: Gelo ---
                case "5.1":
                {
                    if (slideBlock != null)
                    {
                        foreach (var dir in slideBlock.solution)
                        {
                            hero.position = slideBlock.prop.position - new Vector3(dir.x, 0, dir.y) * 2f;
                            slideBlock.prop.use?.Invoke();
                            StepTicks(3f);
                        }
                    }
                    else
                    {
                        var cube = FindProp(m, "bloco de gelo");
                        for (int i = 0; i < 30 && !m.done; i++) { UseProp(cube); StepTicks(1.5f); }
                    }
                    return m.done && journal.gold >= goldBefore + 60 && MandatoryDone;
                }
                case "5.2":
                {
                    UseProp(FindProp(m, "vigia"));
                    UseProp(FindProp(m, "braseiro"));
                    return m.done && freezeProof > 0 && journal.earnedCrystals >= crysBefore + 25;
                }
                case "5.3":
                {
                    forcedRolls.Enqueue(2);
                    UseProp(FindProp(m, "buraco do gelo"));
                    WinActiveBar();
                    return m.done && journal.gold >= goldBefore + 70;
                }
                case "5.4":
                {
                    for (int rune = 0; rune < 3; rune++)
                    {
                        var pair = m.props.Where(p => p.tag == "laje " + rune).ToArray();
                        foreach (var p in pair) StepOn(p);
                    }
                    return m.done && journal.earnedCrystals >= crysBefore + 20;
                }
                case "5.5":
                {
                    forcedRolls.Enqueue(1);
                    var st = FindProp(m, "estátua");
                    HitProp(st); HitProp(st); HitProp(st);
                    return m.done;
                }
                case "5.6":
                {
                    moveInput = 0; action = 0;
                    foreach (var bird in m.props.Where(p => p.tag.StartsWith("coruja ")).ToArray())
                    {
                        hero.position = bird.position;
                        stillTime = 0;
                        StepTicks(2f);
                    }
                    return m.done;
                }
                case "5.7":
                {
                    var bunny = FindProp(m, "lebre");
                    hero.position = bunny.position;
                    StepTicks(0.2f);
                    WalkGuideToEnd(m, bunny, 40f);
                    UseProp(FindProp(m, "baú da lebre"));
                    return m.done && journal.earnedCrystals >= crysBefore + 25;
                }
                case "5.8":
                {
                    UseProp(FindProp(m, "cenoura"));
                    UseProp(FindProp(m, "cachecol"));
                    UseProp(FindProp(m, "pedrinhas"));
                    UseProp(FindProp(m, "monte de neve"));
                    return m.done && Unlocked("boneco_neve");
                }

                // --- Livro 6: Floresta ---
                case "6.1":
                {
                    var keeper = FindProp(m, "coveiro");
                    UseProp(keeper);
                    WalkGuideToEnd(m, keeper, 50f);
                    return m.done && journal.gold >= goldBefore + 65 && MandatoryDone;
                }
                case "6.2":
                {
                    StepOn(FindProp(m, "pegadas"));
                    UseProp(FindProp(m, "amuleto do covil"));
                    return m.done && journal.gold >= goldBefore + 85 && journal.earnedCrystals >= crysBefore + 25;
                }
                case "6.3":
                {
                    forcedRolls.Enqueue(1);
                    moveInput = 0; action = 0;
                    hero.position = FindProp(m, "anel de cogumelos").position;
                    stillTime = 0;
                    StepTicks(3.3f);
                    return m.done && journal.earnedCrystals >= crysBefore + 20;
                }
                case "6.4":
                {
                    HitProp(FindProp(m, "baú do corvo"));
                    ClearMissionFoes(m);
                    StepTicks(0.15f);
                    return m.done;
                }
                case "6.5":
                {
                    HitProp(FindProp(m, "árvore viva"));
                    ClearMissionFoes(m);
                    StepTicks(0.15f);
                    return m.done;
                }
                case "6.6":
                {
                    moveInput = 0; action = 0;
                    hero.position = FindProp(m, "cogumelo 0").position;
                    stillTime = 1.0f;
                    StepTicks(0.2f);
                    SolveSequenceByTrial(m, "cogumelo ", true);
                    return m.done && Unlocked("esporos_azuis");
                }

                // --- Livro 7: Vulcão ---
                case "7.1":
                {
                    var block = FindProp(m, "bloco de basalto");
                    for (int i = 0; i < 30 && block.live; i++) { UseProp(block); StepTicks(1.5f); }
                    UseProp(FindProp(m, "corrente"));
                    return m.done && journal.gold >= goldBefore + 70 && MandatoryDone;
                }
                case "7.2":
                {
                    var bellows = FindProp(m, "fole-manso");
                    UseProp(bellows);
                    DropCoreGear(bellows.position);
                    UseProp(FindProp(m, "engrenagem"));
                    UseProp(bellows);
                    var dummy = new Opponent { data = new Foe { id = "minion" } };
                    bool bal = Near(MissionDamage(dummy), 1.15f, 0.02f);
                    check(bal, "Ajuste 7.2: Peças do Autômato soma +15% de dano até o fim da run");
                    return m.done && forgeBonus && bal;
                }
                case "7.3":
                {
                    UseProp(FindProp(m, "poço de lava"));
                    WinActiveBar();
                    return m.done && journal.gold >= goldBefore + 95 && journal.earnedCrystals >= crysBefore + 20;
                }
                case "7.4":
                {
                    maxHealth = 55f; health = 55f;
                    UseProp(FindProp(m, "bigorna"));
                    ChooseDialog(0);
                    bool bal = maxHealth >= 50f && anvilBurn;
                    check(bal, $"Ajuste 7.4: Bigorna Amaldiçoada respeita piso de 50 HP (maxHP={maxHealth:0}) e ativa queimadura");
                    return m.done && bal;
                }
                case "7.5":
                {
                    var gecko = FindProp(m, "lagartixa");
                    hero.position = gecko.position;
                    StepTicks(0.2f);
                    WalkGuideToEnd(m, gecko, 40f);
                    UseProp(FindProp(m, "cristais da ilhota"));
                    return m.done && journal.earnedCrystals >= crysBefore + 35;
                }
                case "7.6":
                {
                    var tatu = FindProp(m, "tatu");
                    HitProp(tatu);
                    WalkGuideToEnd(m, tatu, 20f);
                    return m.done && journal.gold >= goldBefore + 75;
                }
                case "7.7":
                {
                    UseProp(FindProp(m, "anel"));
                    ChooseDialog(0); // Jogar na lava
                    return m.done && Unlocked("aura_brasa");
                }

                // --- Livro 8: Torre ---
                case "8.1":
                {
                    foreach (var t in m.props.Where(p => p.tag.StartsWith("tomo ")).ToArray())
                        UseProp(t);
                    SolveSequenceByTrial(m, "pedestal ", false);
                    return m.done && journal.gold >= goldBefore + 80 && MandatoryDone;
                }
                case "8.2":
                {
                    var draft = FindProp(m, "rascunho");
                    UseProp(draft);
                    UseProp(FindProp(m, "estante da página"));
                    DropScribePage(draft.position);
                    UseProp(FindProp(m, "página do escriba"));
                    UseProp(draft);
                    return m.done && mapRevealed && journal.earnedCrystals >= crysBefore + 25;
                }
                case "8.3":
                {
                    blessings.Add("furia");
                    forcedRolls.Enqueue(15);
                    UseProp(FindProp(m, "livro falante"));
                    ChooseDialog(0);
                    SettleActiveDice();
                    return m.done && doubledBlessing == "furia";
                }
                case "8.4":
                {
                    UseProp(FindProp(m, "livro proibido"));
                    ClearMissionFoes(m);
                    bool bal = grimoireTime >= 44f && grimoireRooms == 2 && SkillSlot == grimoireSkill;
                    check(bal, "Ajuste 8.4: Livro Proibido dá magia forte por 45s ou 2 salas");
                    return m.done && bal;
                }
                case "8.5":
                {
                    moveInput = 0; action = 0;
                    hero.position = FindProp(m, "pena").position;
                    stillTime = 1.0f;
                    StepTicks(0.2f);
                    SolveSequenceByTrial(m, "runa ", false);
                    return m.done;
                }
                case "8.6":
                {
                    UseProp(FindProp(m, "coruja de origami"));
                    ChooseDialog(0);
                    return m.done && Unlocked("corujinha_ombro");
                }
            }
            return false;
        }
    }
}
