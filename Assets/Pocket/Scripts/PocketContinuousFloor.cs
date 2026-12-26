using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        Mesh continuousFloorMesh;
        Material continuousFloorMaterial;

        bool UsesContinuousFloor(Tile tile) =>
            primarySurface && secondarySurface &&
            (selectedBook is 3 or 4 or 5 or 7 || (selectedBook == 6 && tile.c is not ("a" or "b")));

        void BuildContinuousFloor(List<Tile> tiles, Transform parent)
        {
            var shader = Resources.Load<Shader>("Pocket/ContinuousFloor");
            if (!shader || tiles.Count == 0) return;
            continuousFloorMaterial = new Material(shader) { name = "Piso com mescla contínua" };
            continuousFloorMaterial.SetTexture("_BaseMap", primarySurface.GetTexture("_BaseMap"));
            continuousFloorMaterial.SetTexture("_SecondaryMap", secondarySurface.GetTexture("_BaseMap"));
            var normal = primarySurface.GetTexture("_BumpMap");
            if (normal) continuousFloorMaterial.SetTexture("_BumpMap", normal);
            normal = secondarySurface.GetTexture("_BumpMap");
            if (normal) continuousFloorMaterial.SetTexture("_SecondaryNormal", normal);
            continuousFloorMaterial.SetTextureScale("_BaseMap", primarySurface.GetTextureScale("_BaseMap"));
            continuousFloorMaterial.SetTextureScale("_SecondaryMap", secondarySurface.GetTextureScale("_BaseMap"));
            continuousFloorMaterial.SetFloat("_BlendMode", selectedBook switch { 4 => 2, 3 or 5 => 1, _ => 0 });

            int steps = selectedBook == 4 ? 8 : 1;
            int count = (steps + 1) * (steps + 1);
            var vertices = new Vector3[tiles.Count * count];
            var blend = new Vector2[vertices.Length];
            var triangles = new int[tiles.Count * steps * steps * 6];
            int triangle = 0;
            foreach (var (tile, index) in System.Linq.Enumerable.Select(tiles, (tile, index) => (tile, index)))
            {
                Vector3 center = board.Center(tile) - Vector3.up * .048f;
                int first = index * count;
                for (int z = 0; z <= steps; z++)
                    for (int x = 0; x <= steps; x++)
                    {
                        int vertex = first + z * (steps + 1) + x;
                        vertices[vertex] = center + new Vector3(Mathf.Lerp(-2.02f, 2.02f, (float)x / steps), 0,
                            Mathf.Lerp(-2.02f, 2.02f, (float)z / steps));
                        if (selectedBook == 4) blend[vertex].x = IceBlend(vertices[vertex], tile.low);
                        if (x == steps || z == steps) continue;
                        int above = vertex + steps + 1;
                        triangles[triangle++] = vertex;
                        triangles[triangle++] = above;
                        triangles[triangle++] = vertex + 1;
                        triangles[triangle++] = vertex + 1;
                        triangles[triangle++] = above;
                        triangles[triangle++] = above + 1;
                    }
            }

            continuousFloorMesh = new Mesh {
                name = "Piso contínuo",
                indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices = vertices, uv = blend, triangles = triangles
            };
            continuousFloorMesh.RecalculateNormals();
            var floor = new GameObject("Piso contínuo", typeof(MeshFilter), typeof(MeshRenderer));
            floor.transform.SetParent(parent, false);
            floor.GetComponent<MeshFilter>().sharedMesh = continuousFloorMesh;
            floor.GetComponent<MeshRenderer>().sharedMaterial = continuousFloorMaterial;
        }

        float IceBlend(Vector3 position, int level)
        {
            float x = position.x / Board.Cell;
            float z = position.z / Board.Cell;
            int left = Mathf.FloorToInt(x), bottom = Mathf.FloorToInt(z);
            float Neighbor(int a, int b) =>
                board.Tiles.TryGetValue(new Vector2Int(a, b), out var tile) && tile.low == level && tile.c == "i" ? 1f : 0f;
            return Mathf.Lerp(
                Mathf.Lerp(Neighbor(left, bottom), Neighbor(left + 1, bottom), x - left),
                Mathf.Lerp(Neighbor(left, bottom + 1), Neighbor(left + 1, bottom + 1), x - left),
                z - bottom);
        }
    }
}
