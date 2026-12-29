using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        IEnumerator CaptureSet(string folder)
        {
            captureMode=true;
            Directory.CreateDirectory(folder);
            journal = new Journal();
            for (int i = 0; i < atlas.books.Length; i++)
            {
                FrameBook(i);
                yield return CaptureFrame(folder, $"{i + 1:00}_{book.theme}_jogo_v10", versionedPair: false);
                var position = view.transform.position;
                var rotation = view.transform.rotation;
                var fog = RenderSettings.fog;
                float far = view.farClipPlane;
                canvas.gameObject.SetActive(false);
                RenderSettings.fog = false;
                view.orthographic = true;
                view.farClipPlane = 1000;
                var min = mapBounds[0];
                var max = mapBounds[1];
                var focus = (min + max) * .5f;
                view.orthographicSize = Mathf.Max((max.x - min.x) * .29f, (max.z - min.z) * .5f) + 14f;
                view.transform.SetPositionAndRotation(focus + new Vector3(0, 420, -25), Quaternion.Euler(86.6f, 0, 0));
                yield return CaptureFrame(folder, $"{i + 1:00}_{book.theme}_mapa_v10", versionedPair: false);
                view.orthographic = false;
                view.farClipPlane = far;
                view.transform.SetPositionAndRotation(position, rotation);
                RenderSettings.fog = fog;
                canvas.gameObject.SetActive(true);

                // 1 captura de missão em andamento por livro (com quest helper e prompt visíveis)
                FrameBookMission(i);
                yield return CaptureFrame(folder, $"{i + 1:00}_{book.theme}_missao_v10", versionedPair: false);
            }
            Debug.Log("POCKET CAPTURES OK");
            Application.Quit();
        }

        IEnumerator CaptureSwamp(string folder)
        {
            captureMode = true;
            Directory.CreateDirectory(folder);
            FrameBook(1);
            yield return CaptureFrame(folder, "02_pantano_v5", versionedPair: false);
            Application.Quit();
        }

        IEnumerator CaptureShowcase(string folder)
        {
            captureMode = true;
            Directory.CreateDirectory(folder);
            journal = new Journal();

            // 1) Minas: Posto do Golem (base da escada olhando o pedestal rúnico elevado + andaimes + feixe de luz)
            OpenBook(2);
            int golemIdx = System.Array.FindIndex(book.areas, a => a.key == "mini");
            currentArea = Mathf.Max(0, golemIdx);
            visited.Add(currentArea);
            var golemStair = book.cells.FirstOrDefault(t => t.area == currentArea && !string.IsNullOrEmpty(t.up));
            Vector3 golemPos = golemStair != null ? board.Center(golemStair) : ZoneCenter(currentArea);
            hero.position = golemPos;
            if (ambientParticles) ambientParticles.MoveTo(golemPos, 2.8f);
            CameraFollow(true);
            PlayHero("Idle_A");
            UpdateProgress(.04f);
            DrawPlayStatus();
            yield return CaptureFrame(folder, "03_minas_posto_golem", versionedPair: false);

            // 2) Minas: Galeria dos Goblins (trilhos, tábuas elevadas, barris explosivos, andaimes)
            int galIdx = System.Array.FindIndex(book.areas, a => a.key == "sala1");
            currentArea = Mathf.Max(0, galIdx);
            visited.Add(currentArea);
            Vector3 galPos = ZoneCenter(currentArea);
            hero.position = galPos;
            if (ambientParticles) ambientParticles.MoveTo(galPos, 2.8f);
            CameraFollow(true);
            UpdateProgress(.04f);
            DrawPlayStatus();
            yield return CaptureFrame(folder, "03_minas_galeria", versionedPair: false);

            // 3) Floresta: Círculo das Almas (trilhas de pedra elevadas, círculos azuis, lanternas, gaiolas, barrancos)
            OpenBook(5);
            int soulIdx = System.Array.FindIndex(book.areas, a => a.key == "enigma");
            currentArea = Mathf.Max(0, soulIdx);
            visited.Add(currentArea);
            Vector3 soulPos = ZoneCenter(currentArea);
            hero.position = soulPos;
            if (ambientParticles) ambientParticles.MoveTo(soulPos, 2.8f);
            CameraFollow(true);
            PlayHero("Idle_A");
            UpdateProgress(.04f);
            DrawPlayStatus();
            yield return CaptureFrame(folder, "06_floresta_circulo", versionedPair: false);

            // 4) Floresta: Clareira dos Corvos
            int crowIdx = System.Array.FindIndex(book.areas, a => a.key == "hub");
            currentArea = Mathf.Max(0, crowIdx);
            visited.Add(currentArea);
            Vector3 crowPos = ZoneCenter(currentArea);
            hero.position = crowPos;
            if (ambientParticles) ambientParticles.MoveTo(crowPos, 2.8f);
            CameraFollow(true);
            UpdateProgress(.04f);
            DrawPlayStatus();
            yield return CaptureFrame(folder, "06_floresta_clareira", versionedPair: false);

            Debug.Log("POCKET SHOWCASE CAPTURES OK");
            Application.Quit();
        }

        IEnumerator CaptureForestKit(string folder)
        {
            captureMode = true;
            Directory.CreateDirectory(folder);
            journal = new Journal();
            OpenBook(5);
            var sites = ForestLandmarkSites();
            for (int i = 0; i < book.areas.Length; i++)
            {
                currentArea = i;
                visited.Add(i);
                hero.position = ZoneCenter(i);
                if (sites.TryGetValue(i, out var landmark))
                {
                    var target = board.Center(landmark) - Vector3.forward * 5f;
                    var foot = book.cells.Where(t => t.area == i && t.c != "o")
                        .OrderBy(t => Distance(board.Center(t), target)).FirstOrDefault();
                    if (foot != null) hero.position = board.Center(foot);
                }
                else if (book.areas[i].key == "preparo")
                {
                    var gate = book.joins.First(link => link.gate == i);
                    var approach = book.cells.Where(t => t.area == i && t.c == ".")
                        .OrderBy(t => Distance(board.Center(t), board.Center(gate.a) - Vector3.forward * 5f)).First();
                    hero.position = board.Center(approach);
                }
                if (ambientParticles) ambientParticles.MoveTo(hero.position, 2.8f);
                CameraFollow(true);
                PlayHero("Idle_A");
                DrawPlayStatus();
                yield return CaptureFrame(folder, $"{i + 1:00}_{book.areas[i].key}", versionedPair: false);
            }
            // Quadros extras do Círculo das Almas: cantos inferiores (set dressing em clusters).
            int ritual = ForestRitualArea;
            if (ritual >= 0)
            {
                currentArea = ritual;
                foreach (var (name, offset) in new[] { ("13_enigma_canto_direito", new Vector3(6.4f, 0f, -3.4f)),
                                                       ("14_enigma_canto_esquerdo", new Vector3(-6.2f, 0f, 2.4f)) })
                {
                    hero.position = ZoneCenter(ritual) + offset;
                    hero.position = new Vector3(hero.position.x, board.Height(hero.position.x, hero.position.z), hero.position.z);
                    if (ambientParticles) ambientParticles.MoveTo(hero.position, 2.8f);
                    CameraFollow(true);
                    PlayHero("Idle_A");
                    DrawPlayStatus();
                    yield return CaptureFrame(folder, name, versionedPair: false);
                }
            }
            // Quadros dos stamps de portao (contrato: portao com alas, nunca solto).
            int shot = 15;
            foreach (var link in book.joins.Where(l => l.gate >= 0))
            {
                var a = board.Center(link.a); var b = board.Center(link.b);
                var tileA = board.Tiles[link.a.Key];
                currentArea = tileA.area; visited.Add(tileA.area);
                var mid = (a + b) * .5f;
                var near = book.cells.Where(t => t.c != "o" && !t.bridge)
                    .OrderBy(t => Distance(board.Center(t), mid - Vector3.forward * 5f)).First();
                hero.position = board.Center(near);
                if (ambientParticles) ambientParticles.MoveTo(hero.position, 2.8f);
                CameraFollow(true);
                PlayHero("Idle_A");
                DrawPlayStatus();
                yield return CaptureFrame(folder, $"{shot++:00}_portao_{link.gate}", versionedPair: false);
            }
            // Quadros dos NPCs falantes (sem anel no chão) e do chefe (sem espiral girando).
            foreach (var npc in missionProps.Where(m => m.model && m.prompt == Talkative).Take(4).ToList())
            {
                var near = book.cells.Where(t => t.c != "o" && !t.bridge)
                    .OrderBy(t => Distance(board.Center(t), npc.position - Vector3.forward * 2.2f + Vector3.right * 1.2f)).First();
                currentArea = Mathf.Max(0, near.area); visited.Add(currentArea);
                hero.position = board.Center(near);
                if (ambientParticles) ambientParticles.MoveTo(hero.position, 2.8f);
                CameraFollow(true); PlayHero("Idle_A"); DrawPlayStatus();
                yield return new WaitForSeconds(.4f);
                yield return CaptureFrame(folder, $"{shot++:00}_npc_{npc.tag}", versionedPair: false);
            }
            int bossArea = System.Array.FindIndex(book.areas, a => a.type == "chefe");
            if (bossArea >= 0)
            {
                currentArea = bossArea; visited.Add(bossArea);
                hero.position = ZoneCenter(bossArea) - Vector3.forward * 1.5f;
                hero.position = new Vector3(hero.position.x, board.Height(hero.position.x, hero.position.z), hero.position.z);
                Spawn(book.boss, ZoneCenter(bossArea) + Vector3.forward * 1.5f, true);
                if (ambientParticles) ambientParticles.MoveTo(hero.position, 2.8f);
                CameraFollow(true); PlayHero("Idle_A"); DrawPlayStatus();
                yield return new WaitForSeconds(6f);
                yield return CaptureFrame(folder, $"{shot++:00}_chefe_aura", versionedPair: false);
            }
            int rings = FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Count(t => t.name is "AuraRuna" or "AuraContraste" or "NpcAnelPresenca");
            Debug.Log($"POCKET FOREST RINGS={rings}");
            Debug.Log($"POCKET FOREST CAPTURES OK lint={(lastMapLintPassed ? "PASS" : "FAIL")}");
            Application.Quit();
        }

        /// <summary>
        /// Auditoria de um livro qualquer: visao de cima, 1 quadro por area e metricas de vazio por celula.
        /// Uso: --capture-book N pasta (N = indice do livro, 0..7).
        /// </summary>
        IEnumerator CaptureBookAudit(int index, string folder)
        {
            captureMode = true;
            Directory.CreateDirectory(folder);
            journal = new Journal();
            OpenBook(index);
            yield return null;

            // Metrica de vazio: renderers (fora do piso) cujo centro cai em cada celula andavel.
            var walk = book.cells.Where(t => t.c != "o" && !t.bridge).ToList();
            var counts = walk.ToDictionary(t => t.Key, _ => 0);
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                var b = r.bounds;
                if (b.size.x > Board.Cell * 2.5f || b.size.z > Board.Cell * 2.5f) continue; // piso/planos grandes
                if (r.transform.IsChildOf(hero)) continue;
                var k = Board.Key(b.center);
                if (counts.ContainsKey(k)) counts[k]++;
            }
            int empty = counts.Values.Count(v => v == 0), sparse = counts.Values.Count(v => v is > 0 and < 3);
            int borders = 0;
            foreach (var t in walk) foreach (var d in Board.Directions) if (!board.Tiles.ContainsKey(t.Key + d)) borders++;
            string perArea = string.Join(" ", book.areas.Select((a, i) =>
            {
                var cells = walk.Where(t => t.area == i).ToList();
                int e = cells.Count(t => counts[t.Key] == 0);
                return $"{a.key}:{cells.Count}c/{(cells.Count == 0 ? 0 : 100 * e / cells.Count)}%vazio";
            }));
            Debug.Log($"POCKET AUDIT livro={index} tema={book.theme} celulas={walk.Count} areas={book.areas.Length} " +
                      $"portoes={book.joins.Count(l => l.gate >= 0)} bordas={borders} vazias={100 * empty / Mathf.Max(1, walk.Count)}% " +
                      $"ralas={100 * sparse / Mathf.Max(1, walk.Count)}% preset={(FloorPreset.For(index)?.ground != null ? "contrato" : "antigo")}");
            Debug.Log("POCKET AUDIT AREAS " + perArea);

            // Visao de cima (sem HUD).
            var position = view.transform.position; var rotation = view.transform.rotation;
            var fog = RenderSettings.fog; float far = view.farClipPlane;
            canvas.gameObject.SetActive(false); RenderSettings.fog = false;
            view.orthographic = true; view.farClipPlane = 1000;
            var min = mapBounds[0]; var max = mapBounds[1];
            view.orthographicSize = Mathf.Max((max.x - min.x) * .29f, (max.z - min.z) * .5f) + 14f;
            view.transform.SetPositionAndRotation((min + max) * .5f + new Vector3(0, 420, -25), Quaternion.Euler(86.6f, 0, 0));
            yield return CaptureFrame(folder, "00_mapa", versionedPair: false);
            view.orthographic = false; view.farClipPlane = far;
            view.transform.SetPositionAndRotation(position, rotation);
            RenderSettings.fog = fog; canvas.gameObject.SetActive(true);

            for (int i = 0; i < book.areas.Length; i++)
            {
                currentArea = i; visited.Add(i);
                hero.position = ZoneCenter(i);
                if (ambientParticles) ambientParticles.MoveTo(hero.position, 2.8f);
                CameraFollow(true); PlayHero("Idle_A"); DrawPlayStatus();
                yield return CaptureFrame(folder, $"{i + 1:00}_{book.areas[i].key}", versionedPair: false);
            }
            Debug.Log($"POCKET AUDIT CAPTURES OK lint={(UsesMapContracts ? (lastMapLintPassed ? "PASS" : "FAIL") : "n/a")}");
            Application.Quit();
        }

        void FrameBook(int i)
        {
            OpenBook(i);
            string key = i switch { 1 => "hub", 2 => "fosso", 4 => "enigma", 5 => "hub", 6 => "mini", 7 => "hub", _ => "sala1" };
            int zone=System.Array.FindIndex(book.areas,x=>x.key==key);
            currentArea=Mathf.Max(0,zone);
            visited.Add(currentArea);
            Vector3 center = ZoneCenter(currentArea);
            if (i == 7 && HasMacroTerrain)
            {
                var stair = book.cells.FirstOrDefault(t => !string.IsNullOrEmpty(t.up));
                if (stair != null) { center = board.Center(stair); currentArea = stair.area; }
            }
            hero.position = center;
            if (ambientParticles) ambientParticles.MoveTo(center, 2.8f);
            CameraFollow(true);
            PlayHero("Attack_A");
            UpdateProgress(.04f);
            DrawPlayStatus();
        }

        void FrameBookMission(int i)
        {
            var featured = missions.FirstOrDefault(m => m.rank == MissionRank.Optional && m.props.Any(p => p.live))
                ?? missions.FirstOrDefault(m => m.props.Any(p => p.live));
            if (featured == null) return;
            var prop = featured.props.First(p => p.live);
            Discover(featured);
            Vector3 offset = new Vector3(0, 0, -1.6f);
            Vector3 target = prop.position + offset;
            if (!board.Tiles.ContainsKey(Board.Key(target))) target = prop.position;
            hero.position = target;
            hero.rotation = Quaternion.LookRotation(Flat(prop.position - hero.position + Vector3.forward * 0.01f));
            if (board.Tiles.TryGetValue(Board.Key(hero.position), out var t)) { currentArea = Mathf.Max(0, t.area); visited.Add(currentArea); }
            if (ambientParticles) ambientParticles.MoveTo(hero.position, 2.8f);
            CameraFollow(true);
            UpdateMissions(.04f);
            DrawPlayStatus();
        }

        IEnumerator CaptureFrame(string folder,string name,bool versionedPair = true)
        {
            const int width=1600,height=900;
            var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32){antiAliasing=4};
            view.targetTexture=target;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=view;
            canvas.planeDistance=1;
            yield return null;
            Canvas.ForceUpdateCanvases();
            if (!view.orthographic) RefreshSwampReflection(force: true);
            view.Render();
            var previous=RenderTexture.active;
            RenderTexture.active=target;
            var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
            texture.ReadPixels(new Rect(0,0,width,height),0,0);
            texture.Apply();
            byte[] png = texture.EncodeToPNG();
            File.WriteAllBytes(Path.Combine(folder,name+".png"), png);
            if(versionedPair) File.WriteAllBytes(Path.Combine(folder,name+"_v3.png"), png);
            RenderTexture.active=previous;
            view.targetTexture=null;
            Destroy(target);
            Destroy(texture);
            Debug.Log("POCKET SHOT "+name);
        }
    }
}
