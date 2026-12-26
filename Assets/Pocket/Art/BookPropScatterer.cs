using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon.Art
{
    /// <summary>
    /// Posicionador determinístico de props seguindo a Regra 70/25/5 do GUIA_MAPAS.md:
    /// aglomera props em trios (Grande + Médio + Pequeno) nas bordas e cantos,
    /// mantendo o centro jogável livre para combate e leitura de telegraphs.
    /// </summary>
    public class BookPropScatterer : MonoBehaviour
    {
        [Header("Configuração")]
        public BookArtProfile profile;
        public int seed = 1042;
        [Range(0f, 1f)] public float clusterChancePerEdgeCell = 0.42f;
        public float minClearanceFromPath = 1.6f;
        public Vector2 scaleRange = new Vector2(0.86f, 1.16f);

        private Transform _container;

        public void ScatterOnEdgePositions(IReadOnlyList<Vector3> edgePositions, IReadOnlyList<Vector3> protectedCenters = null)
        {
            if (profile == null || profile.edgePropPrefabs == null || profile.edgePropPrefabs.Length == 0)
                return;

            ClearExisting();
            var rng = new System.Random(seed + profile.bookIndex * 997);

            for (int i = 0; i < edgePositions.Count; i++)
            {
                if (rng.NextDouble() > clusterChancePerEdgeCell) continue;

                Vector3 basePos = edgePositions[i];
                if (IsTooCloseToProtected(basePos, protectedCenters)) continue;

                // Trio estilizado: 1 peça principal + 1 a 2 satélites menores
                int count = rng.Next(1, 4);
                for (int k = 0; k < count; k++)
                {
                    var prefab = profile.edgePropPrefabs[rng.Next(profile.edgePropPrefabs.Length)];
                    if (prefab == null) continue;

                    float radius = k == 0 ? 0f : Mathf.Lerp(0.45f, 1.15f, (float)rng.NextDouble());
                    float angle = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                    Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                    Vector3 pos = basePos + offset;

                    if (IsTooCloseToProtected(pos, protectedCenters)) continue;

                    float yaw = (float)(rng.NextDouble() * 360.0);
                    float scale = Mathf.Lerp(scaleRange.x, scaleRange.y, (float)rng.NextDouble());
                    if (k > 0) scale *= 0.78f; // satélites menores que a peça âncora

                    var inst = Instantiate(prefab, pos, Quaternion.Euler(0f, yaw, 0f), _container);
                    inst.transform.localScale *= scale;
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
