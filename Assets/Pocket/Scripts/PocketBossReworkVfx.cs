using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    /// <summary>
    /// VFX 3D AAA em URP (mobile/iOS-ready) para as 14 skills de chefes e mini-chefes em PocketBossRework.cs.
    /// Usa shader procedural HLSL (PocketDungeon/BossVfxProcedural), malhas procedurais cacheadas,
    /// LineRenderers com textura procedural de elos/energia e ParticleSystems em camadas sem texturas externas.
    /// </summary>
    public sealed partial class PocketGame
    {
        // =========================================================================
        // 0. CACHE ESTÁTICO DE SHADER, TEXTURAS PROCEDURAIS, MATERIAIS E MALHAS
        // =========================================================================
        static Shader bossVfxProcShader;
        static Texture2D procChainTex, procBeamTex;
        static readonly Dictionary<string, Material> bossVfxMats = new();
        static Mesh procHookMesh, procIceCrystalMesh, procDiscMesh, procFunnelMesh, procRingBandMesh, procSlashMeshWide, procSlashMeshFull;

        static Shader BossVfxShader()
        {
            if (bossVfxProcShader) return bossVfxProcShader;
            var template = Resources.Load<Material>("Pocket/BossVfxProcedural");
            if (template && template.shader) { bossVfxProcShader = template.shader; return bossVfxProcShader; }
            bossVfxProcShader = Shader.Find("PocketDungeon/BossVfxProcedural")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default");
            return bossVfxProcShader;
        }

        static Material BossProcMat(
            string key,
            Color baseCol,
            Color edgeCol,
            Color coreCol,
            float speed,
            float noiseScale,
            float fresnel,
            float erosion,
            float alpha,
            Vector2 scroll,
            float displace,
            int mode,
            bool additive,
            CullMode cull = CullMode.Off)
        {
            if (bossVfxMats.TryGetValue(key, out var cached) && cached) return cached;
            var sh = BossVfxShader();
            var mat = new Material(sh) { name = "M_BossVfx_" + key };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mat.HasProperty("_EdgeColor")) mat.SetColor("_EdgeColor", edgeCol);
            if (mat.HasProperty("_CoreColor")) mat.SetColor("_CoreColor", coreCol);
            if (mat.HasProperty("_Speed")) mat.SetFloat("_Speed", speed);
            if (mat.HasProperty("_NoiseScale")) mat.SetFloat("_NoiseScale", noiseScale);
            if (mat.HasProperty("_FresnelPower")) mat.SetFloat("_FresnelPower", fresnel);
            if (mat.HasProperty("_Erosion")) mat.SetFloat("_Erosion", erosion);
            if (mat.HasProperty("_Alpha")) mat.SetFloat("_Alpha", alpha);
            if (mat.HasProperty("_ScrollDir")) mat.SetVector("_ScrollDir", new Vector4(scroll.x, scroll.y, 0f, 0f));
            if (mat.HasProperty("_VertexDisplace")) mat.SetFloat("_VertexDisplace", displace);
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", mode);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)cull);
            mat.renderQueue = (int)RenderQueue.Transparent + (additive ? 10 : 2);
            mat.enableInstancing = true;
            bossVfxMats[key] = mat;
            return mat;
        }

        static Material BossMetalMat(string key, Color baseCol, float metallic, float smoothness, Color emission = default)
        {
            if (bossVfxMats.TryGetValue(key, out var cached) && cached) return cached;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(sh) { name = "M_BossMetal_" + key };
            mat.SetColor("_BaseColor", baseCol);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            if (emission.maxColorComponent > 0.01f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            mat.enableInstancing = true;
            bossVfxMats[key] = mat;
            return mat;
        }

        // Textura procedural de elos de corrente metálica (repetível horizontalmente para LineRenderer)
        static Texture2D BossChainTexture()
        {
            if (procChainTex) return procChainTex;
            const int w = 128, h = 48;
            procChainTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                name = "BossVfx_ChainLinks"
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y / (float)(h - 1)) * 2f - 1f;
                for (int x = 0; x < w; x++)
                {
                    float u = (x / (float)w) * 2f; // 2 meios-elos por tile
                    // Elo horizontal (oval vazado)
                    float lu = (u % 1f) * 2f - 1f;
                    float dx = Mathf.Max(0f, Mathf.Abs(lu) - 0.36f);
                    float ovalDist = Mathf.Sqrt(dx * dx * 2.2f + v * v);
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(ovalDist - 0.56f) / 0.22f);
                    // Elo perpendicular central (barra brilhante ligando)
                    float barX = Mathf.Abs(((u + 0.5f) % 1f) * 2f - 1f);
                    float bar = Mathf.Clamp01(1f - barX / 0.34f) * Mathf.Clamp01(1f - Mathf.Abs(v) / 0.24f);

                    float alpha = Mathf.Clamp01(Mathf.Max(ring, bar * 0.95f));
                    float highlight = Mathf.Clamp01(1f - Mathf.Abs(v + 0.16f) * 1.3f);
                    float lum = Mathf.Lerp(0.55f, 1.35f, highlight * 0.65f + bar * 0.35f);
                    px[y * w + x] = new Color(lum, lum, lum, alpha);
                }
            }
            procChainTex.SetPixels(px);
            procChainTex.Apply();
            return procChainTex;
        }

        // Textura procedural de feixe energético com núcleo quente e filamentos
        static Texture2D BossBeamTexture()
        {
            if (procBeamTex) return procBeamTex;
            const int w = 128, h = 48;
            procBeamTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                name = "BossVfx_EnergyBeam"
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                float v = (y / (float)(h - 1)) * 2f - 1f;
                float av = Mathf.Abs(v);
                float core = Mathf.Exp(-(av * av) / 0.08f);
                float sheath = Mathf.Exp(-(av * av) / 0.42f) * 0.7f;
                for (int x = 0; x < w; x++)
                {
                    float u = (x / (float)w) * Mathf.PI * 2f;
                    float wave1 = Mathf.Sin(u * 3f + v * 5.5f) * 0.5f + 0.5f;
                    float wave2 = Mathf.Cos(u * 5f - v * 7.0f) * 0.5f + 0.5f;
                    float pulse = 0.72f + 0.28f * (wave1 * 0.6f + wave2 * 0.4f);
                    float a = Mathf.Clamp01((core + sheath * pulse) * Mathf.Clamp01((1f - av) * 5f));
                    float hot = Mathf.Lerp(0.85f, 1.65f, core);
                    px[y * w + x] = new Color(hot, hot, hot, a);
                }
            }
            procBeamTex.SetPixels(px);
            procBeamTex.Apply();
            return procBeamTex;
        }

        static Material BossLineMat(string key, Texture2D tex, Color tint, bool additive)
        {
            if (bossVfxMats.TryGetValue(key, out var cached) && cached) return cached;
            var mat = new Material(PocketFx.Mat(additive, tex, key));
            mat.SetColor("_BaseColor", tint);
            mat.mainTexture = tex;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            bossVfxMats[key] = mat;
            return mat;
        }

        // Malha procedural: ponta de gancho metálico estilizada (haste + lâmina curva + farpa dupla)
        static Mesh HookBladeMesh()
        {
            if (procHookMesh) return procHookMesh;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            void AddPrism(Vector3 a, Vector3 b, float wA, float hA, float wB, float hB)
            {
                Vector3 fwd = (b - a).normalized;
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                if (right.sqrMagnitude < 0.001f) right = Vector3.right;
                right.Normalize();
                Vector3 up = Vector3.Cross(fwd, right).normalized;
                int s = verts.Count;
                verts.Add(a - right * wA - up * hA);
                verts.Add(a + right * wA - up * hA);
                verts.Add(a + right * wA + up * hA);
                verts.Add(a - right * wA + up * hA);
                verts.Add(b - right * wB - up * hB);
                verts.Add(b + right * wB - up * hB);
                verts.Add(b + right * wB + up * hB);
                verts.Add(b - right * wB + up * hB);
                int[] f = {
                    0,4,5, 0,5,1,  1,5,6, 1,6,2,  2,6,7, 2,7,3,  3,7,4, 3,4,0,
                    0,1,2, 0,2,3,  4,6,5, 4,7,6
                };
                for (int i = 0; i < f.Length; i++) tris.Add(s + f[i]);
            }
            // Haste central + ponta de lança + duas garras/farpas laterais curvadas para trás
            AddPrism(new Vector3(0, 0, -0.45f), new Vector3(0, 0, 0.35f), 0.11f, 0.09f, 0.14f, 0.10f);
            AddPrism(new Vector3(0, 0, 0.35f), new Vector3(0, 0, 0.92f), 0.14f, 0.10f, 0.02f, 0.02f);
            AddPrism(new Vector3(0.08f, 0, 0.38f), new Vector3(0.46f, 0, -0.18f), 0.08f, 0.07f, 0.02f, 0.02f);
            AddPrism(new Vector3(-0.08f, 0, 0.38f), new Vector3(-0.46f, 0, -0.18f), 0.08f, 0.07f, 0.02f, 0.02f);
            // Garra superior curvada de gancho
            AddPrism(new Vector3(0, 0.05f, 0.25f), new Vector3(0, 0.38f, -0.05f), 0.07f, 0.06f, 0.04f, 0.04f);
            AddPrism(new Vector3(0, 0.38f, -0.05f), new Vector3(0, 0.26f, -0.34f), 0.04f, 0.04f, 0.015f, 0.015f);

            var uvs = new Vector2[verts.Count];
            for (int i = 0; i < verts.Count; i++) uvs[i] = new Vector2(verts[i].x + 0.5f, verts[i].z + 0.5f);
            procHookMesh = new Mesh { name = "BossVfx_HookBlade", vertices = verts.ToArray(), triangles = tris.ToArray(), uv = uvs };
            procHookMesh.RecalculateNormals();
            procHookMesh.RecalculateBounds();
            return procHookMesh;
        }

        // Malha procedural: cristal de gelo hexagonal facetado (flat-shaded para brilho nítido mesmo sem Bloom)
        static Mesh IceCrystalMesh()
        {
            if (procIceCrystalMesh) return procIceCrystalMesh;
            const int sides = 6;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            Vector3[] baseRing = new Vector3[sides];
            Vector3[] midRing = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float asym = 0.85f + (i % 2) * 0.25f;
                baseRing[i] = new Vector3(Mathf.Cos(a) * 0.24f * asym, 0f, Mathf.Sin(a) * 0.24f * asym);
                midRing[i] = new Vector3(Mathf.Cos(a + 0.14f) * 0.28f * asym, 0.42f, Mathf.Sin(a + 0.14f) * 0.28f * asym);
            }
            Vector3 tip = new Vector3(0.03f, 1.35f, -0.02f);
            void AddTri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
            {
                int s = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
                tris.Add(s); tris.Add(s + 1); tris.Add(s + 2);
            }
            for (int i = 0; i < sides; i++)
            {
                int n = (i + 1) % sides;
                float u0 = i / (float)sides, u1 = (i + 1) / (float)sides;
                // Base -> Mid
                AddTri(baseRing[i], baseRing[n], midRing[n], new(u0, 0f), new(u1, 0f), new(u1, 0.35f));
                AddTri(baseRing[i], midRing[n], midRing[i], new(u0, 0f), new(u1, 0.35f), new(u0, 0.35f));
                // Mid -> Tip
                AddTri(midRing[i], midRing[n], tip, new(u0, 0.35f), new(u1, 0.35f), new((u0 + u1) * 0.5f, 1f));
            }
            procIceCrystalMesh = new Mesh { name = "BossVfx_IceCrystal", vertices = verts.ToArray(), uv = uvs.ToArray(), triangles = tris.ToArray() };
            procIceCrystalMesh.RecalculateNormals();
            procIceCrystalMesh.RecalculateBounds();
            return procIceCrystalMesh;
        }

        // Malha procedural: funil/vórtice cônico aberto torcido (areia, nevasca, chama, necromancia)
        static Mesh OpenFunnelMesh()
        {
            if (procFunnelMesh) return procFunnelMesh;
            const int segs = 20, rings = 5;
            var verts = new Vector3[(segs + 1) * (rings + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segs * rings * 6];
            int ti = 0;
            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float rad = Mathf.Lerp(0.38f, 1.0f, Mathf.Pow(v, 0.85f));
                float y = v;
                float twist = v * 0.9f;
                for (int s = 0; s <= segs; s++)
                {
                    float u = s / (float)segs;
                    float a = u * Mathf.PI * 2f + twist;
                    int idx = r * (segs + 1) + s;
                    verts[idx] = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad);
                    uvs[idx] = new Vector2(u, v);
                    if (r < rings && s < segs)
                    {
                        int n = idx + segs + 1;
                        tris[ti++] = idx; tris[ti++] = n; tris[ti++] = idx + 1;
                        tris[ti++] = idx + 1; tris[ti++] = n; tris[ti++] = n + 1;
                    }
                }
            }
            procFunnelMesh = new Mesh { name = "BossVfx_OpenFunnel", vertices = verts, uv = uvs, triangles = tris };
            procFunnelMesh.RecalculateNormals();
            procFunnelMesh.RecalculateBounds();
            return procFunnelMesh;
        }

        // Malha procedural: disco horizontal para poças borbulhantes com UV 0..1
        static Mesh GroundDiscMesh()
        {
            if (procDiscMesh) return procDiscMesh;
            const int segs = 24;
            var verts = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var tris = new int[segs * 3];
            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts[i + 1] = new Vector3(c * 0.5f, 0f, s * 0.5f);
                uvs[i + 1] = new Vector2(0.5f + c * 0.5f, 0.5f + s * 0.5f);
                int next = (i + 1) % segs;
                tris[i * 3] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }
            procDiscMesh = new Mesh { name = "BossVfx_Disc", vertices = verts, uv = uvs, triangles = tris };
            procDiscMesh.RecalculateNormals();
            procDiscMesh.RecalculateBounds();
            return procDiscMesh;
        }

        // Malha procedural: banda/anel 3D para ondas de choque flamejantes e auras
        static Mesh RingBandMesh()
        {
            if (procRingBandMesh) return procRingBandMesh;
            const int segs = 28;
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = u * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts[i * 2] = new Vector3(c * 0.68f, 0.04f, s * 0.68f);
                verts[i * 2 + 1] = new Vector3(c * 1.0f, 0.42f, s * 1.0f);
                uvs[i * 2] = new Vector2(u * 2f, 0f);
                uvs[i * 2 + 1] = new Vector2(u * 2f, 1f);
                if (i == segs) continue;
                int k = i * 6, v = i * 2;
                tris[k] = v; tris[k + 1] = v + 1; tris[k + 2] = v + 3;
                tris[k + 3] = v; tris[k + 4] = v + 3; tris[k + 5] = v + 2;
            }
            procRingBandMesh = new Mesh { name = "BossVfx_RingBand", vertices = verts, uv = uvs, triangles = tris };
            procRingBandMesh.RecalculateNormals();
            procRingBandMesh.RecalculateBounds();
            return procRingBandMesh;
        }

        // Malha procedural: arco crescente de corte flamejante (espada do Ferreiro)
        static Mesh SlashArcMesh(bool fullCircle)
        {
            if (fullCircle && procSlashMeshFull) return procSlashMeshFull;
            if (!fullCircle && procSlashMeshWide) return procSlashMeshWide;
            const int segs = 22;
            float span = fullCircle ? 300f : 155f;
            float inner = fullCircle ? 0.42f : 0.48f;
            var verts = new Vector3[(segs + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float u = i / (float)segs;
                float a = (u - 0.5f) * span * Mathf.Deg2Rad;
                float s = Mathf.Sin(a), c = Mathf.Cos(a);
                float profile = Mathf.Sin(u * Mathf.PI);
                float rIn = Mathf.Lerp(0.88f, inner, profile);
                verts[i * 2] = new Vector3(s * rIn, 0f, c * rIn);
                verts[i * 2 + 1] = new Vector3(s * 1.0f, 0.14f * profile, c * 1.0f);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
                if (i == segs) continue;
                int k = i * 6, v = i * 2;
                tris[k] = v; tris[k + 1] = v + 1; tris[k + 2] = v + 3;
                tris[k + 3] = v; tris[k + 4] = v + 3; tris[k + 5] = v + 2;
            }
            var mesh = new Mesh { name = fullCircle ? "BossVfx_SlashFull" : "BossVfx_SlashWide", vertices = verts, uv = uvs, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            if (fullCircle) procSlashMeshFull = mesh; else procSlashMeshWide = mesh;
            return mesh;
        }

        static GameObject MakeMeshNode(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale, Quaternion localRot = default)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot == default ? Quaternion.identity : localRot;
            go.transform.localScale = localScale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        static LineRenderer MakeBossLine(string name, Transform parent, Material mat, float widthStart, float widthEnd, int points = 2)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = points;
            lr.startWidth = widthStart;
            lr.endWidth = widthEnd;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.textureMode = LineTextureMode.Tile;
            lr.alignment = LineAlignment.View;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = mat;
            return lr;
        }

        // =========================================================================
        // ESTADO DE ANIMAÇÕES E EFEITOS PERSISTENTES DO BOSS REWORK VFX
        // =========================================================================
        sealed class BossTransientVfx
        {
            public GameObject go;
            public Transform tr;
            public float elapsed, duration;
            public Vector3 startScale, endScale;
            public float rotSpeedY;
            public Vector3 velocity;
            public float gravity;
            public bool isSpikeErupt;
            public float startY, peakY;
            public List<Renderer> fadeRenderers;
            public Color baseColor;
        }
        readonly List<BossTransientVfx> bossTransientVfx = new();

        // Carcereiro: puxão + stun
        LineRenderer heroHookPullChain;
        GameObject heroStunRingGo;

        // Rei Esqueleto: vórtice + feixes de conjuração
        GameObject skeletonConjureVortexGo;
        readonly List<LineRenderer> skeletonConjureBeams = new();
        readonly List<GameObject> skeletonPileColumns = new();

        // Bruxa do Lodo: feixe de cura
        LineRenderer witchHealBeam;
        GameObject witchHealAura;
        float witchHealBeamActive;

        // Sapo Rei: alerta de exposição no flood
        GameObject toadExposeRingGo;
        float toadSplashClock;

        // Faraó Serpente: vórtice da tempestade
        GameObject pharaohStormVortexGo;

        // Rainha Glacial: marcas de gelo no herói + gaiola de gelo + nevasca
        GameObject heroFrostMarksGo;
        readonly Transform[] heroFrostCrystals = new Transform[3];
        GameObject heroFrostRingGo;
        GameObject heroFreezeCageGo;
        float heroFrostMeltSteamClock;
        GameObject iceBlizzardStormGo;

        // Sentinela de Ferro: emissores de fumaça/brasas e aura incandescente
        sealed class SentinelVfxBundle
        {
            public GameObject root;
            public ParticleSystem smokePs;
            public ParticleSystem embersPs;
            public GameObject auraGo;
        }
        readonly Dictionary<Opponent, SentinelVfxBundle> sentinelVfx = new();

        // Ferreiro Infernal: preparo do martelo + correntes prendendo o herói
        GameObject blacksmithPrepGo;
        Transform blacksmithPrepRing;
        GameObject heroInfernalChainsGo;
        readonly List<LineRenderer> heroChainAnchors = new();
        float heroChainsFrenzyPulseClock;

        void ResetBossReworkVfx()
        {
            bossTransientVfx.Clear();
            heroHookPullChain = null;
            heroStunRingGo = null;
            skeletonConjureVortexGo = null;
            skeletonConjureBeams.Clear();
            skeletonPileColumns.Clear();
            witchHealBeam = null;
            witchHealAura = null;
            witchHealBeamActive = 0f;
            toadExposeRingGo = null;
            toadSplashClock = 0f;
            pharaohStormVortexGo = null;
            heroFrostMarksGo = null;
            heroFrostRingGo = null;
            heroFreezeCageGo = null;
            for (int i = 0; i < 3; i++) heroFrostCrystals[i] = null;
            heroFrostMeltSteamClock = 0f;
            iceBlizzardStormGo = null;
            sentinelVfx.Clear();
            blacksmithPrepGo = null;
            blacksmithPrepRing = null;
            heroInfernalChainsGo = null;
            heroChainAnchors.Clear();
            heroChainsFrenzyPulseClock = 0f;
        }

        void UpdateBossReworkVfx(float dt)
        {
            if (!world) return;
            UpdateBossTransients(dt);
            UpdateCarcereiroPullAndStunVfx(dt);
            UpdateSkeletonConjureVisuals(dt);
            UpdateWitchHealTetherVisual(dt);
            UpdatePharaohStormVisual(dt);
            UpdateHeroFrostMarksVisual(dt);
            UpdateIceBlizzardVisual(dt);
            UpdateHeroInfernalChainsVisual(dt);
            UpdateBraziersFlameVisual(dt);
        }

        void UpdateBossTransients(float dt)
        {
            for (int i = bossTransientVfx.Count - 1; i >= 0; i--)
            {
                var v = bossTransientVfx[i];
                if (!v.go || !v.tr) { bossTransientVfx.RemoveAt(i); continue; }
                v.elapsed += dt;
                float u = Mathf.Clamp01(v.elapsed / Mathf.Max(0.01f, v.duration));

                if (v.isSpikeErupt)
                {
                    float y;
                    if (u < 0.14f)
                    {
                        float p = u / 0.14f;
                        y = Mathf.Lerp(v.startY, v.peakY, 1f - Mathf.Pow(1f - p, 3f));
                    }
                    else if (u < 0.72f)
                    {
                        y = v.peakY;
                    }
                    else
                    {
                        float r = (u - 0.72f) / 0.28f;
                        y = Mathf.Lerp(v.peakY, v.startY, r * r);
                    }
                    var lp = v.tr.localPosition;
                    v.tr.localPosition = new Vector3(lp.x, y, lp.z);
                }
                else
                {
                    if (v.startScale != v.endScale)
                    {
                        float ease = 1f - Mathf.Pow(1f - u, 2.2f);
                        v.tr.localScale = Vector3.Lerp(v.startScale, v.endScale, ease);
                    }
                    if (Mathf.Abs(v.rotSpeedY) > 0.01f)
                        v.tr.Rotate(0f, v.rotSpeedY * dt, 0f, Space.Self);
                    if (v.velocity.sqrMagnitude > 0.0001f || Mathf.Abs(v.gravity) > 0.001f)
                    {
                        v.velocity.y -= v.gravity * dt;
                        v.tr.position += v.velocity * dt;
                    }
                }

                if (v.fadeRenderers != null && v.fadeRenderers.Count > 0)
                {
                    float fade = u < 0.2f ? (u / 0.2f) : Mathf.Clamp01(1f - (u - 0.2f) / 0.8f);
                    var mpb = new MaterialPropertyBlock();
                    Color c = new Color(v.baseColor.r, v.baseColor.g, v.baseColor.b, v.baseColor.a * fade);
                    for (int r = 0; r < v.fadeRenderers.Count; r++)
                    {
                        if (!v.fadeRenderers[r]) continue;
                        v.fadeRenderers[r].GetPropertyBlock(mpb);
                        mpb.SetColor("_BaseColor", c);
                        v.fadeRenderers[r].SetPropertyBlock(mpb);
                    }
                }

                if (v.elapsed >= v.duration)
                {
                    Destroy(v.go);
                    bossTransientVfx.RemoveAt(i);
                }
            }
        }

        // =========================================================================
        // 1. CARCEREIRO: GANCHO LINEAR RÁPIDO + CORRENTE + TELEGRAPH + STUN
        // =========================================================================
        void VfxBossHookTelegraph(Opponent foe, Vector3 origin, Vector3 dir)
        {
            if (!world) return;
            Vector3 handPos = origin + Vector3.up * 1.05f + dir.normalized * 0.55f;
            // Clarão de aviso metálico-âmbar na origem (concentração antes do disparo)
            var flash = OneShotFx("VFX_GanchoAvisoFlash", handPos, true, VfxPackTex("star_08"), 0.48f);
            if (flash)
            {
                var m = flash.main;
                m.startLifetime = 0.42f; m.startSpeed = 0f;
                m.startSize = 1.65f;
                m.startColor = new Color(1.6f, 1.05f, 0.35f, 1f);
                var sz = flash.sizeOverLifetime; sz.enabled = true;
                sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.75f, 1.15f), new Keyframe(1f, 0.1f)));
                flash.Emit(1);
            }
            // Faíscas convergindo/faiscando ao longo da mira
            var sparks = OneShotFx("VFX_GanchoAvisoFaiscas", handPos, true, PocketVfxTex.Streak(), 0.50f);
            if (sparks)
            {
                var m = sparks.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.38f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.2f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.55f), new Color(1f, 0.55f, 0.15f));
                var r = sparks.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 2.6f;
                for (int i = 0; i < 12; i++)
                {
                    Vector3 offset = dir.normalized * Random.Range(0.2f, 3.8f) + Random.insideUnitSphere * 0.25f;
                    sparks.Emit(new ParticleSystem.EmitParams
                    {
                        position = handPos + offset,
                        velocity = dir.normalized * Random.Range(2f, 5f) + Vector3.up * Random.Range(0.3f, 1.5f)
                    }, 1);
                }
            }
        }

        GameObject BuildCarcereiroHookVisual(Vector3 origin, Vector3 dir, out LineRenderer chainLr)
        {
            var root = new GameObject("GanchoCarcereiro");
            root.transform.SetParent(world, false);
            Vector3 startPos = origin + Vector3.up * 0.95f;
            root.transform.position = startPos;
            root.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            // Ponta de gancho metálica estilizada + núcleo de brilho âmbar para leitura imediata
            var steelMat = BossMetalMat("HookSteel", Ink("CFD8E3"), 0.88f, 0.72f, new Color(0.28f, 0.32f, 0.42f));
            MakeMeshNode("PontaGancho", root.transform, HookBladeMesh(), steelMat, Vector3.zero, Vector3.one * 1.15f);

            var glintMat = BossProcMat("HookGlint", Ink("FFAA33"), Ink("FFE699"), Color.white * 1.8f,
                4.2f, 3.0f, 1.8f, 0.22f, 0.9f, new Vector2(0f, -2.0f), 0.01f, 0, true);
            MakeMeshNode("BrilhoGancho", root.transform, OpenFunnelMesh(), glintMat,
                new Vector3(0f, 0f, 0.55f), new Vector3(0.34f, 0.95f, 0.34f), Quaternion.Euler(-90f, 0f, 0f));

            // Corrente metálica tensionada via LineRenderer com elos procedurais
            var chainMat = BossLineMat("CarcereiroChain", BossChainTexture(), new Color(1.25f, 1.28f, 1.38f, 1f), false);
            chainLr = MakeBossLine("CorrenteGancho", root.transform, chainMat, 0.26f, 0.26f, 2);
            chainLr.SetPosition(0, startPos);
            chainLr.SetPosition(1, startPos + dir.normalized * 0.25f);

            // Faíscas em rastro cortante
            var trail = PocketFx.Make("FaiscasGancho", root.transform, startPos, true, PocketVfxTex.Streak());
            trail.transform.localPosition = Vector3.zero;
            var tm = trail.main;
            tm.startLifetime = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            tm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.5f);
            tm.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            tm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.58f), new Color(1f, 0.56f, 0.16f));
            tm.maxParticles = 24;
            var em = trail.emission; em.rateOverTime = 55f;
            var tr = trail.GetComponent<ParticleSystemRenderer>();
            tr.renderMode = ParticleSystemRenderMode.Stretch; tr.lengthScale = 2.8f;
            trail.Play();

            return root;
        }

        void UpdateCarcereiroHookLine(LineRenderer chainLr, Vector3 origin, Vector3 tipPos)
        {
            if (!chainLr) return;
            chainLr.SetPosition(0, origin);
            chainLr.SetPosition(1, tipPos);
            float dist = Vector3.Distance(origin, tipPos);
            if (chainLr.sharedMaterial)
                chainLr.sharedMaterial.mainTextureScale = new Vector2(Mathf.Max(1f, dist * 1.35f), 1f);
        }

        void UpdateCarcereiroPullAndStunVfx(float dt)
        {
            // Corrente viva puxando o herói até o Carcereiro
            bool pulling = heroHookPullTime > 0f && heroHookPuller != null && heroHookPuller.hp > 0 && heroHookPuller.body && hero;
            if (pulling)
            {
                if (!heroHookPullChain)
                {
                    var chainMat = BossLineMat("CarcereiroPullChain", BossChainTexture(), new Color(1.5f, 1.15f, 0.65f, 1f), false);
                    heroHookPullChain = MakeBossLine("VFX_CorrentePuxao", world, chainMat, 0.28f, 0.28f, 2);
                }
                heroHookPullChain.gameObject.SetActive(true);
                Vector3 a = heroHookPuller.body.position + Vector3.up * 1.05f;
                Vector3 b = hero.position + Vector3.up * 0.95f;
                UpdateCarcereiroHookLine(heroHookPullChain, a, b);
                if (Random.value < dt * 28f)
                    VfxRadialSparks(b, Ink("FFE680"), Ink("FF7722"), 3);
            }
            else if (heroHookPullChain && heroHookPullChain.gameObject.activeSelf)
            {
                heroHookPullChain.gameObject.SetActive(false);
            }

            // Anel giratório de atordoamento acima da cabeça do herói (sincronizado com heroStun)
            if (hero && heroStun > 0.02f)
            {
                if (!heroStunRingGo)
                {
                    heroStunRingGo = new GameObject("VFX_HeroStunOrbit");
                    heroStunRingGo.transform.SetParent(world, false);
                    var starMat = BossLineMat("HeroStunStar", VfxPackTex("star_06"), new Color(1.8f, 1.55f, 0.35f, 1f), true);
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120f * Mathf.Deg2Rad;
                        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        q.name = "EstrelaStun_" + i;
                        Destroy(q.GetComponent<Collider>());
                        q.transform.SetParent(heroStunRingGo.transform, false);
                        q.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.55f, 0f, Mathf.Sin(a) * 0.55f);
                        q.transform.localScale = Vector3.one * 0.42f;
                        var r = q.GetComponent<Renderer>();
                        r.sharedMaterial = starMat;
                        r.shadowCastingMode = ShadowCastingMode.Off;
                    }
                }
                heroStunRingGo.SetActive(true);
                heroStunRingGo.transform.position = hero.position + Vector3.up * 2.15f;
                heroStunRingGo.transform.Rotate(0f, 340f * dt, 0f, Space.World);
                if (view)
                {
                    for (int i = 0; i < heroStunRingGo.transform.childCount; i++)
                        heroStunRingGo.transform.GetChild(i).rotation = view.transform.rotation;
                }
            }
            else if (heroStunRingGo && heroStunRingGo.activeSelf)
            {
                heroStunRingGo.SetActive(false);
            }
        }

        // =========================================================================
        // 2. REI ESQUELETO: PILHA DE OSSOS + AURA NECROMÂNTICA + CONJURAÇÃO (2,6s)
        // =========================================================================
        GameObject BuildBonePileVisual(Vector3 deathPos)
        {
            var pileGo = new GameObject("PilhaDeOssos");
            pileGo.transform.SetParent(world, false);
            pileGo.transform.position = deathPos;

            // Ossos estilizados + crânio + costelas (silhueta orgânica de ossada)
            var boneMat = BossMetalMat("BonePileMat", Ink("E6DFCE"), 0.08f, 0.25f, new Color(0.06f, 0.16f, 0.07f));
            var skull = Primitive(PrimitiveType.Sphere, "Cranio", deathPos + new Vector3(0.05f, 0.26f, 0.06f), new Vector3(0.42f, 0.36f, 0.46f), Ink("EFE8D8"), pileGo.transform);
            skull.GetComponent<Renderer>().sharedMaterial = boneMat;
            for (int i = 0; i < 4; i++)
            {
                float ang = i * 48f + 15f;
                var b = Primitive(PrimitiveType.Capsule, "Osso_" + i,
                    deathPos + new Vector3(Mathf.Cos(ang * Mathf.Deg2Rad) * 0.28f, 0.14f + (i % 2) * 0.06f, Mathf.Sin(ang * Mathf.Deg2Rad) * 0.28f),
                    new Vector3(0.13f, 0.36f, 0.13f), Ink("DDD6C5"), pileGo.transform);
                b.transform.rotation = Quaternion.Euler(78f, ang, 18f);
                b.GetComponent<Renderer>().sharedMaterial = boneMat;
            }

            // Disco escuro de contraste + anel necromântico verde-esmeralda (sem estrela — reservada a Solo Sagrado!)
            MakeGroundQuad("ContrasteOssos", pileGo.transform, deathPos + Vector3.up * 0.03f,
                1.75f, 1.75f, PocketFx.SoftDot(), new Color(0.02f, 0.09f, 0.04f, 0.62f), false);
            MakeGroundQuad("AnelNecro", pileGo.transform, deathPos + Vector3.up * 0.05f,
                1.65f, 1.65f, PocketVfxTex.Ring(), new Color(0.35f, 1.45f, 0.55f, 0.72f), true);

            // Aura cônica verde-esmeralda pulsante em shader procedural
            var auraMat = BossProcMat("BonePileAura", new Color(0.14f, 0.85f, 0.36f, 1f), new Color(0.45f, 1.65f, 0.68f, 1f),
                new Color(0.85f, 2.0f, 1.0f, 1f), 1.45f, 3.2f, 2.1f, 0.30f, 0.65f, new Vector2(0.15f, -0.95f), 0.03f, 0, true);
            MakeMeshNode("AuraNecromantica", pileGo.transform, OpenFunnelMesh(), auraMat,
                new Vector3(0f, 0.05f, 0f), new Vector3(0.75f, 0.95f, 0.75f));

            // Partículas sutis esmeraldas subindo da pilha
            var ps = PocketFx.Make("VFX_AlmasOssos", pileGo.transform, deathPos + Vector3.up * 0.18f, true, PocketFx.Spark());
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 1f, 0.48f), new Color(0.8f, 1f, 0.75f));
            m.gravityModifier = -0.18f;
            m.maxParticles = 8;
            var em = ps.emission; em.rateOverTime = 4.5f;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.55f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = PocketFx.Fade(Color.white, 0.9f, 0.15f, 0.6f);
            ps.Play();

            return pileGo;
        }

        void UpdateSkeletonConjureVisuals(float dt)
        {
            bool active = skeletonSummoner != null && skeletonSummoner.hp > 0 && skeletonSummoner.body && skeletonConjureTimer > 0f;
            if (!active)
            {
                if (skeletonConjureVortexGo) { Destroy(skeletonConjureVortexGo); skeletonConjureVortexGo = null; }
                if (skeletonConjureBeams.Count > 0)
                {
                    foreach (var lr in skeletonConjureBeams) if (lr) Destroy(lr.gameObject);
                    skeletonConjureBeams.Clear();
                }
                if (skeletonPileColumns.Count > 0)
                {
                    foreach (var c in skeletonPileColumns) if (c) Destroy(c);
                    skeletonPileColumns.Clear();
                }
                return;
            }

            float progress = Mathf.Clamp01(1f - skeletonConjureTimer / 2.6f);
            Vector3 bossPos = skeletonSummoner.body.position;

            // Vórtice necromântico ao redor do Rei Esqueleto
            if (!skeletonConjureVortexGo)
            {
                skeletonConjureVortexGo = new GameObject("VFX_VorticeReiEsqueleto");
                skeletonConjureVortexGo.transform.SetParent(world, false);
                var vMat = BossProcMat("NecroVortex", new Color(0.12f, 0.85f, 0.34f, 1f), new Color(0.50f, 1.95f, 0.72f, 1f),
                    new Color(1.1f, 2.2f, 1.2f, 1f), 2.8f, 3.6f, 1.9f, 0.25f, 0.82f, new Vector2(0.45f, -1.4f), 0.05f, 2, true);
                MakeMeshNode("FunilExterno", skeletonConjureVortexGo.transform, OpenFunnelMesh(), vMat, Vector3.up * 0.08f, new Vector3(2.2f, 3.2f, 2.2f));
                MakeMeshNode("FunilInterno", skeletonConjureVortexGo.transform, OpenFunnelMesh(), vMat, Vector3.up * 0.12f, new Vector3(1.25f, 3.8f, 1.25f));
                MakeGroundQuad("AnelConjuracao", skeletonConjureVortexGo.transform, Vector3.up * 0.06f, 4.6f, 4.6f,
                    VfxPackTex("circle_03"), new Color(0.32f, 1.6f, 0.55f, 0.85f), true);
            }
            skeletonConjureVortexGo.transform.position = bossPos;
            skeletonConjureVortexGo.transform.Rotate(0f, (160f + progress * 260f) * dt, 0f, Space.World);
            float pulse = 1f + Mathf.Sin(time * (10f + progress * 14f)) * 0.09f;
            skeletonConjureVortexGo.transform.localScale = new Vector3(pulse, 0.85f + progress * 0.45f, pulse);

            // Feixes ligando o Rei Esqueleto a cada Pilha de Ossos + colunas subindo nas pilhas
            int count = skeletonBonePiles.Count;
            var beamMat = BossLineMat("NecroConjureBeam", BossBeamTexture(), new Color(0.48f, 1.85f, 0.68f, 0.96f), true);
            beamMat.mainTextureOffset = new Vector2(-time * (2.6f + progress * 3.0f), 0f);

            while (skeletonConjureBeams.Count < count)
                skeletonConjureBeams.Add(MakeBossLine("FeixeNecro_" + skeletonConjureBeams.Count, world, beamMat, 0.24f, 0.36f, 8));
            while (skeletonConjureBeams.Count > count)
            {
                var last = skeletonConjureBeams[^1];
                if (last) Destroy(last.gameObject);
                skeletonConjureBeams.RemoveAt(skeletonConjureBeams.Count - 1);
            }

            var colMat = BossProcMat("PileReviveCol", new Color(0.18f, 0.92f, 0.38f, 1f), new Color(0.55f, 1.95f, 0.78f, 1f),
                new Color(1.2f, 2.3f, 1.3f, 1f), 3.4f, 3.0f, 1.7f, 0.22f, 0.86f, new Vector2(0.25f, -1.8f), 0.04f, 2, true);
            while (skeletonPileColumns.Count < count)
            {
                var c = new GameObject("VorticePilha_" + skeletonPileColumns.Count);
                c.transform.SetParent(world, false);
                MakeMeshNode("Coluna", c.transform, OpenFunnelMesh(), colMat, Vector3.zero, new Vector3(0.9f, 2.5f, 0.9f));
                skeletonPileColumns.Add(c);
            }
            while (skeletonPileColumns.Count > count)
            {
                var last = skeletonPileColumns[^1];
                if (last) Destroy(last);
                skeletonPileColumns.RemoveAt(skeletonPileColumns.Count - 1);
            }

            Vector3 from = bossPos + Vector3.up * 1.65f;
            for (int i = 0; i < count; i++)
            {
                var bp = skeletonBonePiles[i];
                var lr = skeletonConjureBeams[i];
                Vector3 to = bp.pos + Vector3.up * 0.35f;
                if (lr)
                {
                    float w = Mathf.Lerp(0.16f, 0.34f, progress);
                    lr.startWidth = w * 0.75f;
                    lr.endWidth = w;
                    for (int s = 0; s < 8; s++)
                    {
                        float t = s / 7f;
                        Vector3 pt = Vector3.Lerp(from, to, t);
                        float arch = Mathf.Sin(t * Mathf.PI) * (0.9f + progress * 0.6f);
                        float sway = Mathf.Sin(time * 9f + t * 7f + i * 1.7f) * 0.22f * Mathf.Sin(t * Mathf.PI);
                        Vector3 side = Vector3.Cross(Vector3.up, (to - from).normalized);
                        lr.SetPosition(s, pt + Vector3.up * arch + side * sway);
                    }
                }
                var colGo = skeletonPileColumns[i];
                if (colGo)
                {
                    colGo.transform.position = bp.pos + Vector3.up * 0.05f;
                    colGo.transform.Rotate(0f, (210f + progress * 240f) * dt, 0f, Space.World);
                    float sc = 0.75f + progress * 0.65f;
                    colGo.transform.localScale = new Vector3(sc, 0.55f + progress * 1.25f, sc);
                }
            }
        }

        void VfxBonePileReviveBurst(Vector3 pos)
        {
            if (!world) return;
            VfxSpecialBurst(pos + Vector3.up * 0.5f, Ink("7CFF88"), Ink("1B7A2E"), 2.1f);
            // Coluna ascendente breve no nascimento do esqueleto
            var go = new GameObject("VFX_RevivePilar");
            go.transform.SetParent(world, false);
            go.transform.position = pos + Vector3.up * 0.05f;
            var mat = BossProcMat("ReviveBurstCol", new Color(0.25f, 1.0f, 0.45f, 1f), new Color(0.7f, 2.1f, 0.9f, 1f),
                Color.white * 2.1f, 4.0f, 2.8f, 1.6f, 0.25f, 0.92f, new Vector2(0f, -2.5f), 0.03f, 0, true);
            MakeMeshNode("Pilar", go.transform, OpenFunnelMesh(), mat, Vector3.zero, Vector3.one);
            bossTransientVfx.Add(new BossTransientVfx
            {
                go = go,
                tr = go.transform,
                duration = 0.48f,
                startScale = new Vector3(0.65f, 0.4f, 0.65f),
                endScale = new Vector3(1.45f, 3.2f, 1.45f),
                rotSpeedY = 240f
            });
        }

        // =========================================================================
        // 3. BRUXA DO LODO (POÇAS DE CURA) & SAPO REI (FLOOD)
        // =========================================================================
        GameObject BuildWitchPuddleVisual(Vector3 pos, float radius)
        {
            var go = new GameObject("PocaBruxa");
            go.transform.SetParent(world, false);
            go.transform.position = pos;

            float dia = radius * 2.0f;
            // Contraste escuro no chão para destacar o verde tóxico em qualquer piso
            MakeGroundQuad("ContrastePocaBruxa", go.transform, pos + Vector3.up * 0.025f,
                dia * 1.12f, dia * 1.12f, PocketFx.SoftDot(), new Color(0.03f, 0.12f, 0.04f, 0.68f), false);

            // Superfície borbulhante procedural (Mode = 1)
            var puddleMat = BossProcMat("WitchPuddle", new Color(0.14f, 0.68f, 0.22f, 1f), new Color(0.55f, 1.65f, 0.32f, 1f),
                new Color(0.85f, 1.95f, 0.48f, 1f), 1.55f, 3.4f, 1.4f, 0.15f, 0.88f, new Vector2(0.2f, 0.2f), 0f, 1, false);
            MakeMeshNode("SuperficieToxica", go.transform, GroundDiscMesh(), puddleMat,
                new Vector3(0f, 0.055f, 0f), new Vector3(dia, 1f, dia));

            // Bolhas tóxicas subindo e estourando
            var bubbles = PocketFx.Make("VFX_BolhasBruxa", go.transform, pos + Vector3.up * 0.10f, true, PocketFx.SoftDot());
            var bm = bubbles.main;
            bm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
            bm.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
            bm.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
            bm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 1.0f, 0.32f, 0.95f), new Color(0.88f, 1.0f, 0.38f, 0.9f));
            bm.gravityModifier = -0.22f;
            bm.maxParticles = 18;
            var bem = bubbles.emission; bem.rateOverTime = 14f;
            var bsh = bubbles.shape; bsh.enabled = true; bsh.shapeType = ParticleSystemShapeType.Circle; bsh.radius = radius * 0.82f;
            bsh.rotation = new Vector3(-90f, 0f, 0f);
            var bsz = bubbles.sizeOverLifetime; bsz.enabled = true;
            bsz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.25f), new Keyframe(0.75f, 1.05f), new Keyframe(1f, 0f)));
            var bcol = bubbles.colorOverLifetime; bcol.enabled = true;
            bcol.color = PocketFx.Fade(Color.white, 0.95f, 0.12f, 0.72f);
            bubbles.Play();

            // Vapor tóxico leve
            var vapor = PocketFx.Make("VFX_VaporBruxa", go.transform, pos + Vector3.up * 0.15f, false, PocketVfxTex.SmokePuff());
            var vm = vapor.main;
            vm.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.5f);
            vm.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.65f);
            vm.startSize = new ParticleSystem.MinMaxCurve(0.48f, 0.88f);
            vm.startColor = new Color(0.24f, 0.72f, 0.26f, 0.28f);
            vm.maxParticles = 8;
            var vem = vapor.emission; vem.rateOverTime = 4.5f;
            var vsh = vapor.shape; vsh.enabled = true; vsh.shapeType = ParticleSystemShapeType.Circle; vsh.radius = radius * 0.7f;
            vsh.rotation = new Vector3(-90f, 0f, 0f);
            var vcol = vapor.colorOverLifetime; vcol.enabled = true;
            vcol.color = PocketFx.Fade(Color.white, 0.85f, 0.2f, 0.6f);
            vapor.Play();

            return go;
        }

        void NotifyWitchHealingInPuddle(Opponent witch, Vector3 puddlePos)
        {
            if (!world || witch == null || !witch.body) return;
            witchHealBeamActive = 0.22f;
            Vector3 wp = puddlePos + Vector3.up * 0.14f;
            Vector3 bp = witch.body.position + Vector3.up * 1.1f;

            if (!witchHealBeam)
            {
                var mat = BossLineMat("WitchHealBeam", BossBeamTexture(), new Color(0.42f, 1.95f, 0.52f, 0.96f), true);
                witchHealBeam = MakeBossLine("VFX_FeixeCuraBruxa", world, mat, 0.34f, 0.22f, 7);
            }
            witchHealBeam.gameObject.SetActive(true);
            if (witchHealBeam.sharedMaterial)
                witchHealBeam.sharedMaterial.mainTextureOffset = new Vector2(-time * 3.4f, 0f);
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                Vector3 pt = Vector3.Lerp(wp, bp, t);
                float spiral = Mathf.Sin(t * Mathf.PI) * 0.34f;
                float a = time * 7.5f + t * 6.0f;
                witchHealBeam.SetPosition(i, pt + new Vector3(Mathf.Cos(a) * spiral, Mathf.Sin(t * Mathf.PI) * 0.35f, Mathf.Sin(a) * spiral));
            }

            if (!witchHealAura)
            {
                witchHealAura = new GameObject("VFX_AuraCuraBruxa");
                witchHealAura.transform.SetParent(world, false);
                var aMat = BossProcMat("WitchHealAura", new Color(0.22f, 0.95f, 0.36f, 1f), new Color(0.62f, 2.0f, 0.72f, 1f),
                    Color.white * 1.8f, 2.6f, 3.0f, 2.0f, 0.28f, 0.72f, new Vector2(0.2f, -1.5f), 0.03f, 0, true);
                MakeMeshNode("CascaCura", witchHealAura.transform, OpenFunnelMesh(), aMat, Vector3.up * 0.1f, new Vector3(1.15f, 1.9f, 1.15f));
            }
            witchHealAura.SetActive(true);
            witchHealAura.transform.position = witch.body.position;
            witchHealAura.transform.Rotate(0f, 180f * Time.deltaTime, 0f, Space.World);
        }

        void UpdateWitchHealTetherVisual(float dt)
        {
            if (witchHealBeamActive > 0f)
            {
                witchHealBeamActive -= dt;
                if (witchHealBeamActive <= 0f)
                {
                    if (witchHealBeam) witchHealBeam.gameObject.SetActive(false);
                    if (witchHealAura) witchHealAura.SetActive(false);
                }
            }
        }

        GameObject BuildToadFloodVisual(Vector3 pos, float radius)
        {
            var go = new GameObject("PocaFloodSapo");
            go.transform.SetParent(world, false);
            go.transform.position = pos;

            float dia = radius * 2.0f;
            // Contraste escuro aquático
            MakeGroundQuad("ContrasteFlood", go.transform, pos + Vector3.up * 0.025f,
                dia * 1.10f, dia * 1.10f, PocketFx.SoftDot(), new Color(0.03f, 0.10f, 0.11f, 0.65f), false);

            // Água turva pantanosa procedural (paleta verde-azulada mais escura e ondulada, distinta da Bruxa!)
            var waterMat = BossProcMat("ToadFloodWater", new Color(0.10f, 0.36f, 0.34f, 1f), new Color(0.32f, 0.76f, 0.68f, 1f),
                new Color(0.68f, 0.96f, 0.88f, 1f), 1.05f, 2.8f, 1.3f, 0.12f, 0.86f, new Vector2(0.12f, -0.15f), 0f, 1, false);
            MakeMeshNode("AguaTurva", go.transform, GroundDiscMesh(), waterMat,
                new Vector3(0f, 0.055f, 0f), new Vector3(dia, 1f, dia));

            // Respingos e bolhas de água turva
            var splash = PocketFx.Make("VFX_BolhasFlood", go.transform, pos + Vector3.up * 0.08f, false, PocketFx.SoftDot());
            var sm = splash.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.75f, 1.95f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.56f, 0.88f, 0.78f, 0.85f), new Color(0.24f, 0.56f, 0.50f, 0.75f));
            sm.gravityModifier = 0.85f;
            sm.maxParticles = 14;
            var sem = splash.emission; sem.rateOverTime = 9f;
            var ssh = splash.shape; ssh.enabled = true; ssh.shapeType = ParticleSystemShapeType.Circle; ssh.radius = radius * 0.8f;
            ssh.rotation = new Vector3(-90f, 0f, 0f);
            var scol = splash.colorOverLifetime; scol.enabled = true;
            scol.color = PocketFx.Fade(Color.white, 0.85f, 0.08f, 0.65f);
            splash.Play();

            return go;
        }

        void UpdateToadFloodExposeVisual(bool heroInFlood, float expose, float dt)
        {
            if (!world || !hero) return;
            if (heroInFlood)
            {
                toadSplashClock -= dt;
                if (toadSplashClock <= 0f)
                {
                    toadSplashClock = Mathf.Lerp(0.36f, 0.14f, Mathf.Clamp01(expose / 2.0f));
                    VfxWaterSplash(hero.position, big: expose > 1.35f);
                }
                if (!toadExposeRingGo)
                {
                    toadExposeRingGo = MakeGroundQuad("VFX_AlertaFlood", world, hero.position + Vector3.up * 0.08f,
                        2.1f, 2.1f, PocketVfxTex.Ring(), new Color(0.45f, 1.25f, 0.95f, 0.85f), true);
                }
                toadExposeRingGo.SetActive(true);
                toadExposeRingGo.transform.position = hero.position + Vector3.up * 0.08f;
                float u = Mathf.Clamp01(expose / 2.0f);
                float sz = Mathf.Lerp(1.1f, 2.5f, u) * (1f + Mathf.Sin(time * 16f) * 0.06f);
                toadExposeRingGo.transform.localScale = new Vector3(sz, sz, 1f);
            }
            else if (toadExposeRingGo && toadExposeRingGo.activeSelf)
            {
                toadExposeRingGo.SetActive(false);
            }
        }

        // =========================================================================
        // 4. ESCORPIÃO REI (MERGULHO NA AREIA) & FARAÓ SERPENTE (TEMPESTADE + PILARES)
        // =========================================================================
        GameObject BuildScorpionBurrowVisual(Vector3 pos)
        {
            var col = new GameObject("ColunaAreiaEscorpiao");
            col.transform.SetParent(world, false);
            col.transform.position = pos;

            // Sombra/cratera escura de contato no solo
            MakeGroundQuad("ContrasteAreia", col.transform, pos + Vector3.up * 0.04f,
                2.5f, 2.5f, PocketFx.SoftDot(), new Color(0.28f, 0.18f, 0.06f, 0.72f), false);

            // Funil interno denso + vórtice espiralado externo em shader procedural (Mode = 2)
            var innerMat = BossProcMat("ScorpionSandInner", Ink("C6934B"), Ink("E9C37B"), Ink("FFF0C2"),
                2.6f, 3.2f, 1.5f, 0.18f, 0.92f, new Vector2(0.8f, -1.2f), 0.06f, 2, false);
            var outerMat = BossProcMat("ScorpionSandOuter", Ink("D9AA5C"), Ink("FFE099"), Ink("FFF5D6"),
                3.6f, 4.0f, 1.8f, 0.34f, 0.72f, new Vector2(1.2f, -1.8f), 0.08f, 2, true);

            MakeMeshNode("VorticeInterno", col.transform, OpenFunnelMesh(), innerMat, Vector3.up * 0.05f, new Vector3(1.15f, 2.15f, 1.15f));
            MakeMeshNode("VorticeExterno", col.transform, OpenFunnelMesh(), outerMat, Vector3.up * 0.08f, new Vector3(1.65f, 2.55f, 1.65f));

            // Partículas de areia e detritos voando em rastro pelo mundo
            var sand = PocketFx.Make("VFX_RastroAreiaEscorpiao", col.transform, pos + Vector3.up * 0.25f, false, VfxPackTex("dirt_02"));
            var sm = sand.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.72f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 4.2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.26f, 0.62f);
            sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.92f, 0.76f, 0.45f, 0.88f), new Color(0.72f, 0.52f, 0.24f, 0.78f));
            sm.gravityModifier = 0.45f;
            sm.maxParticles = 34;
            var sem = sand.emission; sem.rateOverTime = 42f;
            var ssh = sand.shape; ssh.enabled = true; ssh.shapeType = ParticleSystemShapeType.Cone; ssh.angle = 32f; ssh.radius = 0.75f;
            ssh.rotation = new Vector3(-90f, 0f, 0f);
            var scol = sand.colorOverLifetime; scol.enabled = true;
            scol.color = PocketFx.Fade(Color.white, 0.9f, 0.08f, 0.55f);
            var ssz = sand.sizeOverLifetime; ssz.enabled = true;
            ssz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.45f)));
            sand.Play();

            VfxDustBurst(pos, new Color(0.88f, 0.72f, 0.42f, 0.82f), 1.4f, 12);
            return col;
        }

        void UpdateScorpionBurrowVisual(GameObject columnGo, Vector3 pos, Vector3 dir, float dt)
        {
            if (!columnGo) return;
            columnGo.transform.position = pos;
            var inner = columnGo.transform.Find("VorticeInterno");
            var outer = columnGo.transform.Find("VorticeExterno");
            if (inner) inner.Rotate(0f, 480f * dt, 0f, Space.Self);
            if (outer) outer.Rotate(0f, -340f * dt, 0f, Space.Self);
            if (dir.sqrMagnitude > 0.01f)
            {
                // Inclina levemente o redemoinho para frente na direção da corrida
                Quaternion lean = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(10f, 0f, 0f);
                if (outer) outer.rotation = Quaternion.Slerp(outer.rotation, lean, dt * 8f);
            }
        }

        void UpdatePharaohStormVisual(float dt)
        {
            bool active = pharaohStormTime > 0f && pharaohChanneler != null && pharaohChanneler.hp > 0 && pharaohChanneler.body;
            if (!active)
            {
                if (pharaohStormVortexGo) { Destroy(pharaohStormVortexGo); pharaohStormVortexGo = null; }
                return;
            }

            Vector3 center = pharaohChanneler.body.position;
            if (!pharaohStormVortexGo)
            {
                pharaohStormVortexGo = new GameObject("VFX_TempestadeAreiaFarao");
                pharaohStormVortexGo.transform.SetParent(world, false);

                // Camada 1: vórtice principal ao redor do Faraó
                var stormMatA = BossProcMat("PharaohStormA", Ink("C99748"), Ink("F5D085"), Ink("FFF2C8"),
                    2.4f, 3.8f, 1.8f, 0.24f, 0.78f, new Vector2(0.95f, -0.8f), 0.08f, 2, false);
                var stormMatB = BossProcMat("PharaohStormB", Ink("E5B35C"), Ink("FFE599"), Color.white * 1.6f,
                    3.2f, 4.6f, 2.2f, 0.36f, 0.58f, new Vector2(-1.1f, -1.2f), 0.10f, 2, true);
                MakeMeshNode("FunilTempestadeA", pharaohStormVortexGo.transform, OpenFunnelMesh(), stormMatA, Vector3.up * 0.08f, new Vector3(3.4f, 4.2f, 3.4f));
                MakeMeshNode("FunilTempestadeB", pharaohStormVortexGo.transform, OpenFunnelMesh(), stormMatB, Vector3.up * 0.15f, new Vector3(6.8f, 3.4f, 6.8f));

                // Aura dourada de redução de 50% de dano no Faraó
                var shieldMat = BossProcMat("PharaohShield", Ink("E0A526"), Ink("FFE98A"), Color.white * 1.8f,
                    1.8f, 3.2f, 2.6f, 0.22f, 0.65f, new Vector2(0.3f, -0.6f), 0.02f, 0, true);
                MakeMeshNode("AuraDefesaFarao", pharaohStormVortexGo.transform, OpenFunnelMesh(), shieldMat, Vector3.up * 0.2f, new Vector3(1.55f, 2.6f, 1.55f));

                // Partículas orbitais varrendo a arena inteira
                var swirl = PocketFx.Make("VFX_RedemoinhoArena", pharaohStormVortexGo.transform, center + Vector3.up * 0.6f, false, PocketVfxTex.SmokePuff());
                var m = swirl.main;
                m.simulationSpace = ParticleSystemSimulationSpace.Local;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.45f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.85f, 1.85f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.88f, 0.70f, 0.38f, 0.56f), new Color(0.72f, 0.52f, 0.24f, 0.44f));
                m.maxParticles = 44;
                var em = swirl.emission; em.rateOverTime = 36f;
                var sh = swirl.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 7.2f;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var vel = swirl.velocityOverLifetime; vel.enabled = true;
                vel.orbitalY = new ParticleSystem.MinMaxCurve(3.4f);
                vel.radial = new ParticleSystem.MinMaxCurve(-2.4f);
                var col = swirl.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 0.85f, 0.15f, 0.65f);
                swirl.Play();

                // Faiscas douradas cortando o vento
                var streaks = PocketFx.Make("VFX_FiosAreia", pharaohStormVortexGo.transform, center + Vector3.up * 1.0f, true, PocketVfxTex.Streak());
                var stm = streaks.main;
                stm.simulationSpace = ParticleSystemSimulationSpace.Local;
                stm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
                stm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
                stm.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
                stm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.88f, 0.52f, 0.85f), new Color(0.88f, 0.66f, 0.28f, 0.75f));
                stm.maxParticles = 28;
                var stem = streaks.emission; stem.rateOverTime = 32f;
                var stsh = streaks.shape; stsh.enabled = true; stsh.shapeType = ParticleSystemShapeType.Circle; stsh.radius = 6.5f;
                stsh.rotation = new Vector3(-90f, 0f, 0f);
                var stvel = streaks.velocityOverLifetime; stvel.enabled = true;
                stvel.orbitalY = new ParticleSystem.MinMaxCurve(5.2f);
                stvel.radial = new ParticleSystem.MinMaxCurve(-3.0f);
                var str = streaks.GetComponent<ParticleSystemRenderer>();
                str.renderMode = ParticleSystemRenderMode.Stretch; str.lengthScale = 3.2f;
                streaks.Play();
            }

            pharaohStormVortexGo.transform.position = center;
            var fa = pharaohStormVortexGo.transform.Find("FunilTempestadeA");
            var fb = pharaohStormVortexGo.transform.Find("FunilTempestadeB");
            if (fa) fa.Rotate(0f, 260f * dt, 0f, Space.Self);
            if (fb) fb.Rotate(0f, -195f * dt, 0f, Space.Self);
        }

        GameObject BuildPharaohPillarVisual(Transform holder, Vector3 p, int index)
        {
            var root = new GameObject("PilarFarao_" + index);
            root.transform.SetParent(holder, false);
            root.transform.position = p;

            // Base escalonada + fuste + anéis dourados + capitel trabalhado
            Primitive(PrimitiveType.Cube, "BaseInferior", p + Vector3.up * 0.16f, new Vector3(1.75f, 0.32f, 1.75f), Ink("B89252"), root.transform);
            Primitive(PrimitiveType.Cube, "BaseSuperior", p + Vector3.up * 0.42f, new Vector3(1.45f, 0.22f, 1.45f), Ink("C6A163"), root.transform);
            Primitive(PrimitiveType.Cylinder, "Coluna", p + Vector3.up * 1.72f, new Vector3(1.12f, 1.32f, 1.12f), Ink("D7B374"), root.transform);
            var goldMat = BossMetalMat("PharaohPillarGold", Ink("E5B94E"), 0.72f, 0.65f);
            var ringA = Primitive(PrimitiveType.Cylinder, "AnelOuroA", p + Vector3.up * 0.92f, new Vector3(1.22f, 0.08f, 1.22f), Ink("E5B94E"), root.transform);
            ringA.GetComponent<Renderer>().sharedMaterial = goldMat;
            var ringB = Primitive(PrimitiveType.Cylinder, "AnelOuroB", p + Vector3.up * 2.55f, new Vector3(1.22f, 0.08f, 1.22f), Ink("E5B94E"), root.transform);
            ringB.GetComponent<Renderer>().sharedMaterial = goldMat;
            Primitive(PrimitiveType.Cube, "Capitel", p + Vector3.up * 3.16f, new Vector3(1.56f, 0.38f, 1.56f), Ink("E2C282"), root.transform);

            // Camadas de rachaduras progressivas (ativadas em HP 2 e HP 1)
            var crackMat = BossMetalMat("PillarCrackDark", Ink("2E2012"), 0.05f, 0.1f);
            var crackStage1 = new GameObject("Rachaduras_Stage1");
            crackStage1.transform.SetParent(root.transform, false);
            for (int c = 0; c < 4; c++)
            {
                float a = c * 90f + 22f;
                Vector3 dir = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad));
                var cr = Primitive(PrimitiveType.Cube, "Fissura1_" + c, p + Vector3.up * (1.35f + (c % 2) * 0.55f) + dir * 0.56f,
                    new Vector3(0.11f, 0.75f, 0.11f), Ink("2E2012"), crackStage1.transform);
                cr.transform.rotation = Quaternion.Euler(14f, a, 28f * (c % 2 == 0 ? 1 : -1));
                cr.GetComponent<Renderer>().sharedMaterial = crackMat;
            }
            crackStage1.SetActive(false);

            var crackStage2 = new GameObject("Rachaduras_Stage2");
            crackStage2.transform.SetParent(root.transform, false);
            for (int c = 0; c < 6; c++)
            {
                float a = c * 60f + 10f;
                Vector3 dir = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad));
                var cr = Primitive(PrimitiveType.Cube, "Fissura2_" + c, p + Vector3.up * (1.05f + (c % 3) * 0.65f) + dir * 0.57f,
                    new Vector3(0.15f, 1.05f, 0.15f), Ink("23170B"), crackStage2.transform);
                cr.transform.rotation = Quaternion.Euler(22f, a, -34f * (c % 2 == 0 ? 1 : -1));
                cr.GetComponent<Renderer>().sharedMaterial = crackMat;
            }
            // Poeira caindo continuamente quando o pilar está prestes a ruir (HP = 1)
            var dust = PocketFx.Make("VFX_PoeiraPilarCritico", crackStage2.transform, p + Vector3.up * 2.2f, false, VfxPackTex("dirt_01"));
            var dm = dust.main;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.1f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.16f, 0.34f);
            dm.startColor = new Color(0.84f, 0.68f, 0.42f, 0.85f);
            dm.gravityModifier = 1.1f;
            dm.maxParticles = 14;
            var dem = dust.emission; dem.rateOverTime = 12f;
            var dsh = dust.shape; dsh.enabled = true; dsh.shapeType = ParticleSystemShapeType.Circle; dsh.radius = 0.65f;
            dust.Play();
            crackStage2.SetActive(false);

            return root;
        }

        void UpdatePharaohPillarDamageVisual(PharaohPillar pil)
        {
            if (pil == null || !world) return;
            if (pil.broken)
            {
                // Explosão de desmoronamento: 8 pedaços de coluna caindo + nuvem densa de areia + base de escombros
                VfxDustBurst(pil.pos + Vector3.up * 0.8f, new Color(0.84f, 0.68f, 0.42f, 0.92f), 2.4f, 18);
                VfxSpecialBurst(pil.pos + Vector3.up * 1.1f, Ink("E2C282"), Ink("7A5A2A"), 3.0f);
                for (int i = 0; i < 8; i++)
                {
                    float a = (i * 45f + Random.Range(-15f, 15f)) * Mathf.Deg2Rad;
                    var chunk = Primitive(PrimitiveType.Cube, "DestrocoPilar_" + i,
                        pil.pos + Vector3.up * Random.Range(0.8f, 2.8f),
                        new Vector3(Random.Range(0.32f, 0.62f), Random.Range(0.28f, 0.54f), Random.Range(0.32f, 0.58f)),
                        Ink(i % 2 == 0 ? "D7B374" : "B89252"), world);
                    bossTransientVfx.Add(new BossTransientVfx
                    {
                        go = chunk,
                        tr = chunk.transform,
                        duration = Random.Range(0.75f, 1.15f),
                        startScale = chunk.transform.localScale,
                        endScale = chunk.transform.localScale * 0.25f,
                        rotSpeedY = Random.Range(-320f, 320f),
                        velocity = new Vector3(Mathf.Cos(a) * Random.Range(2.4f, 5.2f), Random.Range(3.2f, 6.2f), Mathf.Sin(a) * Random.Range(2.4f, 5.2f)),
                        gravity = 14.5f
                    });
                }
                // Escombros remanescentes no chão (sem bloquear leitura)
                var rubble = new GameObject("EscombrosPilar");
                rubble.transform.SetParent(world, false);
                rubble.transform.position = pil.pos;
                Primitive(PrimitiveType.Cube, "BaseQuebrada", pil.pos + Vector3.up * 0.14f, new Vector3(1.65f, 0.28f, 1.65f), Ink("A68248"), rubble.transform);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 85f * Mathf.Deg2Rad;
                    var r = Primitive(PrimitiveType.Cube, "Pedra_" + i,
                        pil.pos + new Vector3(Mathf.Cos(a) * 0.72f, 0.16f, Mathf.Sin(a) * 0.72f),
                        new Vector3(0.45f, 0.24f, 0.38f), Ink("C6A163"), rubble.transform);
                    r.transform.rotation = Quaternion.Euler(12f, i * 50f, 18f);
                }
                return;
            }

            if (!pil.go) return;
            var s1 = pil.go.transform.Find("Rachaduras_Stage1");
            var s2 = pil.go.transform.Find("Rachaduras_Stage2");
            if (s1) s1.gameObject.SetActive(pil.hp <= 2);
            if (s2) s2.gameObject.SetActive(pil.hp <= 1);
            // Inclinação sutil de dano + lascas caindo
            pil.go.transform.localScale = new Vector3(1f, 0.80f + 0.07f * pil.hp, 1f);
            pil.go.transform.rotation = pil.hp <= 1 ? Quaternion.Euler(4.5f, 0f, -3.5f) : Quaternion.identity;
            VfxDustBurst(pil.pos + Vector3.up * 1.4f, new Color(0.84f, 0.68f, 0.42f, 0.80f), 1.2f, 10);
        }

        // =========================================================================
        // 5. YETI (BOLA DE NEVE) & RAINHA GLACIAL (BRASEIROS, MARCAS, ESPINHOS, TEMPESTADE)
        // =========================================================================
        GameObject BuildYetiSnowballVisual(Vector3 pos, float initialSize)
        {
            var root = new GameObject("BolaDeNeveYeti");
            root.transform.SetParent(world, false);
            root.transform.position = pos + Vector3.up * (initialSize * 0.45f);
            root.transform.localScale = Vector3.one * initialSize;

            var spin = new GameObject("NucleoRolante").transform;
            spin.SetParent(root.transform, false);

            // Esfera de neve + camadas de cristais de gelo facetados incrustados
            var snowMat = BossMetalMat("YetiSnowCore", Ink("E8F6FF"), 0.06f, 0.48f, new Color(0.14f, 0.24f, 0.34f));
            var core = Primitive(PrimitiveType.Sphere, "Neve", root.transform.position, Vector3.one, Ink("E8F6FF"), spin);
            core.transform.localPosition = Vector3.zero;
            core.transform.localScale = Vector3.one;
            core.GetComponent<Renderer>().sharedMaterial = snowMat;

            var iceMat = BossProcMat("YetiIceCrystal", new Color(0.32f, 0.82f, 1.0f, 1f), new Color(0.82f, 1.65f, 2.0f, 1f),
                Color.white * 1.9f, 1.2f, 3.0f, 2.0f, 0.05f, 0.92f, Vector2.zero, 0f, 3, false);
            Vector3[] spikeDirs = {
                Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back,
                new Vector3(1, 1, 1).normalized, new Vector3(-1, 1, -1).normalized, new Vector3(1, -1, -1).normalized
            };
            for (int i = 0; i < spikeDirs.Length; i++)
            {
                MakeMeshNode("CristalBola_" + i, spin, IceCrystalMesh(), iceMat,
                    spikeDirs[i] * 0.36f, new Vector3(0.45f, 0.32f, 0.45f), Quaternion.FromToRotation(Vector3.up, spikeDirs[i]));
            }

            // Rastro de neve e flocos de gelo no mundo
            var trail = PocketFx.Make("VFX_RastroNeveYeti", root.transform, pos, false, PocketVfxTex.SmokePuff());
            trail.transform.localPosition = new Vector3(0f, -0.35f, 0f);
            var tm = trail.main;
            tm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.90f);
            tm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.8f);
            tm.startSize = new ParticleSystem.MinMaxCurve(0.42f, 0.92f);
            tm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            tm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.90f, 0.97f, 1f, 0.78f), new Color(0.62f, 0.86f, 1f, 0.62f));
            tm.maxParticles = 34;
            var tem = trail.emission; tem.rateOverTime = 38f;
            var tsh = trail.shape; tsh.enabled = true; tsh.shapeType = ParticleSystemShapeType.Sphere; tsh.radius = 0.55f;
            var tcol = trail.colorOverLifetime; tcol.enabled = true;
            tcol.color = PocketFx.Fade(Color.white, 0.88f, 0.08f, 0.55f);
            var tsz = trail.sizeOverLifetime; tsz.enabled = true;
            tsz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.55f), new Keyframe(1f, 1.45f)));
            trail.Play();

            var shards = PocketFx.Make("VFX_CristaisNeveYeti", root.transform, pos, true, VfxPackTex("star_04"));
            shards.transform.localPosition = Vector3.zero;
            var shm = shards.main;
            shm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.56f);
            shm.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.5f);
            shm.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.36f);
            shm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.65f, 0.94f, 1f, 0.95f), Color.white);
            shm.gravityModifier = 0.6f;
            shm.maxParticles = 24;
            var shem = shards.emission; shem.rateOverTime = 26f;
            shards.Play();

            return root;
        }

        void UpdateYetiSnowballVisual(YetiSnowball sb, float dt)
        {
            if (sb == null || !sb.ballGo) return;
            sb.ballGo.transform.position = sb.pos + Vector3.up * (sb.size * 0.45f);
            sb.ballGo.transform.localScale = Vector3.one * sb.size;
            var spin = sb.ballGo.transform.Find("NucleoRolante");
            if (spin && sb.dir.sqrMagnitude > 0.001f)
            {
                // Rotação física sincronizada com distância percorrida / raio
                Vector3 rollAxis = Vector3.Cross(Vector3.up, sb.dir.normalized);
                float radius = Mathf.Max(0.4f, sb.size * 0.5f);
                float deg = (sb.speed * dt / radius) * Mathf.Rad2Deg;
                spin.Rotate(rollAxis, deg, Space.World);
            }
        }

        GameObject BuildIceBrazierVisual(Transform holder, Vector3 p, int index, out GameObject flameGroup, out Light flameLight)
        {
            var root = new GameObject("BraseiroGelo_" + index);
            root.transform.SetParent(holder, false);
            root.transform.position = p;

            var ironMat = BossMetalMat("BrazierIron", Ink("3A4352"), 0.72f, 0.45f);
            var ped = Primitive(PrimitiveType.Cylinder, "Pedestal", p + Vector3.up * 0.42f, new Vector3(1.12f, 0.42f, 1.12f), Ink("3E4652"), root.transform);
            ped.GetComponent<Renderer>().sharedMaterial = ironMat;
            var bowl = Primitive(PrimitiveType.Cylinder, "Bacia", p + Vector3.up * 0.90f, new Vector3(1.52f, 0.24f, 1.52f), Ink("4A3B31"), root.transform);
            bowl.GetComponent<Renderer>().sharedMaterial = ironMat;

            // Leito de brasas incandescentes
            var coalsMat = BossMetalMat("BrazierCoals", Ink("FF5A12"), 0.1f, 0.2f, new Color(2.2f, 0.65f, 0.12f));
            var coals = Primitive(PrimitiveType.Cylinder, "BrasasBase", p + Vector3.up * 1.04f, new Vector3(1.22f, 0.08f, 1.22f), Ink("FF5A12"), root.transform);
            coals.GetComponent<Renderer>().sharedMaterial = coalsMat;

            // Grupo de chama viva (ligado quando lit == true)
            flameGroup = new GameObject("ChamaViva");
            flameGroup.transform.SetParent(root.transform, false);
            flameGroup.transform.position = p + Vector3.up * 1.05f;

            var outerFlameMat = BossProcMat("BrazierFlameOuter", new Color(1.0f, 0.36f, 0.05f, 1f), new Color(1.85f, 0.78f, 0.12f, 1f),
                new Color(2.2f, 1.65f, 0.55f, 1f), 3.4f, 3.8f, 1.7f, 0.28f, 0.94f, new Vector2(0.15f, -2.1f), 0.08f, 0, true);
            var innerFlameMat = BossProcMat("BrazierFlameInner", new Color(1.2f, 0.88f, 0.22f, 1f), new Color(2.0f, 1.65f, 0.65f, 1f),
                Color.white * 2.2f, 4.2f, 3.0f, 1.4f, 0.22f, 0.96f, new Vector2(-0.1f, -2.6f), 0.05f, 0, true);
            MakeMeshNode("ChamaExterna", flameGroup.transform, OpenFunnelMesh(), outerFlameMat, Vector3.zero, new Vector3(0.75f, 1.45f, 0.75f));
            MakeMeshNode("ChamaInterna", flameGroup.transform, OpenFunnelMesh(), innerFlameMat, Vector3.up * 0.05f, new Vector3(0.42f, 1.05f, 0.42f));

            // Anel sutil de calor no chão indicando a zona de 3,6m onde Marcas de Gelo derretem
            MakeGroundQuad("ZonaCalorBraseiro", flameGroup.transform, p + Vector3.up * 0.05f,
                7.0f, 7.0f, PocketVfxTex.Ring(), new Color(1.0f, 0.58f, 0.16f, 0.26f), true);

            // Emissor contínuo de brasas + labaredas
            var embers = PocketFx.Make("VFX_BrasasBraseiro", flameGroup.transform, p + Vector3.up * 1.25f, true, PocketFx.Spark());
            var em = embers.main;
            em.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            em.startSpeed = new ParticleSystem.MinMaxCurve(0.9f, 2.2f);
            em.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
            em.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.42f), new Color(1f, 0.36f, 0.08f));
            em.gravityModifier = -0.25f;
            em.maxParticles = 16;
            var eRate = embers.emission; eRate.rateOverTime = 12f;
            var esh = embers.shape; esh.enabled = true; esh.shapeType = ParticleSystemShapeType.Circle; esh.radius = 0.45f;
            esh.rotation = new Vector3(-90f, 0f, 0f);
            var en = embers.noise; en.enabled = true; en.strength = 0.4f; en.frequency = 2.0f;
            var ecol = embers.colorOverLifetime; ecol.enabled = true;
            ecol.color = PocketFx.Fade(Color.white, 1f, 0.1f, 0.55f);
            embers.Play();

            // Grupo congelado (ativado ao apagar o braseiro)
            var frozenGroup = new GameObject("BraseiroCongelado");
            frozenGroup.transform.SetParent(root.transform, false);
            frozenGroup.transform.position = p + Vector3.up * 1.05f;
            var iceMat = BossProcMat("BrazierFrozenIce", new Color(0.32f, 0.78f, 0.98f, 1f), new Color(0.85f, 1.55f, 1.95f, 1f),
                Color.white * 1.6f, 0.8f, 3.0f, 2.1f, 0.05f, 0.88f, Vector2.zero, 0f, 3, false);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + 25f;
                MakeMeshNode("GeloBacia_" + i, frozenGroup.transform, IceCrystalMesh(), iceMat,
                    new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 0.25f, 0f, Mathf.Sin(a * Mathf.Deg2Rad) * 0.25f),
                    new Vector3(0.65f, 0.65f + (i % 2) * 0.25f, 0.65f), Quaternion.Euler(14f, a, 0f));
            }
            // Fumaça fria contínua subindo após apagar
            var coldSmoke = PocketFx.Make("VFX_FumacaFriaBraseiro", frozenGroup.transform, p + Vector3.up * 1.25f, false, PocketVfxTex.SmokePuff());
            var csm = coldSmoke.main;
            csm.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
            csm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            csm.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            csm.startColor = new Color(0.76f, 0.90f, 1.0f, 0.34f);
            csm.gravityModifier = -0.10f;
            csm.maxParticles = 10;
            var csem = coldSmoke.emission; csem.rateOverTime = 5f;
            var cscol = coldSmoke.colorOverLifetime; cscol.enabled = true;
            cscol.color = PocketFx.Fade(Color.white, 0.85f, 0.15f, 0.6f);
            coldSmoke.Play();
            frozenGroup.SetActive(false);

            var lightGo = new GameObject("LuzBraseiro");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.position = p + Vector3.up * 1.85f;
            flameLight = lightGo.AddComponent<Light>();
            flameLight.type = LightType.Point;
            flameLight.color = Ink("FF8B2E");
            flameLight.range = 8.5f;
            flameLight.intensity = 3.2f;
            flameLight.shadows = LightShadows.None;

            return root;
        }

        void UpdateBraziersFlameVisual(float dt)
        {
            for (int i = 0; i < iceQueenBraziers.Count; i++)
            {
                var b = iceQueenBraziers[i];
                if (b == null || !b.lit) continue;
                float flicker = 0.92f + 0.14f * Mathf.Sin(time * 13f + i * 2.3f) + 0.06f * Mathf.Cos(time * 23f + i);
                if (b.flameGo)
                {
                    var ext = b.flameGo.transform.Find("ChamaExterna");
                    if (ext) ext.localScale = new Vector3(0.75f * flicker, 1.45f * (0.94f + 0.16f * Mathf.Sin(time * 16f + i)), 0.75f * flicker);
                }
                if (b.flameLight) b.flameLight.intensity = 3.1f * flicker;
            }
        }

        void VfxExtinguishBrazierVisual(IceQueenBrazier b)
        {
            if (b == null || !b.go || !world) return;
            var coals = b.go.transform.Find("BrasasBase");
            if (coals)
            {
                var r = coals.GetComponent<Renderer>();
                if (r) r.sharedMaterial = BossMetalMat("BrazierDeadCoals", Ink("2D3A4A"), 0.2f, 0.3f);
            }
            var frozen = b.go.transform.Find("BraseiroCongelado");
            if (frozen) frozen.gameObject.SetActive(true);
            // Explosão de fumaça fria branco-azulada + cristais
            VfxDustBurst(b.pos + Vector3.up * 1.15f, new Color(0.78f, 0.92f, 1.0f, 0.76f), 1.5f, 14);
            VfxRadialSparks(b.pos + Vector3.up * 1.25f, Ink("B8EEFF"), Ink("4298D8"), 16);
        }

        void UpdateHeroFrostMarksVisual(float dt)
        {
            if (!world || !hero) return;
            bool hasMarks = heroFrostMarks > 0;
            if (hasMarks)
            {
                if (!heroFrostMarksGo)
                {
                    heroFrostMarksGo = new GameObject("VFX_MarcasGeloHeroi");
                    heroFrostMarksGo.transform.SetParent(world, false);
                    var iceMat = BossProcMat("HeroFrostMarkCrystal", new Color(0.30f, 0.85f, 1.0f, 1f), new Color(0.85f, 1.75f, 2.2f, 1f),
                        Color.white * 2.1f, 1.6f, 3.0f, 1.8f, 0.05f, 0.94f, Vector2.zero, 0f, 3, false);
                    for (int i = 0; i < 3; i++)
                    {
                        var c = MakeMeshNode("CristalMarca_" + i, heroFrostMarksGo.transform, IceCrystalMesh(), iceMat,
                            Vector3.zero, new Vector3(0.75f, 0.52f, 0.75f));
                        heroFrostCrystals[i] = c.transform;
                    }
                    heroFrostRingGo = MakeGroundQuad("AnelGeadaHeroi", heroFrostMarksGo.transform, Vector3.up * 0.07f,
                        2.0f, 2.0f, PocketVfxTex.Ring(), new Color(0.48f, 0.92f, 1.0f, 0.75f), true);
                }
                heroFrostMarksGo.SetActive(true);
                heroFrostMarksGo.transform.position = hero.position;
                float spinSpeed = heroFrostMarks >= 2 ? 235f : 135f;
                for (int i = 0; i < 3; i++)
                {
                    if (!heroFrostCrystals[i]) continue;
                    bool show = i < heroFrostMarks;
                    heroFrostCrystals[i].gameObject.SetActive(show);
                    if (!show) continue;
                    float a = (time * spinSpeed + i * (360f / Mathf.Max(1, heroFrostMarks))) * Mathf.Deg2Rad;
                    float r = 0.88f;
                    float bob = 1.05f + Mathf.Sin(time * 5f + i * 2f) * 0.14f;
                    heroFrostCrystals[i].localPosition = new Vector3(Mathf.Cos(a) * r, bob, Mathf.Sin(a) * r);
                    heroFrostCrystals[i].localRotation = Quaternion.Euler(14f, -a * Mathf.Rad2Deg, 0f);
                    float sc = heroFrostMarks >= 2 ? (0.85f + 0.15f * Mathf.Sin(time * 12f)) : 0.72f;
                    heroFrostCrystals[i].localScale = new Vector3(sc, sc * 0.65f, sc);
                }
                if (heroFrostRingGo)
                {
                    float ringSize = heroFrostMarks >= 2 ? (2.35f + Mathf.Sin(time * 10f) * 0.16f) : 1.85f;
                    heroFrostRingGo.transform.localScale = new Vector3(ringSize, ringSize, 1f);
                }

                // Se perto de braseiro aceso, solta vapor quente indicando que está derretendo!
                bool nearLit = false;
                for (int i = 0; i < iceQueenBraziers.Count; i++)
                    if (iceQueenBraziers[i].lit && Distance(iceQueenBraziers[i].pos, hero.position) < 3.6f) { nearLit = true; break; }
                if (nearLit)
                {
                    heroFrostMeltSteamClock -= dt;
                    if (heroFrostMeltSteamClock <= 0f)
                    {
                        heroFrostMeltSteamClock = 0.25f;
                        VfxDustBurst(hero.position + Vector3.up * 0.75f, new Color(0.95f, 0.96f, 1.0f, 0.45f), 0.7f, 4);
                    }
                }
            }
            else if (heroFrostMarksGo && heroFrostMarksGo.activeSelf)
            {
                heroFrostMarksGo.SetActive(false);
            }

            // Gaiola de gelo temporária quando congelado na 3ª marca
            if (heroFreezeCageGo)
            {
                if (heroStun <= 0.02f)
                {
                    VfxRadialSparks(hero.position + Vector3.up * 0.9f, Ink("E8FAFF"), Ink("4EB8FF"), 18);
                    Destroy(heroFreezeCageGo);
                    heroFreezeCageGo = null;
                }
                else
                {
                    heroFreezeCageGo.transform.position = hero.position;
                }
            }
        }

        void VfxHeroFreezePrison()
        {
            if (!world || !hero) return;
            if (heroFreezeCageGo) Destroy(heroFreezeCageGo);
            heroFreezeCageGo = new GameObject("VFX_PrisaoGeloHeroi");
            heroFreezeCageGo.transform.SetParent(world, false);
            heroFreezeCageGo.transform.position = hero.position;

            var iceMat = BossProcMat("HeroFreezeCage", new Color(0.32f, 0.86f, 1.0f, 1f), new Color(0.90f, 1.85f, 2.2f, 1f),
                Color.white * 2.0f, 1.0f, 2.6f, 1.9f, 0.05f, 0.78f, Vector2.zero, 0f, 3, false);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                MakeMeshNode("BarraGelo_" + i, heroFreezeCageGo.transform, IceCrystalMesh(), iceMat,
                    new Vector3(Mathf.Cos(a) * 0.62f, 0f, Mathf.Sin(a) * 0.62f),
                    new Vector3(1.1f, 1.25f + (i % 2) * 0.28f, 1.1f), Quaternion.Euler(Mathf.Sin(a) * 14f, i * 60f, -Mathf.Cos(a) * 14f));
            }
            VfxSpecialBurst(hero.position + Vector3.up * 0.6f, Ink("B8F4FF"), Ink("3DA2FF"), 2.4f);
        }

        void VfxIceQueenSpikeErupt(Vector3 pos, float radius)
        {
            if (!world) return;
            var root = new GameObject("VFX_EspinhosCristalinos");
            root.transform.SetParent(world, false);
            root.transform.position = pos;

            var group = new GameObject("Cristais").transform;
            group.SetParent(root.transform, false);
            group.localPosition = new Vector3(0f, -1.6f, 0f);

            var iceMat = BossProcMat("IceQueenSpikeMat", new Color(0.26f, 0.82f, 1.0f, 1f), new Color(0.88f, 1.80f, 2.3f, 1f),
                Color.white * 2.2f, 1.4f, 3.0f, 1.8f, 0.04f, 0.94f, Vector2.zero, 0f, 3, false);

            // Cristal central grande + 5 cristais laterais angulados formando silhueta dramática de gelo
            MakeMeshNode("CristalCentral", group, IceCrystalMesh(), iceMat, Vector3.zero, new Vector3(2.2f, 1.85f, 2.2f));
            for (int i = 0; i < 5; i++)
            {
                float a = i * 72f * Mathf.Deg2Rad;
                float r = radius * 0.36f;
                MakeMeshNode("CristalSub_" + i, group, IceCrystalMesh(), iceMat,
                    new Vector3(Mathf.Cos(a) * r, -0.05f, Mathf.Sin(a) * r),
                    new Vector3(1.45f, 1.15f + (i % 2) * 0.35f, 1.45f),
                    Quaternion.Euler(Mathf.Sin(a) * 24f, i * 72f, -Mathf.Cos(a) * 24f));
            }

            MakeGroundQuad("GeadaBaseEspinho", root.transform, pos + Vector3.up * 0.06f,
                radius * 2.1f, radius * 2.1f, PocketVfxTex.Ring(), new Color(0.55f, 0.92f, 1.0f, 0.85f), true);

            bossTransientVfx.Add(new BossTransientVfx
            {
                go = root,
                tr = group,
                duration = 0.88f,
                isSpikeErupt = true,
                startY = -1.65f,
                peakY = 0.04f
            });

            VfxDustBurst(pos + Vector3.up * 0.25f, new Color(0.76f, 0.94f, 1.0f, 0.72f), radius * 0.9f, 10);
            VfxRadialSparks(pos + Vector3.up * 0.95f, Color.white, Ink("52C4FF"), 16);
        }

        void UpdateIceBlizzardVisual(float dt)
        {
            if (iceBlizzardTime <= 0f || !hero)
            {
                if (iceBlizzardStormGo) { Destroy(iceBlizzardStormGo); iceBlizzardStormGo = null; }
                return;
            }

            if (!iceBlizzardStormGo)
            {
                iceBlizzardStormGo = new GameObject("VFX_NevascaRainhaGlacial");
                iceBlizzardStormGo.transform.SetParent(world, false);

                // Camada 1: rajadas diagonais de neve densa cortando o campo de visão
                var snow = PocketFx.Make("VFX_NevascaFlocos", iceBlizzardStormGo.transform, hero.position + Vector3.up * 4.5f, true, VfxPackTex("star_04"));
                var sm = snow.main;
                sm.simulationSpace = ParticleSystemSimulationSpace.World;
                sm.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.35f);
                sm.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
                sm.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
                sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.96f, 1f, 0.95f), new Color(0.45f, 0.86f, 1f, 0.85f));
                sm.maxParticles = 75;
                var sem = snow.emission; sem.rateOverTime = 68f;
                var ssh = snow.shape; ssh.enabled = true; ssh.shapeType = ParticleSystemShapeType.Box; ssh.scale = new Vector3(16f, 2f, 16f);
                var svel = snow.velocityOverLifetime; svel.enabled = true;
                svel.x = new ParticleSystem.MinMaxCurve(-9.5f, -5.5f);
                svel.y = new ParticleSystem.MinMaxCurve(-5.5f, -3.2f);
                svel.z = new ParticleSystem.MinMaxCurve(-4.5f, -1.5f);
                var sr = snow.GetComponent<ParticleSystemRenderer>();
                sr.renderMode = ParticleSystemRenderMode.Stretch; sr.lengthScale = 2.4f;
                snow.Play();

                // Camada 2: névoa gelada rasteira em redemoinho
                var mist = PocketFx.Make("VFX_NevascaNevoa", iceBlizzardStormGo.transform, hero.position + Vector3.up * 0.6f, false, PocketVfxTex.SmokePuff());
                var mm = mist.main;
                mm.simulationSpace = ParticleSystemSimulationSpace.Local;
                mm.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.6f);
                mm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.0f);
                mm.startSize = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
                mm.startColor = new Color(0.74f, 0.92f, 1.0f, 0.34f);
                mm.maxParticles = 28;
                var mem = mist.emission; mem.rateOverTime = 22f;
                var msh = mist.shape; msh.enabled = true; msh.shapeType = ParticleSystemShapeType.Circle; msh.radius = 7.5f;
                msh.rotation = new Vector3(-90f, 0f, 0f);
                var mvel = mist.velocityOverLifetime; mvel.enabled = true;
                mvel.orbitalY = new ParticleSystem.MinMaxCurve(3.0f);
                var mcol = mist.colorOverLifetime; mcol.enabled = true;
                mcol.color = PocketFx.Fade(Color.white, 0.85f, 0.15f, 0.65f);
                mist.Play();

                // Camada 3: anel de vento gelado translúcido ao redor do herói
                var windMat = BossProcMat("BlizzardWindRing", new Color(0.42f, 0.84f, 1.0f, 1f), new Color(0.85f, 1.55f, 2.0f, 1f),
                    Color.white * 1.6f, 3.5f, 4.2f, 2.0f, 0.35f, 0.52f, new Vector2(1.4f, -0.5f), 0.06f, 2, true);
                MakeMeshNode("VentoArtico", iceBlizzardStormGo.transform, OpenFunnelMesh(), windMat, Vector3.up * 0.25f, new Vector3(4.2f, 2.6f, 4.2f));
            }

            iceBlizzardStormGo.transform.position = hero.position;
            var wind = iceBlizzardStormGo.transform.Find("VentoArtico");
            if (wind) wind.Rotate(0f, 280f * dt, 0f, Space.Self);
        }

        // =========================================================================
        // 6. ENT ANCIÃO: 3 RAÍZES DE CURA BIOLUMINESCENTES + FEIXE ENERGÉTICO
        // =========================================================================
        GameObject BuildEntHealingRootVisual(Vector3 pos, Vector3 entPos, int index, out LineRenderer beamCore, out LineRenderer beamAura)
        {
            var go = new GameObject("RaizCuraEnt_" + index);
            go.transform.SetParent(world, false);
            go.transform.position = pos;

            // Contraste escuro no chão
            MakeGroundQuad("ContrasteRaiz", go.transform, pos + Vector3.up * 0.03f,
                2.2f, 2.2f, PocketFx.SoftDot(), new Color(0.03f, 0.10f, 0.05f, 0.68f), false);
            MakeGroundQuad("AnelRaiz", go.transform, pos + Vector3.up * 0.055f,
                2.0f, 2.0f, PocketVfxTex.Ring(), new Color(0.35f, 1.55f, 0.65f, 0.72f), true);

            // Tronco + raízes retorcidas envolvendo o bulbo bioluminescente
            var barkMat = BossMetalMat("EntRootBark", Ink("3C2E1E"), 0.05f, 0.18f);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f + 15f;
                var stem = Primitive(PrimitiveType.Capsule, "RaizTronco_" + i,
                    pos + new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * 0.32f, 0.48f, Mathf.Sin(a * Mathf.Deg2Rad) * 0.32f),
                    new Vector3(0.24f, 0.56f, 0.24f), Ink("3C2E1E"), go.transform);
                stem.transform.rotation = Quaternion.Euler(Mathf.Sin(a * Mathf.Deg2Rad) * 24f, a, -Mathf.Cos(a * Mathf.Deg2Rad) * 24f);
                stem.GetComponent<Renderer>().sharedMaterial = barkMat;
            }

            // Flor/bulbo bioluminescente (pétalas de cristal + núcleo pulsante HDR)
            var petalMat = BossProcMat("EntFlowerPetal", new Color(0.18f, 0.92f, 0.46f, 1f), new Color(0.55f, 1.85f, 0.78f, 1f),
                new Color(1.2f, 2.2f, 1.3f, 1f), 2.0f, 3.2f, 1.9f, 0.12f, 0.94f, new Vector2(0.1f, -0.8f), 0.03f, 0, true);
            var flower = new GameObject("FlorBioluminescente").transform;
            flower.SetParent(go.transform, false);
            flower.localPosition = new Vector3(0f, 0.95f, 0f);
            MakeMeshNode("NucleoFlor", flower, IceCrystalMesh(), petalMat, Vector3.zero, new Vector3(1.55f, 0.92f, 1.55f));
            for (int p = 0; p < 5; p++)
            {
                float a = p * 72f * Mathf.Deg2Rad;
                MakeMeshNode("Petala_" + p, flower, IceCrystalMesh(), petalMat,
                    new Vector3(Mathf.Cos(a) * 0.24f, 0.05f, Mathf.Sin(a) * 0.24f),
                    new Vector3(0.95f, 0.68f, 0.95f), Quaternion.Euler(Mathf.Sin(a) * 42f, p * 72f, -Mathf.Cos(a) * 42f));
            }

            // Esporos luminosos subindo da flor
            var spores = PocketFx.Make("VFX_EsporosRaiz", go.transform, pos + Vector3.up * 1.15f, true, PocketFx.Spark());
            var sm = spores.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.75f, 1.3f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.5f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.42f, 1f, 0.56f), new Color(0.95f, 1f, 0.52f));
            sm.gravityModifier = -0.22f;
            sm.maxParticles = 14;
            var sem = spores.emission; sem.rateOverTime = 10f;
            var ssh = spores.shape; ssh.enabled = true; ssh.shapeType = ParticleSystemShapeType.Sphere; ssh.radius = 0.45f;
            var scol = spores.colorOverLifetime; scol.enabled = true;
            scol.color = PocketFx.Fade(Color.white, 0.95f, 0.1f, 0.6f);
            spores.Play();

            // Feixe energético duplo animado ligando a raiz ao Ent (material compartilhado + MaterialPropertyBlock por raiz)
            var coreMat = BossLineMat("EntBeamCoreBase", BossBeamTexture(), new Color(0.62f, 2.0f, 0.78f, 1f), true);
            var auraMat = BossLineMat("EntBeamAuraBase", BossBeamTexture(), new Color(0.28f, 1.35f, 0.48f, 0.75f), true);
            beamCore = MakeBossLine("FeixeCuraNucleo", go.transform, coreMat, 0.22f, 0.26f, 10);
            beamAura = MakeBossLine("FeixeCuraAura", go.transform, auraMat, 0.46f, 0.54f, 10);

            Vector3 rp = pos + Vector3.up * 1.25f;
            Vector3 ep = entPos + Vector3.up * 1.55f;
            for (int i = 0; i < 10; i++)
            {
                Vector3 pt = Vector3.Lerp(rp, ep, i / 9f);
                beamCore.SetPosition(i, pt);
                beamAura.SetPosition(i, pt);
            }
            return go;
        }

        void UpdateEntRootVisual(EntHealingRoot r, float dt)
        {
            if (r == null || r.dead || !r.go || r.ent == null || !r.ent.body) return;

            // Intensidade sobe quando outras raízes quebram (healFraction: 0.07 -> 0.10 -> 0.13)
            float boost = Mathf.Clamp01((r.healFraction - 0.07f) / 0.06f);
            float pulse = 1f + Mathf.Sin(time * (6f + boost * 8f)) * (0.08f + boost * 0.08f);

            var flower = r.go.transform.Find("FlorBioluminescente");
            if (flower)
            {
                flower.Rotate(0f, (45f + boost * 135f) * dt, 0f, Space.Self);
                float fs = (1f + boost * 0.35f) * pulse;
                flower.localScale = Vector3.one * fs;
            }

            if (r.beamCore && r.beamAura)
            {
                Vector3 rp = r.pos + Vector3.up * 1.28f;
                Vector3 ep = r.ent.body.position + Vector3.up * 1.65f;
                Vector3 side = Vector3.Cross(Vector3.up, (ep - rp).normalized);
                float coreW = Mathf.Lerp(0.18f, 0.36f, boost) * pulse;
                float auraW = Mathf.Lerp(0.42f, 0.82f, boost) * pulse;
                r.beamCore.startWidth = coreW * 0.85f; r.beamCore.endWidth = coreW * 1.1f;
                r.beamAura.startWidth = auraW * 0.85f; r.beamAura.endWidth = auraW * 1.15f;

                // Cor evolui de verde-menta para verde-ouro HDR intenso quando raízes quebram!
                Color coreCol = Color.Lerp(new Color(0.55f, 1.95f, 0.72f, 1f), new Color(1.45f, 2.35f, 0.58f, 1f), boost);
                Color auraCol = Color.Lerp(new Color(0.24f, 1.30f, 0.45f, 0.72f), new Color(0.88f, 1.85f, 0.35f, 0.92f), boost);
                float scroll = -time * (2.6f + boost * 3.8f);
                var mpbCore = new MaterialPropertyBlock();
                r.beamCore.GetPropertyBlock(mpbCore);
                mpbCore.SetColor("_BaseColor", coreCol);
                mpbCore.SetVector("_BaseMap_ST", new Vector4(1.6f, 1f, scroll, 0f));
                r.beamCore.SetPropertyBlock(mpbCore);

                var mpbAura = new MaterialPropertyBlock();
                r.beamAura.GetPropertyBlock(mpbAura);
                mpbAura.SetColor("_BaseColor", auraCol);
                mpbAura.SetVector("_BaseMap_ST", new Vector4(1.2f, 1f, scroll * 0.7f, 0f));
                r.beamAura.SetPropertyBlock(mpbAura);

                for (int i = 0; i < 10; i++)
                {
                    float t = i / 9f;
                    float env = Mathf.Sin(t * Mathf.PI);
                    Vector3 pt = Vector3.Lerp(rp, ep, t);
                    float wave = Mathf.Sin(time * (8f + boost * 7f) - t * 9.5f) * (0.22f + boost * 0.14f) * env;
                    float arch = env * 0.55f;
                    Vector3 posA = pt + Vector3.up * arch + side * wave;
                    Vector3 posB = pt + Vector3.up * (arch - wave * 0.5f) - side * (wave * 0.7f);
                    r.beamCore.SetPosition(i, posA);
                    r.beamAura.SetPosition(i, posB);
                }
            }
        }

        // =========================================================================
        // 7. SENTINELA DE FERRO (SUPERAQUECIMENTO) & FERREIRO INFERNAL (3 ARMAS)
        // =========================================================================
        void UpdateSentinelHeatVisual(Opponent foe, float heat, float incandescentTimer, float dt)
        {
            if (foe == null || !foe.body || !world) return;
            float t = incandescentTimer > 0f ? 1f : Mathf.Clamp01(heat / 100f);

            // Brilho incandescente progressivo na armadura (BaseColor + Emission HDR)
            if (foe.model)
            {
                var block = new MaterialPropertyBlock();
                Color baseCol = Color.Lerp(Ink("525866"), Ink("FF7420"), t);
                float pulse = incandescentTimer > 0f ? (1.1f + 0.35f * Mathf.Sin(time * 16f)) : 1f;
                Color emis = t > 0.15f
                    ? Color.Lerp(new Color(0.55f, 0.14f, 0.02f), new Color(2.4f, 0.75f, 0.12f), t) * (t * pulse)
                    : Color.black;
                foreach (var r in foe.model.GetComponentsInChildren<Renderer>())
                {
                    r.GetPropertyBlock(block);
                    block.SetColor("_BaseColor", baseCol);
                    block.SetColor("_EmissionColor", emis);
                    r.SetPropertyBlock(block);
                }
            }

            if (t < 0.15f)
            {
                if (sentinelVfx.TryGetValue(foe, out var old) && old.root)
                {
                    Destroy(old.root);
                    sentinelVfx.Remove(foe);
                }
                return;
            }

            if (!sentinelVfx.TryGetValue(foe, out var b) || !b.root)
            {
                b = new SentinelVfxBundle();
                b.root = new GameObject("VFX_SentinelaCalor");
                b.root.transform.SetParent(foe.body, false);
                b.root.transform.localPosition = Vector3.zero;

                // Fumaça subindo das juntas da armadura
                b.smokePs = PocketFx.Make("FumacaArmadura", b.root.transform, foe.body.position + Vector3.up * 1.1f, false, PocketVfxTex.SmokePuff());
                b.smokePs.transform.localPosition = Vector3.up * 1.1f;
                var sm = b.smokePs.main;
                sm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.15f);
                sm.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.4f);
                sm.startSize = new ParticleSystem.MinMaxCurve(0.38f, 0.78f);
                sm.startColor = new Color(0.22f, 0.18f, 0.16f, 0.45f);
                sm.gravityModifier = -0.18f;
                sm.maxParticles = 18;
                var ssh = b.smokePs.shape; ssh.enabled = true; ssh.shapeType = ParticleSystemShapeType.Sphere; ssh.radius = 0.55f;
                var scol = b.smokePs.colorOverLifetime; scol.enabled = true;
                scol.color = PocketFx.Fade(Color.white, 0.85f, 0.12f, 0.6f);
                b.smokePs.Play();

                // Brasas vivas saindo da armadura
                b.embersPs = PocketFx.Make("BrasasArmadura", b.root.transform, foe.body.position + Vector3.up * 0.9f, true, PocketFx.Spark());
                b.embersPs.transform.localPosition = Vector3.up * 0.9f;
                var em = b.embersPs.main;
                em.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
                em.startSpeed = new ParticleSystem.MinMaxCurve(1.1f, 3.2f);
                em.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
                em.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.90f, 0.35f), new Color(1f, 0.34f, 0.06f));
                em.gravityModifier = -0.25f;
                em.maxParticles = 24;
                var esh = b.embersPs.shape; esh.enabled = true; esh.shapeType = ParticleSystemShapeType.Sphere; esh.radius = 0.65f;
                var ecol = b.embersPs.colorOverLifetime; ecol.enabled = true;
                ecol.color = PocketFx.Fade(Color.white, 1f, 0.08f, 0.55f);
                b.embersPs.Play();

                // Aura incandescente pulsante (ativa quando superaquecido!)
                var auraMat = BossProcMat("SentinelIncandescentAura", new Color(1.0f, 0.34f, 0.05f, 1f), new Color(2.0f, 0.85f, 0.15f, 1f),
                    Color.white * 2.1f, 3.4f, 3.6f, 1.9f, 0.26f, 0.78f, new Vector2(0.25f, -2.0f), 0.05f, 0, true);
                b.auraGo = MakeMeshNode("AuraIncandescente", b.root.transform, OpenFunnelMesh(), auraMat,
                    Vector3.up * 0.1f, new Vector3(1.45f, 2.25f, 1.45f));
                b.auraGo.SetActive(false);

                sentinelVfx[foe] = b;
            }

            if (b.smokePs) { var e = b.smokePs.emission; e.rateOverTime = Mathf.Lerp(4f, 18f, t); }
            if (b.embersPs) { var e = b.embersPs.emission; e.rateOverTime = t > 0.45f ? Mathf.Lerp(6f, 28f, (t - 0.45f) / 0.55f) : 0f; }
            if (b.auraGo)
            {
                bool hot = incandescentTimer > 0f;
                b.auraGo.SetActive(hot);
                if (hot) b.auraGo.transform.Rotate(0f, 210f * dt, 0f, Space.Self);
            }
        }

        void CleanupSentinelVfx(Opponent foe)
        {
            if (foe == null) return;
            if (sentinelVfx.TryGetValue(foe, out var b))
            {
                if (b.root) Destroy(b.root);
                sentinelVfx.Remove(foe);
            }
        }

        void VfxSentinelFireTrailRich(Vector3 pos)
        {
            if (!world) return;
            // Chamas vivas + brasas no rastro de fogo do Sentinela
            var fire = OneShotFx("VFX_RastroFogoSentinela", pos + Vector3.up * 0.12f, true, VfxPackTex("fire_01"), 1.35f);
            if (fire)
            {
                var m = fire.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
                m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.88f, 0.35f, 1f), new Color(1f, 0.28f, 0.04f, 0.95f));
                m.gravityModifier = -0.25f;
                var sh = fire.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.65f;
                sh.rotation = new Vector3(-90f, 0f, 0f);
                var col = fire.colorOverLifetime; col.enabled = true;
                col.color = PocketFx.Fade(Color.white, 0.95f, 0.1f, 0.55f);
                fire.Emit(8);
            }
            VfxGroundRing(pos, 2.2f, "scorch_02", new Color(1.0f, 0.48f, 0.10f, 0.85f), 0.55f);
        }

        // Ferreiro Infernal — Fase 1: Preparo Souls-like do Martelo (0.82s)
        void UpdateBlacksmithHammerPrepVisual(Opponent foe, bool preparing, float prepTimer, float dt)
        {
            if (!world) return;
            if (!preparing || foe == null || foe.hp <= 0 || !foe.body)
            {
                if (blacksmithPrepGo) { Destroy(blacksmithPrepGo); blacksmithPrepGo = null; blacksmithPrepRing = null; }
                return;
            }

            float u = Mathf.Clamp01(1f - prepTimer / 0.82f);
            Vector3 p = foe.body.position;
            if (!blacksmithPrepGo)
            {
                blacksmithPrepGo = new GameObject("VFX_PreparoMarteloFerreiro");
                blacksmithPrepGo.transform.SetParent(world, false);
                var ring = MakeGroundQuad("AnelCargaMartelo", blacksmithPrepGo.transform, p + Vector3.up * 0.08f,
                    5.2f, 5.2f, PocketVfxTex.Ring(), new Color(1.8f, 0.85f, 0.18f, 0.92f), true);
                blacksmithPrepRing = ring.transform;

                var auraMat = BossProcMat("HammerPrepAura", new Color(1.0f, 0.45f, 0.08f, 1f), new Color(2.1f, 1.35f, 0.35f, 1f),
                    Color.white * 2.3f, 3.8f, 3.2f, 1.8f, 0.25f, 0.88f, new Vector2(0.2f, -2.2f), 0.06f, 0, true);
                MakeMeshNode("AuraCargaMartelo", blacksmithPrepGo.transform, OpenFunnelMesh(), auraMat,
                    Vector3.up * 0.2f, new Vector3(1.6f, 2.5f, 1.6f));
            }
            blacksmithPrepGo.transform.position = p;
            if (blacksmithPrepRing)
            {
                // Anel contrai em direção ao Ferreiro até o pico de tensão Souls-like!
                float sz = Mathf.Lerp(5.4f, 1.35f, u * u);
                blacksmithPrepRing.localScale = new Vector3(sz, sz, 1f);
            }
            var aura = blacksmithPrepGo.transform.Find("AuraCargaMartelo");
            if (aura)
            {
                aura.Rotate(0f, (240f + u * 320f) * dt, 0f, Space.Self);
                float sc = Mathf.Lerp(1.1f, 1.85f, u);
                aura.localScale = new Vector3(sc, sc * 1.4f, sc);
            }
            if (Random.value < dt * (18f + u * 26f))
            {
                float a = Random.Range(0f, Mathf.PI * 2f);
                VfxRadialSparks(p + Vector3.up * 1.4f + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (1.8f * (1f - u * 0.6f)),
                    Color.white, Ink("FF8811"), 2);
            }
        }

        // Ferreiro Infernal — Fase 1: Onda de Choque Flamejante do Martelo (raio 6.2m)
        void VfxBlacksmithHammerShockwave(Vector3 origin, Vector3 dir)
        {
            if (!world) return;
            Vector3 impactPos = origin + dir.normalized * 1.2f;
            var root = new GameObject("VFX_OndaChoqueMartelo");
            root.transform.SetParent(world, false);
            root.transform.position = impactPos + Vector3.up * 0.06f;

            var waveMat = BossProcMat("HammerShockwaveMat", new Color(1.0f, 0.32f, 0.04f, 1f), new Color(2.1f, 0.95f, 0.16f, 1f),
                Color.white * 2.2f, 4.4f, 3.8f, 1.6f, 0.22f, 0.96f, new Vector2(0.5f, -2.5f), 0.04f, 0, true);
            MakeMeshNode("AnelFogo3D", root.transform, RingBandMesh(), waveMat, Vector3.zero, Vector3.one);

            bossTransientVfx.Add(new BossTransientVfx
            {
                go = root,
                tr = root.transform,
                duration = 0.44f,
                startScale = new Vector3(0.9f, 1.4f, 0.9f),
                endScale = new Vector3(6.4f, 1.85f, 6.4f),
                rotSpeedY = 120f
            });

            // Contraste escuro + anel de fogo + colunas de chamas e fumaça densa
            VfxGroundRing(impactPos, 11.5f, "fire_01", new Color(1.0f, 0.46f, 0.10f, 0.95f), 0.52f);
            VfxDustBurst(impactPos, new Color(0.26f, 0.18f, 0.14f, 0.78f), 3.6f, 16);
            VfxRadialSparks(impactPos + Vector3.up * 0.6f, Color.white, Ink("FF5500"), 26);
        }

        // Ferreiro Infernal — Fase 2: Cortes de Fogo 3D no Combo de 3 Hits da Espada em Chamas
        void VfxBlacksmithSwordSlash(Vector3 pos, Vector3 dir, int hitsLeft, bool finisher)
        {
            if (!world) return;
            var root = new GameObject("VFX_CorteEspadaFerreiro");
            root.transform.SetParent(world, false);
            root.transform.position = pos + Vector3.up * 1.05f;
            float tilt = finisher ? 0f : (hitsLeft % 2 == 0 ? 18f : -18f);
            root.transform.rotation = Quaternion.LookRotation(dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward, Vector3.up)
                * Quaternion.Euler(0f, 0f, tilt);

            var slashMat = BossProcMat("BlacksmithFireSlash", new Color(1.0f, 0.34f, 0.04f, 1f), new Color(2.2f, 1.05f, 0.20f, 1f),
                Color.white * 2.4f, 4.8f, 3.2f, 1.5f, 0.18f, 0.98f, new Vector2(2.0f, -1.0f), 0.02f, 0, true);
            MakeMeshNode("ArcoChamas", root.transform, SlashArcMesh(finisher), slashMat, Vector3.zero, Vector3.one);

            float radius = finisher ? 3.55f : 2.65f;
            bossTransientVfx.Add(new BossTransientVfx
            {
                go = root,
                tr = root.transform,
                duration = finisher ? 0.34f : 0.24f,
                startScale = new Vector3(radius * 0.55f, 1.0f, radius * 0.55f),
                endScale = new Vector3(radius * 1.15f, 1.35f, radius * 1.15f),
                rotSpeedY = finisher ? 420f : (hitsLeft % 2 == 0 ? 340f : -340f)
            });

            VfxSlashTrail(pos, dir, radius, finisher ? 240f : 140f, heavy: true);
            VfxRadialSparks(pos + dir.normalized * 1.2f + Vector3.up * 1.0f, new Color(1f, 0.92f, 0.45f), new Color(1f, 0.35f, 0.05f), finisher ? 18 : 10);
        }

        // Ferreiro Infernal — Arremesso do Martelo (66%) ou da Espada em Chamas (33%)
        GameObject BuildBossThrownWeaponVisual(Vector3 pos, bool isSword)
        {
            var go = new GameObject(isSword ? "EspadaArremessada" : "MarteloArremessado");
            go.transform.SetParent(world, false);
            go.transform.position = pos;

            var darkIron = BossMetalMat("BlacksmithDarkIron", Ink("3A3E47"), 0.85f, 0.62f);
            var moltenMat = BossMetalMat("BlacksmithMoltenEdge", Ink("FF6A14"), 0.45f, 0.72f, new Color(2.4f, 0.78f, 0.14f));

            if (isSword)
            {
                // Espada em Chamas estilizada (lâmina incandescente + guarda + punho)
                var blade = Primitive(PrimitiveType.Cube, "Lamina", pos + new Vector3(0f, 0f, 0.45f), new Vector3(0.22f, 0.08f, 1.75f), Ink("FF7722"), go.transform);
                blade.GetComponent<Renderer>().sharedMaterial = moltenMat;
                var guard = Primitive(PrimitiveType.Cube, "Guarda", pos + new Vector3(0f, 0f, -0.42f), new Vector3(0.72f, 0.14f, 0.16f), Ink("3A3E47"), go.transform);
                guard.GetComponent<Renderer>().sharedMaterial = darkIron;
                var hilt = Primitive(PrimitiveType.Cylinder, "Punho", pos + new Vector3(0f, 0f, -0.78f), new Vector3(0.12f, 0.32f, 0.12f), Ink("3A3E47"), go.transform);
                hilt.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                hilt.GetComponent<Renderer>().sharedMaterial = darkIron;
            }
            else
            {
                // Martelo de Forja pesado (cabeça rúnica incandescente + cabo)
                var handle = Primitive(PrimitiveType.Cylinder, "Cabo", pos + new Vector3(0f, 0f, -0.25f), new Vector3(0.14f, 0.82f, 0.14f), Ink("3A3E47"), go.transform);
                handle.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                handle.GetComponent<Renderer>().sharedMaterial = darkIron;
                var head = Primitive(PrimitiveType.Cube, "CabecaMartelo", pos + new Vector3(0f, 0f, 0.55f), new Vector3(1.15f, 0.62f, 0.68f), Ink("4A4E58"), go.transform);
                head.GetComponent<Renderer>().sharedMaterial = darkIron;
                var core = Primitive(PrimitiveType.Cube, "BrasaMartelo", pos + new Vector3(0f, 0f, 0.55f), new Vector3(1.20f, 0.24f, 0.32f), Ink("FF6A14"), go.transform);
                core.GetComponent<Renderer>().sharedMaterial = moltenMat;
            }

            // Rastro de fogo/brasas contínuo na arma arremessada
            var trail = PocketFx.Make("VFX_RastroArmaFerreiro", go.transform, pos, true, VfxPackTex("fire_01"));
            trail.transform.localPosition = Vector3.zero;
            var tm = trail.main;
            tm.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.42f);
            tm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.2f);
            tm.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            tm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.90f, 0.36f), new Color(1f, 0.28f, 0.05f));
            tm.maxParticles = 28;
            var tem = trail.emission; tem.rateOverTime = 50f;
            var tcol = trail.colorOverLifetime; tcol.enabled = true;
            tcol.color = PocketFx.Fade(Color.white, 0.95f, 0.06f, 0.45f);
            trail.Play();

            return go;
        }

        // Ferreiro Infernal — Fase 3: Chicote / Disparo de Correntes Incandescentes
        void VfxBlacksmithChainLine(Vector3 origin, Vector3 dir, float length, bool isBind)
        {
            if (!world) return;
            var go = new GameObject(isBind ? "VFX_CorrenteBind" : "VFX_CorrenteChicote");
            go.transform.SetParent(world, false);
            var mat = BossLineMat("InfernalChainWhip", BossChainTexture(),
                new Color(2.4f, 0.85f, 0.22f, 1f), true);
            var lr = MakeBossLine("EloChicote", go.transform, mat, 0.34f, 0.28f, 10);
            var mpb = new MaterialPropertyBlock();
            mpb.SetVector("_BaseMap_ST", new Vector4(Mathf.Max(2f, length * 1.4f), 1f, 0f, 0f));
            mpb.SetColor("_BaseColor", isBind ? new Color(2.4f, 0.85f, 0.22f, 1f) : new Color(2.2f, 0.62f, 0.14f, 1f));
            lr.SetPropertyBlock(mpb);
            Vector3 d = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
            Vector3 side = Vector3.Cross(Vector3.up, d);
            for (int i = 0; i < 10; i++)
            {
                float t = i / 9f;
                float whip = Mathf.Sin(t * Mathf.PI * 2.5f) * 0.42f * Mathf.Sin(t * Mathf.PI);
                lr.SetPosition(i, origin + Vector3.up * 0.95f + d * (t * length) + side * whip);
            }
            bossTransientVfx.Add(new BossTransientVfx
            {
                go = go,
                tr = go.transform,
                duration = isBind ? 0.56f : 0.44f,
                startScale = Vector3.one,
                endScale = Vector3.one,
                fadeRenderers = new List<Renderer> { lr },
                baseColor = isBind ? new Color(2.4f, 0.85f, 0.22f, 1f) : new Color(2.2f, 0.62f, 0.14f, 1f)
            });
            VfxRadialSparks(origin + d * (length * 0.5f) + Vector3.up * 0.95f, Ink("FFDD66"), Ink("FF4400"), 14);
        }

        // Ferreiro Infernal — Fase 3: Correntes Incandescentes prendendo o herói + pulso de frenesi nos monstros
        void UpdateHeroInfernalChainsVisual(float dt)
        {
            if (!world || !hero) return;
            bool bound = heroRoot > 0.02f && heroChainsFrenzy > 0.02f;
            if (bound)
            {
                if (!heroInfernalChainsGo)
                {
                    heroInfernalChainsGo = new GameObject("VFX_CorrentesNoHeroi");
                    heroInfernalChainsGo.transform.SetParent(world, false);
                    var chainMat = BossLineMat("HeroBoundChains", BossChainTexture(), new Color(2.5f, 0.92f, 0.24f, 1f), true);
                    chainMat.mainTextureScale = new Vector2(3.5f, 1f);

                    // 2 anéis cruzados de correntes incandescentes envolvendo o corpo do herói
                    for (int r = 0; r < 2; r++)
                    {
                        var ringLr = MakeBossLine("AnelCorrente_" + r, heroInfernalChainsGo.transform, chainMat, 0.24f, 0.24f, 13);
                        ringLr.useWorldSpace = false;
                        for (int s = 0; s <= 12; s++)
                        {
                            float a = s * Mathf.PI * 2f / 12f;
                            float y = (r == 0 ? 0.55f : 1.05f) + Mathf.Sin(a) * (r == 0 ? 0.14f : -0.18f);
                            ringLr.SetPosition(s, new Vector3(Mathf.Cos(a) * 0.68f, y, Mathf.Sin(a) * 0.68f));
                        }
                    }

                    // 3 correntes tensionadas cravadas no chão prendendo o herói no lugar
                    heroChainAnchors.Clear();
                    var anchorMat = BossLineMat("HeroBoundAnchors", BossChainTexture(), new Color(2.2f, 0.68f, 0.16f, 1f), true);
                    anchorMat.mainTextureScale = new Vector2(2.6f, 1f);
                    for (int k = 0; k < 3; k++)
                    {
                        var alr = MakeBossLine("AncoraCorrente_" + k, heroInfernalChainsGo.transform, anchorMat, 0.26f, 0.22f, 2);
                        heroChainAnchors.Add(alr);
                    }

                    MakeGroundQuad("SeloCorrentes", heroInfernalChainsGo.transform, Vector3.up * 0.06f,
                        3.2f, 3.2f, VfxPackTex("scorch_02"), new Color(1.4f, 0.45f, 0.08f, 0.85f), true);

                    // Brasas queimando nas correntes
                    var sparks = PocketFx.Make("VFX_BrasasCorrentes", heroInfernalChainsGo.transform, hero.position + Vector3.up * 0.8f, true, PocketFx.Spark());
                    sparks.transform.localPosition = Vector3.up * 0.8f;
                    var sm = sparks.main;
                    sm.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.65f);
                    sm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
                    sm.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
                    sm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.42f), new Color(1f, 0.32f, 0.06f));
                    sm.maxParticles = 18;
                    var sem = sparks.emission; sem.rateOverTime = 20f;
                    sparks.Play();
                }

                heroInfernalChainsGo.SetActive(true);
                heroInfernalChainsGo.transform.position = hero.position;
                Vector3 center = hero.position + Vector3.up * 0.82f;
                for (int k = 0; k < heroChainAnchors.Count; k++)
                {
                    if (!heroChainAnchors[k]) continue;
                    float a = (k * 120f + 30f) * Mathf.Deg2Rad;
                    Vector3 stake = hero.position + new Vector3(Mathf.Cos(a) * 1.95f, 0.06f, Mathf.Sin(a) * 1.95f);
                    heroChainAnchors[k].SetPosition(0, center);
                    heroChainAnchors[k].SetPosition(1, stake);
                }
            }
            else if (heroInfernalChainsGo && heroInfernalChainsGo.activeSelf)
            {
                heroInfernalChainsGo.SetActive(false);
            }

            // Pulso visual de frenesi nos monstros menores enquanto heroChainsFrenzy > 0
            if (heroChainsFrenzy > 0.05f)
            {
                heroChainsFrenzyPulseClock -= dt;
                if (heroChainsFrenzyPulseClock <= 0f)
                {
                    heroChainsFrenzyPulseClock = 0.35f;
                    for (int i = 0; i < foes.Count; i++)
                    {
                        var f = foes[i];
                        if (f == null || f.boss || f.hp <= 0 || !f.body) continue;
                        VfxRadialSparks(f.body.position + Vector3.up * 1.0f, Ink("FF5522"), Ink("FFCC33"), 4);
                    }
                }
            }
        }
    }
}
