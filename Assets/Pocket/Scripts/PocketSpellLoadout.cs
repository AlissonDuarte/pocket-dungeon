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
            public int category;
            public bool martial; // escola Física: golpe de guerreiro, não gasta mana
        }

        const int SpellSlotCount = 4;
        readonly string[] runSpellSlots = new string[SpellSlotCount];
        readonly float[] slotCd = new float[SpellSlotCount];
        readonly float[] slotCdMax = new float[SpellSlotCount];
        readonly bool[] touchSpell = new bool[SpellSlotCount];
        readonly Dictionary<string, Sprite> spellIconCache = new();

        static SpellEntry FindSpellEntry(string id)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith("t:") || !int.TryParse(id.Substring(2), out int n)) return null;
            if (n < 0 || n >= PocketTree.All.Length) return null;
            var p = PocketTree.All[n];
            return new SpellEntry { id = id, name = p.name, shortName = p.name, tag = p.tag, desc = p.desc,
                tint = p.Color, iconKey = p.icon, baseCd = p.cooldown, martial = p.school == PocketTree.School.Physical };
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
            var state = TreeState;
            var body = Panel(1120, 560);
            Label("Sua build", body, 36, 18, 640, 50, 36, parchment, true);
            Label(string.IsNullOrEmpty(subtitle) ? "Os 4 botões de combate vêm dos grimórios equipados." : subtitle,
                body, 38, 68, 1040, 28, 17, golden);

            for (int i = 0; i < SpellSlotCount; i++)
            {
                var entry = FindSpellEntry(runSpellSlots[i]);
                var card = Fill(body, 38 + i * 264, 112, 252, 190, Ink("221D2E"), 0, 1, Card);
                Decorate(card, 18f);
                if (entry == null)
                {
                    Label("Botão livre", card.transform, 8, 70, 236, 40, 18, golden, false, true);
                    continue;
                }
                var orb = Fill(card.transform, 88, 12, 76, 76, Ink(entry.tint), 0, 1, Disc);
                Fill(orb.transform, 5, 5, 66, 66, DeepInk, 0, 1, Disc);
                Fill(orb.transform, 11, 11, 54, 54, Color.white, 0, 1, SpellIconSprite(entry)).preserveAspect = true;
                Titled(Label(entry.name, card.transform, 6, 94, 240, 30, 18, parchment, true, true));
                Label(entry.martial ? "Golpe marcial: sem custo" : $"Custo: {SpellManaCost(entry)} de mana", card.transform, 12, 122, 228, 22, 14, entry.martial ? Ink("D9A066") : Ink("7FB6FF"), true, true);
                Label(entry.desc, card.transform, 12, 144, 228, 44, 12, new Color(.84f, .80f, .92f), false, true);
            }

            var arm = FindWare(journal.arm);
            Label($"Arma (ataque básico): {(arm != null ? arm.name : "Espada comum")}", body, 38, 322, 1040, 30, 19, parchment, true);
            var passives = ActivePassives(hub: true);
            Label(passives.Count > 0 ? "Passivas: " + string.Join(" · ", passives) : "Sem passivas: a primeira chega com 10 pontos num atributo.",
                body, 38, 356, 1040, 56, 17, golden);
            int free = PocketTree.MaxButtons - state.bar.Count;
            if (free > 0) Label($"Você tem {free} {(free == 1 ? "botão" : "botões")} sem grimório.", body, 38, 416, 1040, 28, 17, Ink("FFE082"), true);

            UI("Voltar", body, 38, 480, 190, 52, onBack ?? DrawHub, size: 18);
            UI("Grimórios", body, 244, 480, 220, 52, DrawBuild, size: 18);
            UI(string.IsNullOrEmpty(confirmLabel) ? "Confirmar" : confirmLabel,
                body, 770, 480, 312, 52, onConfirm ?? DrawHub, new Color(1.0f, .86f, .46f, 1f), 20);
        }
    }
}
