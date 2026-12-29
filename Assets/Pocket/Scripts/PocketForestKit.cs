using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        // Fit modular pieces along their own axes before rotating them into the map.
        GameObject ForestModule(string id, Vector3 position, Transform parent, Vector3 size, float yaw) =>
            FitModel("forest/" + id, position, parent, size, yaw);

        /// <summary>Modelo esticado para caber exatamente na caixa (largura x altura x profundidade) e girado.</summary>
        GameObject FitModel(string key, Vector3 position, Transform parent, Vector3 size, float yaw)
        {
            var model = Model(key, position, parent, 1f, 0f);
            if (!model) return null;
            var bounds = model.GetComponentInChildren<Renderer>().bounds;
            model.transform.localScale = Vector3.Scale(model.transform.localScale, new Vector3(
                size.x / Mathf.Max(.001f, bounds.size.x), size.y / Mathf.Max(.001f, bounds.size.y),
                size.z / Mathf.Max(.001f, bounds.size.z)));
            model.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * model.transform.rotation;
            return model;
        }

        Dictionary<int, Tile> ForestLandmarkSites()
        {
            var sites = new Dictionary<int, Tile>();
            if (selectedBook != 5) return sites;
            for (int area = 0; area < book.areas.Length; area++)
            {
                string key = book.areas[area].key;
                if (key is "enigma" or "jaulas" or "preparo") continue; // Built at their interactive anchors.
                var center = ZoneCenter(area);
                var edge = book.cells.Where(t => t.area == area && t.c == "o")
                    .OrderBy(t => Distance(board.Center(t), center + new Vector3(-2f, 0f, 5f)))
                    .FirstOrDefault();
                if (edge != null) sites.Add(area, edge);
            }
            return sites;
        }

        void BuildForestLandmarks(Transform holder, Dictionary<int, Tile> sites)
        {
            foreach (var (area, edge) in sites)
            {
                string key = book.areas[area].key;
                var center = ZoneCenter(area);
                var anchor = board.Center(edge);
                Vector3 toward = Flat(center - anchor).normalized;
                Vector3 across = Vector3.Cross(Vector3.up, toward);
                float yaw = Vector3.SignedAngle(Vector3.forward, toward, Vector3.up);
                var group = new GameObject("Marco_" + key).transform;
                group.SetParent(holder, false);
                void Prop(string id, float x, float z, float height, float turn, float width)
                {
                    Vector3 at = anchor + across * x + toward * z;
                    if (board.Height(at.x, at.z) < -50f) return;
                    Model(id.Contains("/") ? id : "forest/" + id, at, group, height, yaw + turn, maxFootprint: width);
                }
                switch (key)
                {
                    case "inicio":
                        Prop("polytope/PT_Generic_Rock_01", 0f, 0f, 1.4f, 8f, 2.2f);
                        Prop("raiz_rasteira", 0f, 1.2f, .30f, 28f, 3f);
                        Prop("dungeon/barrel_large", 1f, .4f, .75f, 10f, .8f);
                        Prop("moita_seca", -1.4f, 1.3f, .55f, 50f, 1.1f);
                        break;
                    case "hub":
                        Prop("arvore_morta", 0f, 0f, 7.8f, 25f, 8.4f);
                        Prop("raiz_rasteira", 0f, 1.8f, .42f, 20f, 4.4f);
                        Prop("samambaia", -1.6f, 1.5f, .68f, 30f, 1.4f);
                        break;
                    case "sala1":
                        Prop("tronco_oco", 0f, .3f, 2.25f, 48f, 6.4f);
                        Prop("moita_seca", 2.1f, .7f, .62f, 35f, 1.6f);
                        break;
                    case "bau":
                        Prop("worlds/tent", 0f, .1f, 2.1f, -10f, 3.4f);
                        Prop("dungeon/crates_stacked", 1.6f, 1.25f, .75f, 15f, 1f);
                        Prop("worlds/campfire", -1.7f, 1.6f, .38f, 17f, 1.1f);
                        break;
                    case "sala2":
                        Prop("jazigo_aberto", 0f, .25f, 2.3f, 0f, 3.45f);
                        Prop("raiz_alvenaria", -1.2f, .35f, 1.8f, 16f, 2.1f);
                        Prop("bits/gravestone", 1.7f, 1.05f, .85f, -18f, .65f);
                        Prop("tapete_musgo", .8f, 1.6f, .075f, 8f, 2.2f);
                        break;
                    case "fosso":
                        Prop("tronco_oco", 0f, .2f, 1.6f, 12f, 3.8f);
                        Prop("fungos_prateleira", .9f, .85f, .7f, 23f, 1.1f);
                        Prop("tapete_musgo", 0f, 1.4f, .075f, 35f, 3f);
                        Prop("samambaia", -1.2f, 1.4f, .8f, 70f, 1.7f);
                        Prop("samambaia", 1.9f, 1.05f, .64f, 8f, 1.4f);
                        break;
                    case "mini":
                        Prop("boca_toca", 0f, 0f, 4.1f, 0f, 6.4f);
                        Prop("bits/bone_A", 1.45f, 1.65f, .24f, 31f, .8f);
                        Prop("raiz_rasteira", -1.65f, .9f, .35f, 35f, 2.75f);
                        break;
                    case "chefe":
                        Prop("raiz_anciao", 0f, 0f, 5.4f, 0f, 8.1f);
                        Prop("raiz_rasteira", 2.65f, .35f, .52f, 64f, 4.6f);
                        Prop("raiz_rasteira", -2.45f, .9f, .48f, -40f, 4f);
                        break;
                    case "tesouro":
                        Prop("polytope/PT_Generic_Rock_01", 0f, 0f, 1.9f, 8f, 2.45f);
                        Prop("raiz_alvenaria", 0f, .2f, 2.2f, 0f, 2.9f);
                        Prop("mureta", 1.35f, .65f, .9f, -12f, 2.15f);
                        break;
                }
            }
        }
    }
}

