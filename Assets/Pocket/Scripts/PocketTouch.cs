using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Touch controls: same places, colours and feel as touch.gd, drawn as crisp shapes at any resolution.
    public sealed partial class PocketGame
    {
        // Onde cada botão do HUD está: usado pelos marcadores de quest para não ficarem embaixo do dedo.
        sealed class TouchButton { public RectTransform root; public Image icon; }

        RectTransform stickBase;
        TouchButton attackButton, dodgeButton, useButton;
        readonly TouchButton[] spellButtons = new TouchButton[SpellSlotCount];
        static readonly Dictionary<string, Sprite> drawn = new();

        // ---------- Shapes from distance fields (coordinates from -1 to 1) ----------
        static Sprite Drawn(string key, int size, Func<Vector2, float> shape, float border = 0)
        {
            if (drawn.TryGetValue(key, out var ready) && ready) return ready;
            var pixels = new Color32[size * size];
            float edge = 2.4f / size;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var p = new Vector2((x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1);
                    float a = Mathf.Clamp01(.5f - shape(p) / edge);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
                { name = key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(pixels); texture.Apply(true, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * border);
            return drawn[key] = sprite;
        }
        static float Rod(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            Vector2 pa = p - a, ba = b - a;
            return (pa - ba * Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba))).magnitude - r;
        }
        static float Shape(Vector2 p, params float[] xy)
        {
            int n = xy.Length / 2;
            float best = float.MaxValue; bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                var a = new Vector2(xy[i * 2], xy[i * 2 + 1]); var b = new Vector2(xy[j * 2], xy[j * 2 + 1]);
                best = Mathf.Min(best, Rod(p, a, b, 0));
                if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside ? -best : best;
        }
        static float Slab(Vector2 p, float w, float h, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x) - w + r, Mathf.Abs(p.y) - h + r);
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
        }

        static Sprite Disc => Drawn("disco", 256, p => p.magnitude - .985f);
        static Sprite Hoop => Drawn("aro", 256, p => Mathf.Abs(p.magnitude - .94f) - .038f);
        static Sprite Halo => Drawn("halo", 256, p => Mathf.Abs(p.magnitude - .90f) - .07f);
        static Sprite Pill => Drawn("pilula", 64, p => Slab(p, .985f, .985f, .72f), 24);
        static Sprite Card => Drawn("cartao", 64, p => Slab(p, .985f, .985f, .42f), 16);

        static Sprite SwordIcon => Drawn("espada", 128, p =>
        {
            // Rotated 45°: x runs along the blade.
            var q = new Vector2(p.x + p.y, p.y - p.x) * .7071f;
            float blade = Shape(q, -.30f, .13f, .62f, .13f, .92f, 0, .62f, -.13f, -.30f, -.13f);
            float groove = Rod(q, new(-.2f, 0), new(.52f, 0), .025f);
            float guard = Rod(q, new(-.38f, -.34f), new(-.38f, .34f), .075f);
            float grip = Rod(q, new(-.40f, 0), new(-.72f, 0), .075f);
            float pommel = (q - new Vector2(-.82f, 0)).magnitude - .12f;
            return Mathf.Min(Mathf.Min(Mathf.Max(blade, -groove), guard), Mathf.Min(grip, pommel));
        });
        static Sprite ShieldIcon => Drawn("escudo", 128, p =>
        {
            float Plate(float k)
            {
                Vector2 q = p / k;
                float half = q.y > -.02f ? .66f : .66f * Mathf.Sqrt(Mathf.Max(0, 1 - Mathf.Pow((q.y + .02f) / .84f, 2)));
                float side = Mathf.Abs(q.x) - half, top = q.y - (.66f - .10f * Mathf.Abs(Mathf.Cos(q.x * 2.4f)) + .10f), low = -.86f - q.y;
                return Mathf.Max(side * .8f, Mathf.Max(top, low)) * k;
            }
            float rim = Mathf.Max(Plate(1), -Plate(.80f));
            float cross = Mathf.Min(Slab(p - new Vector2(0, -.06f), .085f, .46f, .04f), Slab(p - new Vector2(0, .12f), .33f, .085f, .04f));
            return Mathf.Min(rim, cross);
        });
        static Sprite DodgeIcon => Drawn("esquiva", 128, p =>
        {
            float Chevron(float x) => Mathf.Min(Rod(p, new(x - .32f, .50f), new(x + .16f, 0), .105f), Rod(p, new(x - .32f, -.50f), new(x + .16f, 0), .105f));
            float lines = Mathf.Min(Rod(p, new(-.86f, .24f), new(-.46f, .24f), .06f), Rod(p, new(-.86f, -.24f), new(-.46f, -.24f), .06f));
            return Mathf.Min(Mathf.Min(Chevron(.60f), Chevron(.12f)), lines);
        });
        static Sprite ChargeIcon => Drawn("investida", 128, p =>
            Shape(p, .22f, .90f, -.52f, -.10f, -.06f, -.10f, -.24f, -.90f, .54f, .16f, .06f, .16f) - .03f);
        static Sprite HandIcon => Drawn("interagir", 128, p =>
        {
            float index = Rod(p, new(-.14f, .72f), new(-.14f, -.1f), .115f);
            float fingers = Mathf.Min(Rod(p, new(.12f, .16f), new(.12f, -.2f), .11f), Mathf.Min(Rod(p, new(.35f, .10f), new(.35f, -.2f), .105f), Rod(p, new(.56f, 0), new(.54f, -.3f), .10f)));
            float palm = Slab(p - new Vector2(.20f, -.45f), .44f, .34f, .22f);
            float thumb = Rod(p, new(-.52f, -.10f), new(-.16f, -.50f), .12f);
            return Mathf.Min(Mathf.Min(index, fingers), Mathf.Min(palm, thumb));
        });
        static Sprite GrimoireIcon => Drawn("grimorio", 128, p =>
        {
            float cover = Slab(p, .62f, .72f, .10f);
            float inner = Slab(p - new Vector2(.05f, 0f), .46f, .56f, .06f);
            float spine = Slab(p - new Vector2(-.48f, 0f), .12f, .70f, .05f);
            float starH = Rod(p - new Vector2(.06f, .04f), new(-.24f, 0f), new(.24f, 0f), .07f);
            float starV = Rod(p - new Vector2(.06f, .04f), new(0f, -.26f), new(0f, .26f), .07f);
            return Mathf.Min(Mathf.Min(Mathf.Max(cover, -inner), spine), Mathf.Min(starH, starV));
        });
        static Sprite CoinIcon => Drawn("moeda", 64, p => Mathf.Min(Mathf.Abs(p.magnitude - .74f) - .15f, p.magnitude - .42f));
        static Sprite GemIcon => Drawn("cristal", 64, p => Shape(p, 0, .92f, .66f, .24f, 0, -.92f, -.66f, .24f));
        static Sprite HeartIcon => Drawn("vida", 96, p =>
        {
            float bumps = Mathf.Min((p - new Vector2(-.38f, .30f)).magnitude, (p - new Vector2(.38f, .30f)).magnitude) - .46f;
            return Mathf.Min(bumps, Shape(p, -.77f, .10f, 0, .32f, .77f, .10f, 0, -.84f) - .03f);
        });

        // ---------- Construction ----------
        Image Piece(string name, Transform parent, Vector2 at, float diameter, Color color, Sprite sprite)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            var rect = image.rectTransform; rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = at; rect.sizeDelta = Vector2.one * diameter;
            image.sprite = sprite; image.color = color; image.raycastTarget = false;
            return image;
        }

        static Color Fade(Color c, float a) { c.a = a; return c; }

        static readonly string[] ArmIcons = Array.ConvertAll((ArmKind[])Enum.GetValues(typeof(ArmKind)), k => "arm_" + (int)k);
        Sprite AttackArt => StoreIcon(ArmIcons[(int)Kind]) ?? SwordIcon;

        // Margens de safe area convertidas para coordenadas da UI (respeita notch/Dynamic Island do iPhone em 19,5:9 e 16:9).
        void GetHudSafeInsets(out float left, out float right, out float bottom, out float top)
        {
            left = right = bottom = top = 0f;
            float sw = Mathf.Max(1f, Screen.width);
            float sh = Mathf.Max(1f, Screen.height);
            Rect sa = Screen.safeArea;
            float uiW = ui && ui.rect.width > 10f ? ui.rect.width : 1600f;
            float uiH = ui && ui.rect.height > 10f ? ui.rect.height : 900f;
            left = Mathf.Max(0f, sa.xMin / sw * uiW);
            right = Mathf.Max(0f, (sw - sa.xMax) / sw * uiW);
            bottom = Mathf.Max(0f, sa.yMin / sh * uiH);
            top = Mathf.Max(0f, (sh - sa.yMax) / sh * uiH);
            // Em telas ultrawide 19,5:9+ sem safeArea simulada (desktop/captura), aplica folga lateral suave igual ao iPhone deitado.
            float aspect = Mathf.Max(sw / sh, uiW / Mathf.Max(1f, uiH));
            if (aspect >= 2.0f && right < 20f)
            {
                left = Mathf.Max(left, 44f);
                right = Mathf.Max(right, 44f);
                bottom = Mathf.Max(bottom, 20f);
            }
        }

        Vector2 lastSteer;

    }
}
