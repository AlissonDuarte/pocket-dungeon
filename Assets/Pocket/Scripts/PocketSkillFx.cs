using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    // Efeitos 3D das habilidades: malhas geradas por código (rochas, cristais, cúpulas, fitas de vento)
    // somadas a partículas por elemento. Tudo vive em "world" e nas zonas da árvore, então some sozinho.
    public sealed partial class PocketGame
    {
        // ---------- Malhas ----------
        static readonly Dictionary<string, Mesh> skillMeshes = new();
        static readonly Vector3 fxLight = new Vector3(-.45f, .8f, -.4f).normalized;

        static void IcoData(int subdivisions, out List<Vector3> v, out List<int> t)
        {
            float g = (1f + Mathf.Sqrt(5f)) * .5f;
            var verts = new List<Vector3>
            {
                new(-1, g, 0), new(1, g, 0), new(-1, -g, 0), new(1, -g, 0), new(0, -1, g), new(0, 1, g),
                new(0, -1, -g), new(0, 1, -g), new(g, 0, -1), new(g, 0, 1), new(-g, 0, -1), new(-g, 0, 1)
            };
            for (int i = 0; i < verts.Count; i++) verts[i] = verts[i].normalized;
            var tris = new List<int>
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1
            };
            for (int s = 0; s < subdivisions; s++)
            {
                var mids = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = (long)Mathf.Min(a, b) << 32 | (long)Mathf.Max(a, b);
                    if (mids.TryGetValue(key, out var found)) return found;
                    verts.Add((verts[a] + verts[b]).normalized);
                    return mids[key] = verts.Count - 1;
                }
                var next = new List<int>();
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
            v = verts; t = tris;
        }

        static Mesh MakeMesh(string name, List<Vector3> v, List<Color> c, List<int> t)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v);
            var uv = new Vector2[v.Count];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(.5f, .5f);
            mesh.uv = uv;
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Face solta, virada para fora, com a sombra pintada no vértice (dá volume sem depender de luz).
        static void Facet(List<Vector3> v, List<Color> c, List<int> t, Vector3 a, Vector3 b, Vector3 d, Color dark, Color lit, Vector3 inside)
        {
            var n = Vector3.Cross(b - a, d - a).normalized;
            if (Vector3.Dot(n, (a + b + d) / 3f - inside) < 0) { (b, d) = (d, b); n = -n; }
            var colour = Color.Lerp(dark, lit, Mathf.Clamp01(Vector3.Dot(n, fxLight) * .75f + .35f));
            int k = v.Count;
            v.Add(a); v.Add(b); v.Add(d);
            c.Add(colour); c.Add(colour); c.Add(colour);
            t.Add(k); t.Add(k + 1); t.Add(k + 2);
        }

        /// <summary>Rocha facetada de raio .5; com "lava", parte das faces brilha como brasa.</summary>
        static Mesh RockMesh(bool lava, int seed)
        {
            string key = "rock" + (lava ? "L" : "S") + seed;
            if (skillMeshes.TryGetValue(key, out var found) && found) return found;
            IcoData(1, out var verts, out var tris);
            var random = new System.Random(seed);
            for (int i = 0; i < verts.Count; i++) verts[i] *= .5f * (.78f + (float)random.NextDouble() * .42f);
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i < tris.Count; i += 3)
            {
                Color dark = lava ? new Color(.09f, .04f, .03f) : new Color(.2f, .16f, .11f);
                Color lit = lava ? new Color(.46f, .22f, .13f) : new Color(.72f, .62f, .44f);
                if (lava && random.NextDouble() < .3)
                {
                    dark = new Color(1.5f, .36f, .03f);
                    lit = new Color(2.6f, 1.15f, .18f);
                }
                Facet(v, c, t, verts[tris[i]], verts[tris[i + 1]], verts[tris[i + 2]], dark, lit, Vector3.zero);
            }
            return skillMeshes[key] = MakeMesh(key, v, c, t);
        }

        /// <summary>Cristal de gelo (ou arcano): base em y=0, ponta em y=1.</summary>
        static Mesh CrystalMesh(bool arcane = false)
        {
            string key = arcane ? "crystalA" : "crystal";
            if (skillMeshes.TryGetValue(key, out var found) && found) return found;
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            Color dark = arcane ? new Color(.32f, .12f, .9f, .95f) : new Color(.12f, .42f, .85f, .9f);
            Color lit = arcane ? new Color(1.7f, 1.3f, 2.6f, 1f) : new Color(1.25f, 1.7f, 2.1f, .95f);
            var inside = new Vector3(0, .35f, 0);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f, b = (i + 1) * Mathf.PI / 3f;
                var p = new Vector3(Mathf.Cos(a) * .17f, .28f, Mathf.Sin(a) * .17f);
                var q = new Vector3(Mathf.Cos(b) * .17f, .28f, Mathf.Sin(b) * .17f);
                Facet(v, c, t, p, q, new Vector3(0, 1f, 0), dark, lit, inside);
                Facet(v, c, t, q, p, Vector3.zero, dark, lit, inside);
            }
            return skillMeshes[key] = MakeMesh(key, v, c, t);
        }

        // Casca redonda: quase transparente no meio e acesa na borda, vista pelo ângulo da câmera do jogo.
        Mesh BubbleMesh()
        {
            if (skillMeshes.TryGetValue("bubble", out var found) && found) return found;
            IcoData(3, out var verts, out var tris);
            var toCamera = view ? -view.transform.forward : new Vector3(0, .75f, -.66f);
            var colours = new List<Color>();
            var points = new List<Vector3>();
            foreach (var p in verts)
            {
                float rim = 1f - Mathf.Abs(Vector3.Dot(p, toCamera));
                colours.Add(new Color(1, 1, 1, .03f + .82f * Mathf.Pow(rim, 2.4f)));
                points.Add(p);
            }
            return skillMeshes["bubble"] = MakeMesh("bubble", points, colours, tris);
        }

        // Grade de hexágonos em volta da esfera (raio 1).
        static Mesh HexShellMesh()
        {
            if (skillMeshes.TryGetValue("hexshell", out var found) && found) return found;
            IcoData(1, out var verts, out var tris);
            var edges = new Dictionary<long, Vector3>();
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i < tris.Count; i += 3)
            {
                var centre = (verts[tris[i]] + verts[tris[i + 1]] + verts[tris[i + 2]]).normalized;
                for (int e = 0; e < 3; e++)
                {
                    int a = tris[i + e], b = tris[i + (e + 1) % 3];
                    long key = (long)Mathf.Min(a, b) << 32 | (long)Mathf.Max(a, b);
                    if (!edges.TryGetValue(key, out var other)) { edges[key] = centre; continue; }
                    var side = Vector3.Cross(centre - other, (centre + other) * .5f).normalized * .016f;
                    int k = v.Count;
                    v.Add(other - side); v.Add(other + side); v.Add(centre + side); v.Add(centre - side);
                    for (int n = 0; n < 4; n++) c.Add(Color.white);
                    t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                }
            }
            return skillMeshes["hexshell"] = MakeMesh("hexshell", v, c, t);
        }

        // Fita curva de vento: arco de raio 1, fina nas pontas.
        static Mesh WindMesh()
        {
            if (skillMeshes.TryGetValue("wind", out var found) && found) return found;
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            const int steps = 24;
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps, a = u * Mathf.PI * 1.25f, body = Mathf.Sin(u * Mathf.PI);
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                float w = .02f + body * .085f, lift = u * .22f;
                v.Add(dir * (1f - w) + Vector3.up * (lift - w * .6f)); v.Add(dir * (1f + w) + Vector3.up * (lift + w * .6f));
                var colour = new Color(1, 1, 1, body * u);
                c.Add(colour); c.Add(colour);
                if (i == 0) continue;
                int k = v.Count - 4;
                t.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
            }
            return skillMeshes["wind"] = MakeMesh("wind", v, c, t);
        }

        // ---------- Materiais e objetos ----------
        static Texture2D fxWhite;
        static Material fxSolid;

        static Texture2D FxWhite()
        {
            if (fxWhite) return fxWhite;
            fxWhite = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "PocketBranco" };
            var pixels = new Color32[16];
            for (int i = 0; i < 16; i++) pixels[i] = new Color32(255, 255, 255, 255);
            fxWhite.SetPixels32(pixels); fxWhite.Apply();
            return fxWhite;
        }

        static Material SolidMat()
        {
            if (fxSolid) return fxSolid;
            fxSolid = new Material(PocketFx.Mat(false, FxWhite(), "solid")) { name = "PocketFx solido" };
            fxSolid.SetColor("_BaseColor", Color.white);
            if (fxSolid.HasProperty("_ZWrite")) fxSolid.SetFloat("_ZWrite", 1f);
            if (fxSolid.HasProperty("_Cull")) fxSolid.SetFloat("_Cull", 2f);
            fxSolid.renderQueue = 2950;
            return fxSolid;
        }

        static Material GlowMat(Color tint)
        {
            var mat = new Material(PocketFx.Mat(true, FxWhite(), "glow"));
            mat.SetColor("_BaseColor", tint);
            return mat;
        }

        static Transform Part(string name, Transform parent, Vector3 localPosition, Mesh mesh, Material material, Vector3 scale)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            return go.transform;
        }

        Transform FxRoot(string name, Vector3 at)
        {
            var root = new GameObject("VFX_" + name).transform;
            root.SetParent(world, false);
            root.position = at;
            return root;
        }

        // Peça temporária animada: "tick" recebe o avanço de 0 a 1 e o passo.
        void Animate(Transform root, float life, Action<float, float> tick)
        {
            float age = 0;
            Zone(life, 0, null, dt =>
            {
                age += dt;
                if (root) tick(Mathf.Clamp01(age / life), dt);
            }, null, root);
        }

        // ---------- Partículas por elemento ----------
        ParticleSystem pFire, pFlame, pEmber, pSmoke, pMist, pSnow, pShade, pArcane, pDust, pSpark;

        ParticleSystem PFire => pFire ? pFire : pFire = Stream("VFX_Fogo", "fire_01", new Color(1f, .5f, .07f), new Color(.8f, .08f, .01f), .42f, .8f, .2f, -.3f, 500);
        ParticleSystem Flame => pFlame ? pFlame : pFlame = Tongues("VFX_Labaredas", .5f, 1.1f, 350);
        ParticleSystem Ember => pEmber ? pEmber : pEmber = Stream("VFX_Brasas", "star_04", new Color(1f, .8f, .25f), new Color(1f, .2f, .02f), .9f, .2f, .3f, .25f, 400);
        ParticleSystem Smoke => pSmoke ? pSmoke : pSmoke = Stream("VFX_Fumaca", "smoke_04", new Color(.14f, .09f, .08f, .75f), new Color(.1f, .1f, .11f, .5f), 1.1f, 1.15f, .2f, -.12f, 250, false);
        ParticleSystem Mist => pMist ? pMist : pMist = Stream("VFX_Nevoa", "smoke_07", new Color(.3f, .55f, .8f, .55f), new Color(.2f, .35f, .7f, .35f), .8f, 1.2f, .15f, 0f, 350);
        ParticleSystem Snow => pSnow ? pSnow : pSnow = Stream("VFX_Neve", "circle_05", new Color(1f, 1.05f, 1.15f), new Color(.6f, .85f, 1f), .9f, .17f, .2f, .15f, 900);
        ParticleSystem PShade => pShade ? pShade : pShade = Stream("VFX_Trevas", "smoke_08", new Color(.16f, .02f, .24f, .95f), new Color(.02f, 0f, .05f, .7f), .65f, .85f, .2f, -.18f, 300, false);
        ParticleSystem Arcane => pArcane ? pArcane : pArcane = Stream("VFX_Arcano", "star_06", new Color(.85f, .65f, 1f), new Color(.35f, .15f, 1f), .5f, .34f, .15f, 0f, 500);
        ParticleSystem Dust => pDust ? pDust : pDust = Stream("VFX_Poeira", "smoke_04", new Color(.4f, .33f, .26f, .7f), new Color(.3f, .27f, .24f, .4f), .8f, .9f, .4f, -.05f, 200, false);
        ParticleSystem PSpark
        {
            get
            {
                if (pSpark) return pSpark;
                pSpark = Stream("VFX_FaiscasEletricas", "spark_05", new Color(1.8f, 2.4f, 3.0f, 1f), new Color(.25f, .75f, 2.2f, .85f), .28f, .22f, .15f, .45f, 320);
                var r = pSpark.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.lengthScale = 2.6f;
                r.velocityScale = 0.14f;
                return pSpark;
            }
        }

        void ElectricSparks(Vector3 at, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                var dir = UnityEngine.Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) * .75f + .1f;
                Puff(PSpark, at + Jitter(.18f), dir.normalized * speed * UnityEngine.Random.Range(.55f, 1.25f));
            }
        }

        static Vector3 Jitter(float radius) => UnityEngine.Random.insideUnitSphere * radius;

        void FireBurst(Vector3 at, float radius)
        {
            FadeFlashLight(at + Vector3.up * .8f, Ink("FF8B2E"), radius * 4.2f, 5.2f, .26f);
            // Casca quente curta que expande no impacto para dar peso à explosão.
            var flashRoot = FxRoot("FogoFlash", at + Vector3.up * .25f);
            var flashMat = GlowMat(new Color(3.2f, 1.55f, .35f, .92f));
            var flashShell = Part("Core", flashRoot, Vector3.zero, BubbleMesh(), flashMat, Vector3.one * .25f);
            Animate(flashRoot, .24f, (t, dt) =>
            {
                float s = Mathf.Lerp(.25f, radius * 1.45f, 1f - (1f - t) * (1f - t));
                flashShell.localScale = new Vector3(s, s * .65f, s);
                flashMat.SetColor("_BaseColor", new Color(3.2f, 1.55f, .35f, .92f * (1f - t) * (1f - t)));
            });
            for (int i = 0; i < 26; i++)
            {
                var out_ = UnityEngine.Random.onUnitSphere; out_.y = Mathf.Abs(out_.y) * .7f;
                Puff(PFire, at + out_ * radius * .15f, out_ * radius * UnityEngine.Random.Range(1f, 2.4f));
                if (i % 2 == 0) Puff(Flame, at + Flat(out_) * radius * UnityEngine.Random.Range(.2f, .8f), Vector3.up * 1.2f);
                Puff(Ember, at, (out_ + Vector3.up * .7f) * radius * UnityEngine.Random.Range(1.2f, 2.6f));
                if (i % 3 == 0) Puff(Smoke, at + Flat(out_) * radius * .4f + Vector3.up * .3f, Vector3.up * UnityEngine.Random.Range(.4f, 1.3f));
            }
        }

        void IceBurst(Vector3 at, float radius)
        {
            FadeFlashLight(at + Vector3.up * .7f, Ink("7AD8FF"), radius * 3.8f, 4.4f, .24f);
            for (int i = 0; i < 30; i++)
            {
                var out_ = UnityEngine.Random.onUnitSphere; out_.y = Mathf.Abs(out_.y) * .6f;
                Puff(Snow, at, out_ * radius * UnityEngine.Random.Range(1.4f, 3f));
                if (i % 3 == 0) Puff(Mist, at + out_ * radius * .3f, out_ * radius * .7f);
            }
            Debris(at, CrystalMesh(), 9, radius * 1.6f, .45f);
        }

        // Pedaços que voam, giram e caem.
        void Debris(Vector3 at, Mesh mesh, int count, float speed, float size)
        {
            var root = FxRoot("Estilhacos", at);
            var pieces = new List<Transform>(); var velocity = new List<Vector3>(); var spin = new List<Vector3>();
            float floor = board.Height(at.x, at.z);
            for (int i = 0; i < count; i++)
            {
                var piece = Part("P", root, Jitter(.2f), mesh, SolidMat(), Vector3.one * size * UnityEngine.Random.Range(.6f, 1.2f));
                piece.localRotation = UnityEngine.Random.rotation;
                pieces.Add(piece);
                var way = UnityEngine.Random.onUnitSphere;
                velocity.Add(new Vector3(way.x * speed, Mathf.Abs(way.y) * speed + 2f, way.z * speed));
                spin.Add(Jitter(600f));
            }
            Animate(root, .75f, (t, dt) =>
            {
                for (int i = 0; i < pieces.Count; i++)
                {
                    velocity[i] += Vector3.down * 16f * dt;
                    var p = pieces[i].position + velocity[i] * dt;
                    if (floor > -90 && p.y < floor + .08f) { p.y = floor + .08f; velocity[i] *= .5f; }
                    pieces[i].position = p;
                    pieces[i].Rotate(spin[i] * dt);
                    if (t > .7f) pieces[i].localScale *= 1f - dt * 6f;
                }
            });
        }

        // Casca de energia que se abre (explosões arcanas, impacto de gelo).
        void Shockwave(Vector3 at, Color tint, float radius, float life = .42f)
        {
            var glow = tint / Mathf.Max(1f, tint.maxColorComponent); glow.a = 1f;
            FadeFlashLight(at + Vector3.up * 1.1f, glow, radius * 2.6f, 4.2f, Mathf.Min(.28f, life));
            var root = FxRoot("OndaDeChoque", at + Vector3.up * .5f);
            var mat = GlowMat(tint);
            var bubble = Part("Casca", root, Vector3.zero, BubbleMesh(), mat, Vector3.one * .3f);
            var lattice = Part("Grade", root, Vector3.zero, HexShellMesh(), mat, Vector3.one * .3f);
            Animate(root, life, (t, dt) =>
            {
                float grow = Mathf.Lerp(.3f, radius, 1f - (1f - t) * (1f - t));
                bubble.localScale = new Vector3(grow, grow * .7f, grow);
                lattice.localScale = bubble.localScale * .99f;
                lattice.Rotate(0, 90f * dt, 0);
                var c = tint; c.a *= 1f - t;
                mat.SetColor("_BaseColor", c);
            });
        }

        // ---------- Projéteis ----------
        void DressShot(TreeShot s)
        {
            var root = s.body;
            float size = s.size;
            switch (s.kind)
            {
                case "fire":
                    // Brasa pequena dentro de um miolo incandescente; o corpo da bola são as chamas.
                    s.spin = Part("Nucleo", root, Vector3.zero, RockMesh(true, 3), GlowMat(new Color(2.2f, 1.1f, .35f, 1f)), Vector3.one * size * .62f);
                    Part("Miolo", root, Vector3.zero, BubbleMesh(), GlowMat(new Color(3.2f, 1.9f, .5f, 1f)), Vector3.one * size * .5f);
                    Part("Halo", root, Vector3.zero, BubbleMesh(), GlowMat(new Color(2.6f, .6f, .05f, .7f)), Vector3.one * size * 1.05f);
                    break;
                case "ice":
                {
                    s.spin = FxRoot("Lasca", root.position);
                    s.spin.SetParent(root, false); s.spin.localPosition = Vector3.zero;
                    s.spin.rotation = Quaternion.LookRotation(s.direction);
                    var tip = Part("Ponta", s.spin, new Vector3(0, 0, -size * 1.3f), CrystalMesh(), SolidMat(), new Vector3(size * 1.9f, size * 3.6f, size * 1.9f));
                    tip.localRotation = Quaternion.Euler(90f, 0, 0);
                    for (int i = 0; i < 4; i++)
                    {
                        var round = Quaternion.Euler(0, 0, i * 90f + 45f) * Vector3.up;
                        var small = Part("Lasquinha", s.spin, round * size * .6f - Vector3.forward * size * .7f, CrystalMesh(), SolidMat(), Vector3.one * size * 1.3f);
                        small.localRotation = Quaternion.LookRotation(round * .35f - Vector3.forward) * Quaternion.Euler(90f, 0, 0);
                    }
                    break;
                }
                case "shadow":
                    Part("Vazio", root, Vector3.zero, RockMesh(false, 9), ShadowCoreMat(), Vector3.one * size * .95f);
                    Part("Borda", root, Vector3.zero, BubbleMesh(), GlowMat(new Color(1.5f, .25f, 2.6f, 1f)), Vector3.one * size * .82f);
                    s.spin = FxRoot("Orbitas", root.position);
                    s.spin.SetParent(root, false); s.spin.localPosition = Vector3.zero;
                    for (int i = 0; i < 3; i++)
                        Part("Fragmento", s.spin, Quaternion.Euler(i * 40f, i * 120f, 0) * Vector3.forward * size * .95f, CrystalMesh(true), SolidMat(), Vector3.one * size * .5f);
                    break;
                case "arcane":
                    s.spin = Part("Agulha", root, Vector3.zero, CrystalMesh(true), SolidMat(), new Vector3(size * 1.5f, size * 2.6f, size * 1.5f));
                    s.spin.rotation = Quaternion.LookRotation(s.direction) * Quaternion.Euler(90f, 0, 0);
                    break;
                case "orb":
                {
                    Part("Casca", root, Vector3.zero, BubbleMesh(), GlowMat(new Color(1.1f, .7f, 2.8f, 1f)), Vector3.one * size * .62f);
                    s.spin = FxRoot("Grade", root.position);
                    s.spin.SetParent(root, false); s.spin.localPosition = Vector3.zero;
                    Part("Hex", s.spin, Vector3.zero, HexShellMesh(), GlowMat(new Color(1.3f, 1f, 2.6f, .75f)), Vector3.one * size * .6f);
                    for (int i = 0; i < 5; i++)
                    {
                        var round = Quaternion.Euler(0, i * 72f, 0) * Vector3.forward;
                        var shard = Part("Estrela", s.spin, round * size * .82f, CrystalMesh(true), SolidMat(), Vector3.one * size * .42f);
                        shard.localRotation = Quaternion.LookRotation(round) * Quaternion.Euler(90f, 0, 0);
                    }
                    break;
                }
            }
        }

        static Material fxVoid;
        static Material ShadowCoreMat()
        {
            if (fxVoid) return fxVoid;
            fxVoid = new Material(SolidMat()) { name = "PocketFx vazio" };
            fxVoid.SetColor("_BaseColor", new Color(.12f, .02f, .2f, 1f));
            return fxVoid;
        }

        void ShotTrail(TreeShot s, float dt)
        {
            var at = s.body.position;
            var back = -s.direction;
            float size = s.size;
            s.age += dt;
            s.emit += dt * 45f;
            int n = (int)s.emit; s.emit -= n;
            n = Mathf.Min(n, 5);
            switch (s.kind)
            {
                case "fire":
                    s.spin.Rotate(420f * dt, 230f * dt, 0);
                    for (int i = 0; i < n; i++)
                    {
                        var p = at + back * UnityEngine.Random.Range(0f, size * 1.1f) + Jitter(size * .3f);
                        Puff(PFire, p, back * 1.6f + Vector3.up * .4f);
                        Puff(PFire, at + Jitter(size * .55f), back * .9f + Vector3.up * .9f);
                        Puff(Flame, at + Jitter(size * .45f), back * .8f + Vector3.up * 1.1f);
                        Puff(Flame, at + back * size * .45f + Jitter(size * .25f), back * 1.2f + Vector3.up * .5f);
                        Puff(Ember, at + Jitter(size * .5f), back * UnityEngine.Random.Range(1f, 3f) + Jitter(1.2f));
                        if (i % 2 == 0) Puff(Smoke, at + back * size * 1.3f + Jitter(.1f), back * .5f + Vector3.up * .7f);
                    }
                    break;
                case "ice":
                    s.spin.Rotate(0, 0, 540f * dt, Space.Self);
                    for (int i = 0; i < n; i++)
                    {
                        Puff(Mist, at + back * UnityEngine.Random.Range(.2f, .9f), back * .6f);
                        Puff(Snow, at + back * .3f + Jitter(size * .9f), back * 2f + Jitter(.8f) + Vector3.down * .6f);
                        Puff(Snow, at + Jitter(size), back * 1.2f + Jitter(1f));
                    }
                    break;
                case "shadow":
                    s.spin.Rotate(90f * dt, 480f * dt, 0, Space.Self);
                    for (int i = 0; i < n; i++)
                    {
                        Puff(PShade, at + back * UnityEngine.Random.Range(.1f, .7f) + Jitter(size * .35f), back * .8f + Vector3.up * .3f);
                        if (i % 2 == 0) Puff(Arcane, s.spin.GetChild(i % s.spin.childCount).position, Vector3.up * .25f);
                    }
                    break;
                case "arcane":
                {
                    s.spin.rotation = Quaternion.LookRotation(s.direction) * Quaternion.Euler(90f, 0, 0);
                    var side = Vector3.Cross(Vector3.up, s.direction);
                    var twist = (side * Mathf.Cos(s.age * 24f) + Vector3.up * Mathf.Sin(s.age * 24f)) * .26f;
                    for (int i = 0; i < n; i++)
                    {
                        if (i % 2 == 0) Puff(Arcane, at + back * (i * .11f) + twist, Vector3.zero);
                    }
                    break;
                }
                case "orb":
                    s.spin.Rotate(0, 130f * dt, 0, Space.Self);
                    for (int i = 0; i < n; i++)
                    {
                        var round = Quaternion.Euler(0, UnityEngine.Random.value * 360f, 0) * Vector3.forward * size * .8f;
                        Puff(Arcane, at + round, -round * 1.4f);
                    }
                    break;
                default:
                    FadeQuad(at, PocketFx.SoftDot(), s.color, .55f, .16f, -.5f);
                    break;
            }
        }

        // Alma roubada: fiapos que voltam do inimigo para o herói.
        void SoulReturn(Vector3 from)
        {
            var root = FxRoot("AlmaRoubada", from + Vector3.up);
            var wisps = new Transform[3];
            for (int i = 0; i < 3; i++) wisps[i] = Part("Alma", root, Vector3.zero, BubbleMesh(), GlowMat(new Color(1.9f, .5f, 2.8f, 1f)), Vector3.one * .2f);
            Animate(root, .5f, (t, dt) =>
            {
                var goal = hero.position + Vector3.up * 1.05f;
                for (int i = 0; i < 3; i++)
                {
                    var p = Vector3.Lerp(from + Vector3.up, goal, t);
                    var side = Vector3.Cross(Vector3.up, (goal - from).normalized);
                    p += (side * (i - 1) * 1.1f + Vector3.up * .7f) * Mathf.Sin(t * Mathf.PI);
                    wisps[i].position = p;
                    Puff(PShade, p, Vector3.zero);
                    Puff(Arcane, p, Vector3.zero);
                }
            });
        }

        // Raio em ziguezague, do céu ou entre dois pontos.
        void Zap(Vector3 from, Vector3 to, Color colour, float width = .2f, float life = .2f)
        {
            var root = FxRoot("Zap", from);
            var mat = GlowMat(Color.white);
            var lines = new LineRenderer[3];
            for (int l = 0; l < 3; l++)
            {
                var go = new GameObject("Fio"); go.transform.SetParent(root, false);
                var line = lines[l] = go.AddComponent<LineRenderer>();
                line.sharedMaterial = mat; line.positionCount = 11;
                line.widthMultiplier = l == 0 ? width : width * (l == 1 ? .4f : .25f);
                line.startColor = line.endColor = l == 1 ? Color.white * 2f : colour;
                line.shadowCastingMode = ShadowCastingMode.Off;
            }
            float redraw = 0;
            void Shape()
            {
                for (int l = 0; l < 3; l++)
                    for (int i = 0; i <= 10; i++)
                    {
                        var p = Vector3.Lerp(from, to, i / 10f);
                        if (i > 0 && i < 10) p += Jitter(l == 1 ? .12f : .38f);
                        lines[l].SetPosition(i, p);
                    }
            }
            Shape();
            Animate(root, life, (t, dt) =>
            {
                if ((redraw -= dt) > 0) return;
                redraw = .05f; Shape();
            });
            ElectricSparks(to, 10, 4.8f);
        }

        // ---------- Fogo ----------
        Transform MeteorRock(Vector3 at, float size)
        {
            var root = FxRoot("Meteoro", at);
            Part("Rocha", root, Vector3.zero, RockMesh(true, 11), SolidMat(), Vector3.one * size);
            SpellLight(root, at, Ink("FF7A2A"), size * 3.5f, 3.5f);
            return root;
        }

        void MeteorFire(Vector3 at, float size, Vector3 drag, int count)
        {
            for (int i = 0; i < count; i++)
            {
                Puff(PFire, at + Jitter(size * .5f) + drag * size * .3f, drag * 2f + Vector3.up * .5f);
                Puff(Flame, at + Jitter(size * .45f), drag * 1.5f + Vector3.up * .8f);
                Puff(Ember, at + Jitter(size * .6f), drag * 3f + Jitter(2f));
                if (i % 2 == 0) Puff(Smoke, at + drag * size * .8f + Jitter(size * .3f), Vector3.up * .8f);
            }
        }

        // A rocha cai, explode, e sai rolando na direção do golpe, atropelando quem estiver na frente.
        void RollingMeteor(Vector3 land, Vector3 direction, float size, float fall, float damage, float rollDamage)
        {
            float ground = board.Height(land.x, land.z);
            if (ground > -90) land.y = ground;
            var rock = MeteorRock(land - direction * 4f + Vector3.up * 11f, size);
            var from = rock.position;
            float t = 0, puff = 0;
            Zone(fall, 0, null, dt =>
            {
                t += dt; puff -= dt;
                if (!rock) return;
                float u = Mathf.Clamp01(t / fall);
                rock.position = Vector3.Lerp(from, land + Vector3.up * size * .5f, u * u);
                rock.GetChild(0).Rotate(200f * dt, 90f * dt, 0);
                if (puff > 0) return;
                puff = .03f;
                MeteorFire(rock.position, size, (from - land).normalized, 3);
            }, () =>
            {
                FireBurst(land + Vector3.up * .5f, size * 2f);
                Shockwave(land, new Color(2.8f, 1.05f, .18f, .9f), size * 2.1f, .38f);
                Debris(land + Vector3.up * .4f, RockMesh(true, 5), 10, 5f, size * .28f);
                Ring(land, CrackTex(), Hdr("FF7A2A"), size * 1.9f, .8f, 1.4f);
                shake = Mathf.Max(shake, .55f);
                foreach (var foe in FoesNear(land, size * 1.4f)) { Damage(foe, damage); ApplyFoeBurn(foe, 4f); }
                Roll(land, direction, size, rollDamage);
            }, rock);
        }

        void Roll(Vector3 start, Vector3 direction, float size, float damage)
        {
            var rock = MeteorRock(start + Vector3.up * size * .5f, size);
            var hit = new HashSet<Opponent>();
            var at = start;
            float rolled = 0, puff = 0, scorch = 0;
            const float reach = 8f, speed = 7.5f;
            var zone = new TreeZone { life = reach / speed, root = rock };
            zone.frame = dt =>
            {
                if (!rock) return;
                var next = Move(at, direction * (speed * dt));
                if ((next - at).sqrMagnitude < .0001f) { zone.life = 0; return; }
                float moved = Distance(at, next);
                at = next; rolled += moved; puff -= dt;
                rock.position = at + Vector3.up * size * .5f;
                rock.GetChild(0).Rotate(Vector3.Cross(Vector3.up, direction), moved / (size * .5f) * Mathf.Rad2Deg, Space.World);
                if (puff <= 0)
                {
                    puff = .035f;
                    MeteorFire(rock.position, size * .8f, -direction, 2);
                    Puff(Dust, at + Jitter(.5f) + Vector3.up * .2f, -direction * 1.5f);
                }
                if (rolled > scorch) { scorch = rolled + 1.5f; FirePatch(at, SpellPower * .3f); }
                shake = Mathf.Max(shake, .12f);
                foreach (var foe in FoesNear(at, size * .6f))
                {
                    if (!hit.Add(foe)) continue;
                    Damage(foe, damage); ApplyFoeBurn(foe, 3f);
                    if (foe.hp > 0 && !foe.boss) foe.push = (direction + Vector3.Cross(Vector3.up, direction) * .5f).normalized * 9f;
                    FireBurst(foe.body.position + Vector3.up * .8f, 1.1f);
                }
            };
            zone.end = () =>
            {
                FireBurst(at + Vector3.up * .6f, size * 1.5f);
                Debris(at + Vector3.up * .5f, RockMesh(true, 5), 12, 4.5f, size * .35f);
                shake = Mathf.Max(shake, .3f);
            };
            treeZones.Add(zone);
        }

        // Redemoinho de fogo que sobe: fitas girando e labaredas em espiral.
        void FlamePillar(Vector3 at, float radius)
        {
            FadeFlashLight(at + Vector3.up * 1.8f, Ink("FF7E24"), radius * 3.8f, 5.5f, .55f);
            var root = FxRoot("ColunaFogo", at);
            var mat = GlowMat(new Color(2.6f, .8f, .08f, 1f));
            var ribbons = new Transform[7];
            for (int i = 0; i < ribbons.Length; i++)
            {
                ribbons[i] = Part("Fita", root, Vector3.up * (.25f + i * .55f), WindMesh(), mat, Vector3.one * radius * (.34f + i * .045f));
                ribbons[i].localRotation = Quaternion.Euler(0, i * 77f, 0);
            }
            float puff = 0, age = 0;
            Animate(root, .9f, (t, dt) =>
            {
                age += dt; puff -= dt;
                foreach (var r in ribbons) r.Rotate(0, -700f * dt, 0, Space.Self);
                root.localScale = new Vector3(1f - t * .4f, Mathf.Min(1f, t * 3.5f), 1f - t * .4f);
                var c = new Color(2.6f, .8f, .08f, Mathf.Clamp01((1f - t) * 2f));
                mat.SetColor("_BaseColor", c);
                if (puff > 0 || t > .7f) return;
                puff = .03f;
                for (int i = 0; i < 4; i++)
                {
                    float a = age * 11f + i * Mathf.PI * .5f;
                    var round = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius * .32f;
                    Puff(Flame, at + round + Vector3.up * UnityEngine.Random.Range(.3f, 1f), Vector3.up * UnityEngine.Random.Range(3f, 7f));
                    Puff(PFire, at + round * .6f + Vector3.up * UnityEngine.Random.Range(.2f, 2.5f), Vector3.up * 4f);
                    Puff(Ember, at + round, Vector3.up * UnityEngine.Random.Range(3f, 8f) + Jitter(1.5f));
                }
                Puff(Smoke, at + Vector3.up * 3.4f + Jitter(.6f), Vector3.up * 1.2f);
            });
        }

        // ---------- Gelo ----------
        // Espinho de gelo que rompe o chão, fica um tempo e se parte.
        void IceSpike(Vector3 at, Vector3 lean, float height, float delay, float hold)
        {
            float ground = board.Height(at.x, at.z);
            if (ground < -90) return;
            at.y = ground;
            var root = FxRoot("Espinho", at);
            root.rotation = Quaternion.FromToRotation(Vector3.up, (Vector3.up + lean).normalized) * Quaternion.Euler(0, UnityEngine.Random.value * 60f, 0);
            Part("Cristal", root, Vector3.zero, CrystalMesh(), SolidMat(), new Vector3(height * .9f, height, height * .9f));
            root.localScale = Vector3.zero;
            float life = delay + hold, age = 0; bool burst = false;
            Animate(root, life, (t, dt) =>
            {
                age += dt;
                if (age < delay) return;
                float rise = Mathf.Clamp01((age - delay) / .12f);
                root.localScale = new Vector3(1, rise * (1f + Mathf.Sin(rise * Mathf.PI) * .25f), 1);
                if (!burst)
                {
                    burst = true;
                    for (int i = 0; i < 3; i++) Puff(Snow, at + Vector3.up * .2f, Jitter(2f) + Vector3.up * 2f);
                    Puff(Mist, at + Vector3.up * .25f, Jitter(.5f));
                }
                if (life - age < .15f) root.localScale *= Mathf.Clamp01((life - age) / .15f);
            });
        }

        void FrostNova(Vector3 centre, float radius)
        {
            FadeFlashLight(centre + Vector3.up * 1.0f, Ink("7EE0FF"), radius * 3.2f, 4.8f, .32f);
            for (int i = 0; i < 28; i++)
            {
                float ring = i % 2 == 0 ? radius * .92f : radius * .6f;
                var way = Quaternion.Euler(0, i * 360f / 28f, 0) * Vector3.forward;
                IceSpike(centre + way * ring, way * .55f, i % 2 == 0 ? 1.25f : .8f, ring * .035f, 1.3f);
            }
            for (int i = 0; i < 70; i++)
            {
                var way = Quaternion.Euler(0, i * 360f / 70f, 0) * Vector3.forward;
                Puff(Snow, centre + Vector3.up * UnityEngine.Random.Range(.2f, 1f), way * radius * 2.2f);
                if (i % 3 == 0) Puff(Mist, centre + Vector3.up * .3f, way * radius * 1.8f);
            }
            Shockwave(centre, new Color(.5f, 1.4f, 2.6f, 1f), radius);
        }

        void IceTomb(Opponent foe, float seconds)
        {
            if (!foe.body) return;
            for (int i = 0; i < 4; i++)
            {
                var way = Quaternion.Euler(0, i * 90f + 45f, 0) * Vector3.forward;
                IceSpike(foe.body.position + way * .48f, -way * .35f, UnityEngine.Random.Range(1.2f, 1.7f), .1f, seconds);
            }
        }

        // Onda de vento gelado em leque: rajadas e espinhos avançando.
        void FrostWave(Vector3 centre, Vector3 ahead, float degrees, float reach)
        {
            int rays = degrees > 150f ? 9 : 5;
            for (int i = 0; i < rays; i++)
            {
                var way = Quaternion.Euler(0, Mathf.Lerp(-degrees * .42f, degrees * .42f, i / (rays - 1f)), 0) * ahead;
                for (float d = 1.1f; d <= reach; d += 1.05f)
                    IceSpike(centre + way * d + Jitter(.2f), way * .8f, .45f + d * .17f, d * .055f, .8f);
                for (int k = 0; k < 14; k++)
                {
                    var origin = centre + way * UnityEngine.Random.Range(.3f, 1.6f) + Vector3.up * UnityEngine.Random.Range(.3f, 1.5f);
                    Puff(Snow, origin, way * UnityEngine.Random.Range(6f, 11f) + Jitter(1f));
                    if (k % 3 == 0) Puff(Mist, origin, way * UnityEngine.Random.Range(4f, 7f));
                }
            }
            var root = FxRoot("Rajada", centre);
            var mat = GlowMat(new Color(.8f, 1.6f, 2.4f, .8f));
            var gusts = new Transform[3];
            for (int i = 0; i < 3; i++)
            {
                gusts[i] = Part("Vento", root, Vector3.up * (.3f + i * .45f), WindMesh(), mat, Vector3.one);
                // o arco da fita vai de 0 a 225 graus: centraliza a barriga na frente do herói
                gusts[i].localRotation = Quaternion.LookRotation(ahead) * Quaternion.Euler(0, -22f + (i - 1) * 14f, 0);
            }
            Animate(root, .5f, (t, dt) =>
            {
                for (int i = 0; i < 3; i++) gusts[i].localScale = Vector3.one * Mathf.Lerp(.6f, reach * (1f - i * .12f), Mathf.Sqrt(t));
                mat.SetColor("_BaseColor", new Color(.8f, 1.6f, 2.4f, .8f * (1f - t)));
            });
        }

        // Nevasca: fitas de vento girando, neve de lado e granizo caindo.
        void Blizzard(Vector3 at, float radius, float seconds, bool hail)
        {
            float ground = board.Height(at.x, at.z);
            if (ground > -90) at.y = ground;
            var root = FxRoot("Nevasca", at);
            FadeQuad(at + Vector3.up * .06f, FrostTex(), new Color(.55f, 1.15f, 2.0f, .42f), radius * 2.05f, seconds, .05f);
            var mat = GlowMat(new Color(.7f, 1.4f, 2.3f, .55f));
            var gusts = new Transform[8];
            for (int i = 0; i < gusts.Length; i++)
            {
                gusts[i] = Part("Vento", root, Vector3.up * (.15f + i % 4 * .75f), WindMesh(), mat, Vector3.one * radius * (.4f + .6f * (i % 3) / 2f));
                gusts[i].localRotation = Quaternion.Euler(0, i * 137f, 0);
            }
            var wind = new Vector3(3.2f, 0, 1.2f);
            float snow = 0, stone = 0;
            Animate(root, seconds, (t, dt) =>
            {
                float fade = Mathf.Clamp01(Mathf.Min(t * seconds / .5f, (1f - t) * seconds / .6f));
                mat.SetColor("_BaseColor", new Color(.7f, 1.4f, 2.3f, .55f * fade));
                for (int i = 0; i < gusts.Length; i++) gusts[i].Rotate(0, -(190f + i * 25f) * dt, 0, Space.Self);
                snow += dt * radius * 36f;
                for (; snow >= 1; snow--)
                {
                    var p = at + Quaternion.Euler(0, UnityEngine.Random.value * 360f, 0) * Vector3.forward * UnityEngine.Random.Range(.2f, radius);
                    var swirl = Vector3.Cross(Vector3.up, (p - at).normalized);
                    Puff(Snow, p + Vector3.up * UnityEngine.Random.Range(.4f, 3.6f), swirl * 4f + wind + Vector3.down * 2.5f);
                    if (UnityEngine.Random.value < .12f) Puff(Mist, p + Vector3.up * .35f, swirl * 2.5f);
                }
                stone += dt * (hail ? 26f : 9f);
                for (; stone >= 1; stone--)
                    if (fade > .9f) HailStone(at + Quaternion.Euler(0, UnityEngine.Random.value * 360f, 0) * Vector3.forward * UnityEngine.Random.Range(0, radius), wind, hail ? .8f : .5f);
            });
        }

        void HailStone(Vector3 hit, Vector3 wind, float size)
        {
            float ground = board.Height(hit.x, hit.z);
            if (ground < -90) return;
            hit.y = ground;
            var from = hit - wind * .8f + Vector3.up * UnityEngine.Random.Range(5f, 6.5f);
            var root = FxRoot("Granizo", from);
            root.rotation = Quaternion.FromToRotation(Vector3.up, (hit - from).normalized);
            Part("Pedra", root, Vector3.zero, CrystalMesh(), SolidMat(), new Vector3(size, size * 1.5f, size));
            float age = 0;
            Zone(.3f, 0, null, dt =>
            {
                age += dt;
                if (root) root.position = Vector3.Lerp(from, hit, age / .3f);
            }, () =>
            {
                for (int i = 0; i < 4; i++) Puff(Snow, hit + Vector3.up * .15f, Jitter(2.5f) + Vector3.up * 1.8f);
                Puff(Mist, hit + Vector3.up * .2f, Vector3.zero);
            }, root);
        }

        // ---------- Escudos em volta do herói ----------
        string shieldStyle = "holy";
        float shieldHit;
        string shieldBuilt;
        Transform shieldShell, shieldLattice, shieldOrbit;
        Material shieldBubbleMat, shieldLatticeMat;

        static Color ShieldTint(string style) => style switch
        {
            "ice" => new Color(.45f, 1.35f, 2.6f, 1f),
            "earth" => new Color(.75f, 1.6f, .3f, .8f),
            "mirror" => new Color(1.4f, 1.6f, 2.4f, 1f),
            _ => new Color(2.2f, 1.45f, .4f, 1f)
        };

        void BuildShield(string style)
        {
            if (heroShieldAura) Destroy(heroShieldAura);
            shieldBuilt = style;
            heroShieldAura = FxRoot("BarreiraEscudo", hero.position).gameObject;
            var tint = ShieldTint(style);
            shieldBubbleMat = GlowMat(tint);
            shieldLatticeMat = GlowMat(tint);
            shieldShell = Part("Casca", heroShieldAura.transform, Vector3.up * .95f, BubbleMesh(), shieldBubbleMat, Vector3.one);
            shieldLattice = Part("Grade", heroShieldAura.transform, Vector3.up * .95f, HexShellMesh(), shieldLatticeMat, Vector3.one);
            shieldOrbit = new GameObject("Orbita").transform;
            shieldOrbit.SetParent(heroShieldAura.transform, false);
            if (style != "ice" && style != "earth") return;
            bool ice = style == "ice";
            for (int i = 0; i < 7; i++)
            {
                float a = i * Mathf.PI * 2f / 7f;
                var p = new Vector3(Mathf.Cos(a) * 1.3f, (ice ? .55f : .7f) + i % 3 * .3f, Mathf.Sin(a) * 1.3f);
                var piece = Part("Guarda", shieldOrbit, p, ice ? CrystalMesh() : RockMesh(false, 20 + i), SolidMat(),
                    ice ? new Vector3(.6f, .62f + i % 2 * .2f, .6f) : Vector3.one * (.34f + i % 3 * .08f));
                piece.localRotation = ice ? Quaternion.Euler(Mathf.Sin(a) * 14f, 0, -Mathf.Cos(a) * 14f) : UnityEngine.Random.rotation;
            }
        }

        void UpdateShieldVfx(float dt)
        {
            if (!hero || !world) return;
            if (barrier <= .01f && guardTime <= 0 && orbShield <= .01f) shieldStyle = "holy";
            bool active = health > 0 && (orbShield > .01f || barrier > .01f || guardTime > 0 || action == 2);
            if (!active)
            {
                if (heroShieldAura && heroShieldAura.activeSelf) heroShieldAura.SetActive(false);
                return;
            }
            if (!heroShieldAura || shieldBuilt != shieldStyle) BuildShield(shieldStyle);
            if (!heroShieldAura.activeSelf) heroShieldAura.SetActive(true);
            shieldHit = Mathf.Max(0, shieldHit - dt);
            // Só o bloqueio, sem barreira, fica bem mais discreto.
            float strength = barrier > .01f || guardTime > 0 || orbShield > .01f ? 1f : .55f;
            float scale = avatarTime > 0 ? 1.3f : 1f;
            heroShieldAura.transform.position = hero.position;
            heroShieldAura.transform.localScale = Vector3.one * scale;
            float pulse = 1f + Mathf.Sin(Time.time * 4f) * .025f + shieldHit * .5f;
            shieldShell.localScale = new Vector3(1.12f, 1.22f, 1.12f) * pulse;
            shieldLattice.localScale = shieldShell.localScale * 1.01f;
            shieldLattice.Rotate(0, 26f * dt, 0, Space.Self);
            shieldOrbit.Rotate(0, (shieldStyle == "ice" ? 100f : -70f) * dt, 0, Space.Self);
            var tint = ShieldTint(shieldStyle);
            float glow = strength * (1f + shieldHit * 4f);
            shieldBubbleMat.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, tint.a * glow));
            shieldLatticeMat.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, (shieldStyle == "earth" ? .2f : .42f) * glow));
            if (shieldStyle == "ice" && UnityEngine.Random.value < dt * 14f)
                Puff(Snow, hero.position + Jitter(1.1f) + Vector3.up * 1.1f, Vector3.down * .4f);
        }
    }
}
