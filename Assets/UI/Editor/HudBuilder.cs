using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace PocketDungeon.Hud.Editor
{
    // Monta sprites, atlas, fontes, prefabs e a cena HUD_Sandbox. Medidas em 1920x1080.
    public static class HudBuilder
    {
        const string Art = "Assets/UI/Sprites/HUD", Prefabs = "Assets/UI/Prefabs/HUD", Fonts = "Assets/UI/Fonts", AtlasPath = "Assets/UI/Sprites/HUD_Atlas.spriteatlasv2";
        const float Art2Ui = 1.4f; // a folha está em 2x; 1/1,4 a traz para 1080p
        static readonly Color Gold = Hex("F2C14E"), Cream = Hex("F6E8C8"), Ice = Hex("9FDCFF");
        static TMP_FontAsset number, title; static Material numberInk, combatInk, titleInk;

        [MenuItem("Pocket/HUD/Montar tudo")]
        public static void Build()
        {
            ImportSprites(); BuildAtlas(); BuildFonts(); BuildPrefabs(); BuildSandbox();
            AssetDatabase.SaveAssets();
            Debug.Log("HUD BUILD OK");
        }

        // ---------- arte ----------
        static void ImportSprites()
        {
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
            AssetDatabase.Refresh();
            var borders = new Dictionary<string, Vector4>();
            foreach (Match m in Regex.Matches(File.ReadAllText("Assets/UI/Editor/hud_borders.json"), "\"(hud_\\w+)\":\\s*\\{[^}]*?\"border\":\\s*\\[\\s*(\\d+),\\s*(\\d+),\\s*(\\d+),\\s*(\\d+)"))
                borders[m.Groups[1].Value] = new Vector4(int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value), int.Parse(m.Groups[5].Value));
            foreach (var path in Directory.GetFiles(Art, "*.png").Select(p => p.Replace('\\', '/')))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.spritePixelsPerUnit = 100;
                ti.mipmapEnabled = false; ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.Uncompressed; ti.npotScale = TextureImporterNPOTScale.None;
                ti.spriteBorder = borders.TryGetValue(Path.GetFileNameWithoutExtension(path), out var b) ? b : Vector4.zero;
                var s = new TextureImporterSettings(); ti.ReadTextureSettings(s); s.spriteMeshType = SpriteMeshType.FullRect; s.spriteGenerateFallbackPhysicsShape = false; ti.SetTextureSettings(s);
                ti.SaveAndReimport();
            }
        }

        static void BuildAtlas()
        {
            var atlas = new SpriteAtlasAsset();
            atlas.Add(new Object[] { AssetDatabase.LoadAssetAtPath<DefaultAsset>(Art) });
            SpriteAtlasAsset.Save(atlas, AtlasPath);
            AssetDatabase.ImportAsset(AtlasPath, ImportAssetOptions.ForceSynchronousImport);
            var ai = (SpriteAtlasImporter)AssetImporter.GetAtPath(AtlasPath);
            ai.includeInBuild = true;
            ai.packingSettings = new SpriteAtlasPackingSettings { enableRotation = false, enableTightPacking = false, enableAlphaDilation = true, padding = 4, blockOffset = 1 };
            ai.textureSettings = new SpriteAtlasTextureSettings { generateMipMaps = false, readable = false, sRGB = true, filterMode = FilterMode.Bilinear };
            void Platform(string name, TextureImporterFormat format) => ai.SetPlatformSettings(new TextureImporterPlatformSettings { name = name, overridden = true, maxTextureSize = 2048, format = format, compressionQuality = 100 });
            Platform("Android", TextureImporterFormat.ASTC_4x4); Platform("iPhone", TextureImporterFormat.ASTC_4x4); Platform("Standalone", TextureImporterFormat.BC7);
            ai.SaveAndReimport();
            SpriteAtlasUtility.PackAllAtlases(EditorUserBuildSettings.activeBuildTarget);
            var packed = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            var pages = new HashSet<Texture>(); var sprites = new Sprite[packed.spriteCount]; packed.GetSprites(sprites);
            foreach (var s in sprites) pages.Add(s.texture);
            Debug.Log($"HUD ATLAS sprites={packed.spriteCount} paginas={pages.Count} tamanho={pages.First().width}x{pages.First().height}");
        }

        static void BuildFonts()
        {
            number = Font("BarlowSemiCondensed-SemiBold", "HUD_Number"); title = Font("PTSerif-Bold", "HUD_Title");
            numberInk = Ink(number, "HUD_Number_Outline", .17f, .12f); combatInk = Ink(number, "HUD_Combat_Outline", .3f, .26f); titleInk = Ink(title, "HUD_Title_Outline", .14f, .08f);
        }

        static TMP_FontAsset Font(string source, string name)
        {
            string path = $"{Fonts}/{name}.asset";
            var old = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (old) return old;
            var font = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>($"{Fonts}/{source}.ttf"), 64, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            font.name = name;
            var chars = new System.Text.StringBuilder();
            for (char c = ' '; c <= '~'; c++) chars.Append(c);
            for (char c = '\u00A0'; c <= '\u00FF'; c++) chars.Append(c);
            chars.Append("–—‘’“”•…");
            font.TryAddCharacters(chars.ToString(), out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.Log($"HUD FONT {name}: sem {missing.Length} glifos");
            font.atlasPopulationMode = AtlasPopulationMode.Static;
            AssetDatabase.CreateAsset(font, path);
            font.atlasTexture.name = name + " Atlas"; AssetDatabase.AddObjectToAsset(font.atlasTexture, font);
            font.material.name = name + " Material"; AssetDatabase.AddObjectToAsset(font.material, font);
            EditorUtility.SetDirty(font); AssetDatabase.SaveAssets();
            return font;
        }

        static Material Ink(TMP_FontAsset font, string name, float width, float dilate)
        {
            string path = $"{Fonts}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(font.material); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("TextMeshPro/Mobile/Distance Field"); m.SetTexture(ShaderUtilities.ID_MainTex, font.atlasTexture);
            m.EnableKeyword("OUTLINE_ON"); m.SetFloat("_OutlineWidth", width); m.SetFloat("_FaceDilate", dilate); m.SetColor("_OutlineColor", new Color(.07f, .045f, .04f, 1));
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---------- peças ----------
        static Color Hex(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }
        static Sprite S(string name)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{Art}/hud_{name}.png");
            if (!s) throw new System.Exception("Sprite ausente: " + name);
            return s;
        }
        static RectTransform Node(Transform parent, string name) { var g = new GameObject(name, typeof(RectTransform)) { layer = 5 }; var r = (RectTransform)g.transform; if (parent) r.SetParent(parent, false); return r; }
        static RectTransform Full(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; return r; }
        // x,y: centro medido a partir da âncora.
        static RectTransform Put(RectTransform r, float ax, float ay, float x, float y, float w, float h)
        { r.anchorMin = r.anchorMax = new Vector2(ax, ay); r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); return r; }
        // x,y: canto superior esquerdo medido do canto superior esquerdo da tela.
        static RectTransform TopLeft(RectTransform r, float x, float y, float w, float h) => Put(r, 0, 1, x + w / 2, -y - h / 2, w, h);

        static Image Pic(Transform parent, string name, string sprite, Color? color = null)
        {
            var i = Node(parent, name).gameObject.AddComponent<Image>();
            if (sprite != null) i.sprite = S(sprite);
            i.raycastTarget = false; i.maskable = false; i.color = color ?? Color.white;
            if (i.sprite && i.sprite.border != Vector4.zero) { i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = Art2Ui; }
            return i;
        }
        static Image Bar(Transform parent, string name, string sprite, Color? color = null)
        { var i = Pic(parent, name, sprite, color); i.type = Image.Type.Filled; i.fillMethod = Image.FillMethod.Horizontal; i.fillOrigin = 0; return i; }
        static Image Veil(Transform parent, string name, string sprite, Color color)
        { var i = Pic(parent, name, sprite, color); i.type = Image.Type.Filled; i.fillMethod = Image.FillMethod.Radial360; i.fillOrigin = (int)Image.Origin360.Top; i.fillClockwise = false; i.fillAmount = 0; return i; }
        static TextMeshProUGUI Txt(Transform parent, string name, string text, float size, Color color, bool serif = false, Material ink = null, TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            var t = Node(parent, name).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = serif ? title : number; t.fontSharedMaterial = ink ? ink : serif ? titleInk : numberInk;
            t.text = text; t.fontSize = size; t.color = color; t.alignment = align; t.raycastTarget = false; t.maskable = false;
            t.textWrappingMode = TextWrappingModes.NoWrap; t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }
        static void Shrink(TMP_Text t, float min) { t.enableAutoSizing = true; t.fontSizeMax = t.fontSize; t.fontSizeMin = min; t.overflowMode = TextOverflowModes.Ellipsis; }
        static void Touch(RectTransform root, RectTransform hitParent, HudAction action, RectTransform visual, bool round, float grow = 0)
        {
            var hit = Full(Node(hitParent, "Toque")); hit.offsetMin = -Vector2.one * grow; hit.offsetMax = Vector2.one * grow; hit.SetAsFirstSibling();
            var area = hit.gameObject.AddComponent<HitArea>(); area.Round = round; area.raycastTarget = true; area.color = Color.clear;
            root.gameObject.AddComponent<HudActionButton>().Action = action;
            root.gameObject.AddComponent<PressFeedback>().Target = visual;
        }
        static (RectTransform root, RectTransform still) Module(string name)
        { var root = Full(Node(null, name)); var still = Full(Node(root, "Static")); return (root, still); }
        static GameObject Save(RectTransform root)
        {
            var asset = PrefabUtility.SaveAsPrefabAsset(root.gameObject, $"{Prefabs}/{root.name}.prefab");
            Object.DestroyImmediate(root.gameObject); return asset;
        }
        static RectTransform Spawn(GameObject prefab, Transform parent) { var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent); return (RectTransform)g.transform; }

        // ---------- prefabs ----------
        static void BuildPrefabs()
        {
            Directory.CreateDirectory(Prefabs); Directory.CreateDirectory("Assets/UI/Resources"); AssetDatabase.Refresh();
            var buff = BuffPrefab(); var slot = SlotPrefab();
            var stone = SkillPrefab("SkillButton", 122, "frame_stone", 104, true, "glow_purple");
            var small = SkillPrefab("AuxButton_Stone", 102, "frame_stone", 86, false, "glow_gold");
            var smallBronze = SkillPrefab("AuxButton_Bronze", 100, "frame_bronze", 86, false, "glow_gold");
            var attack = AttackPrefab();
            var modules = new[] { StatusModule(buff), HeaderModule(), MapModule(), MovementModule(), ConsumablesModule(slot), CombatModule(stone, small, smallBronze, attack), FloatingModule() };
            RootPrefab(modules);
        }

        static GameObject BuffPrefab()
        {
            var r = Node(null, "BuffIcon"); r.sizeDelta = new Vector2(50, 50);
            var b = r.gameObject.AddComponent<BuffIcon>();
            b.border = Pic(r, "Borda", "slot"); Full(b.border.rectTransform); b.border.pixelsPerUnitMultiplier = 3.6f;
            b.back = Pic(r, "Fundo", null); Full(b.back.rectTransform); b.back.rectTransform.offsetMin = Vector2.one * 6; b.back.rectTransform.offsetMax = -Vector2.one * 6;
            b.icon = Pic(r, "Icone", "buff_sword"); Full(b.icon.rectTransform);
            b.stacks = Txt(r, "Acumulos", "3", 24, Color.white, ink: combatInk, align: TextAlignmentOptions.BottomRight); Full((RectTransform)b.stacks.transform); b.stacks.rectTransform.offsetMin = new Vector2(0, -6); b.stacks.rectTransform.offsetMax = new Vector2(3, 0);
            return Save(r);
        }

        static GameObject SlotPrefab()
        {
            var r = Node(null, "ConsumableSlot"); r.sizeDelta = new Vector2(104, 102);
            var visual = Full(Node(r, "Visual"));
            var s = r.gameObject.AddComponent<ConsumableSlot>();
            Full(Pic(visual, "Moldura", "slot").rectTransform);
            s.icon = Pic(visual, "Icone", "potion_life"); Put(s.icon.rectTransform, .5f, .5f, 0, 3, 62, 70); s.icon.preserveAspect = true;
            s.cooldown = Veil(visual, "Recarga", "skill_back", new Color(0, 0, 0, .66f)); Put(s.cooldown.rectTransform, .5f, .5f, 0, 0, 84, 84);
            s.count = Txt(visual, "Quantidade", "x3", 27, Color.white, ink: combatInk, align: TextAlignmentOptions.BottomRight); Full(s.count.rectTransform); s.count.rectTransform.offsetMax = new Vector2(-9, 0); s.count.rectTransform.offsetMin = new Vector2(0, 4);
            Touch(r, r, HudAction.PotionLife, visual, false, 4);
            var label = Txt(r, "Rotulo", "Poção de Vida", 20, Cream); Put(label.rectTransform, .5f, 0, 0, -13, 156, 24);
            return Save(r);
        }

        static GameObject SkillPrefab(string name, float size, string frame, float art, bool full, string activeGlow)
        {
            var r = Node(null, name); r.sizeDelta = new Vector2(size, size);
            var b = r.gameObject.AddComponent<SkillButton>();
            var body = Full(Node(r, "Corpo")); var visual = Full(Node(body, "Visual")); b.body = body.gameObject; b.visual = visual;
            float glow = size / 2 / 87f * 280f;
            b.glowReady = Pic(visual, "BrilhoPronto", "glow_gold"); Put(b.glowReady.rectTransform, .5f, .5f, 0, 0, glow, glow);
            b.glowActive = Pic(visual, "BrilhoAtivo", activeGlow); Put(b.glowActive.rectTransform, .5f, .5f, 0, 0, glow, glow); b.glowActive.enabled = false;
            if (full) { b.back = Pic(visual, "Disco", "skill_back"); Put(b.back.rectTransform, .5f, .5f, 0, 0, art, art); }
            b.icon = Pic(visual, "Icone", full ? "skill_trovoada" : "dodge_art"); Put(b.icon.rectTransform, .5f, .5f, 0, 0, art, art); b.icon.preserveAspect = true;
            b.overlay = Veil(visual, "Recarga", "disc", new Color(.02f, .02f, .05f, .72f)); Put(b.overlay.rectTransform, .5f, .5f, 0, 0, art, art);
            b.frame = Pic(visual, "Moldura", frame); Full(b.frame.rectTransform);
            b.timer = Txt(visual, "Tempo", "2s", full ? 40 : 30, Color.white, ink: combatInk); Full(b.timer.rectTransform); b.timer.enabled = false;
            b.glowWhenReady = full;
            if (full) { b.label = Txt(body, "Rotulo", "TROVOADA", 19, Cream); Put(b.label.rectTransform, .5f, 0, 0, -10, 138, 22); Shrink(b.label, 14); b.label.fontStyle = FontStyles.UpperCase; }
            Touch(r, body, HudAction.Skill1, visual, true, full ? 4 : 6);
            return Save(r);
        }

        static GameObject AttackPrefab()
        {
            const float size = 266;
            var r = Node(null, "AttackButton"); r.sizeDelta = new Vector2(size, size);
            var b = r.gameObject.AddComponent<SkillButton>(); b.action = HudAction.Attack;
            var body = Full(Node(r, "Corpo")); var visual = Full(Node(body, "Visual")); b.body = body.gameObject; b.visual = visual;
            float glow = (size - 26) / 2 / 87f * 280f;
            b.glowReady = Pic(visual, "BrilhoPronto", "glow_gold"); Put(b.glowReady.rectTransform, .5f, .5f, 0, 0, glow, glow); b.glowReady.enabled = false;
            b.glowActive = Pic(visual, "BrilhoAtivo", "glow_gold"); Put(b.glowActive.rectTransform, .5f, .5f, 0, 0, glow, glow); b.glowActive.enabled = false;
            b.frame = Pic(visual, "Base", "attack_base"); Full(b.frame.rectTransform); b.frame.preserveAspect = true;
            b.icon = Pic(visual, "Arma", "attack_sword"); Put(b.icon.rectTransform, .5f, .5f, 0, 0, 116, 118); b.icon.preserveAspect = true;
            b.overlay = Veil(visual, "Recarga", "disc", new Color(.02f, .02f, .05f, .6f)); Put(b.overlay.rectTransform, .5f, .5f, 0, 0, 180, 180);
            b.glowWhenReady = false;
            Touch(r, body, HudAction.Attack, visual, true);
            return Save(r);
        }

        static GameObject StatusModule(GameObject buff)
        {
            var (root, still) = Module("HUD_PlayerStatus");
            var m = root.gameObject.AddComponent<HudPlayerStatus>(); m.StaticPart = still;
            TopLeft(Pic(still, "MolduraBarras", "bars_frame").rectTransform, 193, 46, 371, 148);
            still.GetChild(0).GetComponent<Image>().type = Image.Type.Simple;
            m.charge = Veil(root, "Carga", "glow_purple", Color.white); Put(m.charge.rectTransform, 0, 1, 124, -124, 300, 300); m.charge.fillClockwise = true;
            m.chargeReady = Pic(root, "CargaPronta", "glow_purple"); Put(m.chargeReady.rectTransform, 0, 1, 124, -124, 316, 316); m.chargeReady.enabled = false;
            m.healthGhost = Bar(root, "VidaPerdida", "hp_fill", new Color(1f, .82f, .5f, .75f)); TopLeft(m.healthGhost.rectTransform, 186, 82, 353, 38);
            m.health = Bar(root, "Vida", "hp_fill"); TopLeft(m.health.rectTransform, 186, 82, 353, 38); m.lifeRoom = m.health.rectTransform;
            m.shield = Bar(root, "Escudo", "thin_fill", new Color(.72f, .9f, 1f, .8f)); TopLeft(m.shield.rectTransform, 190, 84, 345, 9); m.shield.enabled = false;
            m.mana = Bar(root, "Mana", "mp_fill"); TopLeft(m.mana.rectTransform, 186, 128, 353, 36);
            m.healthText = Txt(root, "TextoVida", "312 / 380 HP", 25, Color.white); TopLeft(m.healthText.rectTransform, 232, 82, 306, 38);
            m.manaText = Txt(root, "TextoMana", "110 / 120 MP", 23, Color.white); TopLeft(m.manaText.rectTransform, 232, 128, 306, 36);
            var face = TopLeft(Node(root, "Retrato"), 18, 14, 214, 200);
            Full(Pic(face, "Heroi", "portrait_knight").rectTransform); Full(Pic(face, "Aro", "portrait_ring").rectTransform);
            TopLeft(Pic(face, "Insignia", "level_badge").rectTransform, 69, 172, 73, 90);
            var nv = Txt(face, "Nv", "Nv.", 16, Cream, true); TopLeft(nv.rectTransform, 69, 186, 73, 20);
            m.level = Txt(face, "Nivel", "15", 32, Color.white, true); TopLeft(m.level.rectTransform, 69, 202, 73, 38);
            Touch(face, face, HudAction.Special, face, true);
            var row = TopLeft(Node(root, "Buffs"), 205, 204, 340, 50);
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>(); layout.spacing = 8; layout.childAlignment = TextAnchor.MiddleLeft; layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            m.buffs = new BuffIcon[HudEvents.BuffSlots];
            for (int i = 0; i < m.buffs.Length; i++) m.buffs[i] = Spawn(buff, row).GetComponent<BuffIcon>();
            return Save(root);
        }

        static GameObject HeaderModule()
        {
            var (root, still) = Module("HUD_DungeonHeader");
            var m = root.gameObject.AddComponent<HudDungeonHeader>(); m.StaticPart = still;
            Put(Pic(still, "Faixa", "banner").rectTransform, .5f, 1, 0, -61, 640, 79);
            Put(Pic(still, "Gema", "banner_gem").rectTransform, .5f, 1, 0, -22, 139, 44);
            m.place = Txt(still, "Lugar", "CRIPTA DO APRENDIZ  ·  SALA 4/8", 29, Gold, true); Put(m.place.rectTransform, .5f, 1, 0, -62, 500, 44); Shrink(m.place, 18);
            var frame = Put(Node(still, "PainelObjetivo"), .5f, 1, 0, -146, 560, 84); m.objectiveFrame = frame.gameObject;
            Full(Pic(frame, "Fundo", "panel").rectTransform);
            Put(Pic(frame, "Caveira", "skull").rectTransform, 0, .5f, 40, 2, 38, 48);
            Put(Pic(frame, "Trilho", "thinbar").rectTransform, .5f, 0, 24, 21, 456, 20);
            var panel = Put(Node(root, "Objetivo"), .5f, 1, 0, -146, 560, 84); m.objectivePanel = panel.gameObject;
            m.progress = Bar(panel, "Progresso", "thin_fill"); Put(m.progress.rectTransform, .5f, 0, 24, 21, 440, 10);
            m.objective = Txt(panel, "Texto", "Selo Rompido · Destrua os Núcleos (1/3)", 24, Cream); Put(m.objective.rectTransform, .5f, 1, 24, -32, 464, 34); Shrink(m.objective, 17); m.objective.richText = true;
            Touch(panel, panel, HudAction.Objective, panel, false, 6);
            return Save(root);
        }

        static GameObject MapModule()
        {
            var (root, still) = Module("HUD_MinimapAndResources");
            var m = root.gameObject.AddComponent<HudMinimapAndResources>(); m.StaticPart = still;
            const float cx = -146;
            m.ring = Put(Node(root, "Minimapa"), 1, 1, cx, -142, 264, 266);
            m.window = Put(Node(m.ring, "Janela"), .5f, .5f, 0, 0, 206, 206);
            var mask = m.window.gameObject.AddComponent<Image>(); mask.sprite = S("map_paper"); mask.raycastTarget = false;
            m.window.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            m.content = Put(Node(m.window, "Mapa"), .5f, .5f, 0, 0, 430, 430);
            m.map = m.content.gameObject.AddComponent<RawImage>(); m.map.raycastTarget = false; m.map.enabled = false;
            m.pins = new Image[10];
            for (int i = 0; i < m.pins.Length; i++) { m.pins[i] = Pic(m.content, "Marca" + i, "pin_chest"); m.pins[i].maskable = true; m.pins[i].enabled = false; m.pins[i].preserveAspect = true; Put(m.pins[i].rectTransform, .5f, .5f, 0, 0, 28, 28); }
            m.chestPin = S("pin_chest"); m.bossPin = S("pin_boss");
            m.hero = Pic(m.ring, "Heroi", "pin_hero"); Put(m.hero.rectTransform, .5f, .5f, 0, 0, 20, 20);
            Full(Pic(m.ring, "Aro", "map_ring").rectTransform);
            void Plate(string name, string icon, float y, float w, float h) { Put(Pic(still, name, "plate").rectTransform, 1, 1, cx, y, 192, 52); Put(Pic(still, name + "Icone", icon).rectTransform, 1, 1, cx - 66, y, w, h); }
            Plate("PlacaOuro", "coin", -304, 33, 33); Plate("PlacaCristais", "crystal", -358, 27, 36);
            m.gold = Txt(root, "Ouro", "142 Ouro", 25, Cream, align: TextAlignmentOptions.MidlineLeft); Put(m.gold.rectTransform, 1, 1, cx + 22, -304, 132, 40); Shrink(m.gold, 16);
            m.crystals = Txt(root, "Cristais", "15 Cristais", 25, Ice, align: TextAlignmentOptions.MidlineLeft); Put(m.crystals.rectTransform, 1, 1, cx + 22, -358, 132, 40); Shrink(m.crystals, 16);
            var bag = Put(Node(root, "Mochila"), 1, 1, -72, -434, 104, 96); var art = Full(Node(bag, "Visual")); Put(Pic(art, "Bolsa", "bag").rectTransform, .5f, .5f, 0, 0, 108, 62);
            Touch(bag, bag, HudAction.Bag, art, false);
            return Save(root);
        }

        static GameObject MovementModule()
        {
            var (root, still) = Module("HUD_MovementControls");
            var m = root.gameObject.AddComponent<HudMovementControls>(); m.StaticPart = still;
            // Área de toque: quarto inferior esquerdo, abaixo do atalho.
            var zone = Node(root, "Joystick"); zone.anchorMin = Vector2.zero; zone.anchorMax = new Vector2(.3f, 0); zone.pivot = Vector2.zero; zone.anchoredPosition = Vector2.zero; zone.sizeDelta = new Vector2(0, 350);
            var area = zone.gameObject.AddComponent<HitArea>(); area.Round = false; area.raycastTarget = true; area.color = Color.clear;
            m.joystick = zone.gameObject.AddComponent<VirtualJoystick>();
            m.joystick.stick = Put(Node(zone, "Base"), 0, 0, 195, 180, 303, 306); Full(Pic(m.joystick.stick, "Aro", "stick_base").rectTransform);
            m.joystick.thumb = Put(Pic(m.joystick.stick, "Polegar", "stick_thumb").rectTransform, .5f, .5f, 0, 0, 120, 120);
            var cut = Put(Node(root, "AtalhoPocao"), 0, 0, 170, 405, 299, 92); var art = Full(Node(cut, "Visual")); m.shortcutGroup = art.gameObject.AddComponent<CanvasGroup>(); m.shortcutGroup.blocksRaycasts = m.shortcutGroup.interactable = false;
            Full(Pic(art, "Placa", "shortcut").rectTransform);
            Put(Pic(art, "Frasco", "potion_life").rectTransform, 0, .5f, 46, 2, 44, 50);
            m.shortcutCooldown = Veil(art, "Recarga", "disc", new Color(.02f, .02f, .05f, .7f)); Put(m.shortcutCooldown.rectTransform, 0, .5f, 46, 0, 74, 74);
            m.shortcut = Txt(art, "Texto", "Poção de Vida (3)", 24, Cream); Put(m.shortcut.rectTransform, .5f, .5f, 40, 0, 196, 40); Shrink(m.shortcut, 17);
            Touch(cut, cut, HudAction.PotionLife, art, false, 3);
            return Save(root);
        }

        static GameObject ConsumablesModule(GameObject slot)
        {
            var (root, still) = Module("HUD_ConsumablesAndXP");
            var m = root.gameObject.AddComponent<HudConsumablesAndXp>(); m.StaticPart = still;
            string[] icons = { "potion_life", "potion_mana", "scroll" }, names = { "Poção de Vida", "Poção de Mana", "Perg. de Retorno" };
            HudAction[] acts = { HudAction.PotionLife, HudAction.PotionMana, HudAction.Scroll };
            m.slots = new ConsumableSlot[3];
            for (int i = 0; i < 3; i++)
            {
                var r = Spawn(slot, root); r.name = "Slot_" + acts[i]; Put(r, .5f, 0, (i - 1) * 164, 127, 104, 102);
                var s = m.slots[i] = r.GetComponent<ConsumableSlot>(); s.action = acts[i]; s.icon.sprite = S(icons[i]); s.showCount = i < 2;
                r.GetComponent<HudActionButton>().Action = acts[i]; r.Find("Rotulo").GetComponent<TMP_Text>().text = names[i];
            }
            Put(Pic(still, "TrilhoXP", "xp_frame").rectTransform, .5f, 0, 0, 24, 560, 36);
            m.experience = Bar(root, "XP", "xp_fill"); Put(m.experience.rectTransform, .5f, 0, 0, 24, 536, 18); m.experience.fillAmount = .74f;
            m.experienceText = Txt(root, "TextoXP", "EXP: 74%", 21, Color.white, ink: combatInk); Put(m.experienceText.rectTransform, .5f, 0, 0, 24, 300, 30);
            return Save(root);
        }

        static GameObject CombatModule(GameObject skill, GameObject stone, GameObject bronze, GameObject attack)
        {
            var (root, still) = Module("HUD_CombatCluster");
            var m = root.gameObject.AddComponent<HudCombatCluster>(); m.StaticPart = still;
            SkillButton Add(GameObject prefab, string name, HudAction action, float x, float y, float size)
            {
                var r = Spawn(prefab, root); r.name = name; Put(r, 1, 0, x, y, size, size);
                var b = r.GetComponent<SkillButton>(); b.action = action; r.GetComponent<HudActionButton>().Action = action; return b;
            }
            m.attack = Add(attack, "Ataque", HudAction.Attack, -165, 165, 266);
            m.skills = new SkillButton[4]; float[] angle = { 195, 155, 115, 75 };
            for (int i = 0; i < 4; i++) m.skills[i] = Add(skill, "Habilidade" + (i + 1), (HudAction)i, -165 + 228 * Mathf.Cos(angle[i] * Mathf.Deg2Rad), 165 + 228 * Mathf.Sin(angle[i] * Mathf.Deg2Rad), 122);
            m.dodge = Add(stone, "Esquiva", HudAction.Dodge, -520, 92, 102);
            m.swap = Add(bronze, "TrocaArma", HudAction.Swap, -186, 500, 100); m.swap.icon.sprite = S("swap_art");
            m.interact = Add(bronze, "Interagir", HudAction.Interact, -505, 236, 104); m.interact.body.SetActive(false); m.interact.glowWhenReady = true;
            return Save(root);
        }

        static GameObject FloatingModule()
        {
            var root = Full(Node(null, "FloatingCombatText"));
            root.gameObject.AddComponent<Canvas>(); // subcanvas próprio: o movimento não refaz o resto do HUD
            var m = root.gameObject.AddComponent<FloatingCombatText>();
            m.items = new FloatingCombatText.Item[24];
            for (int i = 0; i < m.items.Length; i++)
            {
                var r = Put(Node(root, "Texto" + i), .5f, .5f, 0, 0, 320, 70);
                var t = Txt(r, "Numero", "", 42, Color.white, ink: combatInk); Full(t.rectTransform); t.enabled = false;
                var a = Pic(r, "Alerta", "alert"); Put(a.rectTransform, .5f, .5f, -74, 2, 42, 40); a.enabled = false;
                m.items[i] = new FloatingCombatText.Item { root = r, text = t, alert = a };
            }
            return Save(root);
        }

        static void RootPrefab(GameObject[] modules)
        {
            var g = new GameObject("HUD_Root", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = 5 };
            var h = g.AddComponent<HudRoot>(); h.canvas = g.GetComponent<Canvas>(); h.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            const AdditionalCanvasShaderChannels tmp = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            h.canvas.additionalShaderChannels = tmp;
            h.scaler = g.GetComponent<CanvasScaler>(); h.scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; h.scaler.referenceResolution = new Vector2(1920, 1080); h.scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; h.scaler.matchWidthOrHeight = .5f;
            var safe = Full(Node(g.transform, "SafeAreaRoot")); h.safeArea = safe.gameObject.AddComponent<SafeAreaRoot>();
            h.staticCanvas = Full(Node(safe, "HUD_StaticCanvas")); h.staticCanvas.gameObject.AddComponent<Canvas>().additionalShaderChannels = tmp;
            h.dynamicCanvas = Full(Node(safe, "HUD_DynamicCanvas")); h.dynamicCanvas.gameObject.AddComponent<Canvas>().additionalShaderChannels = tmp; h.dynamicCanvas.gameObject.AddComponent<GraphicRaycaster>();
            var float_ = Spawn(modules[6], h.dynamicCanvas); h.floating = float_.GetComponent<FloatingCombatText>(); float_.GetComponent<Canvas>().additionalShaderChannels = tmp;
            var all = modules.Take(6).Select(p => Spawn(p, h.dynamicCanvas)).ToArray();
            h.status = all[0].GetComponent<HudPlayerStatus>(); h.header = all[1].GetComponent<HudDungeonHeader>(); h.map = all[2].GetComponent<HudMinimapAndResources>();
            h.movement = all[3].GetComponent<HudMovementControls>(); h.consumables = all[4].GetComponent<HudConsumablesAndXp>(); h.combat = all[5].GetComponent<HudCombatCluster>();
            h.extras = Full(Node(safe, "HUD_Extras")); h.extras.gameObject.AddComponent<Canvas>().additionalShaderChannels = tmp; h.extras.gameObject.AddComponent<GraphicRaycaster>();
            h.skillArt = new[] { S("skill_investida"), S("skill_golpeamplo"), S("skill_pancada"), S("skill_trovoada") };
            h.buffArt = new[] { S("buff_fire"), S("buff_shield"), S("buff_sword"), S("buff_wind") };
            h.swordArt = S("attack_sword"); h.dodgeArt = S("dodge_art"); h.swapArt = S("swap_art");
            h.stoneFrame = S("frame_stone"); h.bronzeFrame = S("frame_bronze"); h.disc = S("disc");
            PrefabUtility.SaveAsPrefabAsset(g, "Assets/UI/Resources/HUD_Root.prefab"); Object.DestroyImmediate(g);
        }

        static void BuildSandbox()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex("3C4A3A");
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var hud = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/UI/Resources/HUD_Root.prefab"));
            var t = new GameObject("HUDMockTester").AddComponent<HUDMockTester>(); t.hud = hud.GetComponent<HudRoot>();
            t.skillArt = new[] { S("skill_investida"), S("skill_trovoada"), S("skill_pancada"), S("skill_golpeamplo") };
            t.buffArt = new[] { S("buff_sword"), S("buff_wind"), S("buff_shield"), S("buff_fire") };
            t.dodgeArt = S("dodge_art"); t.swapArt = S("swap_art"); t.swordArt = S("attack_sword");
            var g = new GameObject("DebugCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = 5 };
            var c = g.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 50;
            var sc = g.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = .5f;
            var acts = new (string, UnityEngine.Events.UnityAction)[] { ("Dano (D)", t.Damage), ("Crítico (C)", t.Critical), ("Ouro (G)", t.Gold), ("XP (X)", t.Experience), ("Objetivo (O)", t.NextStep), ("Reabastecer", t.Refill) };
            for (int i = 0; i < acts.Length; i++)
            {
                var b = Pic(g.transform, acts[i].Item1, "plate"); b.raycastTarget = true; Put(b.rectTransform, .5f, .5f, (i - 2.5f) * 176, -190, 168, 54);
                var btn = b.gameObject.AddComponent<Button>(); UnityEventTools.AddPersistentListener(btn.onClick, acts[i].Item2);
                Full(Txt(b.transform, "Texto", acts[i].Item1, 22, Cream).rectTransform);
            }
            Directory.CreateDirectory("Assets/UI/Scenes");
            EditorSceneManager.SaveScene(scene, "Assets/UI/Scenes/HUD_Sandbox.unity");
        }
    }
}
