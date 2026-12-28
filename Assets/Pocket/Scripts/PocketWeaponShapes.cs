using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        static readonly System.Collections.Generic.Dictionary<string, Mesh> toolMeshes = new();
        // Geometria própria: ferramentas reconhecíveis, sem depender da Asset Store.
        Transform BuildNamedWeapon(string name, Transform parent, string tint)
        {
            var root = new GameObject("Arma").transform;
            root.SetParent(parent, false);
            var steel = WeaponMaterial("toolsteel" + tint, null, Color.Lerp(Ink("A6BCCB"), Ink(tint), .25f), null);
            var edge = WeaponMaterial("tooledge", null, Ink("E0ECF3"), null);
            var wood = WeaponMaterial("toolwood", null, Ink("704326"), null);
            var brass = WeaponMaterial("toolbrass", null, Ink("D8B25A"), null);
            void Box(string label, Vector3 pos, Vector3 size, Material material)
            {
                var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
                part.name = label; part.transform.SetParent(root, false);
                part.transform.localPosition = pos; part.transform.localScale = size;
                part.GetComponent<Renderer>().sharedMaterial = material;
                Destroy(part.GetComponent<Collider>());
            }
            void Profile(string label, Vector2[] outline, float depth, Material material)
            {
                string key = name + label;
                if (!toolMeshes.TryGetValue(key, out var mesh))
                {
                // Outline convex: two triangle fans and side faces.
                int n = outline.Length;
                var vertices = new Vector3[n * 2];
                for (int i = 0; i < n; i++) { vertices[i] = new Vector3(outline[i].x, outline[i].y, -depth / 2); vertices[i+n] = new Vector3(outline[i].x, outline[i].y, depth / 2); }
                var triangles = new System.Collections.Generic.List<int>();
                for (int i = 1; i < n-1; i++) { triangles.AddRange(new[] { 0, i+1, i, n, n+i, n+i+1 }); }
                for (int i = 0; i < n; i++) { int j = (i+1)%n; triangles.AddRange(new[] { i, j, n+j, i, n+j, n+i }); }
                mesh = new Mesh { name = label, vertices = vertices, triangles = triangles.ToArray() };
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                toolMeshes[key] = mesh;
                }
                var part = new GameObject(label); part.transform.SetParent(root, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            if (name == "scimitar")
            {
                Box("Punho", new Vector3(0, -.07f, 0), new Vector3(.09f, .26f, .08f), wood);
                Box("Guarda", new Vector3(0, .09f, 0), new Vector3(.32f, .055f, .095f), brass);
                Profile("Lâmina curva", new[] { new Vector2(-.07f,.12f), new Vector2(.07f,.12f), new Vector2(.12f,.46f), new Vector2(.34f,.98f), new Vector2(.08f,.79f), new Vector2(-.08f,.4f) }, .055f, steel);
                Profile("Fio", new[] { new Vector2(-.07f,.12f), new Vector2(-.08f,.4f), new Vector2(.08f,.79f), new Vector2(.34f,.98f), new Vector2(.06f,.75f), new Vector2(-.10f,.4f) }, .058f, edge);
            }
            else
            {
                bool scythe = name == "scythe";
                float top = scythe ? 1.25f : .78f;
                Box("Cabo", new Vector3(0, (top-.4f)/2, 0), new Vector3(.075f, top+.4f, .075f), wood);
                Box("Virola", new Vector3(0, top-.04f, 0), new Vector3(.13f,.17f,.13f), brass);
                if (scythe)
                {
                    Profile("Foice", new[] { new Vector2(-.06f,top+.08f), new Vector2(.42f,top+.04f), new Vector2(.78f,top-.22f), new Vector2(.98f,top-.69f), new Vector2(.55f,top-.23f), new Vector2(0,top-.10f) }, .065f, steel);
                }
                else
                {
                    Profile("Ponta esquerda", new[] { new Vector2(-.04f,top+.08f), new Vector2(-.42f,top-.02f), new Vector2(-.62f,top-.28f), new Vector2(-.27f,top-.13f), new Vector2(-.04f,top-.10f) }, .10f, steel);
                    Profile("Ponta direita", new[] { new Vector2(.04f,top-.10f), new Vector2(.27f,top-.13f), new Vector2(.62f,top-.28f), new Vector2(.42f,top-.02f), new Vector2(.04f,top+.08f) }, .10f, steel);
                }
            }
            return root;
        }

        static void AddSupportGrip(Transform weapon, Transform character, bool bow)
        {
            var bones = character.GetComponentsInChildren<Transform>();
            var grip = weapon.gameObject.AddComponent<PocketSupportGrip>();
            grip.shoulder = bones.FirstOrDefault(t => t.name == "upperarm.l");
            grip.elbow = bones.FirstOrDefault(t => t.name == "lowerarm.l");
            grip.hand = bones.FirstOrDefault(t => t.name == "handslot.l");
            grip.mainShoulder = bones.FirstOrDefault(t => t.name == "upperarm.r");
            grip.mainElbow = bones.FirstOrDefault(t => t.name == "lowerarm.r");
            grip.mainHand = bones.FirstOrDefault(t => t.name == "handslot.r");
            grip.character = character;
            grip.bow = bow;
            grip.outwardBlade = weapon.Find("Foice") != null;
        }
    }

    // Ajuste posterior à animação: a mão de apoio acompanha o cabo durante os golpes.
    [DefaultExecutionOrder(30)]
    public sealed class PocketSupportGrip : MonoBehaviour
    {
        public Transform shoulder, elbow, hand, character, mainShoulder, mainElbow, mainHand;
        public bool bow, outwardBlade;
        void LateUpdate() => Apply();
        public void Apply()
        {
            if (!shoulder || !elbow || !hand || !mainHand || bow) return;
            // Centro da guarda à frente do peito; acompanha a elevação da mão no clipe de ataque.
            var side = (mainShoulder.position - shoulder.position).normalized;
            var center = (mainShoulder.position + shoulder.position) * .5f;
            float lift = Mathf.Clamp(Vector3.Dot(mainHand.position - center, character.up), -.42f, .35f);
            var mainTarget = center + character.up * lift + character.forward * .35f + side * .12f;
            var axis = (character.up + side * .4f).normalized;
            var rest = Quaternion.LookRotation(Vector3.Cross(axis, character.right), axis);
            if (outwardBlade) rest *= Quaternion.Euler(0, 180, 0);
            bool striking = false;
            if (!pose) pose = character.GetComponent<PocketWeaponPose>();
            if (pose && pose.active && PocketSwing.Sample(pose.kind, pose.combo, pose.U, out var swing))
            {
                float arm = Vector3.Distance(mainShoulder.position, mainElbow.position) + Vector3.Distance(mainElbow.position, mainHand.position);
                var goal = center + character.rotation * (swing.pos * arm);
                var along = (character.rotation * swing.dir).normalized;
                var edge = Vector3.Cross(character.rotation * swing.plane, along).normalized;
                mainTarget = Vector3.Lerp(mainTarget, goal, swing.weight);
                rest = Quaternion.Slerp(rest, Quaternion.LookRotation(Vector3.Cross(edge, along), along), swing.weight);
                striking = pose.U > .74f && pose.U < 1.3f;
            }
            Solve(mainShoulder, mainElbow, mainHand, mainTarget);
            transform.rotation = rest;
            Solve(shoulder, elbow, hand, transform.position + transform.up * .15f);
            Trail(striking);
        }

        PocketWeaponPose pose;
        TrailRenderer trail;

        // Rastro na ponta da arma: é o que deixa o movimento legível na tela pequena.
        void Trail(bool on)
        {
            if (!trail)
            {
                if (!on) return;
                float tip = .5f;
                foreach (var filter in GetComponentsInChildren<MeshFilter>())
                {
                    if (!filter.sharedMesh) continue;
                    var b = filter.sharedMesh.bounds;
                    for (int c = 0; c < 8; c++)
                    {
                        var corner = b.center + Vector3.Scale(b.extents, new Vector3((c & 1) * 2 - 1, (c & 2) - 1, (c & 4) / 2 - 1));
                        tip = Mathf.Max(tip, transform.InverseTransformPoint(filter.transform.TransformPoint(corner)).y);
                    }
                }
                var go = new GameObject("RastroDaArma");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0, tip * .82f, 0);
                trail = go.AddComponent<TrailRenderer>();
                trail.material = PocketFx.Mat(true, PocketFx.SoftDot(), "swingtrail");
                trail.time = .16f;
                trail.minVertexDistance = .04f;
                trail.widthCurve = AnimationCurve.Linear(0, .46f, 1, .04f);
                trail.startColor = new Color(.95f, .9f, .75f, .85f);
                trail.endColor = new Color(.9f, .7f, .35f, 0f);
                trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                trail.Clear();
            }
            trail.emitting = on;
        }
        static void Solve(Transform shoulder, Transform elbow, Transform hand, Vector3 target)
        {
            for (int i = 0; i < 12; i++)
            {
                elbow.rotation = Quaternion.FromToRotation(hand.position - elbow.position, target - elbow.position) * elbow.rotation;
                shoulder.rotation = Quaternion.FromToRotation(hand.position - shoulder.position, target - shoulder.position) * shoulder.rotation;
            }
        }
    }
}
