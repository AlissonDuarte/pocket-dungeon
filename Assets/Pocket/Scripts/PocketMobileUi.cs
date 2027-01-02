using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Peças comuns das telas de menu no celular: área segura, vidro fosco, botões em três níveis, abas, chips e rolagem.
    public sealed partial class PocketGame
    {
        // 2 unidades ≈ 1 ponto num celular deitado; 88 ≈ 44 pontos de toque.
        const float Touch = 88f;

        static readonly Color CardInk = new(.102f, .090f, .149f, .92f), BoardInk = new(.067f, .055f, .106f, .90f);
        static readonly Color SoftInk = new(.80f, .77f, .87f), GoldFill = new(.91f, .71f, .29f), Dark = new(.13f, .08f, .02f);
        static readonly Color Gain = new(.47f, .93f, .50f), Warn = new(1f, .48f, .43f), OffFill = new(.19f, .17f, .25f, .95f), OffText = new(.60f, .57f, .67f);

        // ---------- Área de trabalho ----------
        string screenKey = "";

        // Raiz dentro da área segura. Muda de tela = entra com fade e deslize; redesenhar a mesma tela não pisca.
        RectTransform Stage(string key, out float width, out float height, float margin = 22f)
        {
            Canvas.ForceUpdateCanvases();
            float fullW = ui.rect.width > 100 ? ui.rect.width : 1600f, fullH = ui.rect.height > 100 ? ui.rect.height : 900f;
            GetHudSafeInsets(out float left, out float right, out float bottom, out float top);
            left = Mathf.Max(left, margin); right = Mathf.Max(right, margin);
            bottom = Mathf.Max(bottom, margin * .7f); top = Mathf.Max(top, margin * .55f);
            width = fullW - left - right; height = fullH - top - bottom;
            var root = R("Tela " + key, ui, left, top, width, height);
            if (screenKey != key) PocketTween.Enter(root);
            screenKey = key;
            return root;
        }

        static RectTransform Stretched(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        // ---------- Vidro fosco ----------
        RenderTexture frost;
        bool frostShown, frostReady;
        int sceneMask;

        // Uma foto pequena do cenário, borrada, serve de fundo; enquanto ela cobre a tela a cena 3D nem é desenhada.
        void Frost(float shade = .62f)
        {
            ShootFrost();
            var back = Stretched(R("Vidro", ui, 0, 0, 0, 0)).gameObject.AddComponent<RawImage>();
            back.texture = frost; back.raycastTarget = true;
            back.color = frost ? Color.white : Ink("14111A");
            Stretched(Fill(back.transform, 0, 0, 0, 0, new Color(.055f, .042f, .09f, shade)).rectTransform);
            frostShown = true;
            if (!captureMode && mode == 0 && view && view.cullingMask != 0) { sceneMask = view.cullingMask; view.cullingMask = 0; }
        }

        // Painel de vidro sobre o cenário vivo.
        RectTransform FrostPanel(Transform parent, float x, float y, float w, float h, float shade = .74f)
        {
            ShootFrost();
            var pane = Fill(parent, x, y, w, h, Color.white, 0, 1, Card);
            pane.raycastTarget = true;
            pane.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var glass = Stretched(R("Vidro", pane.transform, 0, 0, 0, 0)).gameObject.AddComponent<RawImage>();
            glass.texture = frost; glass.raycastTarget = false;
            glass.color = frost ? Color.white : Ink("14111A");
            float fullW = Mathf.Max(1, ui.rect.width), fullH = Mathf.Max(1, ui.rect.height);
            // Canto do painel medido a partir do canto superior esquerdo do canvas.
            frostShown = true;
            var corner = (Vector2)ui.InverseTransformPoint(pane.transform.position) - new Vector2(ui.rect.xMin, ui.rect.yMax);
            glass.uvRect = new Rect(corner.x / fullW, 1 + (corner.y - h) / fullH, w / fullW, h / fullH);
            Stretched(Fill(pane.transform, 0, 0, 0, 0, new Color(.067f, .055f, .106f, shade)).rectTransform);
            return pane.rectTransform;
        }

        void ShootFrost()
        {
            if (frostReady && frost) return;
            if (!view) return;
            frostReady = true;
            int w = 320, h = Mathf.Max(90, Mathf.RoundToInt(320 * ui.rect.height / Mathf.Max(1f, ui.rect.width)));
            var shot = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            bool live = canvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.enabled;
            if (live) { canvas.enabled = false; FollowHud(); } // nas capturas a interface também passa pela câmera
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = shot };
            if (RenderPipeline.SupportsRenderRequest(view, request)) RenderPipeline.SubmitRenderRequest(view, request);
            if (live) { canvas.enabled = true; FollowHud(); }
            if (!frost || frost.height != h / 2)
            {
                if (frost) { frost.Release(); Destroy(frost); }
                frost = new RenderTexture(w / 2, h / 2, 0, RenderTextureFormat.ARGB32) { name = "Vidro fosco", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            }
            // Desce e sobe de tamanho: borrão largo sem shader próprio.
            var a = RenderTexture.GetTemporary(w / 2, h / 2, 0, RenderTextureFormat.ARGB32);
            var b = RenderTexture.GetTemporary(w / 4, h / 4, 0, RenderTextureFormat.ARGB32);
            var c = RenderTexture.GetTemporary(w / 8, h / 8, 0, RenderTextureFormat.ARGB32);
            shot.filterMode = a.filterMode = b.filterMode = c.filterMode = FilterMode.Bilinear;
            var active = RenderTexture.active;
            Graphics.Blit(shot, a);
            for (int i = 0; i < 2; i++) { Graphics.Blit(a, b); Graphics.Blit(b, c); Graphics.Blit(c, b); Graphics.Blit(b, a); }
            Graphics.Blit(a, frost);
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(a); RenderTexture.ReleaseTemporary(b); RenderTexture.ReleaseTemporary(c); RenderTexture.ReleaseTemporary(shot);
        }

        // Chamado por ClearUI: a cena volta a ser desenhada e a foto só é refeita quando se sai dos menus.
        void ReleaseFrost()
        {
            if (sceneMask != 0 && view) view.cullingMask = sceneMask;
            sceneMask = 0;
            if (!frostShown) frostReady = false;
            frostShown = false;
        }

        // ---------- Botões ----------
        static Sprite Outline => Drawn("contorno", 64, p => Mathf.Abs(Slab(p, .93f, .93f, .40f)) - .035f, 16);
        static Sprite Underline => Pill;

        Button Tap(Image face, Action use)
        {
            face.raycastTarget = true;
            // O dedo alcança 44 pontos mesmo quando o desenho é menor.
            var area = face.rectTransform.rect.size;
            float reach = Touch / Mathf.Max(.5f, face.transform.lossyScale.x / ui.lossyScale.x); // painéis ampliados já ajudam
            float padX = Mathf.Min(0, (area.x - reach) * .5f), padY = Mathf.Min(0, (area.y - reach) * .5f);
            face.raycastPadding = new Vector4(padX, padY, padX, padY);
            var button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.pressedColor = new Color(.78f, .78f, .78f, 1); colors.disabledColor = Color.white; colors.fadeDuration = .06f;
            button.colors = colors;
            if (use != null) button.onClick.AddListener(() => { Sfx("ui_button", .55f, .98f, 1.03f); use(); });
            return button;
        }

        static void Plain(Text text) { if (text.TryGetComponent<Shadow>(out var shadow)) shadow.enabled = false; }

        static Text Fit(Text text, int min)
        {
            text.resizeTextForBestFit = true; text.resizeTextMinSize = min; text.resizeTextMaxSize = text.fontSize;
            return text;
        }

        // Ícone + texto centralizados juntos.
        Text Caption(Image face, string title, int size, Color color, Sprite icon, Color? iconColor = null)
        {
            var box = face.rectTransform.sizeDelta;
            if (!icon) return Fit(Label(title, face.transform, 10, 2, box.x - 20, box.y - 4, size, color, true, true), 14);
            float mark = size * 1.35f;
            var text = Fit(Label(title, face.transform, 16 + mark + 8, 2, box.x - mark - 36, box.y - 4, size, color, true), 14);
            float wide = Mathf.Min(text.preferredWidth, box.x - mark - 36), left = Mathf.Max(12, (box.x - wide - mark - 10) * .5f);
            text.rectTransform.anchoredPosition = new Vector2(left + mark + 10, -2);
            text.rectTransform.sizeDelta = new Vector2(box.x - left - mark - 18, box.y - 4);
            Fill(face.transform, left, (box.y - mark) * .5f, mark, mark, iconColor ?? color, 0, 1, icon).preserveAspect = true;
            return text;
        }

        // 1º nível: fundo sólido e vibrante. Desligado, fica cinza.
        Button Primary(string title, Transform parent, float x, float y, float w, float h, Action use, Color? fill = null, int size = 26, Sprite icon = null, bool on = true)
        {
            var tone = fill ?? GoldFill;
            var face = Fill(parent, x, y, w, h, on ? tone : OffFill, 0, 1, Card);
            var shade = face.gameObject.AddComponent<PocketGradient>(); shade.top = 1.1f; shade.bottom = .84f;
            bool bright = tone.grayscale > .5f;
            var text = Caption(face, title, size, !on ? OffText : bright ? Dark : Color.white, icon);
            if (on && bright) Plain(text);
            var button = Tap(face, use);
            button.interactable = on;
            return button;
        }

        // 2º nível: contorno fino sobre fundo translúcido.
        Button Secondary(string title, Transform parent, float x, float y, float w, float h, Action use, int size = 22, Sprite icon = null, bool on = true, Color? line = null)
        {
            var face = Fill(parent, x, y, w, h, new Color(.20f, .17f, .28f, .55f), 0, 1, Card);
            Stretched(Fill(face.transform, 0, 0, 0, 0, on ? line ?? new Color(.78f, .68f, .50f, .85f) : new Color(.42f, .39f, .50f, .6f), 0, 1, Outline).rectTransform);
            Caption(face, title, size, on ? parchment : OffText, icon);
            var button = Tap(face, use);
            button.interactable = on;
            return button;
        }

        // 3º nível: voltar, sem moldura, no canto superior esquerdo.
        Button BackButton(Transform parent, Action use, float x = 0, float y = 0)
        {
            var face = Fill(parent, x, y, 158, Touch, new Color(.10f, .085f, .15f, .55f), 0, 1, Card);
            Caption(face, "Voltar", 22, parchment, BackIcon, golden);
            return Tap(face, use);
        }

        // Para os painéis antigos: o voltar sai do rodapé e vai para o canto da tela.
        void BackTo(Action use)
        {
            GetHudSafeInsets(out float left, out _, out _, out float top);
            BackButton(ui, use, Mathf.Max(left, 22), Mathf.Max(top, 14));
        }

        // ---------- Cards, chips e abas ----------
        // Moldura dourada só quando selecionado.
        Image CardBox(Transform parent, float x, float y, float w, float h, bool picked = false, Color? tone = null)
        {
            var face = Fill(parent, x, y, w, h, tone ?? CardInk, 0, 1, Card);
            if (picked) Stretched(Fill(face.transform, 0, 0, 0, 0, Ink("F2C25C"), 0, 1, Outline).rectTransform);
            return face;
        }

        RectTransform Chip(Transform parent, float x, float y, float w, float h, Sprite icon, Color iconColor, string title, int size = 22, Color? color = null)
        {
            var body = Fill(parent, x, y, w, h, new Color(.10f, .085f, .15f, .88f), 0, 1, Pill);
            float mark = Mathf.Min(h * .56f, 40);
            if (icon) Fill(body.transform, h * .28f, (h - mark) * .5f, mark, mark, iconColor, 0, 1, icon).preserveAspect = true;
            float left = icon ? h * .28f + mark + 8 : 14;
            Fit(Label(title, body.transform, left, 0, w - left - 12, h, size, color ?? parchment, true, !icon), 14);
            return body.rectTransform;
        }

        // Abas de texto com sublinhado dourado; rolam na horizontal se não couberem.
        void Tabs(string key, Transform parent, float x, float y, float w, float h, string[] names, int active, Action<int> pick, float least = 150f, int size = 21, Func<int, Color> tint = null)
        {
            float each = Mathf.Max(least, w / names.Length);
            // A faixa de toque passa um pouco do desenho, até os 44 pontos.
            float slack = Mathf.Max(0, (Touch - h) * .5f), at = scrollSpots.TryGetValue(key, out var spot) ? spot.x : 0;
            if (active * each + at < 0) at = -active * each; else if ((active + 1) * each + at > w) at = w - (active + 1) * each;
            scrollSpots[key] = new Vector2(at, 0);
            var strip = ScrollArea(key, parent, x, y - slack, w, h + slack * 2, each * names.Length, h + slack * 2, true);
            for (int i = 0; i < names.Length; i++)
            {
                int id = i;
                bool on = i == active;
                var face = Fill(strip, i * each + 3, slack, each - 6, h, on ? new Color(.24f, .20f, .32f, .80f) : new Color(.12f, .10f, .18f, .55f), 0, 1, Card);
                Fit(Label(names[i].ToUpperInvariant(), face.transform, 6, 0, each - 18, h - 4, size, on ? Color.white : tint != null ? Color.Lerp(tint(i), Color.white, .25f) : SoftInk, true, true), 14);
                if (on) Fill(face.transform, 16, h - 8, each - 38, 5, Ink("F2C25C"), 0, 1);
                Tap(face, () => pick(id));
            }
        }

        // ---------- Rolagem ----------
        readonly Dictionary<string, Vector2> scrollSpots = new();

        // Devolve o conteúdo. A posição sobrevive ao redesenho da tela.
        RectTransform ScrollArea(string key, Transform parent, float x, float y, float w, float h, float contentW, float contentH, bool sideways = false)
        {
            var frame = Fill(parent, x, y, w, h, new Color(0, 0, 0, 0));
            frame.raycastTarget = true;
            frame.gameObject.AddComponent<RectMask2D>();
            var content = R("Conteudo", frame.transform, 0, 0, Mathf.Max(w, contentW), Mathf.Max(h, contentH));
            bool needed = sideways ? contentW > w + 1 : contentH > h + 1;
            if (!needed) return content;
            var spot = scrollSpots.TryGetValue(key, out var saved) ? saved : Vector2.zero;
            content.anchoredPosition = sideways ? new Vector2(Mathf.Clamp(spot.x, w - contentW, 0), 0) : new Vector2(0, Mathf.Clamp(spot.y, 0, contentH - h));
            var scroll = frame.gameObject.AddComponent<ScrollRect>();
            scroll.content = content; scroll.viewport = frame.rectTransform;
            scroll.horizontal = sideways; scroll.vertical = !sideways;
            scroll.movementType = ScrollRect.MovementType.Elastic; scroll.elasticity = .08f; scroll.scrollSensitivity = 40;
            RectTransform knob = null;
            float knobH = h * h / Mathf.Max(h, contentH);
            if (!sideways) knob = Fill(frame.transform, w - 7, 0, 5, knobH, new Color(.85f, .70f, .42f, .55f)).rectTransform;
            void Follow()
            {
                scrollSpots[key] = content.anchoredPosition;
                if (knob) knob.anchoredPosition = new Vector2(w - 7, -Mathf.Clamp01(content.anchoredPosition.y / (contentH - h)) * (h - knobH));
            }
            Follow();
            scroll.onValueChanged.AddListener(_ => Follow());
            return content;
        }

        // Garante que o item escolhido apareça na lista.
        void Reveal(string key, float top, float size, float window, float contentH)
        {
            float at = scrollSpots.TryGetValue(key, out var saved) ? saved.y : 0;
            if (top < at) at = top; else if (top + size > at + window) at = top + size - window;
            scrollSpots[key] = new Vector2(0, Mathf.Clamp(at, 0, Mathf.Max(0, contentH - window)));
        }

        // ---------- Ícones ----------
        static Sprite BackIcon => Drawn("voltar", 96, p => Mathf.Min(Rod(p, new(-.68f, 0), new(.70f, 0), .11f),
            Mathf.Min(Rod(p, new(-.68f, 0), new(-.12f, .52f), .11f), Rod(p, new(-.68f, 0), new(-.12f, -.52f), .11f))));
        static Sprite CheckIcon => Drawn("confere", 96, p => Mathf.Min(Rod(p, new(-.62f, -.05f), new(-.18f, -.50f), .13f), Rod(p, new(-.18f, -.50f), new(.66f, .48f), .13f)));
        static Sprite TurnIcon => Drawn("refazer", 96, p =>
        {
            float ring = Mathf.Abs(p.magnitude - .58f) - .09f, turn = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
            if (turn > 5 && turn < 65) ring = Mathf.Max(ring, .05f); // abertura onde entra a seta
            return Mathf.Min(ring, Shape(p, .41f, .88f, .74f, .30f, .08f, .17f));
        });
        static Sprite PlayIcon => Drawn("assistir", 64, p => Shape(p, -.50f, .72f, .74f, 0, -.50f, -.72f) - .06f);
        static Sprite DownIcon => Drawn("abaixo", 64, p => Shape(p, -.70f, .36f, .70f, .36f, 0, -.52f) - .05f);
        static Sprite AimIcon => Drawn("mira", 96, p => Mathf.Min(Mathf.Min(Mathf.Abs(p.magnitude - .56f) - .09f, p.magnitude - .16f),
            Mathf.Min(Mathf.Min(Rod(p, new(0, .60f), new(0, .90f), .07f), Rod(p, new(0, -.60f), new(0, -.90f), .07f)), Mathf.Min(Rod(p, new(.60f, 0), new(.90f, 0), .07f), Rod(p, new(-.60f, 0), new(-.90f, 0), .07f)))));
        static Sprite SparkIcon => Drawn("magia", 96, p =>
        {
            float Star(Vector2 q, float r) { q = new Vector2(Mathf.Abs(q.x), Mathf.Abs(q.y)) / r; return (Mathf.Pow(q.x, .55f) + Mathf.Pow(q.y, .55f) - 1) * r * .5f; }
            return Mathf.Min(Star(p - new Vector2(-.12f, -.10f), .84f), Star(p - new Vector2(.58f, .58f), .36f));
        });
        static Sprite PersonIcon => Drawn("heroi", 96, p => Mathf.Min((p - new Vector2(0, .42f)).magnitude - .36f,
            Mathf.Max((p - new Vector2(0, -.92f)).magnitude - .82f, -.84f - p.y)));
        static Sprite AnvilIcon => Drawn("forja", 96, p => Mathf.Min(Mathf.Min(Shape(p, -.88f, .34f, .86f, .34f, .86f, .10f, .34f, -.14f, -.30f, -.14f, -.56f, .10f),
            Slab(p - new Vector2(.04f, -.28f), .24f, .24f, .04f)), Mathf.Min(Slab(p - new Vector2(.04f, -.60f), .56f, .13f, .06f), Rod(p, new(-.10f, .62f), new(.48f, .78f), .10f))));
        static Sprite GiftIcon => Drawn("extras", 96, p =>
        {
            float box = Mathf.Min(Slab(p - new Vector2(0, -.36f), .62f, .44f, .08f), Slab(p - new Vector2(0, .22f), .76f, .16f, .06f));
            box = Mathf.Max(box, -(Mathf.Abs(p.x) - .07f));
            return Mathf.Min(box, Mathf.Min(Mathf.Abs((p - new Vector2(.26f, .58f)).magnitude - .20f) - .08f, Mathf.Abs((p - new Vector2(-.26f, .58f)).magnitude - .20f) - .08f));
        });
        static Sprite BrokenSealIcon => Drawn("selo_rompido", 96, p =>
        {
            float seal = Mathf.Min(Mathf.Abs(p.magnitude - .72f) - .12f, p.magnitude - .36f);
            float crack = Mathf.Min(Rod(p, new(.20f, .95f), new(-.14f, .28f), .09f), Mathf.Min(Rod(p, new(-.14f, .28f), new(.18f, -.18f), .09f), Rod(p, new(.18f, -.18f), new(-.16f, -.95f), .09f)));
            return Mathf.Max(seal, -crack);
        });
    }
}
