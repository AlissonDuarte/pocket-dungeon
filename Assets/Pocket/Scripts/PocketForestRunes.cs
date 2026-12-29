using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    // Sprint visual da Floresta: círculos rúnicos em 3 camadas, menires com runa ciano entalhada
    // e grupos de velas com luz falsa (quad aditivo no chão, sem Point Light por vela).
    public sealed partial class PocketGame
    {
        static Texture2D menhirGlyphTex;
        static Material runeCircleMat, runeGlowMat, menhirGlyphMat, candleGlowMat;
        static readonly Color RuneCyan = new(0.22f, 0.91f, 1f); // #38E8FF

        static GameObject FlatQuad(string name, Transform parent, Vector3 pos, float size, float yaw, Material mat)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, false);
            quad.transform.SetPositionAndRotation(pos, Quaternion.Euler(90f, yaw, 0f));
            quad.transform.localScale = new Vector3(size, size, 1f);
            var r = quad.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return quad;
        }

        static Material GlowMaterial(ref Material cache, Texture2D tex, string tag, Color hdr)
        {
            if (cache) return cache;
            cache = new Material(PocketFx.Mat(true, tex, tag)) { name = "Floresta " + tag };
            cache.SetColor("_BaseColor", hdr);
            cache.renderQueue = 3001;
            return cache;
        }

        void BuildRunicCircleLayers(Vector3 c, float yaw, Transform parent)
        {
            var root = new GameObject("VFX_CirculoRunico").transform;
            root.SetParent(parent, false);
            root.position = c;

            // Camada 1: as runas em aditivo HDR, para o Bloom pegar só nelas.
            var runeTex = Resources.Load<Texture2D>("Pocket/Decals/decal_floresta_runas");
            if (runeTex)
                FlatQuad("RunasHDR", root, c + Vector3.up * .045f, 4.55f, yaw,
                    GlowMaterial(ref runeCircleMat, runeTex, "runas_hdr", new Color(RuneCyan.r * 1.5f, RuneCyan.g * 1.5f, RuneCyan.b * 1.5f, .45f)));

            // Camada 2: luz espalhada no chão (gradiente radial suave).
            FlatQuad("BrilhoRadial", root, c + Vector3.up * .038f, 6.4f, 0f,
                GlowMaterial(ref runeGlowMat, PocketFx.SoftDot(), "runas_radial", new Color(.12f, .55f, .75f, .22f)));

            // Camada 3: faíscas ciano/lilás subindo devagar do centro (10/s, vida 2 s, somem no fim).
            var ps = PocketFx.Make("FaiscasRunicas", root, c + Vector3.up * .1f, true, PocketFx.Spark());
            var main = ps.main;
            main.maxParticles = 30;
            main.startLifetime = 2f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(.05f, .11f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.55f, .97f, 1f, 1f) * 1.6f, new Color(.72f, .55f, 1f, 1f) * 1.4f);
            main.prewarm = true;
            var emission = ps.emission; emission.rateOverTime = 10f;
            var shape = ps.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.3f; shape.rotation = new Vector3(90f, 0f, 0f);
            var vel = ps.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(.3f, .45f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var noise = ps.noise; noise.enabled = true; noise.strength = .2f; noise.frequency = .6f; noise.scrollSpeed = .2f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = PocketFx.Fade(Color.white, 1f, .12f, .6f);
            ps.Play();
        }

        void PlaceRunicMenhir(Vector3 spot, Vector3 circleCenter, float height, System.Random rng, Transform parent)
        {
            height *= 1.5f;
            spot.y = board.Height(spot.x, spot.z);
            if (spot.y < -50f) return;
            Vector3 toCenter = Flat(circleCenter - spot).normalized;
            float yaw = Mathf.Atan2(toCenter.x, toCenter.z) * Mathf.Rad2Deg;
            var stone = Model("polytope/PT_Menhir_Rock_02", spot, parent, height, yaw + rng.Next(-20, 21), maxFootprint: 1.05f);
            if (!stone) return;
            stone.name = "MenirRunico";
            // Inclinação leve para FORA do círculo (6–9°), girando em torno do eixo tangente.
            Vector3 outward = -toCenter;
            stone.transform.rotation = Quaternion.AngleAxis(6f + (float)rng.NextDouble() * 3f, Vector3.Cross(Vector3.up, outward)) * stone.transform.rotation;
            TintRenderers(stone, new Color(1.12f, 1.12f, 1.16f)); // textura do menir é muito escura: clareia para ler sob a luar

            // Acha a face do menir voltada para o círculo e entalha a runa ali.
            Vector3 glyphPos = spot + Vector3.up * height * .55f + toCenter * .2f;
            Vector3 normal = toCenter;
            var filters = stone.GetComponentsInChildren<MeshFilter>();
            var temp = new System.Collections.Generic.List<MeshCollider>();
            foreach (var f in filters)
                if (f.sharedMesh) { var mc = f.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = f.sharedMesh; temp.Add(mc); }
            Physics.SyncTransforms();
            var ray = new Ray(spot + Vector3.up * height * .55f + toCenter * 2f, -toCenter);
            foreach (var mc in temp)
                if (mc.Raycast(ray, out var hit, 3f)) { glyphPos = hit.point + hit.normal * .015f; normal = hit.normal; break; }
            foreach (var mc in temp) Object.DestroyImmediate(mc);

            if (!menhirGlyphTex) menhirGlyphTex = BuildMenhirGlyph();
            var glyph = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glyph.name = "RunaEntalhada";
            Object.DestroyImmediate(glyph.GetComponent<Collider>());
            glyph.transform.SetParent(stone.transform, true);
            glyph.transform.SetPositionAndRotation(glyphPos, Quaternion.LookRotation(-normal, Vector3.up));
            glyph.transform.localScale = Vector3.one;
            glyph.transform.localScale = new Vector3(.34f / stone.transform.lossyScale.x, .62f / stone.transform.lossyScale.y, 1f / stone.transform.lossyScale.z);
            var r = glyph.GetComponent<Renderer>();
            r.sharedMaterial = GlowMaterial(ref menhirGlyphMat, menhirGlyphTex, "menir_runa", new Color(RuneCyan.r * 2.5f, RuneCyan.g * 2.5f, RuneCyan.b * 2.5f, 1f)); // #38E8FF HDR x2.5
            r.shadowCastingMode = ShadowCastingMode.Off;

            // Musgo e pedrinhas "colando" a base do menir no chão.
            Vector3 side = new Vector3(-toCenter.z, 0f, toCenter.x);
            var fern = Model("forest/samambaia", spot - toCenter * .35f + side * .3f, parent, .42f + (float)rng.NextDouble() * .2f, rng.Next(360), maxFootprint: .8f);
            DisableShadows(fern);
            var pebbles = Model("bits/Stone_Chunks_Small", spot + side * -.38f + toCenter * .15f, parent, .16f, rng.Next(360), maxFootprint: .4f);
            if (pebbles) { TintRenderers(pebbles, Ink("555C66")); DisableShadows(pebbles); }
        }

        void PlaceCandleCluster(Vector3 spot, System.Random rng, Transform parent)
        {
            spot.y = board.Height(spot.x, spot.z);
            if (spot.y < -50f) return;
            var cluster = new GameObject("GrupoDeVelas").transform;
            cluster.SetParent(parent, false);
            cluster.position = spot;
            Model("dungeon/candle_triple", spot, cluster, .5f, rng.Next(360), maxFootprint: .55f);
            for (int i = 0; i < 2; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                Model("bits/candle_melted", spot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (.2f + i * .08f), cluster,
                    .28f + (float)rng.NextDouble() * .16f, rng.Next(360), maxFootprint: .36f);
            }
            foreach (var rend in cluster.GetComponentsInChildren<Renderer>()) rend.shadowCastingMode = ShadowCastingMode.Off;

            // Ponto emissivo quente (#FFAA44) em cada pavio: os picos locais da malha de cada vela.
            var wicks = FindCandleTips(cluster);
            if (wicks.Count > 0)
            {
                var wickPs = PocketFx.Make("PaviosEmissivos", cluster, spot, true, PocketFx.SoftDot());
                var wm = wickPs.main;
                wm.loop = true; wm.prewarm = false;
                wm.startLifetime = 100000f; wm.startSpeed = 0f;
                wm.maxParticles = wicks.Count;
                var we = wickPs.emission; we.rateOverTime = 0f;
                wickPs.Play();
                foreach (var tip in wicks)
                    wickPs.Emit(new ParticleSystem.EmitParams
                    {
                        position = tip + Vector3.up * .012f, startSize = .1f, startLifetime = 100000f,
                        // #FFAA44 em HDR moderado: acima do limiar do Bloom sem estourar para branco.
                        startColor = new Color(1.35f, .9f, .36f, 1f), applyShapeToPosition = false
                    }, 1);
            }

            // Luz falsa: halo âmbar aditivo no chão, sem Point Light.
            FlatQuad("LuzFalsaVelas", cluster, spot + Vector3.up * .03f, 2.2f, 0f,
                GlowMaterial(ref candleGlowMat, PocketFx.SoftDot(), "velas_halo", new Color(1f, .61f, .24f, .6f)));
            Vector3 flamePos = spot + Vector3.up * .5f;
            foreach (var tip in wicks) if (tip.y + .05f > flamePos.y || flamePos == spot + Vector3.up * .5f) flamePos = tip + Vector3.up * .05f;
            var flame = PocketFx.Make("ChamasVelas", cluster, flamePos, true, PocketFx.SoftDot());
            var main = flame.main;
            main.maxParticles = 6;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .45f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(.06f, .1f);
            main.startColor = new Color(1f, .62f, .25f, 1f) * 2.2f;
            var emission = flame.emission; emission.rateOverTime = 12f;
            var shape = flame.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .14f;
            var vel = flame.velocityOverLifetime; vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f); vel.y = new ParticleSystem.MinMaxCurve(.12f, .22f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var col = flame.colorOverLifetime; col.enabled = true; col.color = PocketFx.Fade(Color.white, 1f, .1f, .5f);
            flame.Play();
        }

        // Picos locais (em grade XZ) das malhas das velas = posição dos pavios.
        static System.Collections.Generic.List<Vector3> FindCandleTips(Transform root)
        {
            var tips = new System.Collections.Generic.List<Vector3>();
            const float cell = .035f;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                var verts = mesh.vertices;
                var m = mf.transform.localToWorldMatrix;
                var best = new System.Collections.Generic.Dictionary<Vector2Int, Vector3>();
                float minY = float.MaxValue, maxY = float.MinValue;
                foreach (var v in verts)
                {
                    var w = m.MultiplyPoint3x4(v);
                    minY = Mathf.Min(minY, w.y); maxY = Mathf.Max(maxY, w.y);
                    var key = new Vector2Int(Mathf.FloorToInt(w.x / cell), Mathf.FloorToInt(w.z / cell));
                    if (!best.TryGetValue(key, out var cur) || w.y > cur.y) best[key] = w;
                }
                float floorY = minY + (maxY - minY) * .4f;
                int found = 0;
                foreach (var kv in best)
                {
                    if (kv.Value.y < floorY) continue;
                    bool peak = true;
                    for (int dx = -2; dx <= 2 && peak; dx++)
                        for (int dz = -2; dz <= 2; dz++)
                        {
                            if (dx == 0 && dz == 0) continue;
                            if (best.TryGetValue(kv.Key + new Vector2Int(dx, dz), out var n) && n.y > kv.Value.y) { peak = false; break; }
                        }
                    if (!peak) continue;
                    bool dup = false;
                    foreach (var t in tips) if (Vector2.Distance(new Vector2(t.x, t.z), new Vector2(kv.Value.x, kv.Value.z)) < .06f) { dup = true; break; }
                    if (dup) continue;
                    tips.Add(kv.Value);
                    if (++found >= 4) break;
                }
            }
            if (tips.Count == 0)
                foreach (var r in root.GetComponentsInChildren<Renderer>())
                    if (r is MeshRenderer) tips.Add(new Vector3(r.bounds.center.x, r.bounds.max.y, r.bounds.center.z));
            return tips;
        }

        // Runa vertical de traços angulares (texto alfa) para entalhar nos menires.
        static Texture2D BuildMenhirGlyph()
        {
            const int w = 64, h = 128;
            var alpha = new float[w * h];
            void Line(Vector2 a, Vector2 b, float thick)
            {
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var p = new Vector2(x + .5f, y + .5f);
                        Vector2 ab = b - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                        float d = Vector2.Distance(p, a + ab * t);
                        float v = Mathf.Clamp01(1f - (d - thick) / 2.2f);
                        int i = y * w + x;
                        if (v > alpha[i]) alpha[i] = v;
                    }
            }
            Line(new Vector2(32, 10), new Vector2(32, 118), 3.2f);
            Line(new Vector2(32, 96), new Vector2(12, 76), 2.6f);
            Line(new Vector2(32, 96), new Vector2(52, 76), 2.6f);
            Line(new Vector2(32, 58), new Vector2(50, 40), 2.6f);
            Line(new Vector2(32, 40), new Vector2(14, 24), 2.6f);
            Line(new Vector2(20, 112), new Vector2(44, 112), 2.2f);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "RunaMenir", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1f, 1f, 1f, alpha[i]);
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }
    }
}
