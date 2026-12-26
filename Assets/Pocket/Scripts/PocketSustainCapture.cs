using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // v14 film: heal and shield orbs dropping and being collected, then the swamp water calling creatures.
    public sealed partial class PocketGame
    {
        IEnumerator SustainFilm(string folder)
        {
            // ---- Part 1: orbs, in the Crypt's Guard Room ----
            OpenBook(0);
            for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            EnterZone(1); yield return Film(6);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();
            string orbFilm = Path.Combine(folder, "orbes_filme"); Directory.CreateDirectory(orbFilm);
            int n = 0;
            var spot = hero.position;
            health = MaxNow * .45f; forward = Vector3.forward;
            string common = atlas.enemies.First(e => !e.elite && e.id != "lodo" && e.id != "lodao").id;
            IEnumerator Take(string dir, int frames, System.Action<int> play)
            {
                for (int i = 0; i < frames; i++) { play?.Invoke(i); yield return null; Still(dir, $"f{n++:000}"); }
            }
            IEnumerator KillAndCollect(Vector3 at, float roll)
            {
                Spawn(common, at); var foe = foes[^1]; foe.stun = 99; foe.hp = Mathf.Min(foe.hp, journal.Damage * .8f);
                foe.body.rotation = Quaternion.LookRotation(Vector3.back);
                forcedOrbRoll = roll; lastOrbTime = -99;
                yield return Take(orbFilm, 40, _ =>
                {
                    touchMove = foe.hp > 0 ? ToFoe(foe, 1.6f) : Vector2.zero;
                    touchAttack = foe.hp > 0 && Distance(foe.body.position, hero.position) < 2.4f;
                });
                touchAttack = false; forcedOrbRoll = -1;
                yield return Take(orbFilm, 14, _ => touchMove = Vector2.zero);   // the orb pops and bobs
                yield return Take(orbFilm, 40, _ =>
                {
                    var orb = orbs.Count > 0 ? orbs[0] : null;
                    touchMove = orb == null ? Vector2.zero : new Vector2(orb.ground.x - hero.position.x, orb.ground.z - hero.position.z).normalized * .55f;
                });
                touchMove = Vector2.zero;
                yield return Take(orbFilm, 22, null);
            }
            yield return KillAndCollect(spot + new Vector3(2.2f, 0, 3.2f), .05f);   // red: heal
            Still(folder, "orbe_cura_coletado");
            yield return KillAndCollect(hero.position + new Vector3(-2.6f, 0, 3.0f), .15f);   // blue: shield
            Still(folder, "orbe_escudo_coletado");
            // A hit on the shield: the blue strip shrinks, life stays.
            Spawn(common, hero.position + Vector3.forward * 1.4f); var biter = foes[^1]; biter.stun = 99;
            invincible = 0; action = 0; Receive(MaxNow * .08f, biter.body.position, biter);
            yield return Take(orbFilm, 24, null);
            Still(folder, "escudo_absorve");
            biter.hp = 0; Destroy(biter.body.gameObject);
            // Guaranteed drops: elite (1) and boss (2), side by side.
            Spawn("*" + common, hero.position + new Vector3(2.5f, 0, 2.5f)); var elite = foes[^1];
            Damage(elite, elite.hp + 1);
            yield return Take(orbFilm, 24, null);
            Still(folder, "elite_solta_orbe");

            // ---- Part 2: the swamp water ----
            OpenBook(1);
            for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();
            bool Water(Tile t) => t.c == "m" && !t.bridge && !constructionColliders.ContainsKey(t.Key);
            var pool = book.cells.Where(Water).OrderByDescending(t =>
                book.cells.Count(o => Water(o) && Mathf.Abs(o.x - t.x) <= 2 && Mathf.Abs(o.z - t.z) <= 2 && Mathf.Abs(board.Center(o).y - board.Center(t).y) < 1)).First();
            var dryTile = book.cells.Where(t => (t.c != "m" || t.bridge) && t.c != "o" && string.IsNullOrEmpty(t.up) && !constructionColliders.ContainsKey(t.Key))
                .OrderBy(t => Distance(board.Center(t), board.Center(pool))).First();
            // Start on the shore and walk into the water.
            hero.position = board.Center(dryTile); CameraFollow(true); health = MaxNow;
            yield return Film(6);
            string waterFilm = Path.Combine(folder, "agua_filme"); Directory.CreateDirectory(waterFilm);
            n = 0;
            Vector3 target = board.Center(pool);
            yield return Take(waterFilm, 40, _ =>
            {
                var way = Flat(target - hero.position);
                touchMove = way.magnitude < .4f ? Vector2.zero : new Vector2(way.x, way.z).normalized * .8f;
            });
            touchMove = Vector2.zero;
            bool warned = false, risen = false, many = false;
            yield return Take(waterFilm, 330, i =>
            {
                if (health < MaxNow * .6f) health = MaxNow;
                var foe = Nearest();
                touchAttack = foe != null && Distance(foe.body.position, hero.position) < 2.3f && i % 8 < 3;
                touchMove = Vector2.zero;
                if (!warned && rises.Count > 0) { warned = true; }
            });
            touchAttack = false;
            Still(folder, "agua_criaturas");
            // Leave: the pending bubbles vanish, the creatures back off and sink.
            var exit = Flat(board.Center(dryTile) - hero.position);
            yield return Take(waterFilm, 150, i =>
            {
                if (health < MaxNow * .6f) health = MaxNow;
                var way = Flat(board.Center(dryTile) - hero.position);
                touchMove = way.magnitude < .3f ? Vector2.zero : new Vector2(way.x, way.z).normalized;
            });
            touchMove = Vector2.zero;
            Still(folder, "agua_saiu");
            yield return Take(waterFilm, 120, _ => { if (health < MaxNow * .6f) health = MaxNow; });
            Still(folder, "agua_recuaram");
            Debug.Log($"SUSTAIN FILM: water called {waterSummoned}, alive {WaterAlive}");

            view.targetTexture = null;
            Debug.Log("POCKET FIDELITY OK");
            Application.Quit();
        }
    }
}
