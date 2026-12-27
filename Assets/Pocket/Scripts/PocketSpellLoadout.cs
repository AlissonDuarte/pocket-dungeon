using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Loadout de 4 magias ativas escolhidas antes da dungeon (pool: 6 grimórios + skills e especiais desbloqueados).
    // Migra saves antigos automaticamente sem repetir magias e exibe tela dedicada de escolha.
    public sealed partial class PocketGame
    {
        sealed class SpellEntry
        {
            public string id, name, shortName, tag, desc, tint, iconKey;
            public float baseCd;
            public int category; // 0 = Grimório, 1 = Skill, 2 = Especial
        }

        const int SpellSlotCount = 4;
        readonly string[] runSpellSlots = new string[SpellSlotCount];
        readonly float[] slotCd = new float[SpellSlotCount];
        readonly float[] slotCdMax = new float[SpellSlotCount];
        readonly bool[] touchSpell = new bool[SpellSlotCount];
        readonly Dictionary<string, Sprite> spellIconCache = new();
        int selectedLoadoutSlot;

        static readonly SpellEntry[] LoadoutSpellPool =
        {
            // 6 Grimórios ativos
            new SpellEntry { id = "g:lance",   name = "Lança do Alvorecer", shortName = "Alvorecer", tag = "Grimório · Ataque",   desc = "Raio perfurante de luz em linha longa.", tint = "6EE2FF", iconKey = "spell_lance",   baseCd = 10f, category = 0 },
            new SpellEntry { id = "g:barrier", name = "Muralha de Prisma",  shortName = "Prisma",    tag = "Grimório · Defesa",   desc = "Barreira hexagonal que absorve e repele.", tint = "78B8F2", iconKey = "spell_barrier", baseCd = 12f, category = 0 },
            new SpellEntry { id = "g:flowers", name = "Jardim das Flores",  shortName = "Flores",    tag = "Grimório · Cura",     desc = "Campo florido que cura e limpa veneno.",  tint = "6DE68C", iconKey = "spell_flowers", baseCd = 14f, category = 0 },
            new SpellEntry { id = "g:chains",  name = "Correntes do Selo",  shortName = "Correntes", tag = "Grimório · Controle", desc = "Prende inimigos e aumenta dano recebido.", tint = "C878F2", iconKey = "spell_chains",  baseCd = 11f, category = 0 },
            new SpellEntry { id = "g:echo",    name = "Eco de Luz",         shortName = "Eco Luz",   tag = "Grimório · Isca",     desc = "Clone luminoso que atrai e dispara raios.", tint = "FFE478", iconKey = "spell_echo",    baseCd = 12f, category = 0 },
            new SpellEntry { id = "g:feather", name = "Passo de Pluma",     shortName = "Pluma",     tag = "Grimório · Buff",     desc = "Acelera ataque, movimento e esquiva.",     tint = "8CF0D8", iconKey = "spell_feather", baseCd = 10f, category = 0 },

            // Skills (padrão + desbloqueáveis por talento/atributo)
            new SpellEntry { id = "sk:0", name = "Guarda de Escudo", shortName = "Escudo",    tag = "Técnica · Defesa",   desc = "Bloqueia golpes frontais e atordoa.",       tint = "4C8DF0", iconKey = "spell_guard", baseCd = 5.1f, category = 1 },
            new SpellEntry { id = "sk:1", name = "Orbe Bifásico",    shortName = "Orbe",      tag = "Elemental · Magia",  desc = "Explosão elemental de fogo e gelo.",        tint = "FF7A38", iconKey = "spell_sk1",   baseCd = 4.0f, category = 1 },
            new SpellEntry { id = "sk:2", name = "Seta Perfurante",  shortName = "Seta",      tag = "Arcana · Magia",     desc = "Projétil arcano que atravessa inimigos.",   tint = "9B78FF", iconKey = "spell_sk2",   baseCd = 3.2f, category = 1 },
            new SpellEntry { id = "sk:3", name = "Prisão de Raízes", shortName = "Raízes",    tag = "Natural · Controle", desc = "Raízes prendem inimigos na área.",          tint = "58C868", iconKey = "spell_sk3",   baseCd = 4.5f, category = 1 },
            new SpellEntry { id = "sk:4", name = "Martelo da Aurora",shortName = "Martelo",   tag = "Luz · Impacto",      desc = "Golpe sagrado em área com atordoamento.",   tint = "FFD464", iconKey = "spell_sk4",   baseCd = 4.5f, category = 1 },
            new SpellEntry { id = "sk:5", name = "Passo Sombrio",    shortName = "Sombra",    tag = "Sombra · Golpe",     desc = "Avanço sombrio com acerto crítico.",        tint = "A56CF0", iconKey = "spell_sk5",   baseCd = 3.8f, category = 1 },
            new SpellEntry { id = "sk:6", name = "Quebra-Escudo",    shortName = "Quebra",    tag = "Força · Impacto",    desc = "Golpe pesado que rompe defesas.",           tint = "E87A42", iconKey = "spell_sk6",   baseCd = 4.0f, category = 1 },
            new SpellEntry { id = "sk:7", name = "Leque de Adagas",  shortName = "Adagas",    tag = "Destreza · Leque",   desc = "Dispara várias adagas em cone rápido.",     tint = "62D4C4", iconKey = "spell_sk7",   baseCd = 3.2f, category = 1 },

            // Especiais (Investida + desbloqueáveis por talento/atributo)
            new SpellEntry { id = "sp:0", name = "Investida",           shortName = "Investida", tag = "Especial · Avanço",  desc = "Avança invencível esmagando e atordoando.", tint = "F0453A", iconKey = "spell_charge", baseCd = 9.0f,  category = 2 },
            new SpellEntry { id = "sp:1", name = "Cataclismo",          shortName = "Cataclismo",tag = "Elemental · Sup.",   desc = "Tempestade de chamas e impacto em área.",   tint = "FF5428", iconKey = "spell_sp1",    baseCd = 14.0f, category = 2 },
            new SpellEntry { id = "sp:2", name = "Fenda Gravitacional", shortName = "Fenda",     tag = "Arcana · Sup.",      desc = "Vórtice que puxa e esmaga inimigos.",       tint = "8B58FF", iconKey = "spell_sp2",    baseCd = 14.0f, category = 2 },
            new SpellEntry { id = "sp:3", name = "Fúria do Bosque",     shortName = "Bosque",    tag = "Natural · Sup.",     desc = "Onda selvagem que fere e regenera.",        tint = "46C260", iconKey = "spell_sp3",    baseCd = 14.0f, category = 2 },
            new SpellEntry { id = "sp:4", name = "Avatar Radiante",     shortName = "Avatar",    tag = "Luz · Sup.",         desc = "Aura divina de velocidade e poder.",        tint = "FFE066", iconKey = "spell_sp4",    baseCd = 14.0f, category = 2 },
            new SpellEntry { id = "sp:5", name = "Chuva de Lâminas",    shortName = "Lâminas",   tag = "Sombra · Sup.",      desc = "Tormenta de lâminas sombrias ao redor.",    tint = "B26BFF", iconKey = "spell_sp5",    baseCd = 14.0f, category = 2 },
            new SpellEntry { id = "sp:6", name = "Explosão Arcana",     shortName = "Explosão",  tag = "Força · Sup.",       desc = "Detonação arcana massiva em volta.",        tint = "FF6E48", iconKey = "spell_sp6",    baseCd = 13.0f, category = 2 },
            new SpellEntry { id = "sp:7", name = "Rajada Letal",        shortName = "Rajada",    tag = "Destreza · Sup.",    desc = "Série veloz de disparos precisos.",         tint = "55E0D0", iconKey = "spell_sp7",    baseCd = 13.0f, category = 2 }
        };

        static readonly string[] DefaultSpellOrder =
        {
            "g:lance", "sk:0", "sp:0", "g:flowers",
            "g:barrier", "g:chains", "g:echo", "g:feather"
        };

        static SpellEntry FindSpellEntry(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < LoadoutSpellPool.Length; i++)
                if (LoadoutSpellPool[i].id == id) return LoadoutSpellPool[i];
            return null;
        }

        static string GrimoireWareIdToSpellId(string wareId)
        {
            string migrated = MigrateGrimoireId(wareId);
            if (string.IsNullOrEmpty(migrated)) return "";
            var ware = Wares.Find(w => w.id == migrated && w.kind == GrimoireTab);
            return ware != null && !string.IsNullOrEmpty(ware.grimoireKey) ? "g:" + ware.grimoireKey : "";
        }

        bool IsSpellUnlocked(Journal j, string id)
        {
            if (j == null || string.IsNullOrEmpty(id)) return false;
            if (id == "sk:0" || id == "sp:0") return true;
            if (id.StartsWith("g:"))
            {
                string key = id.Substring(2);
                var ware = Wares.Find(w => w.kind == GrimoireTab && w.grimoireKey == key);
                if (ware == null) return false;
                if (FreeArsenalTest) return true;
                return j.armory != null && j.armory.Any(a => MigrateGrimoireId(a) == ware.id);
            }
            if (id.StartsWith("sk:") && int.TryParse(id.Substring(3), out int sk))
            {
                if (sk == 0) return true;
                if (sk >= 1 && sk <= 5) return j.nodes != null && j.nodes.Length >= 20 && j.nodes[(sk - 1) * 4 + 1] > 0;
                if (sk == 6) return j.attributes != null && j.attributes.Length >= 5 && j.attributes[0] >= 4;
                if (sk == 7) return j.attributes != null && j.attributes.Length >= 5 && j.attributes[1] >= 4;
                return false;
            }
            if (id.StartsWith("sp:") && int.TryParse(id.Substring(3), out int sp))
            {
                if (sp == 0) return true;
                if (sp >= 1 && sp <= 5) return j.nodes != null && j.nodes.Length >= 20 && j.nodes[(sp - 1) * 4 + 3] > 0;
                if (sp == 6) return j.attributes != null && j.attributes.Length >= 5 && j.attributes[0] >= 7;
                if (sp == 7) return j.attributes != null && j.attributes.Length >= 5 && j.attributes[1] >= 7;
                return false;
            }
            return false;
        }

        List<SpellEntry> UnlockedSpells(Journal j)
        {
            var list = new List<SpellEntry>(LoadoutSpellPool.Length);
            foreach (var e in LoadoutSpellPool)
                if (IsSpellUnlocked(j, e.id)) list.Add(e);
            return list;
        }

        // Garante sempre 4 slots preenchidos, válidos, desbloqueados e sem repetição; migra saves antigos automaticamente.
        void EnsureSpellLoadout(Journal j)
        {
            if (j == null) return;
            MigrateJournalGrimoires(j);
            var chosen = new List<string>(SpellSlotCount);

            void TryAdd(string id)
            {
                if (chosen.Count >= SpellSlotCount || string.IsNullOrEmpty(id)) return;
                if (chosen.Contains(id)) return;
                if (FindSpellEntry(id) == null || !IsSpellUnlocked(j, id)) return;
                chosen.Add(id);
            }

            // 1) Mantém slots salvos válidos sem repetir.
            if (j.spellSlots != null)
                foreach (var s in j.spellSlots) TryAdd(s);

            // 2) Se veio de save antigo (sem 4 slots completos), migra grimório, skill e especial antigos.
            if (chosen.Count < SpellSlotCount)
            {
                TryAdd(GrimoireWareIdToSpellId(j.grimoire));
                TryAdd("sk:" + j.skill);
                TryAdd("sp:" + j.special);
            }

            // 3) Preenche o restante com a ordem padrão sem repetir.
            foreach (var def in DefaultSpellOrder) TryAdd(def);
            foreach (var e in LoadoutSpellPool) TryAdd(e.id);

            j.spellSlots = chosen.Take(SpellSlotCount).ToArray();
            if (j.spellSlots.Length < SpellSlotCount)
            {
                var padded = new string[SpellSlotCount];
                for (int i = 0; i < SpellSlotCount; i++)
                    padded[i] = i < j.spellSlots.Length ? j.spellSlots[i] : DefaultSpellOrder[i];
                j.spellSlots = padded;
            }
        }

        void SyncRunSpellSlots()
        {
            EnsureSpellLoadout(journal);
            for (int i = 0; i < SpellSlotCount; i++)
                runSpellSlots[i] = journal.spellSlots[i];
        }

        void ResetSpellSlotCooldowns()
        {
            for (int i = 0; i < SpellSlotCount; i++)
            {
                slotCd[i] = 0f;
                slotCdMax[i] = 0f;
                touchSpell[i] = false;
            }
        }

        void TickSpellSlotCooldowns(float dt)
        {
            for (int i = 0; i < SpellSlotCount; i++)
                if (slotCd[i] > 0f) slotCd[i] = Mathf.Max(0f, slotCd[i] - dt);
        }

        // Atribui spellId ao slot sem permitir repetição: se já estiver em outro slot, troca de lugar.
        bool SetSpellSlot(Journal j, int slotIndex, string spellId)
        {
            if (j == null || slotIndex < 0 || slotIndex >= SpellSlotCount) return false;
            EnsureSpellLoadout(j);
            if (FindSpellEntry(spellId) == null || !IsSpellUnlocked(j, spellId)) return false;
            int existing = Array.IndexOf(j.spellSlots, spellId);
            if (existing == slotIndex) return true;
            if (existing >= 0)
            {
                string prev = j.spellSlots[slotIndex];
                j.spellSlots[slotIndex] = spellId;
                j.spellSlots[existing] = prev;
            }
            else
            {
                j.spellSlots[slotIndex] = spellId;
            }
            if (spellId.StartsWith("g:"))
            {
                string key = spellId.Substring(2);
                var ware = Wares.Find(w => w.kind == GrimoireTab && w.grimoireKey == key);
                if (ware != null) j.grimoire = ware.id;
            }
            if (SavingAllowed) j.Write();
            SyncRunSpellSlots();
            return true;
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
            return entry.id == "sk:0" ? ShieldIcon
                : entry.id == "sp:0" ? ChargeIcon
                : entry.category == 0 ? GrimoireIcon
                : entry.category == 2 ? ChargeIcon
                : SwordIcon;
        }

        bool HasExternalSpellIcon(SpellEntry entry)
            => entry != null && Resources.Load<Texture2D>("PocketStore/Icons/" + entry.iconKey) != null;

        bool CanCastSpellSlot(int index)
        {
            if (index < 0 || index >= SpellSlotCount || !hero || !world || toadTime > 0f) return false;
            if (slotCd[index] > 0f) return false;
            return FindSpellEntry(runSpellSlots[index]) != null;
        }

        void CastSpellSlot(int index, Vector3 move)
        {
            if (!CanCastSpellSlot(index)) return;
            var entry = FindSpellEntry(runSpellSlots[index]);
            if (entry == null) return;

            float cd = Mathf.Max(2.2f, entry.baseCd * EffCooldownMult());
            slotCdMax[index] = cd;
            slotCd[index] = cd;

            if (entry.id.StartsWith("g:"))
            {
                string key = entry.id.Substring(2);
                grimoireCdMax = cd;
                grimoireCd = cd;
                CastGrimoireByKey(key, entry.name, Ink(entry.tint));
                return;
            }

            if (entry.id.StartsWith("sk:") && int.TryParse(entry.id.Substring(3), out int sk))
            {
                if (sk == 0)
                {
                    action = 2;
                    actionTime = 1.6f;
                    cooldown = cd;
                    forward = Aim(move, 8f);
                    PlayHero("Block", 1f, false);
                    Sfx("hero_shield", .95f, .98f, 1.05f);
                }
                else
                {
                    Cast(sk, false);
                    slotCdMax[index] = Mathf.Max(2.2f, cooldown);
                    slotCd[index] = slotCdMax[index];
                }
                if (EffAttr(4) >= 5) special = Mathf.Min(100, special + 10);
                return;
            }

            if (entry.id.StartsWith("sp:") && int.TryParse(entry.id.Substring(3), out int sp))
            {
                if (special >= 100f) special = 0f;
                if (sp == 0)
                {
                    action = 4;
                    actionTime = .55f;
                    invincible = .75f;
                    dash = Aim(move, 9f);
                    forward = dash;
                    landed = false;
                    PlayHero("Charge", 1.6f, true);
                    Sfx("hero_charge", 1f, .97f, 1.03f);
                    VfxSpecialBurst(hero.position, new Color(1f, .85f, .30f), new Color(1f, .45f, .12f), 2.3f);
                }
                else
                {
                    Cast(sp, true);
                }
            }
        }

        // ---------- Tela clara de escolha das 4 magias antes de entrar na dungeon ----------
        public void DrawSpellLoadout(string subtitle, string confirmLabel, Action onConfirm, Action onBack)
        {
            EnsureSpellLoadout(journal);
            selectedLoadoutSlot = Mathf.Clamp(selectedLoadoutSlot, 0, SpellSlotCount - 1);
            ClearUI();

            var body = Panel(1180, 740);
            Label("Escolha suas 4 Magias", body, 36, 18, 640, 50, 36, parchment, true);
            Label(string.IsNullOrEmpty(subtitle) ? "Toque em um espaço abaixo e escolha a magia que vai no arco de combate." : subtitle,
                body, 38, 68, 920, 28, 17, golden);

            // Faixa superior: os 4 espaços do arco (Esquerda -> Sup. Esq. -> Cima -> Cima Dir.)
            string[] posHints = { "1 · Esquerda", "2 · Sup. Esq.", "3 · Cima", "4 · Cima Dir." };
            for (int i = 0; i < SpellSlotCount; i++)
            {
                int slotIdx = i;
                var entry = FindSpellEntry(journal.spellSlots[i]);
                bool sel = selectedLoadoutSlot == i;
                float x = 38 + i * 280;
                Color tint = sel ? new Color(1.18f, 1.04f, .82f, 1f) : new Color(.78f, .74f, .84f, .94f);
                var card = Fill(body, x, 108, 266, 114, tint, 0, 1, UiSprite("ui_button_9slice", 26f));
                card.raycastTarget = true;
                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = card;
                btn.onClick.AddListener(() => { Sfx("ui_button", .55f, .98f, 1.03f); selectedLoadoutSlot = slotIdx; DrawSpellLoadout(subtitle, confirmLabel, onConfirm, onBack); });

                // Moldura circular do ícone igual ao botão de combate
                var orb = Fill(card.transform, 14, 19, 76, 76, sel ? Ink("F4C553") : Ink(entry != null ? entry.tint : "78B8F2"), 0, 1, Disc);
                Fill(orb.transform, 5, 5, 66, 66, DeepInk, 0, 1, Disc);
                var ic = Fill(orb.transform, 11, 11, 54, 54, Color.white, 0, 1, SpellIconSprite(entry));
                ic.preserveAspect = true;

                Label(posHints[i], card.transform, 100, 12, 158, 22, 13, sel ? Ink("FFE082") : golden, true);
                Label(entry != null ? entry.name : "Vazio", card.transform, 100, 36, 158, 42, 17, parchment, true);
                if (entry != null)
                    Label($"{entry.baseCd * EffCooldownMult(true):0.0}s · {entry.tag}", card.transform, 100, 80, 158, 22, 12, new Color(.84f, .80f, .92f));
            }

            // Descrição detalhada do espaço selecionado
            var selEntry = FindSpellEntry(journal.spellSlots[selectedLoadoutSlot]);
            var descBar = Fill(body, 38, 232, 1104, 42, DeepInk, 0, 1, Card);
            Label(selEntry != null
                ? $"Espaço {selectedLoadoutSlot + 1}: {selEntry.name} — {selEntry.desc}  (Recarga: {selEntry.baseCd * EffCooldownMult(true):0.0}s)"
                : "Selecione uma magia abaixo.",
                descBar.transform, 16, 4, 1072, 34, 16, parchment, true);

            // Grade de magias disponíveis (sem repetir)
            var pool = UnlockedSpells(journal);
            Label($"Magias disponíveis ({pool.Count}) — clique para colocar no Espaço {selectedLoadoutSlot + 1} (sem repetir)",
                body, 38, 282, 920, 26, 17, golden, true);

            int cols = 4;
            float cellW = 266f, cellH = 82f, gapX = 14f, gapY = 10f;
            int maxShown = Mathf.Min(pool.Count, 16);
            for (int k = 0; k < maxShown; k++)
            {
                var e = pool[k];
                int col = k % cols, row = k / cols;
                float cx = 38 + col * (cellW + gapX);
                float cy = 314 + row * (cellH + gapY);
                int equippedAt = Array.IndexOf(journal.spellSlots, e.id);
                bool inSel = equippedAt == selectedLoadoutSlot;

                Color cardCol = inSel
                    ? Color.Lerp(Color.white, Ink(e.tint), .42f)
                    : equippedAt >= 0
                        ? new Color(.72f, .82f, .76f, .94f)
                        : new Color(.84f, .80f, .88f, .92f);

                var item = Fill(body, cx, cy, cellW, cellH, cardCol, 0, 1, UiSprite("ui_button_9slice", 26f));
                item.raycastTarget = true;
                var b = item.gameObject.AddComponent<Button>();
                b.targetGraphic = item;
                string pickId = e.id;
                b.onClick.AddListener(() =>
                {
                    Sfx("ui_button", .55f, .98f, 1.03f);
                    SetSpellSlot(journal, selectedLoadoutSlot, pickId);
                    DrawSpellLoadout(subtitle, confirmLabel, onConfirm, onBack);
                });

                var badge = Fill(item.transform, 10, 13, 56, 56, Ink(e.tint), 0, 1, Disc);
                Fill(badge.transform, 4, 4, 48, 48, DeepInk, 0, 1, Disc);
                var ic = Fill(badge.transform, 8, 8, 40, 40, Color.white, 0, 1, SpellIconSprite(e));
                ic.preserveAspect = true;

                Label(e.name, item.transform, 74, 8, 184, 26, 15, parchment, true);
                Label(e.desc, item.transform, 74, 34, 184, 26, 11, new Color(.85f, .82f, .92f));
                string footer = equippedAt >= 0 ? $"No Espaço {equippedAt + 1} · {e.baseCd * EffCooldownMult(true):0.0}s" : $"{e.tag} · {e.baseCd * EffCooldownMult(true):0.0}s";
                Label(footer, item.transform, 74, 58, 184, 18, 11, equippedAt >= 0 ? Ink("FFE082") : golden, equippedAt >= 0);
            }

            // Rodapé
            UI("Voltar", body, 38, 676, 190, 48, onBack ?? DrawHub, size: 18);
            UI(string.IsNullOrEmpty(confirmLabel) ? "Confirmar" : confirmLabel,
                body, 830, 676, 312, 48, onConfirm ?? DrawHub, new Color(1.0f, .86f, .46f, 1f), 20);
        }
    }
}
