using UnityEngine;

namespace PocketDungeon
{
    // Mana: cada magia gasta mana; o ataque básico, a esquiva e o especial continuam grátis.
    // Custo proporcional à recarga base (magia forte = mana cara) e Int aumenta o tanque e a regeneração.
    public sealed partial class PocketGame
    {
        float mana = ManaBase, manaFlash;
        const float ManaBase = 100f, ManaKillGain = 3f;

        float MaxMana => ManaBase + (journal == null ? 0f : EffAttr(PocketTree.Int) * 2f);
        float ManaRegen => (3.4f + (journal == null ? 0f : EffAttr(PocketTree.Int) * .08f)) * (1f + TreeStats.cooldown);

        // raio (recarga 4) ≈ 18, nova (10) ≈ 34, meteoro (20) ≈ 60, avatar (26) ≈ 76.
        static int SpellManaCost(SpellEntry entry) => entry == null ? 0 : Mathf.RoundToInt(8f + entry.baseCd * 2.6f);

        bool HasManaFor(SpellEntry entry) => mana + .01f >= SpellManaCost(entry);

        void FillMana() { mana = MaxMana; manaFlash = 0f; }

        void GainMana(float amount) { if (amount > 0f) mana = Mathf.Min(MaxMana, mana + amount); }

        void TickMana(float dt)
        {
            float max = MaxMana;
            if (mana < max) mana = Mathf.Min(max, mana + ManaRegen * dt);
            else if (mana > max) mana = max;
            if (manaFlash > 0f) manaFlash = Mathf.Max(0f, manaFlash - dt * 2.5f);
        }

        // O botão está pronto (sem recarga), mas falta mana.
        bool SlotLacksMana(int index)
        {
            if (index < 0 || index >= SpellSlotCount || !hero || !world || toadTime > 0f || slotCd[index] > 0f) return false;
            var entry = FindSpellEntry(runSpellSlots[index]);
            return entry != null && !HasManaFor(entry);
        }

        void ManaDenied()
        {
            manaFlash = 1f;
            Say("Mana insuficiente", 1.2f);
            Sfx("ui_button", .5f, .55f, .65f);
        }
    }
}
