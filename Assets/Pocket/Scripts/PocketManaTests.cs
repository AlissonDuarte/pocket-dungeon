using System;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        void TestCreatureVoices(Action<bool, string> check)
        {
            string[] ids = { "sapo", "lodo", "lodinho", "lodao", "escorpiao", "rato", "morcego", "cobra", "lobo", "lobisomem", "goblin", "bombeiro", "golem", "mumia", "yeti", "mago_gelo", "fantasma", "ent", "diabrete", "salamandra", "automato", "livro" };
            string[] evs = { "attack", "hurt", "death" };
            var missing = new System.Collections.Generic.List<string>();
            foreach (var id in ids) foreach (var ev in evs) if (ResolveVoiceClip(id, ev) == null) missing.Add(id + "_" + ev);
            check(missing.Count == 0, "Toda criatura tem voz própria de ataque, dor e morte" + (missing.Count > 0 ? " (faltam: " + string.Join(",", missing) + ")" : ""));
            var seen = new System.Collections.Generic.HashSet<string>();
            bool distinct = true;
            foreach (var id in new[] { "sapo", "lodo", "escorpiao", "rato", "morcego", "cobra", "lobo" })
                if (!seen.Add(ResolveVoiceClip(id, "attack"))) distinct = false;
            check(distinct, "Sapo, lodo, escorpião, rato, morcego, cobra e lobo não dividem o mesmo som de ataque");
        }

        void TestMana(Action<bool, string> check)
        {
            journal = new Journal(); OpenBook(0);
            journal.attributes = new int[PocketTree.AttrCount];
            journal.build = new[] { "raio", "meteoro" };
            journal.attributes[PocketTree.Nat] = 30; journal.attributes[PocketTree.Fog] = 30; journal.attributes[PocketTree.Int] = 15; journal.level = PocketTree.MaxLevel;
            SyncRunSpellSlots(); ResetSpellSlotCooldowns();

            var raio = FindSpellEntry(runSpellSlots[0]);
            var meteoro = FindSpellEntry(runSpellSlots[1]);
            check(raio != null && meteoro != null, "As duas magias de teste estão equipadas");
            check(Near(mana, MaxMana, .01f) && MaxMana >= 100f, $"Começa com a mana cheia ({mana:0}/{MaxMana:0})");
            check(SpellManaCost(raio) < SpellManaCost(meteoro) && SpellManaCost(raio) > 0, $"Magia mais forte custa mais ({SpellManaCost(raio)} x {SpellManaCost(meteoro)})");

            float before = mana;
            CastSpellSlot(0, Vector3.zero);
            check(Near(before - mana, SpellManaCost(raio), .05f) && slotCd[0] > 0f, "Conjurar gasta o custo e entra em recarga");

            // Sem mana: não conjura, não gasta recarga.
            mana = SpellManaCost(meteoro) - 1f;
            check(!CanCastSpellSlot(1) && SlotLacksMana(1), "Sem mana suficiente a magia não sai");
            CastSpellSlot(1, Vector3.zero);
            check(slotCd[1] <= 0f && Near(mana, SpellManaCost(meteoro) - 1f, .05f), "Tentativa sem mana não gasta nada nem entra em recarga");

            // Regeneração e teto.
            mana = 0f;
            for (int i = 0; i < 40; i++) TickMana(.25f);
            check(mana > 20f && mana <= MaxMana, $"Regenera com o tempo ({mana:0} em 10 s)");
            for (int i = 0; i < 400; i++) TickMana(.25f);
            check(Near(mana, MaxMana, .01f), "A regeneração para no máximo");
            GainMana(50f);
            check(mana <= MaxMana, "Ganho de mana não passa do máximo");

            // Inteligência aumenta o tanque.
            float low = MaxMana;
            journal.attributes[PocketTree.Int] = 30;
            check(MaxMana > low, "Inteligência aumenta a mana máxima");

            // Salvar e carregar a corrida.
            mana = 37f;
            var save = Capture();
            check(Near(save.mana, 37f, .01f), "A mana entra no save da corrida");
            check(new RunSave().mana < 0f, "Save antigo sem mana volta cheio");

            // Barra do HUD.
            BuildPlayUI(); DrawPlayStatus();
            check(manaBar != null && manaText != null && manaText.text.StartsWith("Mana 37"), "HUD mostra a barra de mana");
        }
    }
}
