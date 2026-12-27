using System;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        void TestCaveMusic(Action<bool, string> Check)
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
                musicMuted = false;
                StopMusicImmediate();
                musicCatalog.Clear();

                // 1. Validate both tracks load, trim MP3 lead-in silence and zero-declick boundaries
                var baseTrack = LoadMusicTrack(TrackCaveBase);
                var tenseTrack = LoadMusicTrack(TrackCaveTense);
                Check(baseTrack != null && baseTrack.clip != null && baseTrack.length > 18.5f && baseTrack.length <= 20.1f,
                    $"Faixa base '{TrackCaveBase}' carregada ({baseTrack?.length:0.00}s, lead-in cortado={baseTrack?.trimmedLeadIn:0.000}s)");
                Check(tenseTrack != null && tenseTrack.clip != null && tenseTrack.length > 18.5f && tenseTrack.length <= 20.1f,
                    $"Faixa tensa '{TrackCaveTense}' carregada ({tenseTrack?.length:0.00}s, lead-in cortado={tenseTrack?.trimmedLeadIn:0.000}s)");
                Check(baseTrack != null && tenseTrack != null &&
                      baseTrack.trimmedLeadIn > 0.05f && tenseTrack.trimmedLeadIn > 0.35f &&
                      baseTrack.firstSampleAbs <= 1e-6f && baseTrack.lastSampleAbs <= 1e-6f &&
                      tenseTrack.firstSampleAbs <= 1e-6f && tenseTrack.lastSampleAbs <= 1e-6f,
                    "Bordas PCM tratadas com micro-rampa cosseno (amostra inicial=0 e final=0, sem clique)");

                // 2. Cripta (Book 0) starts base theme and loops smoothly across 20s boundary with equal-power crossfade
                OpenBook(0);
                musicLoopCrossfadeCount = 0;
                const float dt = 1f / 60f;
                UpdateMusic(0f);
                Check(currentMusicKey == TrackCaveBase, $"Cripta inicia com tema base '{currentMusicKey}'");

                // Advance past initial fade-in (1.2s)
                for (int i = 0; i < 72; i++) UpdateMusic(dt);

                float minPowerDuringLoop = 99f;
                float maxPowerDuringLoop = 0f;
                float maxStepJump = 0f;
                float prevPower = musicDecks.Where(d => d.active).Sum(d => d.weight * d.weight);
                int dualVoiceFrames = 0;

                // Simulate 23 seconds of continuous playback to cross at least one full ~19.87s loop seam
                for (int i = 0; i < 23 * 60; i++)
                {
                    UpdateMusic(dt);
                    int activeCount = musicDecks.Count(d => d.active);
                    float power = musicDecks.Where(d => d.active).Sum(d => d.weight * d.weight);
                    maxStepJump = Mathf.Max(maxStepJump, Mathf.Abs(power - prevPower));
                    prevPower = power;
                    if (activeCount >= 2)
                    {
                        dualVoiceFrames++;
                        minPowerDuringLoop = Mathf.Min(minPowerDuringLoop, power);
                        maxPowerDuringLoop = Mathf.Max(maxPowerDuringLoop, power);
                    }
                }

                Check(musicLoopCrossfadeCount >= 1 && dualVoiceFrames >= 90,
                    $"Loop de ~20s executou crossfade sobreposto ({musicLoopCrossfadeCount}x, {dualVoiceFrames} quadros em 2 canais)");
                Check(minPowerDuringLoop > 0.96f && maxPowerDuringLoop < 1.04f && maxStepJump < 0.03f,
                    $"Potência constante durante o crossfade do loop (min={minPowerDuringLoop:0.000}, max={maxPowerDuringLoop:0.000}, salto máx={maxStepJump:0.0000})");

                // 3. Boss fight in Cripta -> crossfades to caverna_3_tensa, then returns to caverna_2_sombria when defeated
                int cryptBossArea = Array.FindIndex(book.areas, a => a.type == "chefe");
                fighting = cryptBossArea;
                UpdateMusic(dt);
                bool crossfadingToBoss = currentMusicKey == TrackCaveTense &&
                                         musicDecks.Any(d => d.active && !d.fadingOut && d.track.key == TrackCaveTense) &&
                                         musicDecks.Any(d => d.active && d.fadingOut && d.track.key == TrackCaveBase);
                Check(crossfadingToBoss, "Entrar na luta de boss na Cripta inicia crossfade suave de sombria -> tensa");

                for (int i = 0; i < 100; i++) UpdateMusic(dt);
                Check(currentMusicKey == TrackCaveTense && musicDecks.Count(d => d.active) == 1 && primaryMusicDeck?.track.key == TrackCaveTense,
                    "Durante a luta de boss apenas caverna_3_tensa permanece ativa após o crossfade");

                // Boss defeated -> returns to caverna_2_sombria
                fighting = -1;
                foes.Clear();
                for (int i = 0; i < 130; i++) UpdateMusic(dt);
                Check(currentMusicKey == TrackCaveBase && primaryMusicDeck?.track.key == TrackCaveBase && musicDecks.Count(d => d.active) == 1,
                    "Após vencer o boss na Cripta, a trilha retorna em crossfade para caverna_2_sombria");

                // 4. Minas (Book 2): base theme -> important moments (mini-boss, Túnel Desabando, emboscada/vagonete) -> return to base
                OpenBook(2);
                for (int i = 0; i < 90; i++) UpdateMusic(dt);
                Check(currentMusicKey == TrackCaveBase && primaryMusicDeck?.track.key == TrackCaveBase,
                    $"Minas inicia com tema base '{currentMusicKey}'");

                int collapseArea = Array.FindIndex(book.areas, a => a.type == "corrida" || a.race);
                cleared.Remove(collapseArea);
                currentArea = collapseArea;
                UpdateMusic(dt);
                Check(currentMusicKey == TrackCaveTense, "Momento importante nas Minas (Túnel Desabando) aciona caverna_3_tensa");

                cleared.Add(collapseArea);
                currentArea = 1;
                for (int i = 0; i < 130; i++) UpdateMusic(dt);
                Check(currentMusicKey == TrackCaveBase, "Sair/concluir o momento importante nas Minas retorna para caverna_2_sombria");

                int mineMiniArea = Array.FindIndex(book.areas, a => a.type == "mini");
                fighting = mineMiniArea;
                UpdateMusic(dt);
                Check(currentMusicKey == TrackCaveTense, "Mini-chefe (Posto do Golem) aciona caverna_3_tensa");
                fighting = -1;
                for (int i = 0; i < 130; i++) UpdateMusic(dt);
                Check(currentMusicKey == TrackCaveBase, "Vencer o mini-chefe retorna para caverna_2_sombria");

                // 5. Volume below SFX & respect for existing volume / mute
                float activeMusicVol = primaryMusicDeck != null ? primaryMusicDeck.source.volume : 0f;
                Check(activeMusicVol > 0.10f && activeMusicVol < SfxReferenceGain &&
                      BaseCaveMusicGain < SfxReferenceGain && TenseCaveMusicGain < SfxReferenceGain,
                    $"Música abaixo dos efeitos (música={activeMusicVol:0.00} < SFX={SfxReferenceGain:0.00})");

                if (sounds)
                {
                    sounds.volume = 0.5f;
                    UpdateMusic(dt);
                    float halfVol = primaryMusicDeck.source.volume;
                    Check(Mathf.Abs(halfVol - activeMusicVol * 0.5f) < 0.01f,
                        $"Respeita volume existente (50% -> {halfVol:0.000})");

                    sounds.mute = true;
                    UpdateMusic(dt);
                    Check(primaryMusicDeck.source.mute && primaryMusicDeck.source.volume == 0f,
                        "Respeita mudo existente em sounds.mute");
                    sounds.mute = false;
                    sounds.volume = 1f;
                }

                AudioListener.pause = true;
                UpdateMusic(dt);
                Check(primaryMusicDeck.source.mute && primaryMusicDeck.source.volume == 0f,
                    "Respeita AudioListener.pause");
                AudioListener.pause = false;

                // 6. Non-cave book & Hub fade out cleanly to silence
                OpenBook(1); // Pântano
                for (int i = 0; i < 80; i++) UpdateMusic(dt);
                Check(currentMusicKey == null && musicDecks.All(d => !d.active),
                    "Livros fora de caverna fazem fade-out limpo e desligam os canais da caverna");

                OpenBook(0);
                for (int i = 0; i < 40; i++) UpdateMusic(dt);
                OpenHub();
                for (int i = 0; i < 80; i++) UpdateMusic(dt);
                Check(currentMusicKey == null && musicDecks.All(d => !d.active),
                    "Voltar à Biblioteca faz fade-out limpo sem clique");
            }
            finally
            {
                StopMusicImmediate();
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
