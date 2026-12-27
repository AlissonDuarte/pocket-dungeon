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
        sealed class TouchButton
        {
            public RectTransform root;
            public Image face, arc, halo, icon;
            public Text name;
            public bool pressed;
            public float scale = 1;
        }

        const float StickRadius = 104, StickDeadZone = .12f;
        static readonly Vector2 StickHome = new(231, 219);
        RectTransform stickBase, stickKnob;
        Image stickArc, stickFace;
        Vector2 stickCenter;
        int stickFinger = int.MinValue;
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

        TouchButton RoundButton(string title, Vector2 fromCorner, float radius, Color color, Sprite icon, Action down, Action up = null)
        {
            var b = new TouchButton();
            var hit = Piece(title, ui, Vector2.zero, radius * 2.3f, Color.clear, null);
            b.root = hit.rectTransform;
            b.root.anchorMin = b.root.anchorMax = new Vector2(1, 0);
            b.root.anchoredPosition = new Vector2(-fromCorner.x, fromCorner.y);
            hit.raycastTarget = true;
            float d = radius * 2;
            b.halo = Piece("Brilho", b.root, Vector2.zero, d * 1.16f, Fade(color, 0), Halo);
            Piece("Sombra", b.root, new Vector2(0, -5), d * 1.02f, new Color(.05f, .03f, .08f, .38f), Disc);
            Piece("Base", b.root, Vector2.zero, d, new Color(.10f, .075f, .15f, .82f), Disc);
            b.face = Piece("Cor", b.root, Vector2.zero, d - 15, Fade(color, .93f), Disc);
            Piece("Luz", b.root, new Vector2(0, radius * .07f), d - 24, new Color(1, 1, 1, .13f), Hoop);
            b.arc = Piece("Recarga", b.root, Vector2.zero, d - 2, Color.white, Hoop);
            b.arc.type = Image.Type.Filled; b.arc.fillMethod = Image.FillMethod.Radial360;
            b.arc.fillOrigin = (int)Image.Origin360.Top; b.arc.fillClockwise = true; b.arc.fillAmount = 0;
            Piece("Sombra do ícone", b.root, new Vector2(0, radius * .16f - 3), radius * .92f, new Color(.10f, .05f, .12f, .42f), icon);
            b.icon = Piece("Ícone", b.root, new Vector2(0, radius * .16f), radius * .92f, Color.white, icon);
            int size = Mathf.RoundToInt(radius * .235f);
            b.name = Label(title, b.root, 0, 0, d, size + 8, size, Color.white, true, true);
            var rect = b.name.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f; rect.anchoredPosition = new Vector2(0, -radius * .53f);
            BindPress(hit.gameObject, () => { b.pressed = true; down(); }, () => { b.pressed = false; up?.Invoke(); });
            return b;
        }

        static void BindPress(GameObject target, Action down, Action up)
        {
            var trigger = target.AddComponent<EventTrigger>();
            void Add(EventTriggerType kind, Action act)
            {
                var entry = new EventTrigger.Entry { eventID = kind };
                entry.callback.AddListener(_ => act()); trigger.triggers.Add(entry);
            }
            Add(EventTriggerType.PointerDown, down); Add(EventTriggerType.PointerUp, up);
        }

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

        TouchButton SpellArcButton(int slotIndex, Vector2 fromCorner, float radius, SpellEntry entry)
        {
            var b = new TouchButton();
            Color ringColor = entry != null ? Ink(entry.tint) : Ink("C8A048");
            var hit = Piece($"Magia_{slotIndex + 1}", ui, Vector2.zero, radius * 2.25f, Color.clear, null);
            b.root = hit.rectTransform;
            b.root.anchorMin = b.root.anchorMax = new Vector2(1, 0);
            b.root.anchoredPosition = new Vector2(-fromCorner.x, fromCorner.y);
            hit.raycastTarget = true;
            float d = radius * 2f;
            b.halo = Piece("Brilho", b.root, Vector2.zero, d * 1.18f, Fade(ringColor, 0), Halo);
            Piece("Sombra", b.root, new Vector2(0, -5), d * 1.04f, new Color(.04f, .02f, .07f, .48f), Disc);
            // Aro metálico dourado/colorido (inspirado no arco clássico da referência)
            Piece("AroExterno", b.root, Vector2.zero, d, Color.Lerp(Ink("D8A446"), ringColor, .45f), Disc);
            b.face = Piece("Cor", b.root, Vector2.zero, d - 12f, new Color(.11f, .085f, .16f, .94f), Disc);
            Piece("Luz", b.root, Vector2.zero, d - 10f, new Color(1f, .94f, .76f, .24f), Hoop);
            b.icon = Piece("Ícone", b.root, new Vector2(0, 2f), d - 24f, Color.white, SpellIconSprite(entry));
            b.icon.preserveAspect = true;
            b.arc = Piece("Recarga", b.root, Vector2.zero, d - 2f, new Color(1f, .92f, .62f, .95f), Hoop);
            b.arc.type = Image.Type.Filled; b.arc.fillMethod = Image.FillMethod.Radial360;
            b.arc.fillOrigin = (int)Image.Origin360.Top; b.arc.fillClockwise = true; b.arc.fillAmount = 0;
            int size = Mathf.RoundToInt(radius * .28f);
            b.name = Label("", b.root, 0, 0, d, size + 10, size, Color.white, true, true);
            var rect = b.name.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * .5f;
            rect.anchoredPosition = new Vector2(0, 0);
            int captured = slotIndex;
            BindPress(hit.gameObject, () => { b.pressed = true; touchSpell[captured] = true; }, () => { b.pressed = false; });
            return b;
        }

        void BuildTouchControls()
        {
            SyncRunSpellSlots();
            GetHudSafeInsets(out float safeL, out float safeR, out float safeB, out _);

            // The whole lower left of the screen listens; the stick appears under the thumb.
            var zone = Piece("Área do direcional", ui, Vector2.zero, 0, Color.clear, null);
            zone.rectTransform.anchorMin = Vector2.zero; zone.rectTransform.anchorMax = new Vector2(.5f, .75f);
            zone.rectTransform.offsetMin = zone.rectTransform.offsetMax = Vector2.zero;
            zone.raycastTarget = true;
            zone.transform.SetAsFirstSibling();
            BindPointer(zone.gameObject, StickDown, StickUp, StickDrag);

            Vector2 stickStart = new Vector2(StickHome.x + safeL, StickHome.y + safeB);
            var shell = Piece("Direcional", ui, stickStart, StickRadius * 2 + 22, new Color(.10f, .075f, .15f, .30f), Disc);
            shell.rectTransform.anchorMin = shell.rectTransform.anchorMax = Vector2.zero;
            stickBase = shell.rectTransform; stickCenter = stickStart; stickFinger = int.MinValue;
            stickFace = Piece("Fundo", stickBase, Vector2.zero, StickRadius * 2 + 6, new Color(1, 1, 1, .09f), Disc);
            stickArc = Piece("Aro", stickBase, Vector2.zero, StickRadius * 2 + 22, new Color(1, 1, 1, .42f), Hoop);
            for (int i = 0; i < 4; i++)
            {
                float turn = i * 90 * Mathf.Deg2Rad;
                var tip = Piece("Marca", stickBase, new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * (StickRadius - 14), 15, new Color(1, 1, 1, .34f),
                    Drawn("marca", 32, p => Shape(p, .7f, 0, -.5f, .75f, -.5f, -.75f)));
                tip.rectTransform.localRotation = Quaternion.Euler(0, 0, i * 90);
            }
            stickKnob = Piece("Pino", stickBase, Vector2.zero, 100, new Color(1, 1, 1, .88f), Disc).rectTransform;
            Piece("Sombra", stickKnob, Vector2.zero, 84, new Color(.42f, .38f, .50f, .22f), Disc);
            Piece("Luz", stickKnob, Vector2.zero, 100, new Color(.10f, .075f, .15f, .30f), Hoop);

            // Lado direito: botão grande de auto-ataque no canto inferior direito + 4 magias em arco em volta.
            Vector2 atkCenter = new Vector2(158f + safeR, 152f + safeB);
            attackButton = RoundButton("Atacar", atkCenter, 104f, Ink("F2B632"), SwordIcon, () => touchAttack = true, () => touchAttack = false);

            // Arco das 4 magias (esquerda, superior esquerda, cima, cima direita) — sem sobreposição.
            float arcRadius = 214f;
            float[] arcAnglesDeg = { 192f, 153f, 114f, 75f };
            for (int i = 0; i < SpellSlotCount; i++)
            {
                float rad = arcAnglesDeg[i] * Mathf.Deg2Rad;
                // fromCorner.x cresce para a esquerda; fromCorner.y cresce para cima.
                Vector2 pos = new Vector2(atkCenter.x - Mathf.Cos(rad) * arcRadius, atkCenter.y + Mathf.Sin(rad) * arcRadius);
                var entry = FindSpellEntry(runSpellSlots[i]);
                spellButtons[i] = SpellArcButton(i, pos, 62f, entry);
            }

            // Esquiva: botão pequeno fora do arco.
            dodgeButton = RoundButton("Esquiva", new Vector2(502f + safeR, 116f + safeB), 54f, Ink("5FC7A0"), DodgeIcon, () => touchDodge = true);
            // Interagir: fora do arco e só aparece quando há algo interagível por perto.
            useButton = RoundButton("Interagir", new Vector2(486f + safeR, 246f + safeB), 52f, Ink("9B6FE0"), HandIcon, () => touchUse = true);
            useButton.root.gameObject.SetActive(false);
            BuildPassiveChip(safeR, safeB);
        }

        void StickDown(PointerEventData e)
        {
            if (stickFinger != int.MinValue) return;
            stickFinger = e.pointerId;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(ui, e.position, e.pressEventCamera, out var p);
            var corner = p - ui.rect.min;
            stickCenter = new Vector2(Mathf.Max(corner.x, StickRadius + 16), Mathf.Max(corner.y, StickRadius + 16));
            stickBase.anchoredPosition = stickCenter;
            StickDrag(e);
        }
        void StickDrag(PointerEventData e)
        {
            if (e.pointerId != stickFinger) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(ui, e.position, e.pressEventCamera, out var p);
            SteerStick((p - ui.rect.min - stickCenter) / StickRadius);
        }
        void StickUp(PointerEventData e)
        {
            if (e.pointerId != stickFinger) return;
            stickFinger = int.MinValue; stickCenter = StickHome;
            SteerStick(Vector2.zero);
        }
        void SteerStick(Vector2 tilt)
        {
            tilt = Vector2.ClampMagnitude(tilt, 1);
            float push = tilt.magnitude;
            touchMove = push < StickDeadZone ? Vector2.zero : tilt / push * Mathf.InverseLerp(StickDeadZone, .92f, push);
            if (stickKnob) stickKnob.anchoredPosition = tilt * StickRadius * .82f;
        }

        void DrawTouchControls()
        {
            if (!stickBase) return;
            float dt = captureMode ? 1 : Time.unscaledDeltaTime;
            bool held = stickFinger != int.MinValue;
            if (!held)
            {
                GetHudSafeInsets(out float safeL, out _, out float safeB, out _);
                Vector2 home = new Vector2(StickHome.x + safeL, StickHome.y + safeB);
                stickBase.anchoredPosition = Vector2.Lerp(stickBase.anchoredPosition, home, 1 - Mathf.Exp(-16 * dt));
                // Mirrors keyboard and gamepad, and springs back to the centre.
                var lean = captureMode ? touchMove : Vector2.ClampMagnitude(lastSteer, 1);
                stickKnob.anchoredPosition = Vector2.Lerp(stickKnob.anchoredPosition, lean * StickRadius * .82f, 1 - Mathf.Exp(-22 * dt));
            }
            stickArc.color = new Color(1, 1, 1, held ? .70f : .42f);
            stickFace.color = new Color(1, 1, 1, held ? .15f : .09f);

            Paint(attackButton, attackHeld || action == 1, 1, false, dt);
            Paint(dodgeButton, action == 3, dodgeDelay <= 0 ? 1 : 1 - dodgeDelay / 1.1f, false, dt);

            bool canInteract = !string.IsNullOrEmpty(missionPrompt);
            if (useButton != null && useButton.root)
            {
                if (useButton.root.gameObject.activeSelf != canInteract) useButton.root.gameObject.SetActive(canInteract);
                if (canInteract)
                {
                    Paint(useButton, false, 1f, true, dt);
                    useButton.arc.fillAmount = 0;
                }
            }

            for (int i = 0; i < SpellSlotCount; i++)
            {
                var sb = spellButtons[i];
                if (sb == null || !sb.root) continue;
                var entry = FindSpellEntry(runSpellSlots[i]);
                if (entry == null) { sb.root.gameObject.SetActive(false); continue; }
                if (!sb.root.gameObject.activeSelf) sb.root.gameObject.SetActive(true);
                var spIcon = SpellIconSprite(entry);
                if (sb.icon.sprite != spIcon) sb.icon.sprite = spIcon;
                float cd = slotCd[i];
                float ready = cd <= 0f ? 1f : 1f - cd / Mathf.Max(slotCdMax[i], .1f);
                bool full = cd <= 0f && toadTime <= 0f;
                sb.name.text = cd > .05f ? $"{cd:0.0}s" : "";
                float pulse = full ? 1f + Mathf.Sin(time * 5.2f + i) * .025f : 1f;
                sb.scale = Mathf.Lerp(sb.scale, sb.pressed ? .92f : pulse, 1 - Mathf.Exp(-28 * dt));
                sb.root.localScale = Vector3.one * sb.scale;
                sb.face.color = new Color(.11f, .085f, .16f, full ? .92f : .96f);
                sb.icon.color = full ? Color.white : new Color(.48f, .46f, .54f, .68f);
                sb.arc.fillAmount = full ? 0f : Mathf.Clamp01(ready);
                sb.halo.color = Fade(Ink(entry.tint), full ? .32f + Mathf.Sin(time * 5.2f + i) * .14f : 0f);
            }
        }
        float skillSpan;
        Vector2 lastSteer;

        void Paint(TouchButton b, bool active, float ready, bool glow, float dt)
        {
            bool down = b.pressed || active, full = ready >= 1;
            float pulse = glow ? 1 + Mathf.Sin(time * 6) * .035f : 1;
            b.scale = Mathf.Lerp(b.scale, down ? .93f : pulse, 1 - Mathf.Exp(-28 * dt));
            b.root.localScale = Vector3.one * b.scale;
            b.face.color = Fade(b.face.color, Mathf.MoveTowards(b.face.color.a, full ? .93f : .30f, dt * 6));
            b.icon.color = new Color(1, 1, 1, full ? 1 : .62f);
            b.name.color = new Color(1, 1, 1, full ? 1 : .70f);
            b.arc.fillAmount = full ? 0 : Mathf.Clamp01(ready);
            b.halo.color = Fade(b.halo.color, glow ? .45f + Mathf.Sin(time * 6) * .2f : 0);
        }
    }
}
