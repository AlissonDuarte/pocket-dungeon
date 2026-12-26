using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon
{
    // Ground warnings: a faint shape that fills up until the blow lands, as in the original.
    public sealed partial class PocketGame
    {
        readonly Dictionary<Color, Material> warningInks = new();
        readonly Dictionary<int, Mesh> warningRings = new();

        Material WarningInk(Color color)
        {
            if (warningInks.TryGetValue(color, out var mat) && mat) return mat;
            var source = Resources.Load<Material>("Pocket/DecalAlpha");
            mat = source ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", color);
            return warningInks[color] = mat;
        }
        Transform PaintWarning(GameObject mark, bool friendly, bool line)
        {
            var tint = friendly ? new Color(.45f, .82f, 1f) : new Color(1f, .15f, .1f);
            var face = mark.GetComponent<MeshRenderer>();
            face.sharedMaterial = WarningInk(new Color(tint.r, tint.g, tint.b, .24f));
            face.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var fill = Instantiate(mark, mark.transform);
            fill.name = "Contagem";
            fill.transform.localRotation = Quaternion.identity;
            fill.transform.localPosition = new Vector3(0, .3f, line ? -.475f : 0);
            fill.transform.localScale = new Vector3(line ? 1 : .05f, 1, .05f);
            fill.GetComponent<MeshRenderer>().sharedMaterial = WarningInk(new Color(tint.r, tint.g + .05f, tint.b, .42f));
            return fill.transform;
        }
        void GrowWarning(Strike s)
        {
            if (!s.fill) return;
            float k = Mathf.Lerp(.05f, 1, 1 - s.delay / s.lead);
            if (s.line)
            {
                s.fill.localScale = new Vector3(1, 1, k);
                s.fill.localPosition = new Vector3(0, .3f, (k - 1) * .5f);
                return;
            }
            if (s.inner > 0)
            {
                // Safe centre: show the ring that really hurts.
                var ring = WarningRing(s.inner / s.width);
                s.mark.GetComponent<MeshFilter>().sharedMesh = ring;
                s.fill.GetComponent<MeshFilter>().sharedMesh = ring;
                s.fill.gameObject.SetActive(s.delay < s.lead * .5f);
                k = 1;
            }
            s.fill.localScale = new Vector3(k, 1, k);
        }
        Mesh WarningRing(float hole)
        {
            int key = Mathf.RoundToInt(hole * 100);
            if (warningRings.TryGetValue(key, out var mesh) && mesh) return mesh;
            const int segs = 48;
            var verts = new Vector3[(segs + 1) * 2]; var tris = new int[segs * 6];
            for (int i = 0; i <= segs; i++)
            {
                float a = i * Mathf.PI * 2 / segs; var ray = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * .5f;
                verts[i * 2] = ray * hole; verts[i * 2 + 1] = ray;
                if (i == segs) continue;
                int k = i * 6, v = i * 2;
                tris[k] = v; tris[k + 1] = v + 1; tris[k + 2] = v + 3; tris[k + 3] = v; tris[k + 4] = v + 3; tris[k + 5] = v + 2;
            }
            mesh = new Mesh { vertices = verts, triangles = tris }; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return warningRings[key] = mesh;
        }
    }
}