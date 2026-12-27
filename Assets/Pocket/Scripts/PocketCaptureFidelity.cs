using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // Plays the real game loop at a fixed step and photographs it: stills for the Godot sheet and frames for the GIF.
    public sealed partial class PocketGame
    {
        RenderTexture filmTarget;
        Texture2D filmPage;

        IEnumerator CaptureFidelity(string folder)
        {
            Directory.CreateDirectory(folder);
            const int fps = 30;
            Time.captureDeltaTime = 1f / fps;
            Application.runInBackground = true;
            journal = new Journal();
            filmTarget = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            filmPage = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            view.targetTexture = filmTarget;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = view; canvas.planeDistance = 1;

            if (Environment.CommandLine.Contains("--books-only")) { yield return Books(folder); yield break; }
            if (Environment.CommandLine.Contains("--scenery")) { yield return Scenery(folder); yield break; }
            if (Environment.CommandLine.Contains("--sustain")) { yield return SustainFilm(folder); yield break; }
            if (Environment.CommandLine.Contains("--v15")) { yield return V15Film(folder); yield break; }
            if (Environment.CommandLine.Contains("--v16")) { yield return V16Film(folder); yield break; }
            if (Environment.CommandLine.Contains("--v17")) { yield return V17Film(folder); yield break; }
            if (Environment.CommandLine.Contains("--arsenal")) { yield return ArsenalFilm(folder); yield break; }
            if (Environment.CommandLine.Contains("--magias")) { yield return SpellFilm(folder); yield break; }
            if (Environment.CommandLine.Contains("--v18")) { yield return V18Film(folder); yield break; }
            if (Environment.CommandLine.Contains("--v19")) { yield return V19Film(folder); yield break; }
            if (Environment.CommandLine.Contains("--v21")) { yield return V21Film(folder); yield break; }
            if (Environment.CommandLine.Contains("--v20")) { yield return V20Film(folder); yield break; }
            if (Environment.CommandLine.Contains("--v23")) { yield return V23Film(folder); yield break; }
            if (Environment.CommandLine.Contains("--v24")) { yield return V24Film(folder); yield break; }
            if (Environment.CommandLine.Contains("--v25")) { yield return V25Film(folder); yield break; }
            OpenBook(0); yield return Film(40);
            Still(folder, "idle");
            touchMove = Vector2.right; yield return Film(15);
            Still(folder, "correndo");
            touchMove = Vector2.zero; yield return Film(30);
            touchAttack = true; yield return Film(7); touchAttack = false;
            Still(folder, "ataque"); yield return Film(45);
            touchMove = Vector2.left; yield return Film(3);
            touchDodge = true; yield return Film(6);
            Still(folder, "esquiva"); touchMove = Vector2.zero; yield return Film(20);

            // One continuous take: run in, fight, block, dodge, charge.
            OpenBook(0);
            EnterZone(1); yield return Film(30);
            Still(folder, "sala");
            string film = Path.Combine(folder, "filme"); Directory.CreateDirectory(film);
            int n = 0;
            IEnumerator Take(int frames, Action<int> play)
            {
                for (int i = 0; i < frames; i++)
                {
                    play?.Invoke(i);
                    // The camera take shows moves, so the traveller must survive it.
                    if (health < MaxNow * .5f) health = MaxNow;
                    yield return null;
                    Still(film, $"f{n++:000}");
                }
            }
            yield return Take(14, _ => touchMove = Vector2.right);
            yield return Take(12, _ => touchMove = new Vector2(.7f, .7f));
            yield return Take(16, _ => touchMove = Vector2.left);
            yield return Take(70, _ =>
            {
                var foe = Nearest();
                touchMove = foe == null ? Vector2.zero : ToFoe(foe, 1.7f);
                touchAttack = foe != null && Distance(foe.body.position, hero.position) < 2.6f;
            });
            Still(folder, "combate");
            yield return Take(18, i => { touchAttack = false; touchMove = Vector2.left; if (i == 2) touchDodge = true; });
            yield return Take(26, i => { touchMove = Vector2.zero; if (i == 1) touchSkill = true; });
            special = 100;
            yield return Take(30, i =>
            {
                var foe = Nearest(); if (foe != null) touchMove = ToFoe(foe, 1);
                if (i == 3) touchSpecial = true;
            });
            yield return Take(16, _ => touchMove = Vector2.zero);

            view.targetTexture = null;
            Debug.Log("POCKET FIDELITY OK");
            Application.Quit();
        }

        // Capturas v25: barricadas + água profunda no Pântano, ataques naturais (ácido/língua),
        // geografia + minimapa de cada zona (livros 2-8) e machado na mão após retomar save.
        IEnumerator V25Film(string folder)
        {
            const float dt = 1f / 30f;
            journal = new Journal();
            journal.gold = 5000;
            journal.arm = "1:Machado de Lenha";
            journal.shield = "10:Escudo de Torre";
            journal.armory = new[] { journal.arm, journal.shield };

            // 1) Pântano: barricada visível em caminho bloqueado + curvas de declive + água profunda + minimapa
            OpenBook(1);
            var lockedLink = book.joins.FirstOrDefault(l => l.locks is { Length: > 0 });
            if (lockedLink != null)
            {
                hero.position = board.Center(lockedLink.a) + Vector3.back * 1.4f;
                forward = Flat(board.Center(lockedLink.b) - hero.position).normalized;
                if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
                hero.rotation = Quaternion.LookRotation(forward);
            }
            mapRevealed = true; mapVisited = -1; RefreshMinimap();
            CameraFollow(true);
            for (int i = 0; i < 6; i++) { SpellFrame(dt); yield return null; }
            Still(folder, "v25_pantano_barricada_agua");

            // 2) Pântano: ataques naturais — gosma cuspindo bolinha de ácido + sapo usando língua (sem runa arcana!)
            var openTile = book.cells.FirstOrDefault(t => t.area == 0 && t.c == "." && !t.bridge) ?? book.cells[0];
            hero.position = board.Center(openTile);
            forward = Vector3.right; hero.rotation = Quaternion.LookRotation(forward);
            foreach (var f in foes) if (f.body) Destroy(f.body.gameObject);
            foes.Clear();
            Spawn("lodo", Move(hero.position, new Vector3(3.4f, 0f, 1.2f)));
            var slime = foes[^1]; slime.emerge = 0; slime.stun = 0; slime.rest = 0; slime.aim = hero.position;
            Spawn("sapo", Move(hero.position, new Vector3(3.8f, 0f, -1.2f)));
            var toad = foes[^1]; toad.emerge = 0; toad.stun = 0; toad.rest = 0; toad.aim = hero.position;
            CameraFollow(true);
            Attack(slime);
            Attack(toad);
            for (int i = 0; i < 4; i++) { SpellFrame(dt); yield return null; }
            Still(folder, "v25_pantano_ataques_naturais");

            // 3) Demais zonas (Minas, Areias, Gelo, Floresta, Vulcão, Torre): geografia, barricadas e minimapa fiel
            for (int b = 2; b < atlas.books.Length; b++)
            {
                OpenBook(b);
                var lk = book.joins.FirstOrDefault(l => l.locks is { Length: > 0 });
                if (lk != null)
                {
                    hero.position = board.Center(lk.a) + Vector3.back * 1.2f;
                    forward = Vector3.forward; hero.rotation = Quaternion.LookRotation(forward);
                }
                mapRevealed = true; mapVisited = -1; RefreshMinimap();
                CameraFollow(true);
                for (int i = 0; i < 4; i++) { SpellFrame(dt); yield return null; }
                Still(folder, $"v25_zona_{b}_{book.theme}");
            }

            // 4) Machado na mão após retomar save (regressão iPhone)
            OpenBook(0);
            journal.arm = ""; runArm = ""; RefreshHeroWeapons();
            var saved = Capture();
            journal.arm = "1:Machado de Lenha";
            journal.shield = "10:Escudo de Torre";
            Restore(saved);
            mode = 1; ClearUI(); BuildPlayUI();
            hero.rotation = Quaternion.Euler(0, 155f, 0);
            CameraFollow(true);
            for (int i = 0; i < 5; i++) { SpellFrame(dt); yield return null; }
            Still(folder, "v25_machado_retomado");

            view.targetTexture = null;
            Debug.Log("POCKET V25 CAPTURE OK");
            Application.Quit(0);
        }

        // A look at each of the other books, in motion.
        IEnumerator Books(string folder)
        {
            for (int b = 1; b < atlas.books.Length; b++)
            {
                OpenBook(b); touchMove = Vector2.zero; yield return Film(6);
                EnterZone(0); touchMove = new Vector2(.8f, .3f); yield return Film(12);
                Still(folder, $"livro{b + 1}_{book.theme}"); touchMove = Vector2.zero;
                // v13: the biome's tall border (far side) and, where the book climbs, its Godot stairs.
                var anchor = ZoneCenter(Mathf.Min(1, book.areas.Length - 1));
                var rim = book.cells.Where(t => !t.bridge && string.IsNullOrEmpty(t.up) && t.c != "o" &&
                        !board.Tiles.ContainsKey(t.Key + Vector2Int.up) && board.Tiles.ContainsKey(t.Key + Vector2Int.down))
                    .OrderBy(t => Distance(board.Center(t), anchor)).FirstOrDefault();
                if (rim != null) yield return BookShot(folder, $"livro{b + 1}_borda", board.Center(rim) + Vector3.back * Board.Cell * 1.1f);
                var climb = book.cells.Where(t => !string.IsNullOrEmpty(t.up)).OrderBy(t => Distance(board.Center(t), anchor)).FirstOrDefault();
                if (climb != null) yield return BookShot(folder, $"livro{b + 1}_escada", board.Center(climb) + Vector3.back * Board.Cell * .85f);
            }
            // Every creature, turned to the camera.
            OpenBook(0); EnterZone(1); yield return Film(2);
            foreach (var old in foes) Destroy(old.body.gameObject);
            foes.Clear();
            var spot = hero.position;
            for (int i = 0; i < atlas.enemies.Length; i++)
            {
                Spawn(atlas.enemies[i].id, spot + new Vector3((i % 7 - 3) * 2.1f, 0, 3.6f - i / 7 * 2.4f));
                foes[^1].body.rotation = Quaternion.LookRotation(Vector3.back); foes[^1].stun = 99;
            }
            hero.position = spot + Vector3.back * 4; CameraFollow(true); health = MaxNow;
            yield return Film(22); Still(folder, "criaturas");
            // Close look at the rigged ones: hero, skeletons and the king, all turned to the camera.
            foreach (var old in foes) Destroy(old.body.gameObject);
            foes.Clear();
            Spawn("esqueleto", spot + new Vector3(-2, 0, -2.4f)); Spawn("guerreiro", spot + new Vector3(2, 0, -2.4f));
            foreach (var f in foes) { f.body.rotation = Quaternion.LookRotation(Vector3.back); f.stun = 99; }
            forward = Vector3.back; yield return Film(26);
            view.fieldOfView *= .45f; canvas.enabled = false; Still(folder, "rosto"); canvas.enabled = true; view.fieldOfView /= .45f;
            OpenHub(); yield return Film(6); Still(folder, "biblioteca");
            view.targetTexture = null;
            Debug.Log("POCKET FIDELITY OK");
            Application.Quit();
        }

        // The three framings of the Godot comparison: a north stair, the pillar room, the Guard Room's back wall.
        IEnumerator Scenery(string folder)
        {
            OpenBook(0); yield return Film(4);
            foreach (var old in foes) Destroy(old.body.gameObject);
            foes.Clear();
            IEnumerator Shot(string name, Vector3 at)
            {
                at.y = board.Height(at.x, at.z);
                hero.position = at; forward = Vector3.forward; touchMove = Vector2.zero;
                CameraFollow(true); health = MaxNow; yield return Film(20); Still(folder, name);
            }
            // The stair that leaves the Guard Room to the north, seen from its foot (Godot's first print).
            var stair = book.cells.Where(t => !string.IsNullOrEmpty(t.up) && t.area < 0 && Board.Rise(t) == Vector2Int.up)
                            .OrderBy(t => Distance(board.Center(t), ZoneCenter(1))).FirstOrDefault()
                        ?? book.cells.First(t => !string.IsNullOrEmpty(t.up));
            yield return Shot("escada", board.Center(stair) + Vector3.back * Board.Cell * .85f);
            var pillar = book.cells.Where(t => t.c == "o" && t.area >= 0).OrderBy(t => Distance(board.Center(t), ZoneCenter(1))).First();
            yield return Shot("pilares", board.Center(pillar) + new Vector3(1.6f, 0, -2.4f));
            var guard = book.cells.Where(t => t.area == 1 && t.c != "o").ToArray();
            int top = guard.Max(t => t.z);
            var back = guard.Where(t => t.z == top).OrderBy(t => Mathf.Abs(t.x - (float)guard.Average(g => g.x))).First();
            var side = guard.Where(t => t.z == top).OrderBy(t => t.x).First();
            yield return Shot("parede_guarda", board.Center(side) + new Vector3(1.5f, 0, -.4f));
            view.targetTexture = null;
            Debug.Log("POCKET FIDELITY OK");
            Application.Quit();
        }

        IEnumerator BookShot(string folder, string name, Vector3 at)
        {
            at.y = board.Height(at.x, at.z);
            if (at.y < -50) yield break;
            foreach (var old in foes) Destroy(old.body.gameObject);
            foes.Clear();
            hero.position = at; forward = Vector3.forward; touchMove = Vector2.zero;
            CameraFollow(true); health = MaxNow; yield return Film(16);
            view.fieldOfView *= 1.6f; Still(folder, name); view.fieldOfView /= 1.6f; // wider, so the border reads
        }

        void EnterZone(int area)
        {
            hero.position = ZoneCenter(area); currentArea = area; visited.Add(area);
            CameraFollow(true);
        }
        Opponent Nearest()
        {
            Opponent best = null;
            foreach (var foe in foes)
                if (foe.hp > 0 && (best == null || Distance(foe.body.position, hero.position) < Distance(best.body.position, hero.position))) best = foe;
            return best;
        }
        Vector2 ToFoe(Opponent foe, float stop)
        {
            var way = Flat(foe.body.position - hero.position);
            return way.magnitude < stop ? Vector2.zero : new Vector2(way.x, way.z).normalized;
        }
        IEnumerator Film(int frames) { for (int i = 0; i < frames; i++) yield return null; }
        void Still(string folder, string name)
        {
            RefreshPopups();
            Canvas.ForceUpdateCanvases();
            view.Render();
            var before = RenderTexture.active; RenderTexture.active = filmTarget;
            filmPage.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); filmPage.Apply();
            RenderTexture.active = before;
            bool film = name[0] == 'f' && folder.EndsWith("filme");
            File.WriteAllBytes(Path.Combine(folder, name + (film ? ".jpg" : ".png")), film ? filmPage.EncodeToJPG(92) : filmPage.EncodeToPNG());
        }
    }
}
