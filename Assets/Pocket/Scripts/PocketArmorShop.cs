using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Loja de armaduras: herói vivo no terço esquerdo (arraste para girar) e as peças em vidro fosco à direita.
    public sealed partial class PocketGame
    {
        readonly Dictionary<string, Texture2D> armorShots = new();

        void DrawArmorShop() => DrawArmorShop(null);

        void DrawArmorShop(ArmorSetDef celebrate)
        {
            bool arriving = screenKey != "armaduras";
            ClearUI();
            journal.EnsureArmorSlots();
            if (arriving) shopYaw = 18f;
            shopOpen = true;
            if (captureMode) PoseHubCamera(0, true);
            if (hubHero) ApplyModularArmor(hubHero);

            // O dedo gira o herói em qualquer ponto livre à esquerda.
            var spin = Stretched(Fill(ui, 0, 0, 0, 0, new Color(0, 0, 0, 0)).rectTransform);
            spin.GetComponent<Image>().raycastTarget = true;
            BindPointer(spin.gameObject, _ => { }, _ => { }, e => shopYaw -= e.delta.x * 300f / Mathf.Max(600, Screen.width));

            var root = Stage("armaduras", out float w, out float h);
            BackButton(root, DrawHub);
            float side = w * .62f, free = w - side;
            var hint = Chip(root, free * .5f - 150, h - 62, 290, 52, TurnIcon, golden, "Arraste para girar", 19, SoftInk);
            hint.GetComponent<Image>().color = new Color(.07f, .055f, .11f, .6f);
            if (celebrate != null)
            {
                var flash = Piece("Brilho", ui, Vector2.zero, h * .9f, Fade(celebrate.swatch, .38f), HubGlowSprite());
                flash.rectTransform.Place(ui.rect.width * ShopCenter - h * .45f, h * .06f);
                PocketTween.Glow(flash);
            }

            var body = FrostPanel(root, free, 0, side, h);
            const float pad = 20;
            float inner = side - pad * 2;
            Label("LOJA DE ARMADURAS", body, pad, 10, inner - 210, 44, 31, parchment, true);
            Purse(body, side - pad - 200, 12);
            var totals = ComputeArmorBonuses();
            string sum = BonusText(totals, default, false);
            if (!string.IsNullOrEmpty(totals.activeSetBonus)) sum += $"  [{totals.activeSetBonus}]";
            Fit(Label(sum.Length > 0 ? "Bônus ativos: " + sum : "Nenhum bônus ativo", body, pad, 54, inner - 210, 28, 18, golden, true), 12);

            Tabs("slots", body, pad, 88, inner, 70, ArmorSlotNames, selectedArmorSlot, i => { selectedArmorSlot = i; DrawArmorShop(); }, 158, 20);

            const float foot = 118, listY = 170, gap = 10;
            float cardH = Mathf.Min(210, (h - listY - foot - gap * (ArmorSets.Length - 1) - 8) / ArmorSets.Length);
            for (int i = 0; i < ArmorSets.Length; i++) DrawArmorCard(body, ArmorSets[i], pad, listY + i * (cardH + gap), inner, cardH);

            float footY = h - foot;
            Label("EQUIPAR PEÇAS DO CONJUNTO", body, pad, footY, inner, 28, 17, SoftInk, true);
            string bare = EquippedArmorSetForSlot(selectedArmorSlot);
            float each = (inner - 30) / 4;
            string[] names = { "Guardião Real", "Paladino Solar", "Biblioteca" };
            string[] ids = { "guardiao_real", "paladino_solar", "guardiao_biblioteca" };
            for (int i = 0; i < 3; i++)
            {
                string id = ids[i];
                var def = FindArmorSet(id);
                bool any = false;
                for (int s = 0; s < ArmorSlotCount; s++) any |= OwnsArmorPiece(id, s);
                Secondary(names[i], body, pad + i * (each + 10), footY + 30, each, 76, () => { EquipFullOwnedArmorSet(id); DrawArmorShop(def); }, 19, on: any, line: Color.Lerp(def.swatch, Color.white, .25f));
            }
            Secondary("Remover peça", body, pad + 3 * (each + 10), footY + 30, each, 76, () => { EquipArmorPiece("", selectedArmorSlot); DrawArmorShop(); }, 19, on: !string.IsNullOrEmpty(bare));
        }

        void DrawArmorCard(Transform parent, ArmorSetDef set, float x, float y, float w, float h)
        {
            int slot = selectedArmorSlot;
            var piece = FindArmorPiece(set.id, slot);
            if (piece == null) return;
            bool owned = OwnsArmorPiece(set.id, slot), worn = string.Equals(EquippedArmorSetForSlot(slot), set.id, StringComparison.OrdinalIgnoreCase);
            var card = CardBox(parent, x, y, w, h, worn);
            var body = card.transform;

            float photo = Mathf.Min(h - 20, 150);
            var frame = Fill(body, 10, (h - photo) * .5f, photo, photo, new Color(.15f, .125f, .21f, 1), 0, 1, Card);
            frame.gameObject.AddComponent<Mask>();
            var shot = ArmorShot(set.id, slot);
            if (shot)
            {
                var art = Stretched(R("Peca", frame.transform, 0, 0, 0, 0)).gameObject.AddComponent<RawImage>();
                art.texture = shot; art.raycastTarget = false;
            }

            const float action = 226;
            float textX = photo + 28, textW = w - textX - action - 30, line = h / 4f;
            Fit(Label(piece.displayName, body, textX, 6, textW, line + 2, 24, parchment, true), 15);
            Fit(Label(set.roleTag, body, textX, 6 + line * .98f, textW, line - 6, 17, SoftInk), 12);
            // O que muda no herói se vestir agora, comparado com a peça atual.
            string change = worn ? FormatPieceBonus(piece) : BonusText(BonusesWith(set.id, slot), ComputeArmorBonuses(), true);
            Fit(Label(change.Length > 0 ? change : "Sem mudança", body, textX, 2 + line * 1.9f, textW, line - 2, 20, worn ? golden : change.Contains("-") ? parchment : Gain, true), 13);
            Fit(Label(set.setBonusLabel, body, textX, line * 2.86f, textW, line, 16, SoftInk), 12);

            float bx = w - action - 14, by = (h - Touch) * .5f;
            if (worn)
            {
                var done = Secondary("Equipado", body, bx, by, action, Touch, null, 22, CheckIcon, false, Ink("6FE0E6"));
                done.GetComponentInChildren<Text>().color = Ink("8DEBF0");
            }
            else if (owned)
                Primary("Equipar", body, bx, by, action, Touch, () => { EquipArmorPiece(set.id, slot); DrawArmorShop(set); }, Ink("3F7FC4"), 24);
            else
            {
                bool rich = journal.gold >= piece.goldPrice;
                var buy = Primary($"Comprar · {piece.goldPrice}", body, bx, by, action, Touch, () => { if (BuyArmorPiece(piece)) DrawArmorShop(set); }, size: 22, icon: CoinIcon, on: rich);
                if (!rich) buy.GetComponentInChildren<Text>().color = Warn;
            }
        }

        // Bônus totais como ficariam com a peça no lugar; só faz a conta, não grava.
        ArmorBonusTotals BonusesWith(string setId, int slot)
        {
            string before = journal.armorSlots[slot];
            journal.armorSlots[slot] = setId;
            var totals = ComputeArmorBonuses();
            journal.armorSlots[slot] = before;
            return totals;
        }

        static string BonusText(ArmorBonusTotals a, ArmorBonusTotals b, bool difference)
        {
            var parts = new List<string>();
            void Add(float value, string unit, string name)
            {
                int whole = Mathf.RoundToInt(value);
                if (whole != 0) parts.Add($"{(whole > 0 ? "+" : "-")}{Mathf.Abs(whole)}{unit} {name}");
            }
            if (!difference) b = new ArmorBonusTotals();
            Add(a.hp - b.hp, "", "Vida"); Add((a.armor - b.armor) * 100, "%", "Armadura"); Add((a.damage - b.damage) * 100, "%", "Dano");
            Add((a.magic - b.magic) * 100, "%", "Magia"); Add((a.move - b.move) * 100, "%", "Vel."); Add((a.crit - b.crit) * 100, "%", "Crít.");
            return string.Join(" · ", parts);
        }

        static Sprite hubGlow;
        static Sprite HubGlowSprite()
        {
            if (hubGlow) return hubGlow;
            const int size = 96;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2((x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1).magnitude, a = Mathf.Clamp01(1 - r);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255));
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(pixels); tex.Apply(false, true);
            return hubGlow = Sprite.Create(tex, new Rect(0, 0, size, size), Vector2.one * .5f);
        }

        // Retrato da peça, tirado uma vez por conjunto e guardado.
        Texture2D ArmorShot(string setId, int slot)
        {
            string key = ArmorPieceKey(setId, slot);
            if (armorShots.TryGetValue(key, out var ready)) return ready;
            var prefab = LoadArmorSetPrefab(setId);
            if (!prefab) return armorShots[key] = null;
            var stage = new GameObject("Vitrine").transform;
            stage.position = new Vector3(0, -500, 0);
            var turn = new GameObject("Giro").transform;
            turn.SetParent(stage, false);
            var model = Instantiate(prefab, turn).transform;
            model.localPosition = Vector3.zero; model.localRotation = Quaternion.identity;
            foreach (var animator in model.GetComponentsInChildren<Animator>()) animator.enabled = false;
            var skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var meshes = new List<Mesh>();
            bool any = false; Bounds bounds = default;
            foreach (var skin in skins)
            {
                // Manoplas ficam longe uma da outra: basta a direita.
                bool use = ModularSlotForRendererName(skin.name) == slot && !(slot == 5 && IsLeftSidePiece(skin.name));
                skin.enabled = false;
                if (!use) continue;
                var mesh = new Mesh();
                skin.BakeMesh(mesh, true);
                meshes.Add(mesh);
                var copy = new GameObject("Peca", typeof(MeshFilter), typeof(MeshRenderer));
                copy.transform.SetParent(skin.transform, false);
                copy.GetComponent<MeshFilter>().sharedMesh = mesh;
                var face = copy.GetComponent<MeshRenderer>();
                face.sharedMaterial = GetOrCreateHi3DMaterial(setId);
                if (any) bounds.Encapsulate(face.bounds); else bounds = face.bounds;
                any = true;
            }
            foreach (var other in model.GetComponentsInChildren<MeshRenderer>(true)) if (other.name != "Peca") other.enabled = false;
            Texture2D shot = null;
            if (any)
            {
                model.position -= bounds.center - turn.position;
                turn.localRotation = Quaternion.Euler(-8, slot == 3 ? 22 : 180 + 26, 0); // a capa aparece de costas
                var eye = new GameObject("Lente").AddComponent<Camera>();
                eye.transform.SetParent(stage, false);
                eye.transform.localPosition = new Vector3(0, 0, -20);
                eye.orthographic = true;
                eye.orthographicSize = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z) * .56f;
                eye.clearFlags = CameraClearFlags.SolidColor;
                eye.backgroundColor = new Color(.15f, .125f, .21f, 1);
                eye.nearClipPlane = 1; eye.farClipPlane = 40;
                var lamp = new GameObject("LuzVitrine").AddComponent<Light>();
                lamp.transform.SetParent(stage, false);
                lamp.transform.localPosition = new Vector3(-1.5f, 1.8f, -3);
                lamp.type = LightType.Point; lamp.range = 12; lamp.intensity = 16;
                const int size = 256;
                var target = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
                bool fog = RenderSettings.fog; RenderSettings.fog = false;
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (RenderPipeline.SupportsRenderRequest(eye, request)) RenderPipeline.SubmitRenderRequest(eye, request);
                RenderSettings.fog = fog;
                var before = RenderTexture.active;
                RenderTexture.active = target;
                shot = new Texture2D(size, size, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp };
                shot.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                shot.Apply(true, true);
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(target);
                eye.enabled = false;
            }
            stage.gameObject.SetActive(false);
            Destroy(stage.gameObject);
            foreach (var mesh in meshes) Destroy(mesh);
            return armorShots[key] = shot;
        }
    }
}
