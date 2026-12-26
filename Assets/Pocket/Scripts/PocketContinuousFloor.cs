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
            continuousFloorMaterial.SetFloat("_BlendMode", selectedBook switch { 1 => 3, 4 => 2, 3 => 4, 5 => 1, 7 => 5, _ => 0 });
            // Pieces of 24 m so every torch reaches the floor under it (Forward: 8 lights per renderer).
            foreach (var group in System.Linq.Enumerable.GroupBy(tiles, t =>
                         new Vector2Int(Mathf.FloorToInt(t.x * Board.Cell / LightChunk), Mathf.FloorToInt(t.z * Board.Cell / LightChunk))))
                BuildFloorPiece(System.Linq.Enumerable.ToList(group), parent);
        }

        void BuildFloorPiece(List<Tile> tiles, Transform parent)
        {
            int steps = selectedBook is 1 or 3 or 4 ? 4 : 1;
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
                        if (selectedBook is 1 or 3 or 4)
                            blend[vertex].x = SurfaceBlend(vertices[vertex], tile.low,
                                selectedBook == 1 ? "m" : selectedBook == 3 ? "q" : "i");
                        if (selectedBook == 3) blend[vertex].y = Mathf.Clamp01(-vertices[vertex].z / 11f);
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

            var piece = new Mesh {
                name = "Piso contínuo",
                indexFormat = vertices.Length > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices = vertices, uv = blend, triangles = triangles
            };
            piece.RecalculateNormals();
            macroMeshes.Add(piece);
            var floor = new GameObject("Piso contínuo", typeof(MeshFilter), typeof(MeshRenderer));
            floor.transform.SetParent(parent, false);
            floor.GetComponent<MeshFilter>().sharedMesh = piece;
            floor.GetComponent<MeshRenderer>().sharedMaterial = continuousFloorMaterial;
        }

        float SurfaceBlend(Vector3 position, int level, string surface)
        {
            float x = position.x / Board.Cell;
            float z = position.z / Board.Cell;
            int left = Mathf.FloorToInt(x), bottom = Mathf.FloorToInt(z);
            float Neighbor(int a, int b) =>
                board.Tiles.TryGetValue(new Vector2Int(a, b), out var tile) && tile.low == level && tile.c == surface ? 1f : 0f;
            return Mathf.Lerp(
                Mathf.Lerp(Neighbor(left, bottom), Neighbor(left + 1, bottom), x - left),
                Mathf.Lerp(Neighbor(left, bottom + 1), Neighbor(left + 1, bottom + 1), x - left),
                z - bottom);
        }
    }
}
