using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        // Plays a little: hurts the hero, moves, picks blessings and pokes mission props.
        void ScrambleRun()
        {
            health -= 17; special = 33; time = 91; forward = Vector3.right;
            blessings.Add(Blessings[1]); visited.Add(1); cleared.Add(1);
            var chest = items.FirstOrDefault(x => x.kind == "baú"); if (chest != null) chest.used = true;
            for (int i = 0; i < missionProps.Count; i += 2)
            {
                var p = missionProps[i];
                if (!p.live || p.use == null) continue;
                try { hero.position = p.position; p.use(); } catch (Exception e) { Debug.LogWarning("scramble " + p.tag + ": " + e.Message); }
                if (mode != 1) { mode = 1; BuildPlayUI(); }
            }
            SpawnLoot(LootKind.Coins, hero.position, 7);
            Spawn(book.areas.SelectMany(a => a.waves ?? new Wave[0]).SelectMany(w => w.kinds).DefaultIfEmpty(atlas.enemies[0].id).First(), hero.position + Vector3.forward * 3);
            foes[foes.Count - 1].hp *= .5f;
            foreach (var pair in gates) if (pair.Value) pair.Value.SetActive(!GateOpen(pair.Key));
        }

        string Fingerprint()
        {
            var s = Capture();
            s.mode = 1; s.drops.ForEach(d => d.position = Vector3.zero);
            string lines = JsonUtility.ToJson(s, true);
            // Rounded so that the last bit of a float does not count as a difference.
            return System.Text.RegularExpressions.Regex.Replace(lines, @"-?\d+\.\d+(E-?\d+)?", m => float.Parse(m.Value, System.Globalization.CultureInfo.InvariantCulture).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
        }

        static string FirstDifference(string a, string b)
        {
            var x = a.Split('\n'); var y = b.Split('\n');
            for (int i = 0; i < Mathf.Max(x.Length, y.Length); i++)
            {
                string l = i < x.Length ? x[i] : "(fim)", r = i < y.Length ? y[i] : "(fim)";
                if (l != r) return $"linha {i}: antes [{string.Join(" ", x.Skip(Mathf.Max(0, i - 4)).Take(5).Select(t => t.Trim()))}] depois [{r.Trim()}]";
            }
            return "";
        }

        void TestV22(Action<bool, string> Check)
        {
            // Quest Help: one quest at a time, and the list, banner and marker agree all the way through.
            OpenBook(0); FinishFirstLeaf();
            var followed = MarkedMission();
            Check(followed != null && followed.id == "1.1", "Quest Help começa pela principal");
            var order = new System.Collections.Generic.List<string>();
            for (int guard = 0; guard < 20 && followed != null; guard++)
            {
                Check(ShownMissions().First() == followed && SequentialQuestTarget(followed) != null, $"Lista e marcador seguem {followed.id}");
                DrawPlayStatus(); DrawQuestMarks();
                Check(stepBannerTitle.text.StartsWith(followed.title.ToUpperInvariant()), $"Faixa mostra {followed.id}");
                order.Add(followed.id);
                followed.found = true; CompleteMission(followed); if (mode != 1) { mode = 1; BuildPlayUI(); }
                var next = MarkedMission();
                Check(next != followed, $"Avança sozinho depois de {followed.id}");
                followed = next;
            }
            Check(followed == null && order.Count == missions.Count(m => m.rank != MissionRank.Secret), "Todas as quests visíveis em sequência: " + string.Join(" ", order));
            OpenBook(0); FinishFirstLeaf();
            var side = missions.First(m => m.id == "1.2"); side.found = true; ToggleTrackMission(side);
            Check(MarkedMission() == side, "Escolha manual vale");
            CompleteMission(side);
            Check(MarkedMission().id == "1.1", "Ao concluir a manual, volta ao automático");
            OpenBook(1); FinishFirstLeaf();
            var flies = missions.Find(m => m.id == "2.6");
            flies.found = true; flies.step = 1; ToggleTrackMission(flies);
            Check(ActiveTrackedMission().id == "2.5" && RequestedMission() == flies, "Libélulas pedem a pescaria sem perder a escolha");
            mudFish = true;
            Check(ActiveTrackedMission() == flies && DirectHint(flies).line.Contains("toco"), "Com peixe, retoma o toco");
            OpenBook(1); FinishFirstLeaf();
            var seals = mandatory;
            string first = CurrentStepText(seals);
            var sealProps = seals.props.Where(p => p.tag.Contains("Selo") && p.use != null).ToList();
            if (sealProps.Count > 0) { sealProps[0].use(); Check(CurrentStepText(seals) != first, "2.1 avança o passo ao pegar o primeiro selo"); }

            // Run save: round trip in every book, with no duplicated reward.
            for (int b = 0; b < atlas.books.Length; b++)
            {
                journal.run = ""; OpenBook(b); FinishFirstLeaf(); ScrambleRun();
                string before = Fingerprint();
                int restarts = missions.Select((m, i) => MustRestart(i)).Count(x => x);
                journal.Write(); int gold = journal.gold, ink = journal.ink, done = journal.missionsDone.Count();
                OpenHub();
                journal = Journal.Read();
                Check(StoredRun() != null && ResumeRun(), $"Livro {b + 1}: retoma");
                Check(mode == 5 || mode == 3, $"Livro {b + 1}: volta pausado");
                string after = Fingerprint();
                Check(restarts > 0 || before == after, $"Livro {b + 1}: estado igual (quests reiniciadas: {restarts}) {(before == after ? "" : FirstDifference(before, after))}");
                Check(journal.gold == gold && journal.ink == ink && journal.missionsDone.Count() == done, $"Livro {b + 1}: recompensa não duplica");
            }

            journal.run = ""; OpenBook(0); FinishFirstLeaf(); captureMode = false; LeaveForBackground(); captureMode = true;
            Check(mode == 5 && !string.IsNullOrEmpty(Journal.Read().run), "Segundo plano salva e pausa");
            Finish(false);
            Check(string.IsNullOrEmpty(Journal.Read().run), "Morrer limpa o save da partida");
            OpenBook(0); FinishFirstLeaf(); SaveRun(); mode = 1; Finish(true);
            Check(string.IsNullOrEmpty(Journal.Read().run), "Concluir limpa o save da partida");
            OpenBook(0); FinishFirstLeaf(); SaveRun(); journal.gold += 5; int kept = journal.gold; ToggleRunSave(); SaveRun();
            Check(string.IsNullOrEmpty(Journal.Read().run) && Journal.Read().gold == kept, "Desligado: sem partida salva, progresso permanente continua");
            ToggleRunSave(); OpenHub();
        }

        // Two real processes: the first saves and waits to be killed, the second resumes from disk.
        IEnumerator RunSaveProcess(string path, bool resume)
        {
            captureMode = true; previewUnlocked = true;
            Journal.OverrideFilePath = path; MockPocketStore.OverrideFilePath = path + ".store";
            journal = Journal.Read();
            yield return null;
            if (!resume)
            {
                OpenBook(2); FinishFirstLeaf(); ScrambleRun(); SaveRun();
                File.WriteAllText(path + ".expect", Fingerprint());
                Debug.Log("POCKET RUNSAVE READY");
                while (true) yield return null;
            }
            bool ok = ResumeRun() && mode == 5;
            string expected = File.ReadAllText(path + ".expect"), got = ok ? Fingerprint() : "";
            Debug.Log(ok && expected == got ? "POCKET RUNSAVE RESUMED OK" : "POCKET RUNSAVE FAIL " + (ok ? FirstDifference(expected, got) : "not restored"));
            Application.Quit();
        }
    }
}
