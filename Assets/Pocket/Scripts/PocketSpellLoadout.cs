using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Os 4 botões de combate vêm da build; antes da dungeon há uma tela de conferência.
    public sealed partial class PocketGame
    {
        sealed class SpellEntry
        {
            public string id, name, shortName, tag, desc, tint, iconKey;
            public float baseCd;
            public int category, art = -1; // art: pintura da folha do HUD
            public Color32 ink;
            public bool martial; // escola Física: golpe de guerreiro, não gasta mana
        }

        const int SpellSlotCount = 4;
        readonly string[] runSpellSlots = new string[SpellSlotCount];
        readonly float[] slotCd = new float[SpellSlotCount];
        readonly float[] slotCdMax = new float[SpellSlotCount];
        readonly bool[] touchSpell = new bool[SpellSlotCount];
        readonly Dictionary<string, Sprite> spellIconCache = new();

        // O HUD consulta a cada quadro: cada magia é montada uma vez só.
        static readonly Dictionary<string, SpellEntry> spellEntries = new();
        static SpellEntry FindSpellEntry(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (!spellEntries.TryGetValue(id, out var entry)) spellEntries[id] = entry = ReadSpellEntry(id);
            return entry;
        }
        static SpellEntry ReadSpellEntry(string id)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith("t:") || !int.TryParse(id.Substring(2), out int n)) return null;
            if (n < 0 || n >= PocketTree.All.Length) return null;
            var p = PocketTree.All[n];
            return new SpellEntry { id = id, name = p.name, shortName = p.name, tag = p.tag, desc = p.desc,
                tint = p.Color, ink = Ink(p.Color), art = Array.IndexOf(PaintedSkills, p.id), iconKey = p.icon, baseCd = p.cooldown, martial = p.school == PocketTree.School.Physical };
        }

        void SyncRunSpellSlots()
        {
            var bar = TreeState.bar;
            for (int i = 0; i < SpellSlotCount; i++)
                runSpellSlots[i] = i < bar.Count ? "t:" + bar[i] : "";
        }

        void ResetSpellSlotCooldowns()
        {
            for (int i = 0; i < SpellSlotCount; i++)
            {
                slotCd[i] = 0f;
                slotCdMax[i] = 0f;
                touchSpell[i] = false;
            }
            FillMana();
        }

        void TickSpellSlotCooldowns(float dt)
        {
            TickMana(dt);
            for (int i = 0; i < SpellSlotCount; i++)
                if (slotCd[i] > 0f) slotCd[i] = Mathf.Max(0f, slotCd[i] - dt);
        }

        Sprite SpellIconSprite(SpellEntry entry)
        {
            if (entry == null) return GrimoireIcon;
            if (spellIconCache.TryGetValue(entry.iconKey, out var cached) && cached) return cached;
            var tex = Resources.Load<Texture2D>("PocketStore/Icons/" + entry.iconKey);
            if (tex)
            {
                var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f);
                return spellIconCache[entry.iconKey] = sp;
            }
            // Fallback procedural limpo quando Assets/AssetStoreLocal não está presente.
            return SwordIcon;
        }

        bool HasExternalSpellIcon(SpellEntry entry)
            => entry != null && Resources.Load<Texture2D>("PocketStore/Icons/" + entry.iconKey) != null;

        bool CanCastSpellSlot(int index)
        {
            if (index < 0 || index >= SpellSlotCount || !hero || !world || toadTime > 0f) return false;
            if (slotCd[index] > 0f) return false;
            var entry = FindSpellEntry(runSpellSlots[index]);
            return entry != null && HasManaFor(entry);
        }

        void CastSpellSlot(int index, Vector3 move)
        {
            if (!CanCastSpellSlot(index)) return;
            var entry = FindSpellEntry(runSpellSlots[index]);
            mana = Mathf.Max(0f, mana - SpellManaCost(entry));
            float cd = Mathf.Max(1.5f, TreeCooldown(entry) * EffCooldownMult());
            slotCdMax[index] = cd;
            slotCd[index] = cd;
            CastTreePower(entry, move);
        }

        // ---------- Conferência da build antes de entrar na dungeon ----------
        public void DrawSpellLoadout(string subtitle, string confirmLabel, Action onConfirm, Action onBack)
        {
            ClearUI();
            SyncRunSpellSlots();
            Frost();
            var state = TreeState;
            var root = Stage("preparo", out float w, out float h);
            BackButton(root, onBack ?? DrawHub);
            Label("SUA BUILD", root, 176, 4, w - 180, 50, 34, parchment, true);
            Fit(Label(string.IsNullOrEmpty(subtitle) ? "Os 4 botões de combate vêm dos grimórios equipados." : subtitle,
                root, 178, 54, w - 180, 32, 20, golden), 14);

            const float top = 108, gap = 16, foot = 100, info = 150;
            float cardW = (w - gap * (SpellSlotCount - 1)) / SpellSlotCount, cardH = Mathf.Min(430, h - top - foot - info - gap * 2);
            float art = Mathf.Min(cardH * .42f, cardW * .6f);
            for (int i = 0; i < SpellSlotCount; i++)
            {
                var entry = FindSpellEntry(runSpellSlots[i]);
                var card = CardBox(root, i * (cardW + gap), top, cardW, cardH).transform;
                if (entry == null)
                {
                    // Botão vazio leva direto aos grimórios.
                    Fill(card, (cardW - art) * .5f, 18, art, art, new Color(.30f, .27f, .38f), 0, 1, GrimoireIcon).preserveAspect = true;
                    Label("Botão livre", card, 8, art + 30, cardW - 16, 40, 24, SoftInk, true, true);
                    Label("Toque para escolher", card, 8, art + 70, cardW - 16, 32, 18, golden, false, true);
                    Tap(card.GetComponent<Image>(), DrawBuild);
                    continue;
                }
                Fill(card, (cardW - art) * .5f, 14, art, art, Color.white, 0, 1, SpellIconSprite(entry)).preserveAspect = true;
                Fit(Titled(Label(entry.name, card, 8, art + 20, cardW - 16, 38, 24, parchment, true, true)), 14);
                Fit(Label(entry.martial ? "Sem custo" : $"{SpellManaCost(entry)} de mana", card, 12, art + 58, cardW - 24, 28, 18, entry.martial ? Ink("D9A066") : Ink("7FB6FF"), true, true), 13);
                Fit(Label(entry.desc, card, 14, art + 90, cardW - 28, cardH - art - 100, 18, SoftInk, false, true), 13);
            }

            float y = top + cardH + gap;
            var band = CardBox(root, 0, y, w, info).transform;
            var arm = FindWare(journal.arm);
            Fit(Label($"Arma: {(arm != null ? arm.name : "Espada comum")}", band, 22, 12, w - 44, 34, 22, parchment, true), 14);
            var passives = ActivePassives(hub: true);
            Fit(Label(passives.Count > 0 ? "Passivas: " + string.Join(" · ", passives) : "Sem passivas: a primeira chega com 10 pontos num atributo.",
                band, 22, 48, w - 44, 58, 19, golden), 13);
            int free = PocketTree.MaxButtons - state.bar.Count;
            if (free > 0) Label($"Você tem {free} {(free == 1 ? "botão" : "botões")} sem grimório.", band, 22, 108, w - 44, 30, 18, Ink("FFE082"), true);

            float act = h - foot + 4, main = Mathf.Min(560, w * .5f);
            Secondary("Grimórios", root, 0, act, 260, 92, DrawBuild, 22, GrimoireIcon);
            Primary(string.IsNullOrEmpty(confirmLabel) ? "Confirmar" : confirmLabel, root, w - main, act, main, 92, onConfirm ?? DrawHub, size: 30);
        }
    }
}
