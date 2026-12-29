using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon.Art
{
    // One cheap loop makes every torch light breathe a little, like a real flame.
    // Perlin noise per light (own seed, so they never pulse together): intensity about ±12%
    // and a tiny position jitter (±3 cm) so the shadows and highlights wobble. No allocations per frame.
    public sealed class TorchFlicker : MonoBehaviour
    {
        struct Flame
        {
            public Light light;
            public Transform transform;
            public Vector3 basePosition;
            public float strength, seed, jitter;
        }

        static TorchFlicker runner;
        readonly List<Flame> lights = new();

        public static void Add(Light light, float jitter = .03f)
        {
            if (!light) return;
            if (!runner)
            {
                var go = new GameObject("Chamas das tochas");
                DontDestroyOnLoad(go);
                runner = go.AddComponent<TorchFlicker>();
            }
            runner.lights.Add(new Flame
            {
                light = light,
                transform = light.transform,
                basePosition = light.transform.localPosition,
                strength = light.intensity,
                seed = Random.value * 100f,
                jitter = jitter
            });
        }

        void Update()
        {
            float t = Time.time * 6f;
            for (int i = lights.Count - 1; i >= 0; i--)
            {
                var f = lights[i];
                if (!f.light) { lights.RemoveAt(i); continue; }
                float noise = Mathf.PerlinNoise(t, f.seed) * 2f - 1f;
                float fast = Mathf.Sin(t * 2.2f + f.seed) * .25f;
                f.light.intensity = Mathf.Max(.05f, f.strength * (1f + (noise * .75f + fast * .25f) * .12f));
                if (f.jitter <= 0f) continue;
                float jx = (Mathf.PerlinNoise(t * .8f, f.seed + 31f) * 2f - 1f) * f.jitter;
                float jy = (Mathf.PerlinNoise(t * .8f, f.seed + 67f) * 2f - 1f) * f.jitter;
                f.transform.localPosition = f.basePosition + new Vector3(jx, jy, 0f);
            }
        }
    }
}
