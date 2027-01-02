using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        const float BossCamMaxDist = 7.6f;
        const float BossCamMinDist = 3.2f;
        const float BossCamBaseHeight = 4.5f;
        const float BossCamRetractExtraHeight = 1.35f;
        const float BossCamWallMargin = 0.65f;
        const float BossCamOccludeHold = 0.16f;

        float camArmDist = BossCamMaxDist;
        int bossOccluderArea = -1;
        readonly List<BossOccluder> bossOccluders = new();

        bool BossTopCamera => journal != null && journal.bossTopCam;
        string BossCamLabel => BossTopCamera ? "Câmera do chefe: De cima" : "Câmera do chefe: Atrás";
        void ToggleBossCam()
        {
            if (journal == null) return;
            journal.bossTopCam = !journal.bossTopCam;
            journal.Write();
            if (hint) DrawBosses();
        }

        sealed class BossOccluder
        {
            public Renderer renderer;
            public Bounds bounds;
            public bool origEnabled;
            public ShadowCastingMode origShadow;
            public bool hidden;
            public float holdUntil;
        }

        void ResetBossCameraOcclusion()
        {
            RestoreBossCameraOccluded();
            bossOccluders.Clear();
            bossOccluderArea = -1;
            camArmDist = BossCamMaxDist;
        }

        void RestoreBossCameraOccluded()
        {
            for (int i = 0; i < bossOccluders.Count; i++)
            {
                var o = bossOccluders[i];
                if (!o.hidden) continue;
                if (o.renderer)
                {
                    o.renderer.enabled = o.origEnabled;
                    o.renderer.shadowCastingMode = o.origShadow;
                }
                o.hidden = false;
                o.holdUntil = 0f;
            }
        }

        bool BossCameraStepBlocked(Vector2Int fromKey, Vector2Int toKey, int arenaArea)
        {
            if (!board.Tiles.TryGetValue(toKey, out var nextTile)) return true;
            if (nextTile.c == "o") return true;
            if (arenaArea >= 0 && nextTile.area != arenaArea) return true;
            if (fromKey == toKey) return false;

            int dx = toKey.x - fromKey.x;
            int dy = toKey.y - fromKey.y;
            if (Mathf.Abs(dx) + Mathf.Abs(dy) == 1)
                return !board.Connected(fromKey, toKey);

            // Passo diagonal: só permite se ao menos um dos caminhos ortogonais for conectado e livre.
            var midA = new Vector2Int(toKey.x, fromKey.y);
            var midB = new Vector2Int(fromKey.x, toKey.y);
            bool pathA = board.Tiles.TryGetValue(midA, out var tA) && tA.c != "o" &&
                         (arenaArea < 0 || tA.area == arenaArea) &&
                         board.Connected(fromKey, midA) && board.Connected(midA, toKey);
            bool pathB = board.Tiles.TryGetValue(midB, out var tB) && tB.c != "o" &&
                         (arenaArea < 0 || tB.area == arenaArea) &&
                         board.Connected(fromKey, midB) && board.Connected(midB, toKey);
            return !pathA && !pathB;
        }

        float ComputeBossCameraArmDist(Vector3 focus, Vector3 backDir, int arenaArea)
        {
            if (board == null) return BossCamMaxDist;
            float maxCheck = BossCamMaxDist + BossCamWallMargin;
            const float step = 0.25f;
            Vector2Int prevKey = Board.Key(focus);

            for (float d = step; d <= maxCheck; d += step)
            {
                Vector3 sample = focus + backDir * d;
                Vector2Int key = Board.Key(sample);
                if (key != prevKey)
                {
                    if (BossCameraStepBlocked(prevKey, key, arenaArea))
                        return Mathf.Clamp(d - BossCamWallMargin, BossCamMinDist, BossCamMaxDist);
                    prevKey = key;
                }

                if (constructionColliders.Count > 0)
                {
                    Vector3 probe = new Vector3(sample.x, focus.y + 1.2f, sample.z);
                    foreach (var bounds in constructionColliders.Values)
                    {
                        var expanded = bounds;
                        expanded.Expand(new Vector3(0.7f, 0.5f, 0.7f));
                        if (expanded.Contains(probe))
                            return Mathf.Clamp(d - BossCamWallMargin, BossCamMinDist, BossCamMaxDist);
                    }
                }
            }
            return BossCamMaxDist;
        }

        (Vector3 pos, Quaternion rot) ComputeBossCameraPose(Vector3 forwardBoss, float dt, bool snap)
        {
            int arenaArea = fighting >= 0 && fighting < book.areas.Length && book.areas[fighting].type == "chefe"
                ? fighting
                : -1;
            float targetDist = ComputeBossCameraArmDist(camFocus, -forwardBoss, arenaArea);
            if (snap)
                camArmDist = targetDist;
            else
            {
                float speed = targetDist < camArmDist ? 14f : 4.5f;
                camArmDist = Mathf.Lerp(camArmDist, targetDist, 1f - Mathf.Exp(-speed * dt));
            }

            float retractFrac = Mathf.InverseLerp(BossCamMaxDist, BossCamMinDist, camArmDist);
            float height = Mathf.Lerp(BossCamBaseHeight, BossCamBaseHeight + BossCamRetractExtraHeight, retractFrac);
            float lookAhead = Mathf.Lerp(3.5f, 2.2f, retractFrac);
            Vector3 behindPos = camFocus - forwardBoss * camArmDist + Vector3.up * height;
            Vector3 lookTarget = camFocus + forwardBoss * lookAhead + Vector3.up * 1.0f;
            Quaternion behindRot = Quaternion.LookRotation(lookTarget - behindPos);
            return (behindPos, behindRot);
        }

        static bool IsFloorOrIgnoredOccluder(Renderer r)
        {
            string n = r.gameObject.name;
            if (string.IsNullOrEmpty(n)) return false;
            if (n.StartsWith("Decal_", StringComparison.OrdinalIgnoreCase)) return true;
            if (n.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n == "Base" || n == "Horizonte" || n == "Ponte" || n == "Degrau" || n == "Escada" ||
                n == "Chama" || n == "BordaBasalto" || n == "Patamar" || n == "Degrau Borda" ||
                n.StartsWith("Lama cont", StringComparison.OrdinalIgnoreCase) ||
                n.StartsWith("Po", StringComparison.OrdinalIgnoreCase) && n.Contains("rasa"))
                return true;
            return false;
        }

        bool BelongsToDynamicEntity(Transform tr)
        {
            if (hero && tr.IsChildOf(hero)) return true;
            for (int i = 0; i < foes.Count; i++)
                if (foes[i].body && tr.IsChildOf(foes[i].body)) return true;
            for (int i = 0; i < items.Count; i++)
                if (items[i].model && tr.IsChildOf(items[i].model.transform)) return true;
            return false;
        }

        void CollectBossOccluders(int arenaArea)
        {
            RestoreBossCameraOccluded();
            bossOccluders.Clear();
            bossOccluderArea = arenaArea;
            if (!world || book == null || arenaArea < 0 || arenaArea >= book.areas.Length) return;

            Vector3 center = ZoneCenter(arenaArea);
            float floorY = board != null ? board.Height(center.x, center.z) : center.y;
            if (floorY < -50f) floorY = center.y;

            const float radiusSq = 34f * 34f;
            var renderers = world.GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (!r || !r.enabled) continue;
                if (IsFloorOrIgnoredOccluder(r)) continue;
                if (BelongsToDynamicEntity(r.transform)) continue;

                Bounds b = r.bounds;
                if (b.max.y <= floorY + 0.65f) continue;
                Vector3 d = b.center - center;
                if (d.x * d.x + d.z * d.z > radiusSq) continue;

                bossOccluders.Add(new BossOccluder
                {
                    renderer = r,
                    bounds = b,
                    origEnabled = r.enabled,
                    origShadow = r.shadowCastingMode,
                    hidden = false,
                    holdUntil = 0f
                });
            }
        }

        void UpdateBossCameraOcclusion(float chaseT, bool snap)
        {
            if (chaseT <= 0.05f || !hero || !view || book == null)
            {
                if (bossOccluders.Count > 0) RestoreBossCameraOccluded();
                return;
            }

            int arenaArea = fighting >= 0 && fighting < book.areas.Length && book.areas[fighting].type == "chefe"
                ? fighting
                : bossOccluderArea;
            if (arenaArea < 0) return;

            if (bossOccluderArea != arenaArea)
                CollectBossOccluders(arenaArea);

            Vector3 camPos = view.transform.position;
            Vector3 heroEye = hero.position + Vector3.up * 1.15f;
            Vector3 seg = heroEye - camPos;
            float segLen = seg.magnitude;
            if (segLen < 0.8f)
            {
                RestoreBossCameraOccluded();
                return;
            }

            Ray ray = new Ray(camPos, seg / segLen);
            float maxHitDist = Mathf.Max(0.25f, segLen - 0.55f);
            float now = Time.time;

            for (int i = 0; i < bossOccluders.Count; i++)
            {
                var o = bossOccluders[i];
                if (!o.renderer) continue;

                Bounds expanded = o.bounds;
                expanded.Expand(new Vector3(1.7f, 1.2f, 1.7f));
                bool blocking = expanded.IntersectRay(ray, out float hitDist) && hitDist <= maxHitDist;

                if (blocking)
                {
                    o.holdUntil = now + BossCamOccludeHold;
                    if (!o.hidden)
                    {
                        o.origEnabled = o.renderer.enabled;
                        o.origShadow = o.renderer.shadowCastingMode;
                        if (o.origShadow != ShadowCastingMode.Off)
                            o.renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                        else
                            o.renderer.enabled = false;
                        o.hidden = true;
                    }
                }
                else if (o.hidden && (snap || now >= o.holdUntil))
                {
                    o.renderer.enabled = o.origEnabled;
                    o.renderer.shadowCastingMode = o.origShadow;
                    o.hidden = false;
                }
            }
        }
    }
}
