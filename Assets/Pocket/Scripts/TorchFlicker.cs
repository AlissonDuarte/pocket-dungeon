using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon.Art
{
    // One cheap loop makes every torch light breathe a little, like a real flame.
    public sealed class TorchFlicker : MonoBehaviour
    {
        static TorchFlicker runner;
        readonly List<(Light light, float strength, float seed)> lights = new();

        public static void Add(Light light)
        {
            if (!runner)
            {
                var go = new GameObject("Chamas das tochas");
                DontDestroyOnLoad(go);
                runner = go.AddComponent<TorchFlicker>();
            }
            runner.lights.Add((light, light.intensity, Random.value * 100f));
        }

        void Update()
        {
            float t = Time.time;
            for (int i = lights.Count - 1; i >= 0; i--)
            {
                var (light, strength, seed) = lights[i];
                if (!light) { lights.RemoveAt(i); continue; }
                float wave = Mathf.Sin(t * 7.3f + seed) * .05f + Mathf.Sin(t * 13.1f + seed * 1.7f) * .035f
                    + (Mathf.PerlinNoise(t * 3.2f, seed) - .5f) * .12f;
                light.intensity = strength * (1f + wave);
            }
        }
    }
}
