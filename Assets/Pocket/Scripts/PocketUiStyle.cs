using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Degradê vertical sobre a cor da própria imagem (clara em cima, escura embaixo).
    public sealed class PocketGradient : BaseMeshEffect
    {
        public float top = 1.18f, bottom = .72f;

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive() || mesh.currentVertCount == 0) return;
            Rect rect = ((RectTransform)transform).rect;
            var v = new UIVertex();
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref v, i);
                float k = Mathf.Lerp(bottom, top, Mathf.InverseLerp(rect.yMin, rect.yMax, v.position.y));
                Color c = v.color;
                v.color = new Color(c.r * k, c.g * k, c.b * k, c.a);
                mesh.SetUIVertex(v, i);
            }
        }
    }

    // Identidade dos menus e do HUD: fonte de fantasia nos títulos, painéis com profundidade e ícones pintados.
    public sealed partial class PocketGame
    {
        Font titleFont;
        Sprite innerShade;
        readonly Dictionary<string, Sprite> storeIcons = new();

        Font TitleFont => titleFont ? titleFont : titleFont = Resources.Load<Font>("Pocket/Fonts/Cinzel-Bold");

        Text Titled(Text text)
        {
            if (TitleFont) { text.font = TitleFont; text.fontStyle = FontStyle.Normal; }
            return text;
        }

        // Ícone pintado do pacote local; null quando o pacote não está presente.
        Sprite StoreIcon(string key)
        {
            if (storeIcons.TryGetValue(key, out var ready) && ready) return ready;
            var tex = Resources.Load<Texture2D>("PocketStore/Icons/" + key);
            if (!tex) return null;
            return storeIcons[key] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), Vector2.one * .5f, 100f);
        }

        Sprite InnerShade
        {
            get
            {
                if (innerShade) return innerShade;
                const int size = 64;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        var p = new Vector2(x + .5f - size * .5f, y + .5f - size * .5f);
                        float inside = -Slab(p, size * .5f, size * .5f, 13f);
                        float a = inside <= 0 ? 0 : Mathf.Pow(1 - Mathf.Clamp01(inside / 18f), 2);
                        pixels[y * size + x] = new Color32(0, 0, 0, (byte)(a * 190));
                    }
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "sombra interna", wrapMode = TextureWrapMode.Clamp };
                texture.SetPixels32(pixels); texture.Apply(false, true);
                return innerShade = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * 24);
            }
        }

        static Sprite CornerArt => Drawn("canto", 64, p =>
        {
            float bars = Mathf.Min(Rod(p, new(-.86f, .86f), new(.70f, .86f), .09f), Rod(p, new(-.86f, .86f), new(-.86f, -.70f), .09f));
            float gem = (Mathf.Abs(p.x + .44f) + Mathf.Abs(p.y - .44f) - .30f) * .7071f;
            return Mathf.Min(bars, gem);
        });

        // Chamar logo depois de criar o painel, antes do conteúdo.
        Image Decorate(Image panel, float ornament = 0f, bool gradient = true)
        {
            if (gradient) panel.gameObject.AddComponent<PocketGradient>();
            var shade = Fill(panel.transform, 0, 0, 0, 0, Color.white, 0, 1, InnerShade);
            var rect = shade.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            if (ornament > 0) Ornaments(panel.transform, ornament);
            return panel;
        }

        void Ornaments(Transform panel, float size)
        {
            var corners = new[] { new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0), new Vector2(0, 0) };
            for (int i = 0; i < 4; i++)
            {
                var c = corners[i];
                var art = Piece("Canto", panel, Vector2.zero, size, Ink("D8A446"), CornerArt).rectTransform;
                art.anchorMin = art.anchorMax = c;
                art.anchoredPosition = new Vector2(c.x < .5f ? 1 : -1, c.y < .5f ? 1 : -1) * (size * .5f + 3f);
                art.localRotation = Quaternion.Euler(0, 0, -90 * i);
            }
        }

        // Medalhão redondo com aro colorido e ícone pintado (HUD, ficha e carregamento).
        Image Medal(Transform parent, float x, float y, float size, Color ring, Sprite icon)
        {
            var rim = Fill(parent, x, y, size, size, ring, 0, 1, Disc);
            var face = Fill(rim.transform, size * .065f, size * .065f, size * .87f, size * .87f, new Color(.11f, .085f, .16f, 1f), 0, 1, Disc);
            if (icon) Fill(face.transform, size * .065f, size * .065f, size * .74f, size * .74f, Color.white, 0, 1, icon).preserveAspect = true;
            return rim;
        }

        static Sprite LockIcon => Drawn("cadeado", 64, p =>
        {
            float body = Slab(p - new Vector2(0, -.28f), .60f, .48f, .12f);
            float bow = Mathf.Max(Mathf.Abs((p - new Vector2(0, .24f)).magnitude - .40f) - .11f, .20f - p.y);
            float hole = (p - new Vector2(0, -.24f)).magnitude - .13f;
            return Mathf.Max(Mathf.Min(body, bow), -hole);
        });
    }
}
