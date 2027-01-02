using System;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // Visual das armas: uma linha por peça de atlas.gear[livro].arma[nível].
    // "model" é do KayKit Fantasy Weapons Bits (CC0, no repositório). "store" é um prefab
    // opcional da Asset Store em Assets/AssetStoreLocal (fora do git): sem ele vale o KayKit.
    public sealed partial class PocketGame
    {
        readonly struct WeaponLook
        {
            public readonly string model, tint, store;
            public readonly float grip, scale;
            public readonly bool flip, twoHands;
            public WeaponLook(string model, string tint = "FFFFFF", string store = null, float grip = .14f, bool flip = false, bool twoHands = false, float scale = 1f)
            { this.model = model; this.tint = tint; this.store = store; this.grip = grip; this.flip = flip; this.twoHands = twoHands; this.scale = scale; }
        }

        static readonly WeaponLook[] WeaponLooks =
        {
            new("sword_A"), new("sword_B", "C9D6E8"), new("sword_C", "F2D27A", "w_cripta", scale: 1.45f),
            new("sword_A", "A9C78A"), new("dagger_A", "8FD18A"), new("wand_A", "C79BEA", "w_bruxa", .18f),
            new("pickaxe", twoHands: true), new("hammer_A", "D8C3A5", twoHands: true), new("spear_A", "F0B46A", "w_broca", .42f, twoHands: true, scale: 1.25f),
            new("scimitar"), new("sword_B", "FFD45E"), new("staff_A", "F5C85A", "w_farao", .24f, twoHands: true, scale: 1.4f),
            new("sword_B", "8FD8FF"), new("dagger_B", "DCE6F2"), new("spear_A", "A7DCFF", "w_estaca", .28f, twoHands: true, scale: 1.2f),
            new("scythe", "B9AFA0", twoHands: true), new("fistweapon_B", "D9A66B"), new("staff_B", "9CCB7A", twoHands: true),
            new("sword_A", "FF9A5C"), new("dagger_B", "FF7A55"), new("hammer_C", "FFB070", "w_martelo", .2f, twoHands: true, scale: 1.3f),
            new("dagger_A", "E8F0FF"), new("halberd", "C8D2E0", twoHands: true), new("sword_E", "9FE8E0", "w_mapa", twoHands: true),
        };

        int BookWeaponIndex => journal.equippedBook[0] < 0 ? 0 : journal.equippedBook[0] * 3 + Mathf.Clamp(journal.equippedTier[0], 0, 2);
        bool AllowsShield(string arm) => FindWare(arm) is { } ware ? ArmTypes[ware.kind].oneHand : !WeaponLooks[BookWeaponIndex].twoHands;

        Transform runWeapon, hubWeapon;
        readonly System.Collections.Generic.Dictionary<string, Material> weaponMats = new();

        void RefreshHeroWeapons()
        {
            if (costume) runWeapon = HoldWeapon(costume, runWeapon);
            if (hubHero) hubWeapon = HoldWeapon(hubHero, hubWeapon);
        }

        Transform HoldWeapon(Transform character, Transform previous)
        {
            if (previous) { previous.gameObject.SetActive(false); Destroy(previous.gameObject); }
            var bones = character.GetComponentsInChildren<Transform>();
            var hand = bones.FirstOrDefault(t => t.name == "handslot.r");
            var off = bones.FirstOrDefault(t => t.name == "handslot.l");
            if (!hand) return null;
            foreach (Transform child in hand)
                if (child.name == "Arma") { child.name = "Velha"; child.gameObject.SetActive(false); Destroy(child.gameObject); }
            if (off)
                foreach (Transform child in off)
                    if (child.name == "ArmaEsq") { child.name = "Velha"; child.gameObject.SetActive(false); Destroy(child.gameObject); }

            bool hub = character == hubHero;
            var ware = FindWare(hub ? journal.arm : runArm);
            var kind = ware != null ? (ArmKind)ware.kind : ArmKind.Sword;
            bool oneHand = AllowsShield(hub ? journal.arm : runArm);
            var shield = oneHand ? FindWare(hub ? journal.shield : runShield) : null;
            HideBakedSword(character);
            ShowBakedShield(character, oneHand && shield == null);
            if (off && shield != null) Hold(BuildWare(shield, off));

            if (ware == null)
            {
                return BuildHeldWeapon(BookWeaponIndex, hand, character);
            }
            if (kind == ArmKind.Bow && off) return Hold(BuildWare(ware, off));
            if ((kind == ArmKind.Daggers || kind == ArmKind.Fists) && off) Hold(BuildWare(ware, off));
            var held = BuildWare(ware, hand);
            if (held) held.localScale = Vector3.one * HandWeaponScale(hand);
            if (held && !oneHand && kind != ArmKind.Daggers && kind != ArmKind.Fists) AddSupportGrip(held, character, kind == ArmKind.Bow);
            return held;

            Transform Hold(Transform item)
            {
                if (item) { item.name = "ArmaEsq"; item.localScale = Vector3.one * HandWeaponScale(off); }
                return item;
            }
        }

        static float HandWeaponScale(Transform slot) => slot && slot.lossyScale.x > 10f ? .01f : 1f;

        // Arma ou escudo da loja, com o punho na origem.
        Transform BuildWare(Ware ware, Transform parent)
        {
            var asset = Resources.Load<GameObject>("Pocket/Models/weapons/" + ware.model);
            if (!asset) return null;
            var root = new GameObject("Arma").transform;
            root.SetParent(parent, false);
            var body = Instantiate(asset, root, false).transform;
            var texture = Resources.Load<Texture2D>("Pocket/Models/weapons/weapons_bits_texture");
            // Os arcos vêm com esqueleto para a corda; aqui a malha parada basta e tem limites confiáveis.
            foreach (var skinned in body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var holder = skinned.gameObject;
                var mesh = skinned.sharedMesh;
                var materials = skinned.sharedMaterials;
                DestroyImmediate(skinned);
                holder.AddComponent<MeshFilter>().sharedMesh = mesh;
                holder.AddComponent<MeshRenderer>().sharedMaterials = materials;
            }
            var tint = Color.Lerp(Color.white, Ink(ware.tint), .75f);
            foreach (var renderer in body.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => WeaponMaterial("kk" + ware.tint, texture, tint, null)).ToArray();
            return root;
        }

        // O escudo que vem soldado no herói é a maior peça solta presa ao antebraço esquerdo.
        Mesh shieldlessHero;

        void ShowBakedShield(Transform character, bool show)
        {
            var skin = character.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin || !swordlessHero) return;
            if (!shieldlessHero) shieldlessHero = RemoveShield(skin, swordlessHero);
            skin.sharedMesh = show ? swordlessHero : shieldlessHero;
        }

        Mesh RemoveShield(SkinnedMeshRenderer skin, Mesh source)
        {
            int arm = Array.FindIndex(skin.bones, bone => bone.name == "lowerarm.l");
            var weights = source.boneWeights;
            var vertices = source.vertices;
            var weld = new System.Collections.Generic.Dictionary<Vector3, int>();
            var id = new int[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                if (!weld.TryGetValue(vertices[i], out id[i])) weld[vertices[i]] = id[i] = weld.Count;
            }
            var group = Enumerable.Range(0, weld.Count).ToArray();
            int Root(int v) { while (group[v] != v) v = group[v] = group[group[v]]; return v; }
            bool OnArm(int[] t, int i) => weights[t[i]].boneIndex0 == arm && weights[t[i + 1]].boneIndex0 == arm && weights[t[i + 2]].boneIndex0 == arm;
            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                var t = source.GetTriangles(sub);
                for (int i = 0; i < t.Length; i += 3)
                {
                    if (!OnArm(t, i)) continue;
                    group[Root(id[t[i]])] = Root(id[t[i + 1]]);
                    group[Root(id[t[i + 1]])] = Root(id[t[i + 2]]);
                }
            }
            var boxes = new System.Collections.Generic.Dictionary<int, Bounds>();
            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                var t = source.GetTriangles(sub);
                for (int i = 0; i < t.Length; i += 3)
                {
                    if (!OnArm(t, i)) continue;
                    int key = Root(id[t[i]]);
                    var box = boxes.TryGetValue(key, out var b) ? b : new Bounds(vertices[t[i]], Vector3.zero);
                    for (int k = 0; k < 3; k++) box.Encapsulate(vertices[t[i + k]]);
                    boxes[key] = box;
                }
            }
            var result = Instantiate(source);
            result.name = "Herói sem escudo";
            if (boxes.Count == 0) return result;
            float Volume(Bounds b) => b.size.x * b.size.y + b.size.y * b.size.z + b.size.x * b.size.z;
            float biggest = boxes.Values.Max(Volume);
            var plate = boxes.First(p => Volume(p.Value) >= biggest).Value;
            for (int sub = 0; sub < source.subMeshCount; sub++)
            {
                var t = source.GetTriangles(sub);
                var kept = new System.Collections.Generic.List<int>(t.Length);
                for (int i = 0; i < t.Length; i += 3)
                    // Saem a placa e tudo preso ao antebraço do lado de fora dela (face, cruz, umbo); o braço fica.
                    if (!(OnArm(t, i) && boxes[Root(id[t[i]])].center.z > plate.center.z - plate.size.z))
                    { kept.Add(t[i]); kept.Add(t[i + 1]); kept.Add(t[i + 2]); }
                result.SetTriangles(kept, sub);
            }
            return result;
        }

        Transform BuildHeldWeapon(int index, Transform hand, Transform character)
        {
            var weapon = BuildWeapon(index, hand);
            // O osso do KayKit vem em centímetros (lossyScale ~100); modelos Blender vêm em metros (~1).
            if (weapon) weapon.localScale = Vector3.one * HandWeaponScale(hand);
            if (weapon && WeaponLooks[index].twoHands) AddSupportGrip(weapon, character, false);
            return weapon;
        }

        // O modelo do herói traz a espada soldada na malha: tira esses triângulos só dele.
        Mesh swordlessHero, bakedHero;

        void HideBakedSword(Transform character)
        {
            var skin = character.GetComponentInChildren<SkinnedMeshRenderer>();
            if (!skin || !skin.sharedMesh || skin.sharedMesh == swordlessHero || (shieldlessHero && skin.sharedMesh == shieldlessHero) || !skin.sharedMesh.isReadable) return;
            if (skin.sharedMesh != bakedHero) { bakedHero = skin.sharedMesh; swordlessHero = shieldlessHero = null; }
            if (!swordlessHero)
            {
                int slot = Array.FindIndex(skin.bones, bone => bone.name == "handslot.r");
                var weights = skin.sharedMesh.boneWeights;
                swordlessHero = Instantiate(skin.sharedMesh);
                swordlessHero.name = "Herói sem espada";
                for (int sub = 0; sub < swordlessHero.subMeshCount; sub++)
                {
                    var triangles = swordlessHero.GetTriangles(sub);
                    var kept = new System.Collections.Generic.List<int>(triangles.Length);
                    for (int i = 0; i < triangles.Length; i += 3)
                        if (weights[triangles[i]].boneIndex0 != slot) { kept.Add(triangles[i]); kept.Add(triangles[i + 1]); kept.Add(triangles[i + 2]); }
                    swordlessHero.SetTriangles(kept, sub);
                }
            }
            skin.sharedMesh = swordlessHero;
        }

        // A origem do resultado é o punho e a lâmina sobe em +Y, o padrão do handslot do KayKit.
        Transform BuildWeapon(int index, Transform hand, bool allowStore = true)
        {
            var look = WeaponLooks[Mathf.Clamp(index, 0, WeaponLooks.Length - 1)];
            if (look.model == "pickaxe" || look.model == "scythe" || look.model == "scimitar") return BuildNamedWeapon(look.model, hand, look.tint);
            var asset = Resources.Load<GameObject>("Pocket/Models/weapons/" + look.model);
            if (!asset) return null;
            var root = new GameObject("Arma").transform;
            root.SetParent(hand, false);
            var body = Instantiate(asset, root, false).transform;
            body.localScale *= look.scale;
            var texture = Resources.Load<Texture2D>("Pocket/Models/weapons/weapons_bits_texture");
            var tint = Color.Lerp(Color.white, Ink(look.tint), .75f);
            foreach (var renderer in body.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => WeaponMaterial("kk" + look.tint, texture, tint, null)).ToArray();

            var prefab = allowStore && look.store != null ? Resources.Load<GameObject>("PocketStore/" + look.store) : null;
            if (!prefab) return root;
            var size = LocalBounds(body, root).size;
            float length = Mathf.Max(size.x, size.y, size.z);
            body.gameObject.SetActive(false);
            Destroy(body.gameObject);
            FitStoreWeapon(prefab, root, length, look);
            return root;
        }

        // Prefabs da Asset Store vêm com escala, eixo e pivô próprios e material do pipeline antigo.
        void FitStoreWeapon(GameObject prefab, Transform root, float length, WeaponLook look)
        {
            var body = Instantiate(prefab, root, false).transform;
            body.localPosition = Vector3.zero;
            foreach (var collider in body.GetComponentsInChildren<Collider>()) Destroy(collider);
            foreach (var renderer in body.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(source => !source ? source :
                    WeaponMaterial("store" + source.name,
                        source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : source.mainTexture, Color.white,
                        source.HasProperty("_EmissionMap") ? source.GetTexture("_EmissionMap") : null)).ToArray();
            var size = LocalBounds(body, root).size;
            var axis = size.x > size.y && size.x > size.z ? Vector3.right : size.z > size.y ? Vector3.forward : Vector3.up;
            body.localRotation = Quaternion.FromToRotation(look.flip ? -axis : axis, Vector3.up) * body.localRotation;
            var turned = LocalBounds(body, root);
            body.localScale *= length / Mathf.Max(.0001f, turned.size.y);
            var fitted = LocalBounds(body, root);
            body.localPosition -= new Vector3(fitted.center.x, fitted.min.y + fitted.size.y * look.grip, fitted.center.z);
        }

        static Bounds LocalBounds(Transform body, Transform space)
        {
            var result = new Bounds();
            bool first = true;
            foreach (var filter in body.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh) continue;
                var b = filter.sharedMesh.bounds;
                var m = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1)));
                    if (first) { result = new Bounds(p, Vector3.zero); first = false; }
                    else result.Encapsulate(p);
                }
            }
            return result;
        }

        Material WeaponMaterial(string key, Texture texture, Color color, Texture emission)
        {
            if (weaponMats.TryGetValue(key, out var cached) && cached) return cached;
            var mat = new Material(MaterialFor(color));
            mat.name = "Arma " + key;
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (texture)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", texture);
                mat.mainTexture = texture;
            }
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .35f);
            if (emission)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetTexture("_EmissionMap", emission);
                mat.SetColor("_EmissionColor", Color.white);
            }
            return weaponMats[key] = mat;
        }

        // Efeito opcional da Asset Store (Magic Effects FREE); sem os arquivos não faz nada.
        void StoreFx(string key, Vector3 position, float scale, float life)
        {
            var prefab = world ? Resources.Load<GameObject>("PocketStore/" + key) : null;
            if (!prefab) return;
            var fx = Instantiate(prefab, position, prefab.transform.rotation, world);
            fx.transform.localScale *= scale;
            foreach (var renderer in fx.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterials = renderer.sharedMaterials.Select(source =>
                {
                    if (!source) return source;
                    var mat = new Material(PocketFx.Mat(true, source.mainTexture as Texture2D, "store"));
                    if (source.HasProperty("_TintColor")) mat.SetColor("_BaseColor", source.GetColor("_TintColor") * 2f);
                    Destroy(mat, life);
                    return mat;
                }).ToArray();
            foreach (var particles in fx.GetComponentsInChildren<ParticleSystemRenderer>(true))
                particles.trailMaterial = particles.sharedMaterial;
            Destroy(fx, life);
        }
    }
}
