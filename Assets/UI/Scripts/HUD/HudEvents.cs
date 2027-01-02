using System;
using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon.Hud
{
    // Ordem fixa: os quatro primeiros são os espaços de magia.
    public enum HudAction { Skill1, Skill2, Skill3, Skill4, Attack, Dodge, Swap, Interact, PotionLife, PotionMana, Scroll, Bag, Objective, Special }
    public enum HudPopupKind { Damage, Critical, HeroDamage, Heal, Shield, Gold, Crystals, Dodge }

    public readonly struct HudGauge : IEquatable<HudGauge>
    {
        public readonly int value, max, extra; public readonly bool visible;
        public HudGauge(int value, int max, int extra = 0, bool visible = true) { this.value = value; this.max = max; this.extra = extra; this.visible = visible; }
        public float Ratio => max > 0 ? Mathf.Clamp01((float)value / max) : 0f;
        public bool Equals(HudGauge o) => value == o.value && max == o.max && extra == o.extra && visible == o.visible;
    }

    public readonly struct HudPlace : IEquatable<HudPlace>
    {
        public readonly string title; public readonly int room, rooms, wave;
        public HudPlace(string title, int room, int rooms, int wave = 0) { this.title = title; this.room = room; this.rooms = rooms; this.wave = wave; }
        public bool Equals(HudPlace o) => room == o.room && rooms == o.rooms && wave == o.wave && string.Equals(title, o.title);
    }

    public readonly struct HudObjective : IEquatable<HudObjective>
    {
        public readonly string title, text; public readonly int step, goal, meters; public readonly bool visible;
        public HudObjective(string title, string text, int step, int goal, bool visible = true, int meters = -1)
        { this.title = title; this.text = text; this.step = step; this.goal = goal; this.visible = visible; this.meters = meters; }
        public bool Equals(HudObjective o) => step == o.step && goal == o.goal && meters == o.meters && visible == o.visible && string.Equals(title, o.title) && string.Equals(text, o.text);
    }

    public readonly struct HudBuff : IEquatable<HudBuff>
    {
        public readonly Sprite icon; public readonly Color32 color; public readonly int stacks; public readonly bool painted;
        // painted: o ícone já traz moldura própria (arte da folha); senão o prefab desenha borda e fundo na cor.
        public HudBuff(Sprite icon, Color32 color, int stacks, bool painted = false) { this.icon = icon; this.color = color; this.stacks = stacks; this.painted = painted; }
        public bool Equals(HudBuff o) => ReferenceEquals(icon, o.icon) && stacks == o.stacks && painted == o.painted && color.r == o.color.r && color.g == o.color.g && color.b == o.color.b;
    }

    public readonly struct HudSkill : IEquatable<HudSkill>
    {
        public readonly Sprite icon; public readonly Color32 tint; public readonly string label; public readonly bool visible, painted;
        // painted: o ícone é o disco inteiro; senão vai sobre o disco tingido.
        public HudSkill(Sprite icon, Color32 tint, string label, bool visible = true, bool painted = false) { this.icon = icon; this.tint = tint; this.label = label; this.visible = visible; this.painted = painted; }
        public bool Equals(HudSkill o) => ReferenceEquals(icon, o.icon) && visible == o.visible && painted == o.painted && tint.r == o.tint.r && tint.g == o.tint.g && tint.b == o.tint.b && string.Equals(label, o.label);
    }

    public readonly struct HudCooldown : IEquatable<HudCooldown>
    {
        public readonly float left, total; public readonly bool active, blocked; public readonly int cost;
        public HudCooldown(float left, float total, bool active = false, bool blocked = false, int cost = 0) { this.left = left > 0 ? left : 0; this.total = total; this.active = active; this.blocked = blocked; this.cost = cost; }
        public float Ratio => total > 0 ? Mathf.Clamp01(left / total) : 0f;
        public bool Equals(HudCooldown o) => left == o.left && total == o.total && active == o.active && blocked == o.blocked && cost == o.cost;
    }

    public readonly struct HudPopup
    {
        public readonly HudPopupKind kind; public readonly int amount; public readonly Vector3 world; public readonly Color32 color;
        public HudPopup(HudPopupKind kind, int amount, Vector3 world, Color32 color) { this.kind = kind; this.amount = amount; this.world = world; this.color = color; }
    }

    // Guarda o último valor: só avisa quando muda e atualiza na hora quem assina depois.
    public sealed class HudSignal<T> where T : IEquatable<T>
    {
        event Action<T> Changed;
        T last; bool has;
        public void Publish(T value)
        {
            if (has && last.Equals(value)) return;
            last = value; has = true; Changed?.Invoke(value);
        }
        public void Listen(Action<T> handler) { Changed += handler; if (has) handler(last); }
        public void Ignore(Action<T> handler) => Changed -= handler;
        public void Clear() { Changed = null; has = false; last = default; }
    }

    // Único ponto de contato entre o jogo e o HUD. A UI não conhece regras do jogo.
    public static class HudEvents
    {
        public const int BuffSlots = 6, ActionSlots = 11;

        // Jogo -> HUD
        public static readonly HudSignal<HudGauge> Health = new(), Mana = new(), Experience = new(), Charge = new();
        public static readonly HudSignal<int> Level = new(), Gold = new(), Crystals = new();
        public static readonly HudSignal<HudPlace> Place = new();
        public static readonly HudSignal<HudObjective> Objective = new();
        public static readonly HudSignal<HudBuff>[] Buffs = Make<HudBuff>(BuffSlots);
        public static readonly HudSignal<HudSkill>[] Skills = Make<HudSkill>(ActionSlots);
        public static readonly HudSignal<HudCooldown>[] Cooldowns = Make<HudCooldown>(ActionSlots);
        public static readonly HudSignal<int>[] Stock = Make<int>(ActionSlots);
        public static event Action<HudPopup> Popup;

        // HUD -> jogo
        public static event Action<HudAction, bool> Pressed;
        public static event Action<Vector2> Steered;

        public static void RaisePopup(in HudPopup popup) => Popup?.Invoke(popup);
        public static void RaisePressed(HudAction action, bool down) => Pressed?.Invoke(action, down);
        public static void RaiseSteered(Vector2 tilt) => Steered?.Invoke(tilt);

        static HudSignal<T>[] Make<T>(int count) where T : IEquatable<T>
        {
            var list = new HudSignal<T>[count];
            for (int i = 0; i < count; i++) list[i] = new HudSignal<T>();
            return list;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Health.Clear(); Mana.Clear(); Experience.Clear(); Charge.Clear(); Level.Clear(); Gold.Clear(); Crystals.Clear(); Place.Clear(); Objective.Clear();
            foreach (var s in Buffs) s.Clear();
            foreach (var s in Skills) s.Clear();
            foreach (var s in Cooldowns) s.Clear();
            foreach (var s in Stock) s.Clear();
            Popup = null; Pressed = null; Steered = null;
        }
    }
}
