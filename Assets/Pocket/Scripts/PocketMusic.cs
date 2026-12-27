using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // Cave soundtrack system (Cripta & Minas):
    // - caverna_2_sombria: base cave exploration & standard combat theme
    // - caverna_3_tensa: boss fights & high-tension moments, returning to base afterwards
    // Uses trimmed + micro-declicked PCM buffers and multi-deck equal-power (sin/cos) crossfading
    // so 20 s loops and track transitions never click or drop out, while staying below SFX volume.
    public sealed partial class PocketGame
    {
        const string TrackCaveBase = "caverna_2_sombria";
        const string TrackCaveTense = "caverna_3_tensa";

        // The MP3s sit at about -20 LUFS, so these gains put the music near -28 LUFS in game.
        // SFX gain went up together (0.38 -> 0.55) so hits and steps stay on top.
        const float SfxReferenceGain = 0.55f;
        const float BaseCaveMusicGain = 0.43f;
        const float TenseCaveMusicGain = 0.47f;

        const float LoopCrossfadeSeconds = 1.80f;
        const float SwitchCrossfadeSeconds = 1.40f;
        const float EntryFadeInSeconds = 0.90f;
        const float ExitFadeOutSeconds = 1.00f;
        const float TenseReleaseHoldSeconds = 0.55f;

        sealed class MusicTrack
        {
            public string key;
            public AudioClip clip;
            public float baseGain;
            public float length;
            public float trimmedLeadIn;
            public float firstSampleAbs;
            public float lastSampleAbs;
        }

        sealed class MusicDeck
        {
            public AudioSource source;
            public MusicTrack track;
            public float playhead;
            public bool active;
            public bool fadingOut;
            public float fadeElapsed;
            public float fadeDuration;
            public float fadeStartWeight;
            public float weight;
        }

        readonly Dictionary<string, MusicTrack> musicCatalog = new();
        MusicDeck[] musicDecks;
        MusicDeck primaryMusicDeck;
        string currentMusicKey;
        float musicTenseHold;
        bool musicMuted;
        int musicLoopCrossfadeCount;

        void EnsureMusicDecks()
        {
            if (musicDecks != null) return;
            musicDecks = new MusicDeck[4];
            for (int i = 0; i < musicDecks.Length; i++)
            {
                var go = new GameObject($"MusicDeck_{i}");
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false; // Handled manually via overlapping equal-power crossfade decks
                src.spatialBlend = 0f;
                src.priority = 192; // Lower priority than SFX (128)
                src.volume = 0f;
                src.ignoreListenerVolume = false;
                src.ignoreListenerPause = false;
                musicDecks[i] = new MusicDeck { source = src };
            }
        }

        MusicTrack LoadMusicTrack(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (musicCatalog.TryGetValue(key, out var cached) && cached?.clip) return cached;

            var raw = Resources.Load<AudioClip>("Pocket/Audio/Music/" + key);
            if (!raw) return null;

            float gain = key == TrackCaveTense ? TenseCaveMusicGain : BaseCaveMusicGain;
            int channels = Mathf.Max(1, raw.channels);
            int freq = Mathf.Max(8000, raw.frequency);
            int totalFrames = raw.samples;

            AudioClip prepared = raw;
            float trimmedLead = 0f;
            float edgeStart = 0f, edgeEnd = 0f;

            if (totalFrames > freq * 2)
            {
                var pcm = new float[totalFrames * channels];
                if (raw.GetData(pcm, 0))
                {
                    // Trim MP3 encoder/lead-in silence (e.g. ~0.13s on sombria, ~0.51s on tensa)
                    // while preserving 12 ms before the first transient.
                    int maxScanStart = Mathf.Min(totalFrames / 3, freq * 3);
                    int firstActive = 0;
                    for (int f = 0; f < maxScanStart; f++)
                    {
                        float peak = 0f;
                        int baseIdx = f * channels;
                        for (int c = 0; c < channels; c++)
                        {
                            float a = Mathf.Abs(pcm[baseIdx + c]);
                            if (a > peak) peak = a;
                        }
                        if (peak > 0.0025f) { firstActive = f; break; }
                    }

                    int startFrame = Mathf.Max(0, firstActive - Mathf.RoundToInt(freq * 0.012f));

                    int lastActive = totalFrames - 1;
                    int minScanEnd = Mathf.Max(startFrame + freq, totalFrames - freq * 2);
                    for (int f = totalFrames - 1; f >= minScanEnd; f--)
                    {
                        float peak = 0f;
                        int baseIdx = f * channels;
                        for (int c = 0; c < channels; c++)
                        {
                            float a = Mathf.Abs(pcm[baseIdx + c]);
                            if (a > peak) peak = a;
                        }
                        if (peak > 0.0015f) { lastActive = f; break; }
                    }

                    int endFrame = Mathf.Min(totalFrames, lastActive + Mathf.RoundToInt(freq * 0.012f));
                    int outFrames = endFrame - startFrame;

                    if (outFrames > freq * 4)
                    {
                        var trimmed = new float[outFrames * channels];
                        Array.Copy(pcm, startFrame * channels, trimmed, 0, outFrames * channels);

                        // Micro raised-cosine ramps (25 ms in, 35 ms out) ensure exact zero at buffer boundaries,
                        // making clicks physically impossible even under heavy frame spikes.
                        int fi = Mathf.Min(outFrames / 4, Mathf.RoundToInt(freq * 0.025f));
                        for (int f = 0; f < fi; f++)
                        {
                            float w = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * f / fi);
                            int idx = f * channels;
                            for (int c = 0; c < channels; c++) trimmed[idx + c] *= w;
                        }

                        int fo = Mathf.Min(outFrames / 4, Mathf.RoundToInt(freq * 0.035f));
                        for (int f = 0; f < fo; f++)
                        {
                            float w = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * f / fo);
                            int idx = (outFrames - 1 - f) * channels;
                            for (int c = 0; c < channels; c++) trimmed[idx + c] *= w;
                        }

                        for (int c = 0; c < channels; c++)
                        {
                            edgeStart = Mathf.Max(edgeStart, Mathf.Abs(trimmed[c]));
                            edgeEnd = Mathf.Max(edgeEnd, Mathf.Abs(trimmed[(outFrames - 1) * channels + c]));
                        }

                        prepared = AudioClip.Create(key + "_seamless", outFrames, channels, freq, false);
                        prepared.SetData(trimmed, 0);
                        trimmedLead = startFrame / (float)freq;
                    }
                }
            }

            var entry = new MusicTrack
            {
                key = key,
                clip = prepared,
                baseGain = gain,
                length = prepared.length,
                trimmedLeadIn = trimmedLead,
                firstSampleAbs = edgeStart,
                lastSampleAbs = edgeEnd
            };
            musicCatalog[key] = entry;
            return entry;
        }

        bool IsCaveBookActive =>
            book != null && (book.theme == "cripta" || book.theme == "minas") &&
            (mode == 1 || mode == 3 || mode == 5 || mode == 6 || mode == 7);

        bool IsCaveImportantMoment()
        {
            if (!IsCaveBookActive) return false;

            // 1. Boss or mini-boss room fight (Rei Esqueleto, Carcereiro, Capataz, Posto do Golem)
            if (fighting >= 0 && fighting < book.areas.Length)
            {
                string kind = book.areas[fighting].type;
                if (kind == "chefe" || kind == "mini") return true;
            }

            // 2. Collapsing tunnel escape in Minas (Túnel Desabando) while still active
            if (currentArea >= 0 && currentArea < book.areas.Length && !cleared.Contains(currentArea))
            {
                var area = book.areas[currentArea];
                if (area.type == "corrida" || area.race) return true;
            }

            // 3. Any living boss or elite monster (e.g. Dorminhoco de Ossos awakened giant)
            for (int i = 0; i < foes.Count; i++)
            {
                var f = foes[i];
                if (f != null && f.hp > 0 && !f.summoned && (f.boss || f.elite || (f.data != null && f.data.elite)))
                    return true;
            }

            // 4. Active mission ambush combat (e.g. Caixão Dourado, Goblins dinamitadores, Aposta d20=1)
            for (int i = 0; i < missions.Count; i++)
            {
                var m = missions[i];
                if (m == null || !m.Active || m.foes == null) continue;
                for (int j = 0; j < m.foes.Count; j++)
                    if (m.foes[j] != null && m.foes[j].hp > 0) return true;
            }

            // 5. Explosive powder wagon / lit dynamite barrel rolling in Minas (3.1 & 3.4)
            for (int i = 0; i < guides.Count; i++)
            {
                var g = guides[i];
                if (g != null && g.active && !g.ended && g.prop != null && g.prop.owner != null && g.prop.owner.Active &&
                    (g.prop.tag == "vagonete" || g.prop.tag == "barril aceso"))
                    return true;
            }

            return false;
        }

        string DesiredMusicKey(float dt)
        {
            if (!IsCaveBookActive)
            {
                musicTenseHold = 0f;
                return null;
            }
            if (IsCaveImportantMoment())
            {
                musicTenseHold = TenseReleaseHoldSeconds;
                return TrackCaveTense;
            }
            if (musicTenseHold > 0f)
            {
                musicTenseHold = Mathf.Max(0f, musicTenseHold - dt);
                if (musicTenseHold > 0f) return TrackCaveTense;
            }
            return TrackCaveBase;
        }

        float MasterMusicScale()
        {
            if (musicMuted || AudioListener.pause || AudioListener.volume <= 0.0001f) return 0f;
            if (sounds != null && sounds.mute) return 0f;
            float sfxVolume = sounds != null ? Mathf.Clamp01(sounds.volume) : 1f;
            float pauseDuck = mode == 5 ? 0.65f : 1f;
            return sfxVolume * pauseDuck;
        }

        MusicDeck AcquireMusicDeck()
        {
            EnsureMusicDecks();
            for (int i = 0; i < musicDecks.Length; i++)
                if (!musicDecks[i].active) return musicDecks[i];

            MusicDeck quietest = musicDecks[0];
            for (int i = 1; i < musicDecks.Length; i++)
            {
                var cand = musicDecks[i];
                if (cand == primaryMusicDeck) continue;
                if (quietest == primaryMusicDeck || cand.weight < quietest.weight)
                    quietest = cand;
            }
            StopDeck(quietest);
            return quietest;
        }

        static void StopDeck(MusicDeck d)
        {
            if (d == null) return;
            d.active = false;
            d.fadingOut = false;
            d.weight = 0f;
            d.fadeElapsed = 0f;
            d.playhead = 0f;
            d.track = null;
            if (d.source)
            {
                d.source.volume = 0f;
                d.source.Stop();
                d.source.clip = null;
            }
        }

        void BeginFadeOutOtherDecks(MusicDeck except, float duration)
        {
            if (musicDecks == null) return;
            float dur = Mathf.Max(0.08f, duration);
            for (int i = 0; i < musicDecks.Length; i++)
            {
                var d = musicDecks[i];
                if (!d.active || d == except) continue;
                if (!d.fadingOut)
                {
                    d.fadingOut = true;
                    d.fadeStartWeight = d.weight;
                    d.fadeElapsed = 0f;
                    d.fadeDuration = dur;
                }
                else
                {
                    // Keep ongoing fade smooth from its current weight
                    float rem = Mathf.Max(0.08f, d.fadeDuration - d.fadeElapsed);
                    d.fadeStartWeight = d.weight;
                    d.fadeElapsed = 0f;
                    d.fadeDuration = Mathf.Min(rem, dur);
                }
            }
        }

        void StartMusicVoice(MusicTrack track, float fadeDuration)
        {
            if (track == null || !track.clip) return;
            var deck = AcquireMusicDeck();
            BeginFadeOutOtherDecks(deck, fadeDuration);

            deck.track = track;
            deck.playhead = 0f;
            deck.active = true;
            deck.fadingOut = false;
            deck.fadeElapsed = 0f;
            deck.fadeDuration = Mathf.Max(0.08f, fadeDuration);
            deck.fadeStartWeight = 0f;
            deck.weight = 0f;

            deck.source.clip = track.clip;
            deck.source.timeSamples = 0;
            deck.source.volume = 0f;
            deck.source.mute = musicMuted || AudioListener.pause || (sounds != null && sounds.mute);
            deck.source.Play();

            primaryMusicDeck = deck;
        }

        void SyncMusicTarget()
        {
            if (captureMode) return;
            UpdateMusic(0f);
        }

        void StopMusicImmediate()
        {
            currentMusicKey = null;
            primaryMusicDeck = null;
            musicTenseHold = 0f;
            if (musicDecks == null) return;
            for (int i = 0; i < musicDecks.Length; i++) StopDeck(musicDecks[i]);
        }

        void UpdateMusic(float dt)
        {
            EnsureMusicDecks();
            string desired = DesiredMusicKey(dt);

            if (desired != currentMusicKey)
            {
                bool hadPlaying = musicDecks.Any(d => d.active && d.weight > 0.01f);
                currentMusicKey = desired;
                if (desired == null)
                {
                    primaryMusicDeck = null;
                    BeginFadeOutOtherDecks(null, ExitFadeOutSeconds);
                }
                else
                {
                    var track = LoadMusicTrack(desired);
                    float fade = hadPlaying ? SwitchCrossfadeSeconds : EntryFadeInSeconds;
                    StartMusicVoice(track, fade);
                }
            }

            // Check if the primary voice is entering its loop tail window -> overlap a fresh voice of the same track
            if (primaryMusicDeck != null && primaryMusicDeck.active && !primaryMusicDeck.fadingOut && primaryMusicDeck.track != null)
            {
                float triggerAt = Mathf.Max(1.0f, primaryMusicDeck.track.length - LoopCrossfadeSeconds);
                if (primaryMusicDeck.playhead + dt >= triggerAt)
                {
                    float remaining = Mathf.Max(0.15f, primaryMusicDeck.track.length - 0.025f - primaryMusicDeck.playhead);
                    float xfade = Mathf.Min(LoopCrossfadeSeconds, remaining);
                    musicLoopCrossfadeCount++;
                    StartMusicVoice(primaryMusicDeck.track, xfade);
                }
            }

            bool hardMuted = musicMuted || AudioListener.pause || (sounds != null && sounds.mute);
            float master = MasterMusicScale();

            for (int i = 0; i < musicDecks.Length; i++)
            {
                var d = musicDecks[i];
                if (!d.active || d.track == null) continue;

                d.playhead += dt;
                if (!captureMode && d.source.isPlaying)
                {
                    float dspTime = d.source.time;
                    if (dspTime > 0.02f && Mathf.Abs(dspTime - d.playhead) > 0.15f)
                        d.playhead = dspTime;
                }

                d.fadeElapsed = Mathf.Min(d.fadeDuration, d.fadeElapsed + dt);
                float t = d.fadeDuration <= 0.001f ? 1f : Mathf.Clamp01(d.fadeElapsed / d.fadeDuration);

                if (d.fadingOut)
                {
                    // Equal-power cosine fade-out
                    d.weight = d.fadeStartWeight * Mathf.Cos(t * Mathf.PI * 0.5f);
                    if (t >= 1f || d.playhead >= d.track.length - 0.01f)
                    {
                        if (primaryMusicDeck == d) primaryMusicDeck = null;
                        StopDeck(d);
                        continue;
                    }
                }
                else
                {
                    // Equal-power sine fade-in
                    d.weight = Mathf.Sin(t * Mathf.PI * 0.5f);
                }

                d.source.mute = hardMuted;
                d.source.volume = hardMuted ? 0f : (d.weight * d.track.baseGain * master);
            }
        }
    }
}
