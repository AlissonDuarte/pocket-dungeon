using System;
using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon
{
    // Lote 1 de áudio (41 sons dedicados: esqueletos, Carcereiro, Rei Esqueleto,
    // poderes de chefe, bruxas e personagens da Cripta).
    // Para trocar a versão (_v1 <-> _v2) de qualquer som após ouvir:
    //   1) Altere o sufixo ("v1" ou "v2") na tabela Lote1Takes abaixo;
    //   2) Substitua o WAV correspondente em Assets/Resources/Pocket/Audio/Lote1/.
    public sealed partial class PocketGame
    {
        static readonly Dictionary<string, string> Lote1Takes = new(StringComparer.Ordinal)
        {
            // Esqueletos (raso, guerreiro, mago)
            ["skeleton_rise"]          = "v1",
            ["skeleton_attack_1"]      = "v2",
            ["skeleton_attack_2"]      = "v2",
            ["skeleton_hurt"]          = "v2",
            ["skeleton_death_1"]       = "v1",
            ["skeleton_death_2"]       = "v2",
            ["skeleton_warrior_slam"]  = "v2",
            ["skeleton_mage_cast"]     = "v1",
            ["skeleton_mage_impact"]   = "v2",

            // Carcereiro (chefe menor)
            ["jailer_appear"]          = "v2",
            ["jailer_taunt"]           = "v2",
            ["jailer_windup"]          = "v2",
            ["jailer_slam"]            = "v1",
            ["jailer_hurt"]            = "v1",
            ["jailer_death"]           = "v1",

            // Rei Esqueleto (chefe) e Dorminhoco de Ossos
            // Nota: king_* toca mais grave/cavernoso (0.76x) e jailer_* mais seco/rouco (1.16x) para vozes bem distintas
            ["king_appear"]            = "v1",
            ["king_taunt"]             = "v2",
            ["king_phase"]             = "v2",
            ["king_hurt"]              = "v2",
            ["king_death"]             = "v1",
            ["king_summon"]            = "v1",
            ["sleeper_wake"]           = "v2",

            // Poderes de chefe (reaproveitados pelos outros chefes)
            ["power_sweep"]            = "v2",
            ["power_slam"]             = "v2",
            ["power_quake"]            = "v2",
            ["power_rush"]             = "v1",
            ["power_bones"]            = "v2",
            ["power_rain"]             = "v2",
            ["power_nova"]             = "v1",

            // Bruxas (Pântano e Torre)
            ["witch_appear"]           = "v2",
            ["witch_cast"]             = "v1",
            ["witch_impact"]           = "v2",
            ["witch_hurt"]             = "v1",
            ["witch_death"]            = "v2",
            ["mudwitch_appear"]        = "v1",
            ["mudwitch_power"]         = "v2",

            // Personagens da Cripta
            ["squire_scared"]          = "v2",
            ["squire_talk"]            = "v1",
            ["squire_saved"]           = "v1",
            ["apprentice_ghost_talk"]  = "v1",
            ["apprentice_ghost_farewell"] = "v2",
        };

        int lastSkelAttackVariant = -1;
        int lastSkelDeathVariant = -1;

        static bool IsSkeletonEnemy(string id) => id is "minion" or "guerreiro" or "mago";

        static float SkeletonPitchFor(string id) => id switch
        {
            "guerreiro" => 0.89f,
            "mago" => 1.11f,
            _ => 1.0f
        };

        static bool HasDedicatedAttackVoice(Opponent e) =>
            e != null && (e.boss || IsSkeletonEnemy(e.data.id) || e.data.id is "carcereiro" or "bruxa");

        // Resolve o caminho em Resources/Pocket/Audio/Lote1/<chave>_<v1|v2>, com fallback para a outra versão se só ela existir.
        string ResolveLote1Resource(string key)
        {
            if (string.IsNullOrEmpty(key) || !Lote1Takes.TryGetValue(key, out string ver)) return null;
            string primary = $"Lote1/{key}_{ver}";
            if (GetSfxClip(primary)) return primary;
            string alt = $"Lote1/{key}_{(ver == "v1" ? "v2" : "v1")}";
            return GetSfxClip(alt) ? alt : null;
        }

        int CountActiveSkeletonVoices()
        {
            if (sfxVoices == null) return 0;
            int count = 0;
            for (int i = 0; i < sfxVoices.Length; i++)
            {
                var src = sfxVoices[i];
                if (src && src.isPlaying && src.clip && src.clip.name.StartsWith("skeleton_", StringComparison.Ordinal))
                    count++;
            }
            return count;
        }

        bool PlayLote1(string key, float relativeVolume = 1f, float pitchMin = 1f, float pitchMax = 1f, string groupOverride = null)
        {
            if (string.IsNullOrEmpty(key)) return false;
            if (key.StartsWith("skeleton_", StringComparison.Ordinal) && CountActiveSkeletonVoices() >= 3)
                return false;
            string resource = ResolveLote1Resource(key);
            if (string.IsNullOrEmpty(resource)) return false;
            return PlaySfx(resource, relativeVolume, pitchMin, pitchMax, groupOverride ?? key, protectLongTail: true);
        }

        // ---------- Ganchos de Spawn ----------
        bool TryPlayLote1Spawn(Opponent foe)
        {
            if (foe == null || foe.data == null) return false;
            string id = foe.data.id;
            if (foe.boss && id == "rei") return PlayLote1("king_appear", 1.06f, 0.75f, 0.79f);
            if (id == "carcereiro") return PlayLote1("jailer_appear", 1.0f, 1.14f, 1.20f);
            if (id == "bruxa")
            {
                if (foe.elite) return PlayLote1("mudwitch_appear", 1.0f, 0.98f, 1.02f);
                return PlayLote1("witch_appear", 0.92f, 0.97f, 1.03f);
            }
            if (IsSkeletonEnemy(id))
            {
                float p = SkeletonPitchFor(id);
                return PlayLote1("skeleton_rise", 0.86f, p * 0.96f, p * 1.04f, "skeleton_rise");
            }
            return false;
        }

        // ---------- Ganchos de Windup (começo da preparação do golpe/poder) ----------
        void PlayLote1Windup(Opponent e)
        {
            if (e == null || e.data == null) return;
            string id = e.data.id;
            if (e.boss) return; // Poderes de chefe tocam no BossAttack com o golpe escolhido.
            if (id == "carcereiro")
            {
                PlayLote1("jailer_windup", 0.98f, 1.14f, 1.20f);
                return;
            }
            if (id == "bruxa")
            {
                if (e.elite) PlayLote1("mudwitch_power", 0.98f, 0.97f, 1.03f);
                else PlayLote1("witch_cast", 0.92f, 0.97f, 1.03f);
                return;
            }
            if (id == "mago")
            {
                PlayLote1("skeleton_mage_cast", 0.92f, 0.97f, 1.03f);
                return;
            }
            if (id == "guerreiro")
            {
                PlayLote1("skeleton_warrior_slam", 0.94f, 0.96f, 1.04f);
                return;
            }
            if (id == "minion")
            {
                int v = PickNonRepeatingVariant(2, ref lastSkelAttackVariant) + 1;
                PlayLote1("skeleton_attack_" + v, 0.88f, 0.95f, 1.05f, "skeleton_attack");
            }
        }

        // ---------- Ganchos de Ataque / Impacto ----------
        void PlayLote1AttackRelease(Opponent e)
        {
            if (e == null || e.data == null) return;
            if (e.data.id == "carcereiro")
                PlayLote1("jailer_slam", 1.02f, 1.12f, 1.18f);
        }

        static string ImpactSfxForEnemy(Opponent e)
        {
            if (e == null || e.data == null) return null;
            if (e.data.id == "mago") return "skeleton_mage_impact";
            if (e.data.id == "bruxa") return "witch_impact";
            return null;
        }

        void PlayLote1Impact(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            PlayLote1(key, 0.96f, 0.96f, 1.04f);
        }

        // ---------- Ganchos de Dano (gemido ~1 a cada 4 acertos, pausa mínima 1,5 s) ----------
        void TryPlayLote1Hurt(Opponent foe)
        {
            if (foe == null || foe.data == null || foe.hp <= 0f) return;
            if (UnityEngine.Random.value >= 0.25f) return;
            string id = foe.data.id;
            if (foe.boss && id == "rei")
                PlayLote1("king_hurt", 0.96f, 0.75f, 0.80f, "lote1_hurt_king");
            else if (id == "carcereiro")
                PlayLote1("jailer_hurt", 0.92f, 1.14f, 1.20f, "lote1_hurt_jailer");
            else if (id == "bruxa")
                PlayLote1("witch_hurt", 0.88f, foe.elite ? 0.86f : 0.97f, foe.elite ? 0.92f : 1.03f, "lote1_hurt_witch");
            else if (IsSkeletonEnemy(id))
            {
                float p = SkeletonPitchFor(id);
                PlayLote1("skeleton_hurt", 0.82f, p * 0.96f, p * 1.04f, "lote1_hurt_skeleton");
            }
        }

        // ---------- Ganchos de Morte ----------
        bool TryPlayLote1Death(Opponent foe)
        {
            if (foe == null || foe.data == null) return false;
            string id = foe.data.id;
            if (foe.boss && id == "rei") return PlayLote1("king_death", 1.08f, 0.75f, 0.79f);
            if (id == "carcereiro") return PlayLote1("jailer_death", 1.02f, 1.14f, 1.20f);
            if (id == "bruxa") return PlayLote1("witch_death", 0.96f, foe.elite ? 0.86f : 0.97f, foe.elite ? 0.92f : 1.03f);
            if (IsSkeletonEnemy(id))
            {
                float p = SkeletonPitchFor(id);
                int v = PickNonRepeatingVariant(2, ref lastSkelDeathVariant) + 1;
                return PlayLote1("skeleton_death_" + v, 0.92f, p * 0.96f, p * 1.04f, "skeleton_death");
            }
            return false;
        }

        // ---------- Ganchos de Chefe (fase, invocação, provocação e poderes) ----------
        void PlayLote1BossPhase(Opponent boss, bool summonedHelpers)
        {
            if (boss == null || boss.data == null) return;
            if (boss.data.id == "rei")
            {
                PlayLote1("king_phase", 1.06f, 0.75f, 0.79f);
                if (summonedHelpers) PlayLote1("king_summon", 0.98f, 0.75f, 0.79f);
            }
        }

        void UpdateLote1Taunts(Opponent e, float dt)
        {
            if (e == null || e.data == null || e.hp <= 0f || e.windup > 0f || e.stun > 0f) return;
            bool isKing = e.boss && e.data.id == "rei";
            bool isJailer = e.data.id == "carcereiro";
            if (!isKing && !isJailer) return;

            if (e.tauntClock <= 0f)
                e.tauntClock = isKing ? UnityEngine.Random.Range(6.5f, 10.5f) : UnityEngine.Random.Range(5.5f, 9.0f);
            e.tauntClock -= dt;
            if (e.tauntClock > 0f) return;

            e.tauntClock = isKing ? UnityEngine.Random.Range(9.5f, 14.0f) : UnityEngine.Random.Range(8.0f, 12.0f);
            if (isKing) PlayLote1("king_taunt", 0.96f, 0.75f, 0.79f);
            else PlayLote1("jailer_taunt", 0.92f, 1.14f, 1.20f);
        }

        bool TryPlayLote1BossPower(Opponent enemy, string move)
        {
            if (enemy == null || enemy.data == null) return false;
            if (move is "hop" or "dive" && enemy.data.id == "sapo_rei") return false;
            string key = move switch
            {
                "sweep" => "power_sweep",
                "quake" => "power_quake",
                "rush" => "power_rush",
                "bones" or "volley" => "power_bones",
                "rain" or "rocks" => "power_rain",
                "nova" => "power_nova",
                "slam" => "power_slam",
                _ => null
            };
            if (string.IsNullOrEmpty(key)) return false;
            return PlayLote1(key, 1.02f, 0.97f, 1.03f);
        }
    }
}
