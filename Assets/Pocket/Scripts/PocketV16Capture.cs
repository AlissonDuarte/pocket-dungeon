using System.Collections;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // v16 stills: suspension bridges, corner-free junctions, and layered URP particle VFX.
    public sealed partial class PocketGame
    {
        IEnumerator V16Film(string folder)
        {
            // 1. Swamp bridges (exact same angles as v15 before shots + suspension span + water splashes)
            OpenBook(1); for (int a = 0; a < book.areas.Length; a++) cleared.Add(a); touchMove = Vector2.zero; yield return Film(8);

            var joint = swampDeckFill.Select(k => board.Tiles.TryGetValue(k, out var t) ? t : null).Where(t => t != null)
                .OrderBy(t => Distance(board.Center(t), ZoneCenter(0))).FirstOrDefault();
            if (joint != null) yield return BookShot(folder, "pantano_ponte_juncao", board.Center(joint) + Vector3.back * 1.5f);

            var span = book.cells.Where(t => t.bridge).OrderBy(t => Distance(board.Center(t), ZoneCenter(1))).FirstOrDefault();
            if (span != null) yield return BookShot(folder, "pantano_ponte", board.Center(span));

            // Longest horizontal suspension bridge span with hero crossing smoothly
            var longSpan = bridgeSpans.OrderByDescending(s => s.endCoord - s.startCoord).FirstOrDefault();
            if (longSpan.endCoord > longSpan.startCoord)
            {
                Vector3 mid = longSpan.alongX
                    ? new Vector3((longSpan.startCoord + longSpan.endCoord) * 0.5f, longSpan.baseY, (longSpan.minZ + longSpan.maxZ) * 0.5f)
                    : new Vector3((longSpan.minX + longSpan.maxX) * 0.5f, longSpan.baseY, (longSpan.startCoord + longSpan.endCoord) * 0.5f);
                mid.y = BridgeHeightAt(mid);
                hero.position = mid;
                forward = longSpan.alongX ? Vector3.right : Vector3.forward;
                CameraFollow(true);
                touchMove = longSpan.alongX ? Vector2.right : Vector2.up;
                yield return Film(6);
                touchMove = Vector2.zero;
                Still(folder, "pantano_ponte_suspensa");
            }

            // Swamp water ripples & splash VFX
            var wetTile = book.cells.Where(IsSwampWater).OrderBy(t => Distance(board.Center(t), ZoneCenter(0))).FirstOrDefault();
            if (wetTile != null)
            {
                Vector3 wp = board.Center(wetTile);
                hero.position = wp;
                CameraFollow(true);
                yield return Film(4);
                VfxWaterSplash(wp, big: true);
                VfxWaterSplash(wp + Vector3.right * 1.4f, big: false);
                touchMove = Vector2.right;
                yield return Film(4);
                touchMove = Vector2.zero;
                Still(folder, "vfx_agua");
            }

            // 2. Volcano suspension bridge over lava
            OpenBook(6); for (int a = 0; a < book.areas.Length; a++) cleared.Add(a); touchMove = Vector2.zero; yield return Film(8);
            var vBridge = book.cells.Where(t => t.bridge).OrderBy(t => Distance(board.Center(t), ZoneCenter(0))).FirstOrDefault();
            if (vBridge != null) yield return BookShot(folder, "vulcao_ponte", board.Center(vBridge));

            // 3. Crypt: torches (embers + smoke), combat slash+sparks, special, heal, shield, dodge dust
            OpenBook(0); for (int a = 0; a < book.areas.Length; a++) cleared.Add(a); touchMove = Vector2.zero; yield return Film(10);

            // Torches with embers and smoke
            var wall = book.cells.Where(t => t.c == "." && !board.Tiles.ContainsKey(t.Key + Vector2Int.up) && board.Tiles.ContainsKey(t.Key + Vector2Int.down))
                .OrderBy(t => Distance(board.Center(t), ZoneCenter(2))).FirstOrDefault();
            if (wall != null)
            {
                hero.position = board.Center(wall) + Vector3.back * Board.Cell * 1.1f;
                CameraFollow(true);
                yield return Film(8);
                Still(folder, "vfx_tochas");
            }

            // Combat: sword slash + directional impact sparks
            EnterZone(1);
            yield return Film(6);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();
            Vector3 arena = hero.position;
            Spawn(atlas.enemies[0].id, arena + Vector3.right * 1.6f);
            if (foes.Count > 0) foes[^1].stun = 99f;
            forward = Vector3.right;
            hero.rotation = Quaternion.LookRotation(forward);
            CameraFollow(true);
            yield return Film(4);
            combo = 2;
            SpawnSwoosh(hero.position, forward, 3.0f, 190f, Color.white);
            VfxHitImpact(arena + Vector3.right * 1.6f + Vector3.up * 0.95f, crit: true, isSkeleton: true);
            PlayHero("Attack_C", 1.5f, true);
            yield return Film(2);
            Still(folder, "vfx_combate_corte");

            // Special burst + charge trail
            yield return Film(4);
            VfxSpecialBurst(arena, new Color(1f, 0.85f, 0.30f), new Color(1f, 0.45f, 0.12f), 2.8f);
            VfxChargeTrailTick(arena - Vector3.right * 0.9f, Vector3.right);
            PlayHero("Charge", 1.4f, true);
            yield return Film(3);
            Still(folder, "vfx_especial");

            // Heal orb + rising heal particles
            yield return Film(4);
            health = MaxNow * 0.65f;
            DropOrb(arena + Vector3.left * 2.0f, shield: false);
            VfxHealBurst(hero.position);
            PlayHero("Idle_A", 1f, false);
            yield return Film(5);
            Still(folder, "vfx_cura");

            // Shield orb + persistent luminous shield barrier + absorb spark burst
            yield return Film(4);
            orbShield = MaxNow * 0.30f;
            orbShieldTime = 20f;
            DropOrb(arena + Vector3.right * 2.1f, shield: true);
            UpdateV16Vfx(0.033f);
            yield return Film(5);
            VfxShieldAbsorb(hero.position, perfectBlock: true);
            PlayHero("Block", 1f, false);
            yield return Film(2);
            Still(folder, "vfx_escudo");

            // Dodge dust + wind streaks
            orbShield = 0f; orbShieldTime = 0f;
            yield return Film(4);
            VfxDodgeDust(hero.position, Vector3.left);
            PlayHero("Dash", 1.5f, true);
            yield return Film(3);
            Still(folder, "vfx_esquiva");

            view.targetTexture = null;
            Debug.Log("POCKET FIDELITY OK");
            Application.Quit();
        }
    }
}
