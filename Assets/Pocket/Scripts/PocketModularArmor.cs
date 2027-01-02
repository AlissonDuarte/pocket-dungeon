using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        public const int ArmorSlotCount = 6;
        public static readonly string[] ArmorSlotNames = { "Elmo", "Ombreiras", "Peitoral", "Capa", "Botas", "Manoplas" };

        public sealed class ArmorSetDef
        {
            public string id, displayName, roleTag;
            public Color swatch;
            public bool starter;
            public float setBonusHp, setBonusArmor, setBonusMagic, setBonusCrit;
            public string setBonusLabel;
        }

        public sealed class ArmorPieceDef
        {
            public string setId;
            public int slot; // 0..5
            public string displayName;
            public int goldPrice;
            public float hp, armor, damage, magic, move, crit;
        }

        public struct ArmorBonusTotals
        {
            public float hp, armor, damage, magic, move, crit;
            public string activeSetBonus;
        }

        static readonly ArmorSetDef[] ArmorSets =
        {
            new ArmorSetDef
            {
                id = "guardiao_real",
                displayName = "Guardião Real",
                roleTag = "Inicial",
                swatch = new Color(0.24f, 0.48f, 0.86f),
                starter = true,
                setBonusLabel = "Armadura inicial equilibrada"
            },
            new ArmorSetDef
            {
                id = "paladino_solar",
                displayName = "Paladino Solar",
                roleTag = "Tanque Radiante",
                swatch = new Color(0.92f, 0.76f, 0.28f),
                starter = false,
                setBonusHp = 25f,
                setBonusArmor = 0.06f,
                setBonusLabel = "3+ peças: +25 Vida · +6% Armadura"
            },
            new ArmorSetDef
            {
                id = "guardiao_biblioteca",
                displayName = "Guardião da Biblioteca",
                roleTag = "Arcano Ágil",
                swatch = new Color(0.36f, 0.34f, 0.74f),
                starter = false,
                setBonusMagic = 0.15f,
                setBonusCrit = 0.06f,
                setBonusLabel = "3+ peças: +15% Magia · +6% Crít."
            }
        };

        static readonly ArmorPieceDef[] ArmorCatalog =
        {
            // Guardião Real (Inicial — gratuito, baseline 0 para manter equilíbrio inicial)
            new ArmorPieceDef { setId = "guardiao_real", slot = 0, displayName = "Elmo do Guardião Real", goldPrice = 0 },
            new ArmorPieceDef { setId = "guardiao_real", slot = 1, displayName = "Ombreiras do Guardião Real", goldPrice = 0 },
            new ArmorPieceDef { setId = "guardiao_real", slot = 2, displayName = "Peitoral do Guardião Real", goldPrice = 0 },
            new ArmorPieceDef { setId = "guardiao_real", slot = 3, displayName = "Capa do Guardião Real", goldPrice = 0 },
            new ArmorPieceDef { setId = "guardiao_real", slot = 4, displayName = "Botas do Guardião Real", goldPrice = 0 },
            new ArmorPieceDef { setId = "guardiao_real", slot = 5, displayName = "Manoplas do Guardião Real", goldPrice = 0 },

            // Paladino Solar (Loja — Vida, Armadura e Dano)
            new ArmorPieceDef { setId = "paladino_solar", slot = 0, displayName = "Elmo do Paladino Solar", goldPrice = 80, hp = 14f, armor = 0.03f },
            new ArmorPieceDef { setId = "paladino_solar", slot = 1, displayName = "Ombreiras do Paladino Solar", goldPrice = 75, damage = 0.09f, armor = 0.02f },
            new ArmorPieceDef { setId = "paladino_solar", slot = 2, displayName = "Peitoral do Paladino Solar", goldPrice = 120, hp = 28f, armor = 0.05f },
            new ArmorPieceDef { setId = "paladino_solar", slot = 3, displayName = "Capa do Paladino Solar", goldPrice = 70, hp = 10f, magic = 0.05f },
            new ArmorPieceDef { setId = "paladino_solar", slot = 4, displayName = "Botas do Paladino Solar", goldPrice = 65, move = 0.05f, armor = 0.02f },
            new ArmorPieceDef { setId = "paladino_solar", slot = 5, displayName = "Manoplas do Paladino Solar", goldPrice = 85, damage = 0.10f, crit = 0.04f },

            // Guardião da Biblioteca (Loja — Magia, Crítico e Velocidade)
            new ArmorPieceDef { setId = "guardiao_biblioteca", slot = 0, displayName = "Capuz-Elmo da Biblioteca", goldPrice = 80, magic = 0.14f, crit = 0.04f },
            new ArmorPieceDef { setId = "guardiao_biblioteca", slot = 1, displayName = "Ombreiras da Biblioteca", goldPrice = 75, magic = 0.10f, damage = 0.06f },
            new ArmorPieceDef { setId = "guardiao_biblioteca", slot = 2, displayName = "Peitoral do Arquivista", goldPrice = 120, hp = 16f, magic = 0.14f, armor = 0.03f },
            new ArmorPieceDef { setId = "guardiao_biblioteca", slot = 3, displayName = "Manto da Biblioteca", goldPrice = 70, magic = 0.08f, move = 0.05f },
            new ArmorPieceDef { setId = "guardiao_biblioteca", slot = 4, displayName = "Botas da Biblioteca", goldPrice = 65, move = 0.08f, crit = 0.03f },
            new ArmorPieceDef { setId = "guardiao_biblioteca", slot = 5, displayName = "Manoplas da Biblioteca", goldPrice = 85, crit = 0.08f, damage = 0.08f },
        };

        int selectedArmorSlot;

        static string ArmorPieceKey(string setId, int slot) => $"{setId}:{slot}";

        static ArmorSetDef FindArmorSet(string setId) =>
            Array.Find(ArmorSets, s => string.Equals(s.id, setId, StringComparison.OrdinalIgnoreCase));

        static ArmorPieceDef FindArmorPiece(string setId, int slot) =>
            Array.Find(ArmorCatalog, p => p.slot == slot && string.Equals(p.setId, setId, StringComparison.OrdinalIgnoreCase));

        bool OwnsArmorPiece(string setId, int slot)
        {
            if (string.IsNullOrEmpty(setId) || setId == "guardiao_real") return true;
            if (journal?.ownedArmorPieces == null) return false;
            return Array.IndexOf(journal.ownedArmorPieces, ArmorPieceKey(setId, slot)) >= 0;
        }

        string EquippedArmorSetForSlot(int slot)
        {
            if (journal == null || slot < 0 || slot >= ArmorSlotCount) return "guardiao_real";
            journal.EnsureArmorSlots();
            return journal.armorSlots[slot] ?? "";
        }

        bool BuyArmorPiece(ArmorPieceDef piece)
        {
            if (piece == null || journal == null) return false;
            if (OwnsArmorPiece(piece.setId, piece.slot)) return true;
            if (journal.gold < piece.goldPrice) return false;
            journal.gold -= piece.goldPrice;
            var list = journal.ownedArmorPieces != null ? new List<string>(journal.ownedArmorPieces) : new List<string>();
            string key = ArmorPieceKey(piece.setId, piece.slot);
            if (!list.Contains(key)) list.Add(key);
            journal.ownedArmorPieces = list.ToArray();
            journal.EnsureArmorSlots();
            journal.armorSlots[piece.slot] = piece.setId;
            journal.Write();
            RefreshAllModularArmorVisuals();
            return true;
        }

        void EquipArmorPiece(string setId, int slot)
        {
            if (journal == null || slot < 0 || slot >= ArmorSlotCount) return;
            if (!string.IsNullOrEmpty(setId) && !OwnsArmorPiece(setId, slot)) return;
            journal.EnsureArmorSlots();
            journal.armorSlots[slot] = setId ?? "";
            journal.Write();
            RefreshAllModularArmorVisuals();
        }

        void EquipFullOwnedArmorSet(string setId)
        {
            if (journal == null) return;
            journal.EnsureArmorSlots();
            for (int s = 0; s < ArmorSlotCount; s++)
            {
                if (OwnsArmorPiece(setId, s))
                    journal.armorSlots[s] = setId;
            }
            journal.Write();
            RefreshAllModularArmorVisuals();
        }

        ArmorBonusTotals ComputeArmorBonuses()
        {
            var totals = new ArmorBonusTotals();
            if (journal == null) return totals;
            journal.EnsureArmorSlots();
            var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int s = 0; s < ArmorSlotCount; s++)
            {
                string setId = journal.armorSlots[s];
                if (string.IsNullOrEmpty(setId)) continue;
                var piece = FindArmorPiece(setId, s);
                if (piece == null) continue;
                totals.hp += piece.hp;
                totals.armor += piece.armor;
                totals.damage += piece.damage;
                totals.magic += piece.magic;
                totals.move += piece.move;
                totals.crit += piece.crit;
                counts[setId] = counts.TryGetValue(setId, out int c) ? c + 1 : 1;
            }
            foreach (var kv in counts)
            {
                if (kv.Value < 3) continue;
                var setDef = FindArmorSet(kv.Key);
                if (setDef == null || setDef.starter) continue;
                totals.hp += setDef.setBonusHp;
                totals.armor += setDef.setBonusArmor;
                totals.magic += setDef.setBonusMagic;
                totals.crit += setDef.setBonusCrit;
                totals.activeSetBonus = $"{setDef.displayName} ({kv.Value}/6)";
            }
            totals.armor = Mathf.Min(0.45f, totals.armor);
            return totals;
        }

        static string FormatPieceBonus(ArmorPieceDef p)
        {
            if (p == null) return "";
            var parts = new List<string>();
            if (p.hp > 0f) parts.Add($"+{p.hp:0} Vida");
            if (p.armor > 0f) parts.Add($"+{p.armor * 100f:0}% Armadura");
            if (p.damage > 0f) parts.Add($"+{p.damage * 100f:0}% Dano");
            if (p.magic > 0f) parts.Add($"+{p.magic * 100f:0}% Magia");
            if (p.move > 0f) parts.Add($"+{p.move * 100f:0}% Vel.");
            if (p.crit > 0f) parts.Add($"+{p.crit * 100f:0}% Crít.");
            return parts.Count > 0 ? string.Join(" · ", parts) : "Sem bônus extra (peça inicial)";
        }

        // Maps renderer names inside our modular Hi3D FBXs to slot index 0..5 (-1 = BonecoBase)
        static int ModularSlotForRendererName(string rendererName)
        {
            if (string.IsNullOrEmpty(rendererName)) return -1;
            string n = rendererName.ToLowerInvariant();
            if (n.StartsWith("elmo")) return 0;
            if (n.StartsWith("ombreira")) return 1;
            if (n.StartsWith("peitoral")) return 2;
            if (n.StartsWith("capa")) return 3;
            if (n.StartsWith("bota")) return 4;
            if (n.StartsWith("manopla")) return 5;
            return -1;
        }

        static bool IsRightSidePiece(string rendererName) =>
            !string.IsNullOrEmpty(rendererName) && rendererName.EndsWith("_R", StringComparison.OrdinalIgnoreCase);

        static bool IsLeftSidePiece(string rendererName) =>
            !string.IsNullOrEmpty(rendererName) && rendererName.EndsWith("_L", StringComparison.OrdinalIgnoreCase);

        Material GetOrCreateHi3DMaterial(string setId)
        {
            string key = "hi3d/" + setId;
            if (modelMaterials.TryGetValue(key, out var mat) && mat) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Hi3D_" + setId };
            var tex = Resources.Load<Texture2D>("Pocket/Palettes/hi3d_" + setId);
            if (tex) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.26f);
            mat.enableInstancing = true;
            modelMaterials[key] = mat;
            return mat;
        }

        GameObject LoadArmorSetPrefab(string setId)
        {
            string key = "hi3d/" + setId;
            if (!models.TryGetValue(key, out var prefab))
                models[key] = prefab = Resources.Load<GameObject>("Pocket/Models/" + key);
            return prefab;
        }

        static SkinnedMeshRenderer FindSourcePieceRenderer(GameObject prefab, int slot, bool wantLeft, bool wantRight)
        {
            if (!prefab) return null;
            var renderers = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var r in renderers)
            {
                if (ModularSlotForRendererName(r.name) != slot) continue;
                if (wantLeft && !IsLeftSidePiece(r.name)) continue;
                if (wantRight && !IsRightSidePiece(r.name)) continue;
                return r;
            }
            return null;
        }

        void ApplyModularArmor(Transform characterRoot)
        {
            if (!characterRoot || journal == null || journal.heroine) return;
            journal.EnsureArmorSlots();

            // Index all bones on the target hero rig by name so swapped SkinnedMeshRenderers bind cleanly
            var boneByName = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in characterRoot.GetComponentsInChildren<Transform>(true))
            {
                if (!boneByName.ContainsKey(t.name))
                    boneByName[t.name] = t;
            }

            var targetRenderers = characterRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var dst in targetRenderers)
            {
                int slot = ModularSlotForRendererName(dst.name);
                if (slot < 0) continue; // Keep BonecoBase untouched

                string setId = journal.armorSlots[slot];
                if (string.IsNullOrEmpty(setId))
                {
                    dst.enabled = false;
                    continue;
                }

                var srcPrefab = LoadArmorSetPrefab(setId);
                var src = FindSourcePieceRenderer(srcPrefab, slot, IsLeftSidePiece(dst.name), IsRightSidePiece(dst.name));
                if (!src || !src.sharedMesh)
                {
                    dst.enabled = true;
                    continue;
                }

                dst.enabled = true;
                dst.sharedMesh = src.sharedMesh;
                dst.updateWhenOffscreen = true;

                // Remap bone transforms by name onto the live hero skeleton
                var srcBones = src.bones;
                if (srcBones != null && srcBones.Length > 0)
                {
                    var mapped = new Transform[srcBones.Length];
                    for (int i = 0; i < srcBones.Length; i++)
                    {
                        var sb = srcBones[i];
                        mapped[i] = (sb && boneByName.TryGetValue(sb.name, out var tb)) ? tb : dst.rootBone;
                    }
                    dst.bones = mapped;
                }
                if (src.rootBone && boneByName.TryGetValue(src.rootBone.name, out var mappedRoot))
                    dst.rootBone = mappedRoot;

                var mat = GetOrCreateHi3DMaterial(setId);
                var mats = dst.sharedMaterials;
                if (mats == null || mats.Length == 0) mats = new Material[1];
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                dst.sharedMaterials = mats;
            }
        }

        void RefreshAllModularArmorVisuals()
        {
            if (hubHero) ApplyModularArmor(hubHero);
            if (costume) ApplyModularArmor(costume);
        }

        System.Collections.IEnumerator CaptureArmorShowcase(string outDir)
        {
            System.IO.Directory.CreateDirectory(outDir);
            Journal.OverrideFilePath = System.IO.Path.Combine(outDir, "tmp_journal.json");
            journal = new Journal { gold = 1500 };
            journal.UpgradeTree();
            journal.EnsureArmorSlots();

            OpenHub();
            yield return null;
            yield return null;


            // 1) Compra e equipa conjunto completo Paladino Solar na Loja
            for (int s = 0; s < ArmorSlotCount; s++)
                BuyArmorPiece(FindArmorPiece("paladino_solar", s));
            selectedArmorSlot = 2; // Peitoral
            DrawArmorShop();
            yield return CaptureFrame(outDir, "01_shop_paladino_solar", versionedPair: false);

            // 2) Compra e equipa conjunto completo Guardião da Biblioteca
            for (int s = 0; s < ArmorSlotCount; s++)
                BuyArmorPiece(FindArmorPiece("guardiao_biblioteca", s));
            selectedArmorSlot = 0; // Elmo
            DrawArmorShop();
            yield return CaptureFrame(outDir, "02_shop_guardiao_biblioteca", versionedPair: false);

            // 3) Combinação modular mista (Elmo Paladino + Peitoral Biblioteca + Ombreiras Paladino + Capa Biblioteca + Botas Paladino + Manoplas Guardião Real)
            EquipArmorPiece("paladino_solar", 0);
            EquipArmorPiece("paladino_solar", 1);
            EquipArmorPiece("guardiao_biblioteca", 2);
            EquipArmorPiece("guardiao_biblioteca", 3);
            EquipArmorPiece("paladino_solar", 4);
            EquipArmorPiece("guardiao_real", 5);
            selectedArmorSlot = 0;
            DrawArmorShop();
            var mixed = ComputeArmorBonuses();
            Debug.Log($"[ArmorShowcase] Mixed stats: HP+{mixed.hp:0} Armor+{mixed.armor*100f:0}% Dmg+{mixed.damage*100f:0}% Mag+{mixed.magic*100f:0}% Mov+{mixed.move*100f:0}% Crit+{mixed.crit*100f:0}% Set={mixed.activeSetBonus}");
            yield return CaptureFrame(outDir, "03_shop_modular_misto", versionedPair: false);

            // 4) Entra na dungeon com a combinação modular mista e corre
            OpenBook(0, 12345);
            yield return null;
            PlayHero("Running_A", 1f, true);
            for (int f = 0; f < 10; f++) yield return null;
            yield return CaptureFrame(outDir, "04_dungeon_modular_misto", versionedPair: false);

            Application.Quit(0);
        }
    }
}
