using UnityEngine;

namespace PocketDungeon
{
    // Mana é o combustível do conjurador: toda magia gasta, mas os golpes marciais (escola Física),
    // o ataque básico, a esquiva e o especial são grátis. O guerreiro puro não usa mana nem vê a barra.
    // O tanque e a regeneração nascem da Inteligência: sem ela só cabe uma magia curta, com ela o conjurador sustenta a luta.
    public sealed partial class PocketGame
    {
        float mana = ManaBase, manaFlash;
        const float ManaBase = 40f, ManaPerInt = 5f, ManaKillGain = 3f;

        float IntPoints => journal == null ? 0f : EffAttr(PocketTree.Int);
        float MaxMana => ManaBase + IntPoints * ManaPerInt;
        float ManaRegen => (2f + IntPoints * .25f) * (1f + TreeStats.cooldown);

        // raio (recarga 4) ≈ 18, nova (10) ≈ 34, meteoro (20) ≈ 60. Golpe marcial = 0.
        static int SpellManaCost(SpellEntry entry) => entry == null || entry.martial ? 0 : Mathf.RoundToInt(8f + entry.baseCd * 2.6f);

        // A build equipou alguma magia que gasta mana? Senão a barra nem aparece.
        bool UsesMana
        {
            get
            {
                for (int i = 0; i < SpellSlotCount; i++)
                    if (SpellManaCost(FindSpellEntry(runSpellSlots[i])) > 0) return true;
                return false;
            }
        }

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
