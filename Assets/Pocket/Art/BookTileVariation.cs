using UnityEngine;

namespace PocketDungeon.Art
{
    /// <summary>
    /// Quebra a repetição visual em pisos modulares aplicando leve variação de cor (_BaseColor)
    /// via MaterialPropertyBlock e rotação aleatória de 90° em tiles orgânicos.
    /// </summary>
    public static class BookTileVariation
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly MaterialPropertyBlock Block = new MaterialPropertyBlock();

        public static void ApplyToTile(Renderer renderer, Vector2Int cell, int bookIndex, bool allowRandom90Rotation, float colorVariance = 0.08f)
        {
            if (renderer == null) return;

            int hash = (cell.x * 73856093) ^ (cell.y * 19349663) ^ (bookIndex * 83492791);
            var rng = new System.Random(hash);

            if (allowRandom90Rotation)
            {
                int rot = rng.Next(0, 4) * 90;
                var e = renderer.transform.localEulerAngles;
                renderer.transform.localEulerAngles = new Vector3(e.x, rot, e.z);
            }

            float v = 1f + (float)(rng.NextDouble() * 2.0 - 1.0) * colorVariance;
            float warm = 1f + (float)(rng.NextDouble() * 2.0 - 1.0) * (colorVariance * 0.4f);
            Color tint = new Color(Mathf.Clamp01(v * warm), Mathf.Clamp01(v), Mathf.Clamp01(v / warm), 1f);

            renderer.GetPropertyBlock(Block);
            Block.SetColor(BaseColorId, tint);
            renderer.SetPropertyBlock(Block);
        }
    }
}
