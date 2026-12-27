using System;
using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon
{
    // Studio SFX & Ambient mixer (50 ElevenLabs WAVs, MAPA.md):
    // - Polyphonic 2D voice pool so per-sound pitch variation never bends already-ringing clips
    // - Non-repeating random variations for sword swings (3), stone/mud footsteps (3+3) and monster hits (2)
    // - Per-group anti-stacking cooldowns so multi-hit cleaves or simultaneous floor traps never clip
    // - Separate stereo ambient loop channel (amb_cave_drips_loop in Cripta/Minas, amb_swamp_loop in Pântano)
    // - Full respect for sounds.volume, sounds.mute, AudioListener.volume and AudioListener.pause
    public sealed partial class PocketGame
    {
        const float SfxBaseGain = 0.55f;
        const float AmbientCaveGain = 0.25f;
        const float AmbientSwampGain = 0.27f;
        const float AmbientFadeSpeed = 1.15f;

        static readonly string[] AllMappedSfxFiles =
        {
            "hero_sword_swing_1", "hero_sword_swing_2", "hero_sword_swing_3",
            "hero_dodge", "hero_charge", "hero_block", "hero_hurt", "hero_death",
            "hero_step_stone_1", "hero_step_stone_2", "hero_step_stone_3",
            "hero_step_mud_1", "hero_step_mud_2", "hero_step_mud_3",
            "hero_heal", "hero_shield",
            "monster_hit_1", "monster_hit_2", "monster_death", "monster_attack_warning",
            "monster_witch_cackle", "monster_witch_potion", "monster_toad_croak", "monster_toad_king_jump",
            "monster_horsefly", "monster_slime", "monster_ghost", "monster_boss_roar", "monster_boss_fall",
            "trap_spikes", "trap_rocks", "trap_darts",
            "scene_door", "scene_lever", "scene_chest", "scene_bell_A", "scene_barrel_explosion",
            "status_poison", "status_freeze", "status_burn", "status_stun",
            "ui_coin", "ui_page", "ui_button", "ui_quest_complete", "ui_upgrade_choice", "ui_victory", "ui_defeat",
            "amb_cave_drips_loop", "amb_swamp_loop"
        };

        readonly Dictionary<string, AudioClip> sfxClipCache = new();
        readonly Dictionary<string, float> lastSfxPlayedAt = new();
        readonly List<string> sfxHistoryLog = new();
        bool recordSfxHistory;

        AudioSource[] sfxVoices;
        bool[] sfxVoiceProtected;
        float[] sfxVoiceStartedAt;
        int nextSfxVoice;
        AudioSource ambientSource;
        string currentAmbientKey;
        float ambientFadeWeight;

        float sfxClock;
        int lastSwingVariant = -1;
        int lastStoneStepVariant = -1;
        int lastMudStepVariant = -1;
        int lastHitVariant = -1;
        bool heroDeathSfxPlayed;
        bool tileSpikesWereUp;

        void EnsureSfxVoices()
        {
            if (sfxVoices == null)
            {
                sfxVoices = new AudioSource[32];
                sfxVoiceProtected = new bool[32];
                sfxVoiceStartedAt = new float[32];
                for (int i = 0; i < sfxVoices.Length; i++)
                {
                    var go = new GameObject($"SfxVoice_{i}");
                    go.transform.SetParent(transform, false);
                    var src = go.AddComponent<AudioSource>();
                    src.playOnAwake = false;
                    src.loop = false;
                    src.spatialBlend = 0f;
                    src.priority = 110;
                    src.ignoreListenerVolume = false;
                    src.ignoreListenerPause = false;
                    sfxVoices[i] = src;
                }
            }
            if (!ambientSource)
            {
                var go = new GameObject("AmbientLoop");
                go.transform.SetParent(transform, false);
                ambientSource = go.AddComponent<AudioSource>();
                ambientSource.playOnAwake = false;
                ambientSource.loop = true;
                ambientSource.spatialBlend = 0f;
                ambientSource.priority = 200;
                ambientSource.volume = 0f;
                ambientSource.ignoreListenerVolume = false;
                ambientSource.ignoreListenerPause = false;
            }
        }

        AudioClip GetSfxClip(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            if (sfxClipCache.TryGetValue(name, out var cached) && cached) return cached;
            var clip = Resources.Load<AudioClip>("Pocket/Audio/" + name);
            if (clip) sfxClipCache[name] = clip;
            return clip;
        }

        bool IsSfxMuted() =>
            AudioListener.pause || AudioListener.volume <= 0.0001f || (sounds != null && sounds.mute);

        float MasterSfxScale() =>
            IsSfxMuted() ? 0f : (sounds != null ? Mathf.Clamp01(sounds.volume) : 1f);

        static string SfxAntiStackGroup(string clipName)
        {
            if (clipName.StartsWith("monster_hit_", StringComparison.Ordinal)) return "monster_hit";
            if (clipName.StartsWith("hero_sword_swing_", StringComparison.Ordinal)) return "hero_sword_swing";
            if (clipName.StartsWith("hero_step_", StringComparison.Ordinal)) return "hero_step";
            return clipName;
        }

        static float SfxMinInterval(string group) => group switch
        {
            "hero_sword_swing" => 0.06f,
            "hero_step" => 0.18f,
            "monster_hit" => 0.055f,
            "monster_death" => 0.075f,
            "monster_attack_warning" => 0.18f,
            "monster_horsefly" => 0.28f,
            "monster_slime" => 0.14f,
            "monster_ghost" => 0.25f,
            "monster_witch_cackle" => 0.35f,
            "lote1_hurt_skeleton" => 1.50f,
            "lote1_hurt_jailer" => 1.50f,
            "lote1_hurt_king" => 1.50f,
            "lote1_hurt_witch" => 1.50f,
            "skeleton_rise" => 0.25f,
            "skeleton_attack" => 0.16f,
            "skeleton_death" => 0.12f,
            "trap_spikes" => 0.14f,
            "trap_rocks" => 0.14f,
            "trap_darts" => 0.14f,
            "status_burn" => 0.16f,
            "status_stun" => 0.16f,
            "status_freeze" => 0.16f,
            "status_poison" => 0.16f,
            "ui_coin" => 0.065f,
            "ui_button" => 0.055f,
            "ui_page" => 0.070f,
            "scene_bell_A" => 0.025f, // Bell puzzle plays distinct notes in sequence
            _ when group.StartsWith("enemy_hurt_", StringComparison.Ordinal) => 1.60f,
            _ when group.StartsWith("enemy_appear_", StringComparison.Ordinal) => 1.80f,
            _ when group.StartsWith("enemy_power_", StringComparison.Ordinal) => 0.75f,
            _ => 0.045f
        };

        bool PlaySfx(string name, float relativeVolume = 1f, float pitchMin = 1f, float pitchMax = 1f, string groupOverride = null, bool protectLongTail = false)
        {
            if (string.IsNullOrEmpty(name)) return false;
            EnsureSfxVoices();

            string group = groupOverride ?? SfxAntiStackGroup(name);
            float minGap = SfxMinInterval(group);
            if (lastSfxPlayedAt.TryGetValue(group, out float lastAt) && sfxClock - lastAt < minGap)
                return false;

            var clip = GetSfxClip(name);
            if (!clip) return false;

            lastSfxPlayedAt[group] = sfxClock;
            if (recordSfxHistory) sfxHistoryLog.Add(name);

            if (IsSfxMuted()) return true;
            float master = MasterSfxScale();
            if (master <= 0.0001f) return true;

            bool isLongTail = protectLongTail || clip.length >= 1.2f;
            int chosen = -1;
            // 1) Prefer any idle voice (clear protection flag once finished)
            for (int i = 0; i < sfxVoices.Length; i++)
            {
                int idx = (nextSfxVoice + i) % sfxVoices.Length;
                if (!sfxVoices[idx].isPlaying)
                {
                    sfxVoiceProtected[idx] = false;
                    chosen = idx;
                    nextSfxVoice = (idx + 1) % sfxVoices.Length;
                    break;
                }
            }
            // 2) If all 32 voices are busy, steal the oldest NON-protected voice so 1.5–4 s tails are never cut
            if (chosen < 0)
            {
                float oldest = float.MaxValue;
                for (int i = 0; i < sfxVoices.Length; i++)
                {
                    if (!sfxVoiceProtected[i] && sfxVoiceStartedAt[i] < oldest)
                    {
                        oldest = sfxVoiceStartedAt[i];
                        chosen = i;
                    }
                }
            }
            // 3) Absolute last resort: oldest protected voice
            if (chosen < 0)
            {
                float oldest = float.MaxValue;
                for (int i = 0; i < sfxVoices.Length; i++)
                {
                    if (sfxVoiceStartedAt[i] < oldest)
                    {
                        oldest = sfxVoiceStartedAt[i];
                        chosen = i;
                    }
                }
            }

            var voice = sfxVoices[chosen];
            if (voice.isPlaying) voice.Stop();
            sfxVoiceProtected[chosen] = isLongTail;
            sfxVoiceStartedAt[chosen] = sfxClock;
            voice.priority = isLongTail ? 48 : 120;

            float pitch = Mathf.Approximately(pitchMin, pitchMax) ? pitchMin : UnityEngine.Random.Range(pitchMin, pitchMax);
            voice.pitch = pitch;
            voice.volume = Mathf.Clamp01(SfxBaseGain * relativeVolume * master);
            voice.mute = false;
            voice.clip = clip;
            voice.timeSamples = 0;
            voice.Play();
            return true;
        }

        static int PickNonRepeatingVariant(int count, ref int lastPicked)
        {
            if (count <= 1) return 0;
            int pick = UnityEngine.Random.Range(0, count);
            if (pick == lastPicked)
                pick = (pick + 1 + UnityEngine.Random.Range(0, count - 1)) % count;
            lastPicked = pick;
            return pick;
        }

        void SfxSwordSwing()
        {
            int idx = PickNonRepeatingVariant(3, ref lastSwingVariant) + 1;
            PlaySfx("hero_sword_swing_" + idx, 0.96f, 0.96f, 1.04f);
        }

        // Roteamento de som por tipo de arma (variantes do mesmo tipo compartilham o som).
        // Quando os WAVs dedicados do Lote 2 chegarem em Resources/Pocket/Audio/Lote2/, entram automaticamente;
        // enquanto isso, usa combinações distintas apenas de arquivos já existentes no projeto.
        bool TryPlayLote2Weapon(string key, float vol = 0.96f, float pMin = 0.96f, float pMax = 1.04f)
        {
            string res = "Lote2/" + key;
            return GetSfxClip(res) && PlaySfx(res, vol, pMin, pMax, "weapon_" + key, protectLongTail: true);
        }

        void SfxHeroAttack(ArmKind kind, bool third)
        {
            int v = PickNonRepeatingVariant(3, ref lastSwingVariant) + 1;
            string group = "hero_weapon_" + kind;
            switch (kind)
            {
                case ArmKind.Sword:
                    PlaySfx("hero_sword_swing_" + v, third ? 1.02f : 0.96f, third ? 0.88f : 0.96f, third ? 0.95f : 1.04f, group);
                    break;
                case ArmKind.Axe:
                    if (third && TryPlayLote2Weapon("axe_spin", 1.02f)) break;
                    if (!third && TryPlayLote2Weapon("axe_swing", 1.0f)) break;
                    // Machado: corte bem mais grave e pesado (diferente da espada); 3º golpe gira com arrasto grave.
                    PlaySfx("hero_sword_swing_" + v, 1.04f, 0.64f, 0.72f, group);
                    if (third) PlaySfx("hero_charge", 0.72f, 0.74f, 0.82f, "hero_weapon_axe_spin");
                    break;
                case ArmKind.Hammer:
                    if (third && TryPlayLote2Weapon("hammer_shockwave", 1.05f)) break;
                    if (!third && TryPlayLote2Weapon("hammer_hit", 1.02f)) break;
                    // Martelo: pancada metálica/rochosa grave; 3º golpe soma explosão surda de onda de choque.
                    PlaySfx("trap_rocks", 0.92f, 0.68f, 0.76f, group);
                    if (third) PlaySfx("scene_barrel_explosion", 0.58f, 0.72f, 0.80f, "hero_weapon_hammer_wave");
                    break;
                case ArmKind.Daggers:
                    if (third && TryPlayLote2Weapon("dagger_shadowstep", 0.96f)) break;
                    if (!third && TryPlayLote2Weapon("dagger_flurry", 0.94f)) break;
                    // Adagas: cortes agudos e rápidos; 3º golpe adiciona passo das sombras.
                    PlaySfx("hero_sword_swing_" + v, 0.80f, 1.42f, 1.56f, group);
                    if (third) PlaySfx("hero_dodge", 0.82f, 1.24f, 1.34f, "hero_weapon_dagger_step");
                    break;
                case ArmKind.Spear:
                    if (TryPlayLote2Weapon("polearm_thrust", 0.98f)) break;
                    // Lança: estocada perfurante seca.
                    PlaySfx("trap_darts", 0.94f, third ? 0.80f : 0.92f, third ? 0.88f : 1.02f, group);
                    break;
                case ArmKind.Halberd:
                    if (third && TryPlayLote2Weapon("halberd_pull", 1.0f)) break;
                    if (!third && TryPlayLote2Weapon("polearm_thrust", 0.98f)) break;
                    // Alabarda: varrida larga de aço pesado; 3º golpe tem som metálico de gancho/puxão.
                    PlaySfx("hero_block", 0.78f, 0.68f, 0.76f, group);
                    if (third) PlaySfx("scene_lever", 0.86f, 0.78f, 0.86f, "hero_weapon_halberd_pull");
                    break;
                case ArmKind.Bow:
                    if (TryPlayLote2Weapon("bow_shot", 0.98f)) break;
                    // Arco: estalo seco da corda e sibilo da flecha.
                    PlaySfx("trap_darts", 0.96f, third ? 1.04f : 1.22f, third ? 1.12f : 1.32f, group);
                    break;
                case ArmKind.Staff:
                    if (TryPlayLote2Weapon("staff_orb_cast", 0.98f)) break;
                    // Cajado: disparo arcano encorpado.
                    PlaySfx("hero_charge", 0.88f, third ? 0.76f : 0.88f, third ? 0.84f : 0.96f, group);
                    break;
                case ArmKind.Wand:
                    if (TryPlayLote2Weapon("wand_spark", 0.92f)) break;
                    // Varinha: faísca mágica ágil e cristalina.
                    PlaySfx("status_stun", 0.76f, third ? 1.48f : 1.62f, third ? 1.58f : 1.76f, group);
                    break;
                case ArmKind.Fists:
                    if (TryPlayLote2Weapon(third ? "fist_punch_2" : "fist_punch_1", 0.96f)) break;
                    // Punhos: soco seco e encorpado; 3º golpe traz sopro de uppercut.
                    PlaySfx("monster_hit_" + (v % 2 + 1), 0.88f, third ? 0.86f : 1.12f, third ? 0.94f : 1.24f, group);
                    if (third) PlaySfx("hero_dodge", 0.68f, 0.84f, 0.92f, "hero_weapon_fist_upper");
                    break;
            }
        }

        void SfxMonsterHit()
        {
            int idx = PickNonRepeatingVariant(2, ref lastHitVariant) + 1;
            PlaySfx("monster_hit_" + idx, 0.94f, 0.96f, 1.04f);
        }

        void SfxFootstep(bool mud)
        {
            if (mud)
            {
                int idx = PickNonRepeatingVariant(3, ref lastMudStepVariant) + 1;
                PlaySfx("hero_step_mud_" + idx, 0.62f, 0.96f, 1.04f);
            }
            else
            {
                int idx = PickNonRepeatingVariant(3, ref lastStoneStepVariant) + 1;
                PlaySfx("hero_step_stone_" + idx, 0.66f, 0.96f, 1.04f);
            }
        }

        bool HasStoneFootsteps() =>
            book != null && (book.theme == "cripta" || book.theme == "minas" || book.theme == "vulcao" || book.theme == "torre");

        // Steps follow the feet: they fire when the run clip crosses a touchdown frame, so cadence
        // tracks the animation speed (and so the hero's speed) and stops the moment the hero stops.
        const string RunClip = "Running_A";
        float[] runContacts;
        float lastRunPhase = -1f;

        float RunAnimSpeed(float movedDist, float dt) =>
            Mathf.Clamp(movedDist / Mathf.Max(0.0001f, dt) / Mathf.Max(0.1f, journal.Move), 0.55f, 1.25f);

        // Normalized times at which each foot touches the ground, sampled once from the clip itself.
        float[] RunContacts(CharRig rig, AnimationState st)
        {
            if (runContacts != null) return runContacts;
            var feet = new List<Transform>();
            foreach (var part in rig.anim.GetComponentsInChildren<Transform>(true))
            {
                string n = part.name.ToLowerInvariant();
                if (n == "foot.l" || n == "foot.r") feet.Add(part);
            }
            var found = new List<float>();
            const int samples = 96;
            var body = rig.anim.gameObject;
            foreach (var foot in feet)
            {
                var height = new float[samples];
                float min = float.MaxValue, max = float.MinValue;
                for (int i = 0; i < samples; i++)
                {
                    st.clip.SampleAnimation(body, st.length * i / samples);
                    height[i] = body.transform.InverseTransformPoint(foot.position).y;
                    min = Mathf.Min(min, height[i]); max = Mathf.Max(max, height[i]);
                }
                float floor = min + (max - min) * 0.15f;
                for (int i = 0; i < samples; i++)
                    if (height[i] <= floor && height[(i + samples - 1) % samples] > floor) { found.Add(i / (float)samples); break; }
            }
            if (feet.Count > 0) st.clip.SampleAnimation(body, 0f);
            if (found.Count < 2) { found.Clear(); found.Add(0f); found.Add(0.5f); }
            found.Sort();
            return runContacts = found.ToArray();
        }

        void UpdateFootstepSfx(float movedDist, bool inMud)
        {
            var rig = RigOf(costume);
            var st = rig != null && rig.now == RunClip ? rig.anim[RunClip] : null;
            if (st == null || dying > 0f || health <= 0f || toadTime > 0f || rideDuration > 0f || action != 0 || movedDist <= 0.002f)
            {
                lastRunPhase = -1f;
                return;
            }

            var contacts = RunContacts(rig, st);
            float phase = Mathf.Repeat(st.normalizedTime, 1f);
            float previous = lastRunPhase;
            lastRunPhase = phase;
            if (previous < 0f) return;

            float advanced = Mathf.Repeat(phase - previous, 1f);
            foreach (float contact in contacts)
            {
                float ahead = Mathf.Repeat(contact - previous, 1f);
                if (ahead <= 0f || ahead > advanced) continue;
                OnFootContact(inMud);
                return;
            }
        }

        void OnFootContact(bool inMud)
        {
            if (HeroInSwampWater()) VfxWaterSplash(hero.position, big: false);
            else VfxFootstepDust(hero.position, forward);
            bool playMud = inMud || (book != null && book.theme == "pantano");
            if (playMud || HasStoneFootsteps()) SfxFootstep(playMud);
        }

        // Tuned cathedral bell for Os Sinos da Catacumba (1.4): dominant partial ~895 Hz
        void PlayBellNote(int note)
        {
            int[] scale = { 0, 2, 4, 7, 9, 12, 14, 16 };
            int semitone = scale[Mathf.Abs(note) % scale.Length];
            float pitch = 523.25f * Mathf.Pow(2f, semitone / 12f) / 895f;
            PlaySfx("scene_bell_A", 0.95f, pitch, pitch, "scene_bell_note_" + (Mathf.Abs(note) % scale.Length));
        }

        // Status onset helpers: trigger sound ONLY when transitioning from inactive (<= 0) to active (> 0)
        void ApplyFoeBurn(Opponent foe, float seconds)
        {
            if (foe == null || seconds <= 0f) return;
            if (Grimoire("Grimório das Brasas")) seconds *= 2;
            bool onset = foe.burn <= 0.001f;
            foe.burn = Mathf.Max(foe.burn, seconds);
            if (onset) PlaySfx("status_burn", 0.88f, 0.97f, 1.03f);
        }

        void ApplyFoeStun(Opponent foe, float seconds)
        {
            if (foe == null || seconds <= 0f) return;
            bool onset = foe.stun <= 0.001f;
            // Chefe fica alguns segundos imune depois de um atordoamento.
            if (foe.boss) { if (foe.stunGuard > 0) return; foe.stunGuard = seconds + 5f; }
            foe.stun = Mathf.Max(foe.stun, seconds);
            if (onset) PlaySfx("status_stun", 0.88f, 0.97f, 1.03f);
        }

        void ApplyFoeSlow(Opponent foe, float seconds)
        {
            if (foe == null || seconds <= 0f) return;
            bool onset = foe.slow <= 0.001f;
            foe.slow = Mathf.Max(foe.slow, seconds);
            if (onset) PlaySfx("status_freeze", 0.88f, 0.97f, 1.03f);
        }

        void ApplyHeroPoison(float seconds)
        {
            if (poisonProof > 0f || seconds <= 0f) return;
            bool onset = poison <= 0.001f;
            poison = Mathf.Max(poison, seconds);
            if (onset) PlaySfx("status_poison", 0.92f, 0.98f, 1.02f);
        }

        void ApplyHeroChill(float seconds)
        {
            if (freezeProof > 0f || seconds <= 0f) return;
            bool onset = chill <= 0.001f;
            chill = Mathf.Max(chill, seconds);
            if (onset) PlaySfx("status_freeze", 0.92f, 0.98f, 1.02f);
        }

        // ---------- Ambient loop (cave drips & swamp ambience) ----------
        string DesiredAmbientKey()
        {
            if (book == null || (mode != 1 && mode != 3 && mode != 5 && mode != 6 && mode != 7))
                return null;
            if (book.theme == "cripta" || book.theme == "minas")
                return "amb_cave_drips_loop";
            if (book.theme == "pantano")
                return "amb_swamp_loop";
            return null;
        }

        void ResetRunSfxState()
        {
            lastRunPhase = -1f;
            heroDeathSfxPlayed = false;
            tileSpikesWereUp = false;
        }

        void StopAmbientImmediate()
        {
            currentAmbientKey = null;
            ambientFadeWeight = 0f;
            if (ambientSource)
            {
                ambientSource.volume = 0f;
                ambientSource.Stop();
                ambientSource.clip = null;
            }
        }

        void UpdateSfxAndAmbience(float dt)
        {
            sfxClock += Mathf.Max(0f, dt);
            EnsureSfxVoices();

            string desired = DesiredAmbientKey();
            if (desired != currentAmbientKey)
            {
                if (desired == null)
                {
                    ambientFadeWeight = Mathf.MoveTowards(ambientFadeWeight, 0f, dt * AmbientFadeSpeed);
                    if (ambientFadeWeight <= 0.001f)
                    {
                        currentAmbientKey = null;
                        ambientSource.volume = 0f;
                        ambientSource.Stop();
                        ambientSource.clip = null;
                    }
                }
                else
                {
                    // Fade out previous ambient if any before swapping clip
                    if (currentAmbientKey != null && ambientFadeWeight > 0.01f)
                    {
                        ambientFadeWeight = Mathf.MoveTowards(ambientFadeWeight, 0f, dt * AmbientFadeSpeed * 1.6f);
                    }
                    else
                    {
                        var clip = GetSfxClip(desired);
                        currentAmbientKey = desired;
                        ambientFadeWeight = 0f;
                        if (clip)
                        {
                            ambientSource.clip = clip;
                            ambientSource.loop = true;
                            ambientSource.volume = 0f;
                            ambientSource.Play();
                        }
                    }
                }
            }
            else if (currentAmbientKey != null)
            {
                ambientFadeWeight = Mathf.MoveTowards(ambientFadeWeight, 1f, dt * AmbientFadeSpeed);
            }

            if (ambientSource && ambientSource.clip)
            {
                bool muted = IsSfxMuted();
                float baseAmb = currentAmbientKey == "amb_swamp_loop" ? AmbientSwampGain : AmbientCaveGain;
                float duck = mode == 5 ? 0.65f : 1f;
                ambientSource.mute = muted;
                ambientSource.volume = muted ? 0f : ambientFadeWeight * baseAmb * MasterSfxScale() * duck;
            }
        }
    }
}
