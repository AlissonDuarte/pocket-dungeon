using UnityEngine;

namespace PocketDungeon
{
    // Raio do cajado: linha quebrada que treme por um instante e some. Halo azul fino e miolo claro.
    public sealed class PocketBolt : MonoBehaviour
    {
        const float Life = .17f;
        static Texture2D ribbon;

        LineRenderer[] lines;
        Vector3 from, to;
        float age, width, jitterClock;

        public static void Cast(Transform world, Vector3 from, Vector3 to, float width, int branches)
        {
            var bolt = new GameObject("Raio").AddComponent<PocketBolt>();
            bolt.transform.SetParent(world, false);
            bolt.from = from; bolt.to = to; bolt.width = width;
            bolt.lines = new LineRenderer[2 + branches];
            for (int i = 0; i < bolt.lines.Length; i++)
            {
                var line = new GameObject("Traco").AddComponent<LineRenderer>();
                line.transform.SetParent(bolt.transform, false);
                line.material = PocketFx.Mat(true, Ribbon(), "bolt");
                line.textureMode = LineTextureMode.Stretch;
                line.numCapVertices = 2;
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bolt.lines[i] = line;
            }
            bolt.Shape();
        }

        static Texture2D Ribbon()
        {
            if (ribbon) return ribbon;
            ribbon = new Texture2D(2, 32, TextureFormat.RGBA32, false) { name = "raio", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
            {
                float d = Mathf.Abs(y - 15.5f) / 15.5f;
                var c = new Color(1, 1, 1, Mathf.Pow(1f - d, 1.6f));
                ribbon.SetPixel(0, y, c); ribbon.SetPixel(1, y, c);
            }
            ribbon.Apply();
            return ribbon;
        }

        void Shape()
        {
            const int points = 11;
            var along = to - from;
            var side = Vector3.Cross(Vector3.up, along).normalized;
            var path = new Vector3[points];
            for (int i = 0; i < points; i++)
            {
                float t = i / (points - 1f), bell = Mathf.Sin(t * Mathf.PI);
                path[i] = from + along * t + (side * Random.Range(-.34f, .34f) + Vector3.up * Random.Range(-.2f, .2f)) * bell;
            }
            for (int i = 0; i < 2; i++) { lines[i].positionCount = points; lines[i].SetPositions(path); }
            for (int i = 2; i < lines.Length; i++)
            {
                int start = Random.Range(2, points - 3);
                var tip = path[start] + along.normalized * .7f + side * ((i % 2 == 0 ? 1 : -1) * Random.Range(.35f, .7f));
                lines[i].positionCount = 3;
                lines[i].SetPositions(new[] { path[start], Vector3.Lerp(path[start], tip, .5f) + Vector3.up * Random.Range(-.2f, .2f), tip });
            }
        }

        void Update()
        {
            age += Time.deltaTime;
            jitterClock += Time.deltaTime;
            if (age >= Life) { Destroy(gameObject); return; }
            if (jitterClock >= .05f) { jitterClock = 0; Shape(); }
            float fade = 1f - age / Life * (age / Life);
            for (int i = 0; i < lines.Length; i++)
            {
                bool core = i == 1;
                float w = width * (i == 0 ? 1f : core ? .3f : .35f) * fade;
                var colour = core ? new Color(.95f, .98f, 1f, fade) : new Color(.35f, .62f, 1f, .9f * fade);
                lines[i].startWidth = w; lines[i].endWidth = i >= 2 ? w * .2f : w;
                lines[i].startColor = lines[i].endColor = colour;
            }
        }
    }
}
