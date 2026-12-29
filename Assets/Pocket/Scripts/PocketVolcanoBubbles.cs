using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    /// <summary>
    /// Bolhas 3D animadas de lava (domo viscoso inflando, brilho dourado no topo, estouro com anel luminoso
    /// expansivo e gotículas incandescentes saltando sobre o rio de magma).
    /// </summary>
    public sealed class PocketVolcanoBubbles : MonoBehaviour
    {
        struct Bubble
        {
            public Vector3 pos;
            public float maxRadius;
            public float maxHeight;
            public float duration;
            public float phase;
            public float phaseOffset;
            public Transform dome;
            public MeshRenderer domeRenderer;
            public Transform ring;
            public MeshRenderer ringRenderer;
            public Transform[] drops;
            public Vector3[] dropVel;
        }

        readonly List<Bubble> bubbles = new();
        Mesh domeMesh, ringMesh, dropMesh;
        Material domeMat, ringMat, dropMat;
        MaterialPropertyBlock propBlock;
        float elapsed;

        static readonly int StretchId = Shader.PropertyToID("_Stretch");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public void Initialize(List<Vector3> positions, System.Random rng)
        {
            if (positions == null || positions.Count == 0) return;
            propBlock = new MaterialPropertyBlock();
            domeMesh = BuildDomeMesh(14, 7);
            ringMesh = BuildRingMesh(24, 0.52f, 1.0f);
            dropMesh = BuildSphereMesh(8, 5);

            var bubbleShader = Resources.Load<Shader>("Pocket/PocketLavaBubble");
            if (bubbleShader)
            {
                domeMat = new Material(bubbleShader) { name = "LavaBubbleDomeMat" };
                domeMat.SetFloat("_Glow", 1.55f);
            }
            else
            {
                var fallback = Shader.Find("Universal Render Pipeline/Unlit");
                domeMat = new Material(fallback) { name = "LavaBubbleDomeFallback" };
                domeMat.SetColor("_BaseColor", new Color(1.0f, 0.58f, 0.12f, 1f));
            }

            var addTemplate = Resources.Load<Material>("Pocket/ParticleAdditive");
            if (addTemplate)
            {
                ringMat = new Material(addTemplate) { name = "LavaBubbleRingMat" };
            }
            else
            {
                var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                ringMat = new Material(sh) { name = "LavaBubbleRingMat" };
                ringMat.SetFloat("_Surface", 1f);
                ringMat.SetFloat("_Blend", 2f);
                ringMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                ringMat.SetFloat("_DstBlend", (float)BlendMode.One);
                ringMat.SetFloat("_ZWrite", 0f);
                ringMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                ringMat.renderQueue = (int)RenderQueue.Transparent + 2;
            }
            var ringTex = PocketVfxTex.Ring();
            if (ringTex)
            {
                ringMat.SetTexture("_BaseMap", ringTex);
                ringMat.mainTexture = ringTex;
            }
            ringMat.SetColor("_BaseColor", new Color(1.25f, 0.62f, 0.14f, 0.92f));

            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? domeMat.shader;
            dropMat = new Material(unlit) { name = "LavaBubbleDropMat" };
            dropMat.SetColor("_BaseColor", new Color(1.35f, 0.72f, 0.18f, 1f));

            int count = positions.Count;
            for (int i = 0; i < count; i++)
            {
                Vector3 p = positions[i];
                float sizeRoll = (float)rng.NextDouble();
                float maxR = Mathf.Lerp(0.32f, 0.86f, sizeRoll * sizeRoll * 0.45f + sizeRoll * 0.55f);
                float maxH = maxR * Mathf.Lerp(0.68f, 0.88f, (float)rng.NextDouble());
                float dur = Mathf.Lerp(2.3f, 4.4f, (float)rng.NextDouble());
                // Stagger phases evenly across the full cycle so screenshots & live play always show swelling + popping bubbles!
                float startPhase = ((i + (float)rng.NextDouble() * 0.65f) / count) % 1f;

                var domeGo = new GameObject("BolhaLava", typeof(MeshFilter), typeof(MeshRenderer));
                domeGo.transform.SetParent(transform, false);
                domeGo.transform.position = p;
                domeGo.GetComponent<MeshFilter>().sharedMesh = domeMesh;
                var dr = domeGo.GetComponent<MeshRenderer>();
                dr.sharedMaterial = domeMat;
                dr.shadowCastingMode = ShadowCastingMode.Off;
                dr.receiveShadows = false;

                var ringGo = new GameObject("AnelBolhaLava", typeof(MeshFilter), typeof(MeshRenderer));
                ringGo.transform.SetParent(transform, false);
                ringGo.transform.position = p + Vector3.up * 0.045f;
                ringGo.GetComponent<MeshFilter>().sharedMesh = ringMesh;
                var rr = ringGo.GetComponent<MeshRenderer>();
                rr.sharedMaterial = ringMat;
                rr.shadowCastingMode = ShadowCastingMode.Off;
                rr.receiveShadows = false;

                int dropCount = sizeRoll > 0.45f ? 4 : 3;
                var drops = new Transform[dropCount];
                var dropVel = new Vector3[dropCount];
                for (int d = 0; d < dropCount; d++)
                {
                    var dGo = new GameObject("GotaLava", typeof(MeshFilter), typeof(MeshRenderer));
                    dGo.transform.SetParent(transform, false);
                    dGo.GetComponent<MeshFilter>().sharedMesh = dropMesh;
                    var mr = dGo.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = dropMat;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    drops[d] = dGo.transform;

                    float ang = (d / (float)dropCount) * Mathf.PI * 2f + (float)rng.NextDouble() * 1.1f;
                    float spd = Mathf.Lerp(0.75f, 1.85f, (float)rng.NextDouble()) * Mathf.Sqrt(maxR / 0.55f);
                    float up = Mathf.Lerp(2.1f, 3.6f, (float)rng.NextDouble()) * Mathf.Sqrt(maxR / 0.55f);
                    dropVel[d] = new Vector3(Mathf.Cos(ang) * spd, up, Mathf.Sin(ang) * spd);
                }

                bubbles.Add(new Bubble
                {
                    pos = p,
                    maxRadius = maxR,
                    maxHeight = maxH,
                    duration = dur,
                    phase = startPhase,
                    phaseOffset = startPhase,
                    dome = domeGo.transform,
                    domeRenderer = dr,
                    ring = ringGo.transform,
                    ringRenderer = rr,
                    drops = drops,
                    dropVel = dropVel
                });
            }

            // Immediately pose all bubbles so frame 0 / static captures show full lava simmering life
            TickBubbles(0.01f);
        }

        void Update()
        {
            if (bubbles.Count == 0) return;
            TickBubbles(Mathf.Min(Time.deltaTime, 0.05f));
        }

        public void TickBubbles(float dt)
        {
            elapsed += dt;
            for (int i = 0; i < bubbles.Count; i++)
            {
                var b = bubbles[i];
                float ph = (b.phaseOffset + elapsed / b.duration) % 1f;
                b.phase = ph;

                // Phase 0.00..0.64: Viscous molten dome swells out of the lava surface
                if (ph < 0.64f)
                {
                    float u = ph / 0.64f;
                    // Slow viscous start, plump acceleration toward peak stretch
                    float swell = Mathf.Sin(u * Mathf.PI * 0.5f);
                    float pulse = 1f + 0.05f * Mathf.Sin(u * 14f);
                    float rx = b.maxRadius * (0.20f + 0.80f * swell) * pulse;
                    float ry = b.maxHeight * (0.14f + 0.86f * Mathf.Pow(swell, 1.18f));

                    if (!b.domeRenderer.enabled) b.domeRenderer.enabled = true;
                    b.dome.position = b.pos + Vector3.down * (0.04f * (1f - swell));
                    b.dome.localScale = new Vector3(rx, ry, rx);

                    propBlock.Clear();
                    propBlock.SetFloat(StretchId, Mathf.SmoothStep(0.10f, 1.0f, u));
                    b.domeRenderer.SetPropertyBlock(propBlock);

                    // Soft warm halo ring hugs the base of the swelling dome near peak
                    bool showBaseRing = u > 0.45f;
                    b.ringRenderer.enabled = showBaseRing;
                    if (showBaseRing)
                    {
                        float ru = (u - 0.45f) / 0.55f;
                        float rr = rx * (1.02f + 0.14f * ru);
                        b.ring.localScale = new Vector3(rr, 1f, rr);
                        propBlock.Clear();
                        var c = new Color(1.1f, 0.44f, 0.08f, ru * 0.42f);
                        propBlock.SetColor(BaseColorId, c);
                        propBlock.SetColor(ColorId, c);
                        b.ringRenderer.SetPropertyBlock(propBlock);
                    }

                    for (int d = 0; d < b.drops.Length; d++)
                        if (b.drops[d].gameObject.activeSelf) b.drops[d].gameObject.SetActive(false);
                }
                // Phase 0.64..0.90: POP! Expanding bright glowing ring + molten lava droplets arcing into the air
                else if (ph < 0.90f)
                {
                    float p = (ph - 0.64f) / 0.26f;
                    if (b.domeRenderer.enabled) b.domeRenderer.enabled = false;

                    b.ringRenderer.enabled = true;
                    float ringRad = b.maxRadius * Mathf.Lerp(0.95f, 2.25f, 1f - (1f - p) * (1f - p));
                    b.ring.localScale = new Vector3(ringRad, 1f, ringRad);
                    float alpha = Mathf.Clamp01(1f - p) * 0.95f;
                    propBlock.Clear();
                    var rc = Color.Lerp(new Color(1.45f, 0.85f, 0.24f, alpha), new Color(1.0f, 0.30f, 0.04f, alpha * 0.5f), p);
                    propBlock.SetColor(BaseColorId, rc);
                    propBlock.SetColor(ColorId, rc);
                    b.ringRenderer.SetPropertyBlock(propBlock);

                    float tDrop = p * 0.68f;
                    const float gravity = 7.8f;
                    for (int d = 0; d < b.drops.Length; d++)
                    {
                        var drop = b.drops[d];
                        Vector3 v = b.dropVel[d];
                        Vector3 dp = b.pos + Vector3.up * (b.maxHeight * 0.65f) + new Vector3(v.x * tDrop, v.y * tDrop - 0.5f * gravity * tDrop * tDrop, v.z * tDrop);
                        bool alive = dp.y >= b.pos.y - 0.05f && p < 0.88f;
                        if (drop.gameObject.activeSelf != alive) drop.gameObject.SetActive(alive);
                        if (alive)
                        {
                            drop.position = dp;
                            float s = Mathf.Lerp(0.11f, 0.045f, p) * Mathf.Clamp(b.maxRadius / 0.55f, 0.75f, 1.35f);
                            drop.localScale = new Vector3(s, s * 1.35f, s);
                        }
                    }
                }
                // Phase 0.90..1.00: Brief calm before next bubble wells up
                else
                {
                    if (b.domeRenderer.enabled) b.domeRenderer.enabled = false;
                    if (b.ringRenderer.enabled) b.ringRenderer.enabled = false;
                    for (int d = 0; d < b.drops.Length; d++)
                        if (b.drops[d].gameObject.activeSelf) b.drops[d].gameObject.SetActive(false);
                }

                bubbles[i] = b;
            }
        }

        void OnDestroy()
        {
            if (domeMesh) Destroy(domeMesh);
            if (ringMesh) Destroy(ringMesh);
            if (dropMesh) Destroy(dropMesh);
            if (domeMat) Destroy(domeMat);
            if (ringMat) Destroy(ringMat);
            if (dropMat) Destroy(dropMat);
        }

        static Mesh BuildDomeMesh(int slices, int stacks)
        {
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            // Start slightly below y=0 (-12 deg) so the bubble dome sinks smoothly into the lava without floating edges
            for (int st = 0; st <= stacks; st++)
            {
                float v = st / (float)stacks;
                float phi = Mathf.Lerp(-0.18f, Mathf.PI * 0.5f, v);
                float y = Mathf.Sin(phi);
                float r = Mathf.Cos(phi);
                for (int sl = 0; sl <= slices; sl++)
                {
                    float u = sl / (float)slices;
                    float theta = u * Mathf.PI * 2f;
                    float x = Mathf.Cos(theta) * r;
                    float z = Mathf.Sin(theta) * r;
                    verts.Add(new Vector3(x, y, z));
                    norms.Add(new Vector3(x, Mathf.Max(0.08f, y), z).normalized);
                }
            }
            int stride = slices + 1;
            for (int st = 0; st < stacks; st++)
                for (int sl = 0; sl < slices; sl++)
                {
                    int a = st * stride + sl;
                    int b = a + stride;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            var m = new Mesh { name = "LavaBubbleDomeMesh" };
            m.SetVertices(verts);
            m.SetNormals(norms);
            m.SetTriangles(tris, 0);
            return m;
        }

        static Mesh BuildRingMesh(int segs, float innerR, float outerR)
        {
            var verts = new List<Vector3>((segs + 1) * 2);
            var uvs = new List<Vector2>((segs + 1) * 2);
            var tris = new List<int>(segs * 6);
            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                verts.Add(new Vector3(c * innerR, 0f, s * innerR));
                uvs.Add(new Vector2(0.5f + c * 0.34f, 0.5f + s * 0.34f));
                verts.Add(new Vector3(c * outerR, 0f, s * outerR));
                uvs.Add(new Vector2(0.5f + c * 0.49f, 0.5f + s * 0.49f));
            }
            for (int i = 0; i < segs; i++)
            {
                int k = i * 2;
                tris.Add(k); tris.Add(k + 2); tris.Add(k + 1);
                tris.Add(k + 1); tris.Add(k + 2); tris.Add(k + 3);
            }
            var m = new Mesh { name = "LavaBubbleRingMesh" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return m;
        }

        static Mesh BuildSphereMesh(int slices, int stacks)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int st = 0; st <= stacks; st++)
            {
                float phi = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, st / (float)stacks);
                float y = Mathf.Sin(phi), r = Mathf.Cos(phi);
                for (int sl = 0; sl <= slices; sl++)
                {
                    float theta = (sl / (float)slices) * Mathf.PI * 2f;
                    verts.Add(new Vector3(Mathf.Cos(theta) * r, y, Mathf.Sin(theta) * r));
                }
            }
            int stride = slices + 1;
            for (int st = 0; st < stacks; st++)
                for (int sl = 0; sl < slices; sl++)
                {
                    int a = st * stride + sl;
                    int b = a + stride;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            var m = new Mesh { name = "LavaDropMesh" };
            m.SetVertices(verts);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            return m;
        }
    }
}
