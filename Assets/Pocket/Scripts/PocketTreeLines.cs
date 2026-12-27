using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Linhas e arcos do círculo de build, desenhados em malha. Pontos com y para baixo, como no desenho HTML.
    public sealed class PocketTreeLines : MaskableGraphic
    {
        readonly List<(Vector2[] points, Color color, float width)> strokes = new();

        public void Add(Vector2[] points, Color color, float width)
        {
            strokes.Add((points, color, width));
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var center = rectTransform.rect.center;
            foreach (var stroke in strokes)
                for (int i = 1; i < stroke.points.Length; i++)
                {
                    Vector2 a = center + new Vector2(stroke.points[i - 1].x, -stroke.points[i - 1].y);
                    Vector2 b = center + new Vector2(stroke.points[i].x, -stroke.points[i].y);
                    Vector2 along = (b - a).normalized, side = new Vector2(-along.y, along.x) * stroke.width * .5f;
                    // Pequena sobreposição para não abrir fendas nas curvas.
                    a -= along * .6f; b += along * .6f;
                    int n = mesh.currentVertCount;
                    mesh.AddVert(a - side, stroke.color, Vector2.zero);
                    mesh.AddVert(a + side, stroke.color, Vector2.zero);
                    mesh.AddVert(b + side, stroke.color, Vector2.zero);
                    mesh.AddVert(b - side, stroke.color, Vector2.zero);
                    mesh.AddTriangle(n, n + 1, n + 2);
                    mesh.AddTriangle(n + 2, n + 3, n);
                }
        }
    }
}
