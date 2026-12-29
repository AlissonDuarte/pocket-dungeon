using UnityEngine;

namespace PocketDungeon.Art
{
    /// <summary>
    /// Gera partículas ambientes procedurais URP por livro (zero dependência de prefabs externos):
    /// 1: Poeira dourada | 2: Vaga-lumes + bruma | 3: Poeira mineral/faíscas | 4: Areia ao vento |
    /// 5: Nevasca | 6: Esporos + neblina rasteira | 7: Brasas e cinzas subindo | 8: Pó estelar.
    /// </summary>
    public class BookAmbientParticles : MonoBehaviour
    {
        private GameObject _root;
        private static Texture2D _softDot;

        private static Texture2D SoftDot()
        {
            if (_softDot != null) return _softDot;
            const int sz = 64;
            _softDot = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[sz * sz];
            float c = (sz - 1) * 0.5f;
            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c;
                float a = Mathf.Clamp01(1f - d);
                a = a * a * (3f - 2f * a);
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
            _softDot.SetPixels(px);
            _softDot.Apply();
            return _softDot;
        }

        public void BuildForBook(int bookIndex, Vector3 center, float areaRadius = 18f)
        {
            Clear();
            _root = new GameObject($"AmbientVFX_Book0{bookIndex}");
            _root.transform.SetParent(transform, false);
            _root.transform.position = center;

            switch (Mathf.Clamp(bookIndex, 1, 8))
            {
                case 1: // Cripta: poeira dourada lenta
                    SpawnEmitter("DustMotes", areaRadius, 45, 0.08f, 0.18f, 0.25f, new Color(1f, 0.86f, 0.60f, 0.55f), new Vector3(0.15f, 0.12f, 0.15f), 0.5f, 4.5f, false);
                    break;
                case 2: // Pântano: vaga-lumes verde-limão + bruma baixa
                    SpawnEmitter("Fireflies", areaRadius, 70, 0.12f, 0.26f, 0.45f, new Color(0.78f, 1f, 0.35f, 0.95f), new Vector3(0.4f, 0.35f, 0.4f), 0.4f, 3.2f, true);
                    SpawnGroundMist("SwampMist", areaRadius, 42, 4.1f, new Color(0.35f, 0.56f, 0.40f, 0.39f));
                    break;
                case 3: // Minas: poeira mineral + faíscas sutis
                    SpawnEmitter("CaveDust", areaRadius, 60, 0.08f, 0.16f, 0.35f, new Color(0.78f, 0.72f, 0.62f, 0.48f), new Vector3(0.1f, -0.35f, 0.1f), 2.5f, 6.0f, false);
                    SpawnEmitter("CrystalSparks", areaRadius, 36, 0.10f, 0.20f, 0.25f, new Color(0.35f, 0.90f, 1f, 0.90f), new Vector3(0.2f, 0.25f, 0.2f), 0.6f, 3.5f, true);
                    break;
                case 4: // Areias: grãos de areia soprando horizontalmente
                    SpawnEmitter("SandWind", areaRadius, 90, 0.07f, 0.16f, 2.4f, new Color(0.95f, 0.80f, 0.54f, 0.55f), new Vector3(2.8f, 0.15f, 0.9f), 0.3f, 3.5f, false);
                    break;
                case 5: // Gelo: nevasca diagonal contínua
                    SpawnEmitter("Snowflakes", areaRadius, 145, 0.10f, 0.22f, 2.2f, new Color(0.92f, 0.97f, 1f, 0.88f), new Vector3(1.6f, -2.6f, 0.8f), 4.5f, 8.5f, false);
                    break;
                case 6: // Floresta Assombrada: poucos esporos sutis e neblina bem leve (espíritos concentram nos círculos rúnicos)
                    SpawnEmitter("ForestSpores", areaRadius, 7, 0.05f, 0.11f, 0.25f, new Color(0.42f, 0.88f, 1f, 0.45f), new Vector3(0.15f, 0.22f, 0.15f), 0.3f, 2.8f, true);
                    SpawnGroundMist("ForestMist", areaRadius, 12, 4.2f, new Color(0.24f, 0.36f, 0.50f, 0.09f));
                    break;
                case 7: // Forja Vulcânica: brasas incandescentes subindo + cinzas + fumaça quente
                    SpawnEmitter("Embers", areaRadius, 115, 0.10f, 0.24f, 1.45f, new Color(1f, 0.50f, 0.12f, 0.98f), new Vector3(0.45f, 1.85f, 0.45f), 0.2f, 2.2f, true);
                    SpawnEmitter("Ash", areaRadius, 55, 0.08f, 0.16f, 0.65f, new Color(0.28f, 0.22f, 0.22f, 0.60f), new Vector3(0.3f, 0.85f, 0.3f), 0.4f, 3.5f, false);
                    SpawnGroundMist("LavaHeatFog", areaRadius, 32, 4.2f, new Color(0.68f, 0.20f, 0.09f, 0.22f));
                    break;
                case 8: // Torre do Cartógrafo: pó estelar dourado e azul-celeste
                    SpawnEmitter("StarDustGold", areaRadius, 70, 0.10f, 0.20f, 0.35f, new Color(1f, 0.85f, 0.45f, 0.92f), new Vector3(0.2f, 0.28f, 0.2f), 0.4f, 4.5f, true);
                    SpawnEmitter("StarDustBlue", areaRadius, 50, 0.09f, 0.18f, 0.30f, new Color(0.45f, 0.84f, 1f, 0.88f), new Vector3(-0.2f, 0.22f, 0.2f), 0.5f, 4.5f, true);
                    break;
            }
        }

        public void MoveTo(Vector3 center, float simulateSeconds = 0f)
        {
            if (_root == null) return;
            _root.transform.position = center;
            if (simulateSeconds > 0f)
            {
                foreach (var ps in _root.GetComponentsInChildren<ParticleSystem>())
                {
                    ps.Simulate(simulateSeconds, true, true);
                    ps.Play();
                }
            }
        }

        public void Clear()
        {
            if (_root != null)
            {
                if (Application.isPlaying) Destroy(_root);
                else DestroyImmediate(_root);
                _root = null;
            }
        }

        private void SpawnEmitter(string name, float radius, int rate, float minSize, float maxSize, float speed, Color color, Vector3 velocity, float minY, float maxY, bool additiveGlow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = new Vector3(0f, (minY + maxY) * 0.5f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = color;
            main.maxParticles = Mathf.Max(120, rate * 6);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var em = ps.emission;
            em.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(radius * 2f, Mathf.Max(0.5f, maxY - minY), radius * 2f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(velocity.x * 0.6f, velocity.x * 1.4f);
            vel.y = new ParticleSystem.MinMaxCurve(velocity.y * 0.7f, velocity.y * 1.3f);
            vel.z = new ParticleSystem.MinMaxCurve(velocity.z * 0.6f, velocity.z * 1.4f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(color.a, 0.2f), new GradientAlphaKey(color.a, 0.8f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = grad;

            ConfigureParticleRenderer(go.GetComponent<ParticleSystemRenderer>(), additiveGlow);
            ps.Play();
        }

        private void SpawnGroundMist(string name, float radius, int rate, float size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.transform.localPosition = new Vector3(0f, 0.55f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.75f, size * 1.3f);
            main.startColor = color;
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var em = ps.emission;
            em.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(radius * 2f, 0.6f, radius * 2f);

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(color.a, 0.3f), new GradientAlphaKey(color.a * 0.8f, 0.7f), new GradientAlphaKey(0f, 1f) }
            );
            colLife.color = grad;

            ConfigureParticleRenderer(go.GetComponent<ParticleSystemRenderer>(), false);
            ps.Play();
        }

        private static void ConfigureParticleRenderer(ParticleSystemRenderer r, bool additive)
        {
            if (r == null) return;
            var template = Resources.Load<Material>(additive ? "Pocket/ParticleAdditive" : "Pocket/ParticleAlpha");
            Material mat;
            if (template != null)
            {
                mat = new Material(template);
            }
            else
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
                if (sh == null) return;
                mat = new Material(sh);
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", additive ? 2f : 0f);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = 3000;
            }
            var dot = SoftDot();
            mat.SetTexture("_BaseMap", dot);
            mat.mainTexture = dot;
            mat.SetColor("_BaseColor", additive ? Color.white * 1.45f : Color.white);
            r.sharedMaterial = mat;
        }
    }
}
