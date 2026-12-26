using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon.Art
{
    /// <summary>
    /// Posicionador determinístico v3 (Densidade 15–25 props agrupados por sala):
    /// garante clusters densos em cantos, ao longo das paredes e perto das portas,
    /// mantendo o centro de combate livre (Regra 70/25/5).
    /// </summary>
    public class BookPropScatterer : MonoBehaviour
    {
        [Header("Configuração v3 (15–25 props por sala)")]
        public BookArtProfile profile;
        public int seed = 1042;
        [Range(15, 32)] public int targetPropsPerRoom = 20;
        [Range(0f, 1f)] public float clusterChancePerEdgeCell = 0.78f;
        public float minClearanceFromPath = 1.45f;
        public Vector2 scaleRange = new Vector2(0.88f, 1.24f);

        private Transform _container;

        public void ScatterOnEdgePositions(IReadOnlyList<Vector3> edgePositions, IReadOnlyList<Vector3> protectedCenters = null)
        {
            if (profile == null || profile.edgePropPrefabs == null || profile.edgePropPrefabs.Length == 0)
                return;
            if (edgePositions == null || edgePositions.Count == 0)
                return;

            ClearExisting();
            var rng = new System.Random(seed + profile.bookIndex * 997);

            // Embaralha índices das bordas para distribuir clusters de forma orgânica
            var order = new List<int>(edgePositions.Count);
            for (int i = 0; i < edgePositions.Count; i++) order.Add(i);
            for (int i = order.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }

            int placed = 0;
            int maxProps = Mathf.Max(15, targetPropsPerRoom);

            for (int idx = 0; idx < order.Count && placed < maxProps; idx++)
            {
                if (rng.NextDouble() > clusterChancePerEdgeCell && placed >= 15) continue;

                Vector3 basePos = edgePositions[order[idx]];
                if (IsTooCloseToProtected(basePos, protectedCenters)) continue;

                // Cluster de 2 a 4 peças (1 âncora maior + 1 a 3 satélites ao redor)
                int clusterSize = Mathf.Min(rng.Next(2, 5), maxProps - placed);
                for (int k = 0; k < clusterSize; k++)
                {
                    var prefab = profile.edgePropPrefabs[rng.Next(profile.edgePropPrefabs.Length)];
                    if (prefab == null) continue;

                    float radius = k == 0 ? 0f : Mathf.Lerp(0.45f, 1.35f, (float)rng.NextDouble());
                    float angle = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    Vector3 pos = basePos + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

                    if (IsTooCloseToProtected(pos, protectedCenters)) continue;

                    float yaw = (float)(rng.NextDouble() * 360.0);
                    float scale = Mathf.Lerp(scaleRange.x, scaleRange.y, (float)rng.NextDouble());
                    if (k == 0) scale *= 1.12f;      // peça âncora em destaque
                    else scale *= 0.76f;             // satélites menores agrupados

                    var inst = Instantiate(prefab, pos, Quaternion.Euler(0f, yaw, 0f), _container);
                    inst.transform.localScale *= scale;
                    placed++;
                }
            }
        }

        public void ClearExisting()
        {
            if (_container != null)
            {
                if (Application.isPlaying) Destroy(_container.gameObject);
                else DestroyImmediate(_container.gameObject);
            }
            var go = new GameObject($"ArtProps_{profile?.bookId ?? "Book"}");
            go.transform.SetParent(transform, false);
            _container = go.transform;
        }

        private bool IsTooCloseToProtected(Vector3 pos, IReadOnlyList<Vector3> protectedCenters)
        {
            if (protectedCenters == null) return false;
            float sqrMin = minClearanceFromPath * minClearanceFromPath;
            for (int i = 0; i < protectedCenters.Count; i++)
            {
                Vector3 d = pos - protectedCenters[i];
                d.y = 0f;
                if (d.sqrMagnitude < sqrMin) return true;
            }
            return false;
        }
    }
}
