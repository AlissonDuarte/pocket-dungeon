using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon.Hud
{
    // Textos de dano e ganho. Todos os itens já existem no prefab: nada é criado nem destruído em jogo.
    public sealed class FloatingCombatText : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Item
        {
            public RectTransform root; public TMP_Text text; public Image alert;
            [System.NonSerialized] public float age; [System.NonSerialized] public Vector3 world; [System.NonSerialized] public Vector2 offset;
            [System.NonSerialized] public bool live, critical;
            [System.NonSerialized] public long order;
        }

        public Item[] items;
        [SerializeField] float life = .7f, rise = 92;
        public Camera view;
        RectTransform layer; Canvas canvas; long sequence;
        static readonly Color CriticalInk = new(1f, .35f, .16f), HeroInk = new(1f, .27f, .22f), GoldInk = new(1f, .82f, .32f), CrystalInk = new(.56f, .87f, 1f);

        void Awake() { Bind(); foreach (var i in items) Hide(i); }
        void Bind() { if (layer) return; layer = (RectTransform)transform; canvas = GetComponentInParent<Canvas>().rootCanvas; }
        void OnEnable() => HudEvents.Popup += Spawn;
        void OnDisable() { HudEvents.Popup -= Spawn; foreach (var i in items) if (i.live) Hide(i); }

        static void Hide(Item i) { i.live = false; i.text.enabled = false; i.alert.enabled = false; }

        public int Live { get { int n = 0; foreach (var i in items) if (i.live) n++; return n; } }
        public Item Last { get { Item best = null; foreach (var i in items) if (i.live && (best == null || i.order > best.order)) best = i; return best; } }

        public void Spawn(HudPopup p)
        {
            Bind();
            // Livre, ou o mais antigo quando a tela está cheia.
            Item pick = items[0];
            foreach (var i in items) { if (!i.live) { pick = i; break; } if (i.order < pick.order) pick = i; }
            pick.live = true; pick.age = 0; pick.world = p.world; pick.order = ++sequence;
            pick.critical = p.kind == HudPopupKind.Critical;
            pick.offset = new Vector2(((sequence % 3) - 1) * 34f, (sequence % 2) * 14f);
            pick.text.enabled = true; pick.alert.enabled = p.kind == HudPopupKind.HeroDamage;
            pick.text.fontSize = p.kind switch { HudPopupKind.Critical => 58, HudPopupKind.Gold or HudPopupKind.Crystals => 38, HudPopupKind.HeroDamage => 46, _ => 42 };
            switch (p.kind)
            {
                case HudPopupKind.Critical: pick.text.color = CriticalInk; pick.text.SetText("-{0} CRÍT!", p.amount); break;
                case HudPopupKind.HeroDamage: pick.text.color = HeroInk; pick.text.SetText("-{0}", p.amount);
                    float half = 30 + (p.amount > 99 ? 3 : p.amount > 9 ? 2 : 1) * 11; pick.alert.rectTransform.anchoredPosition = new Vector2(-half - 12, 2); break;
                case HudPopupKind.Gold: pick.text.color = GoldInk; pick.text.SetText("+{0} Ouro", p.amount); break;
                case HudPopupKind.Crystals: pick.text.color = CrystalInk; pick.text.SetText("+{0} Cristais", p.amount); break;
                case HudPopupKind.Heal: case HudPopupKind.Shield: pick.text.color = p.color; pick.text.SetText("+{0}", p.amount); break;
                case HudPopupKind.Dodge: pick.text.color = p.color; pick.text.SetText("Esquivou"); break;
                default: pick.text.color = p.color; pick.text.SetText("-{0}", p.amount); break;
            }
            pick.root.SetAsLastSibling();
            Place(pick);
        }

        void Update() => Tick(Time.unscaledDeltaTime);

        public void Tick(float dt)
        {
            foreach (var i in items)
            {
                if (!i.live) continue;
                i.age += dt;
                if (i.age >= life) { Hide(i); continue; }
                Place(i);
            }
        }

        void Place(Item i)
        {
            float t = Mathf.Clamp01(i.age / life);
            float punch = i.critical
                ? i.age < .09f ? Mathf.Lerp(.55f, 1.45f, i.age / .09f) : Mathf.Lerp(1.45f, 1f, Mathf.Clamp01((i.age - .09f) / .16f))
                : 1f + .22f * Mathf.Clamp01(1f - i.age / .12f);
            i.root.localScale = new Vector3(punch, punch, 1);
            float alpha = Mathf.Clamp01((1 - t) * 2.4f);
            i.text.canvasRenderer.SetAlpha(alpha); i.alert.canvasRenderer.SetAlpha(alpha);
            if (!view) { i.root.anchoredPosition = i.offset + new Vector2(i.world.x, i.world.y + rise * (1 - (1 - t) * (1 - t))); return; }
            var screen = view.WorldToScreenPoint(i.world);
            if (screen.z <= 0) { i.text.canvasRenderer.SetAlpha(0); i.alert.canvasRenderer.SetAlpha(0); return; }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, screen, canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera, out var local);
            local += i.offset; local.y += rise * (1 - (1 - t) * (1 - t));
            i.root.anchoredPosition = local;
        }
    }
}
