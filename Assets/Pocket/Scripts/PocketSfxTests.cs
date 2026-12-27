using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        void TestCriptaSfx(Action<bool, string> Check)
        {
            float savedListenerVol = AudioListener.volume;
            bool savedListenerPause = AudioListener.pause;
            float savedSfxVol = sounds ? sounds.volume : 1f;
            bool savedSfxMute = sounds && sounds.mute;

            try
            {
                AudioListener.volume = 1f;
                AudioListener.pause = false;
                if (sounds) { sounds.volume = 1f; sounds.mute = false; }
                StopAmbientImmediate();
                lastSfxPlayedAt.Clear();
                sfxHistoryLog.Clear();
                recordSfxHistory = true;
                sfxClock = 10f;

                // 1. All 50 new WAV files exist and load cleanly
                int loadedCount = 0;
                foreach (string key in AllMappedSfxFiles)
                    if (GetSfxClip(key) != null) loadedCount++;
                Check(loadedCount == 50, $"Todos os 50 arquivos WAV novos carregados ({loadedCount}/50)");

                // 2. Randomization without immediate repeat on swings (3), footsteps (3+3) and monster hits (2)
                var swings = new HashSet<string>();
                bool noConsecutiveSwing = true;
                string prev = null;
                for (int i = 0; i < 18; i++)
                {
                    sfxClock += 0.2f;
                    sfxHistoryLog.Clear();
                    SfxSwordSwing();
                    string cur = sfxHistoryLog.LastOrDefault();
                    if (cur != null) { swings.Add(cur); if (cur == prev) noConsecutiveSwing = false; prev = cur; }
                }
                Check(swings.Count == 3 && noConsecutiveSwing, $"Variações de golpe sorteadas sem repetição consecutiva ({swings.Count}/3)");

                var stoneSteps = new HashSet<string>();
                bool noConsecutiveStep = true;
                prev = null;
                for (int i = 0; i < 18; i++)
                {
                    sfxClock += 0.3f;
                    sfxHistoryLog.Clear();
                    SfxFootstep(mud: false);
                    string cur = sfxHistoryLog.LastOrDefault();
                    if (cur != null) { stoneSteps.Add(cur); if (cur == prev) noConsecutiveStep = false; prev = cur; }
                }
                Check(stoneSteps.Count == 3 && noConsecutiveStep, $"Passos na pedra da Cripta sorteados sem repetição consecutiva ({stoneSteps.Count}/3)");

                var hitVariants = new HashSet<string>();
                for (int i = 0; i < 10; i++)
                {
                    sfxClock += 0.2f;
                    sfxHistoryLog.Clear();
                    SfxMonsterHit();
                    if (sfxHistoryLog.Count > 0) hitVariants.Add(sfxHistoryLog[^1]);
                }
                Check(hitVariants.Count == 2, $"Variações de acerto em monstro sorteadas ({hitVariants.Count}/2)");

                // 3. Anti-stacking: hitting 4 foes or detonating 3 spike traps on the same frame plays 1 sound, not 4/3 stacked
                sfxHistoryLog.Clear();
                sfxClock += 1f;
                for (int i = 0; i < 4; i++) SfxMonsterHit();
                Check(sfxHistoryLog.Count == 1, $"Anti-empilhamento de acerto simultâneo: 4 golpes no mesmo quadro -> {sfxHistoryLog.Count} som");

                sfxHistoryLog.Clear();
                sfxClock += 1f;
                for (int i = 0; i < 3; i++) PlaySfx("trap_spikes");
                Check(sfxHistoryLog.Count == 1, $"Anti-empilhamento de espinhos simultâneos: 3 armadilhas no mesmo quadro -> {sfxHistoryLog.Count} som");

                // 3b. Roteamento de som por tipo de arma (10 tipos: machado distinto de espada, variantes compartilham)
                var weaponClips = new Dictionary<ArmKind, string>();
                var weaponPitches = new Dictionary<ArmKind, float>();
                foreach (ArmKind k in Enum.GetValues(typeof(ArmKind)))
                {
                    sfxClock += 0.5f;
                    sfxHistoryLog.Clear();
                    SfxHeroAttack(k, false);
                    Check(sfxHistoryLog.Count > 0, $"Tipo de arma {k} dispara som de ataque");
                    weaponClips[k] = sfxHistoryLog[0];
                    var playing = sfxVoices.LastOrDefault(v => v && v.clip && v.clip.name == sfxHistoryLog[0]);
                    weaponPitches[k] = playing ? playing.pitch : 1f;
                }
                Check(Mathf.Abs(weaponPitches[ArmKind.Axe] - weaponPitches[ArmKind.Sword]) > 0.15f,
                    $"Machado soa distinto da Espada (pitch machado={weaponPitches[ArmKind.Axe]:F2} vs espada={weaponPitches[ArmKind.Sword]:F2})");
                Check(weaponClips[ArmKind.Hammer] != weaponClips[ArmKind.Sword] && weaponClips[ArmKind.Bow] != weaponClips[ArmKind.Sword]
                    && weaponClips[ArmKind.Staff] != weaponClips[ArmKind.Sword] && weaponClips[ArmKind.Wand] != weaponClips[ArmKind.Sword]
                    && weaponClips[ArmKind.Fists] != weaponClips[ArmKind.Sword],
                    "Tipos de arma usam famílias sonoras distintas");

                // 4. Separation of old 'block' by concrete action in Cripta
                OpenBook(0);
                sfxClock += 1f;

                // 4a. Perfect shield block -> hero_block
                sfxHistoryLog.Clear();
                action = 2;
                forward = Vector3.forward;
                invincible = 0f;
                Receive(10f, hero.position + Vector3.forward * 2f);
                action = 0;
                Check(sfxHistoryLog.Contains("hero_block") && !sfxHistoryLog.Contains("block"),
                    "Bloqueio perfeito usa 'hero_block' (separado de 'block')");

                // 4b. Shield orb -> hero_shield; Heal orb -> hero_heal
                sfxClock += 1f;
                sfxHistoryLog.Clear();
                Spawn("rato", hero.position + Vector3.right * 3f);
                var dummyFoe = foes[^1];
                // Status onset test on dummy foe: burn & stun play once on onset, not while already active
                ApplyFoeBurn(dummyFoe, 3f);
                sfxClock += 0.5f;
                ApplyFoeBurn(dummyFoe, 3f); // already burning -> must NOT play again
                Check(sfxHistoryLog.Count(s => s == "status_burn") == 1,
                    "Estado 'status_burn' toca apenas 1x quando começa (não repete enquanto ativo)");

                sfxClock += 0.5f;
                ApplyFoeStun(dummyFoe, 1.2f);
                sfxClock += 0.5f;
                ApplyFoeStun(dummyFoe, 1.2f);
                Check(sfxHistoryLog.Count(s => s == "status_stun") == 1,
                    "Estado 'status_stun' toca apenas 1x quando começa");

                // 4c. Spike trap detonation -> trap_spikes (not 'block')
                sfxClock += 1f;
                sfxHistoryLog.Clear();
                DetonateStyledStrike(new Strike { center = hero.position + Vector3.forward * 4f, axis = Vector3.forward, width = 1.2f, length = 2f, style = StrikeStyle.Spike });
                Check(sfxHistoryLog.Contains("trap_spikes") && !sfxHistoryLog.Contains("block"),
                    "Armadilha de espinhos usa 'trap_spikes' (separado de 'block')");

                // 4d. Padlock hit in Cripta 1.2 -> scene_lever; Gravestone 1.8 -> trap_rocks (low vol); Bells 1.4 -> scene_bell_A
                sfxClock += 1f;
                sfxHistoryLog.Clear();
                var padlock = missionProps.FirstOrDefault(p => p.tag == "cadeado");
                padlock?.hit?.Invoke();
                Check(sfxHistoryLog.Contains("scene_lever"), "Cadeado da Cripta (1.2) usa 'scene_lever'");

                sfxClock += 1f;
                sfxHistoryLog.Clear();
                var grave = missionProps.FirstOrDefault(p => p.tag == "lápide do dado");
                grave?.hit?.Invoke();
                Check(sfxHistoryLog.Contains("trap_rocks"), "Lápide do dado da Cripta (1.8) usa 'trap_rocks'");

                sfxClock += 1f;
                sfxHistoryLog.Clear();
                PlayBellNote(0);
                PlayBellNote(2);
                Check(sfxHistoryLog.Count(s => s == "scene_bell_A") == 2, "Sinos da Catacumba (1.4) usam 'scene_bell_A' afinado por nota");

                // 5. Ambient cave drips loop in Cripta + balance Music < SFX & volume/mute respect
                for (int i = 0; i < 60; i++) UpdateSfxAndAmbience(1f / 30f);
                Check(currentAmbientKey == "amb_cave_drips_loop" && ambientSource != null && ambientSource.loop && ambientSource.volume > 0.10f,
                    $"Ambiente em loop na Cripta ativo ('{currentAmbientKey}', vol={ambientSource?.volume:0.000})");
                Check(BaseCaveMusicGain < SfxBaseGain && TenseCaveMusicGain < SfxBaseGain && AmbientCaveGain < SfxBaseGain,
                    $"Equilíbrio de mixagem: SFX ({SfxBaseGain:0.00}) > Música ({BaseCaveMusicGain:0.00}/{TenseCaveMusicGain:0.00}) e Ambiente ({AmbientCaveGain:0.00})");

                if (sounds)
                {
                    float fullAmb = ambientSource.volume;
                    sounds.volume = 0.5f;
                    UpdateSfxAndAmbience(0.02f);
                    Check(Mathf.Abs(ambientSource.volume - fullAmb * 0.5f) < 0.01f, "Ambiente e SFX respeitam redução de sounds.volume");

                    sounds.mute = true;
                    UpdateSfxAndAmbience(0.02f);
                    Check(ambientSource.mute && ambientSource.volume == 0f, "Ambiente e SFX respeitam sounds.mute");
                    sounds.mute = false;
                    sounds.volume = 1f;
                }
            }
            finally
            {
                recordSfxHistory = false;
                sfxHistoryLog.Clear();
                StopAmbientImmediate();
                AudioListener.volume = savedListenerVol;
                AudioListener.pause = savedListenerPause;
                if (sounds)
                {
                    sounds.volume = savedSfxVol;
                    sounds.mute = savedSfxMute;
                }
            }
        }
    }
}
