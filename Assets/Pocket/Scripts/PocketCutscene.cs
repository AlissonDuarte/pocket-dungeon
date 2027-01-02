using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace PocketDungeon
{
    // Reprodutor de cinematics das dungeons (StreamingAssets/Cutscenes/<theme>.mp4).
    // Toca automaticamente 1x ao iniciar o mapa pela primeira vez; após vista, libera o ícone de replay na Biblioteca.
    public sealed partial class PocketGame
    {
        VideoPlayer cutscenePlayer;
        AudioSource cutsceneAudio;
        RenderTexture cutsceneTex;
        Action cutsceneOnDone;
        string cutsceneThemeId;
        bool cutsceneMarkSeen;
        float cutsceneElapsed;
        bool cutsceneStartedPlaying;
        bool cutsceneClosing;

        static string CutscenePathForTheme(string themeId)
        {
            if (string.IsNullOrEmpty(themeId)) return null;
            string path = Path.Combine(Application.streamingAssetsPath, "Cutscenes", themeId + ".mp4");
            return File.Exists(path) ? path : null;
        }

        bool HasBookCutscene(int bookIndex)
        {
            if (atlas?.books == null || bookIndex < 0 || bookIndex >= atlas.books.Length) return false;
            return !string.IsNullOrEmpty(CutscenePathForTheme(atlas.books[bookIndex].theme));
        }

        bool HasSeenBookCutscene(int bookIndex)
        {
            if (atlas?.books == null || bookIndex < 0 || bookIndex >= atlas.books.Length || journal == null) return false;
            return journal.HasSeenCutscene(atlas.books[bookIndex].theme);
        }

        bool ShouldPlayFirstTimeCutscene(int bookIndex)
        {
            if (captureMode) return false;
#if !POCKET_RELEASE
            if (autoBotActive) return false;
#endif
            return HasBookCutscene(bookIndex) && !HasSeenBookCutscene(bookIndex);
        }

        void PlayBookCutscene(int bookIndex, Action onFinished, bool markSeen = true)
        {
            if (atlas?.books == null || bookIndex < 0 || bookIndex >= atlas.books.Length)
            {
                onFinished?.Invoke();
                return;
            }
            string themeId = atlas.books[bookIndex].theme;
            string fullPath = CutscenePathForTheme(themeId);
            if (string.IsNullOrEmpty(fullPath))
            {
                onFinished?.Invoke();
                return;
            }

            CleanupCutsceneObjects();
            mode = 8;
            cutsceneThemeId = themeId;
            cutsceneOnDone = onFinished;
            cutsceneMarkSeen = markSeen;
            cutsceneElapsed = 0f;
            cutsceneStartedPlaying = false;
            cutsceneClosing = false;

            StopMusicImmediate();
            musicMuted = true;

            ClearUI();

            // Fundo preto em tela cheia
            var bg = Fill(ui, 0, 0, 0, 0, Color.black, 0, 0);
            bg.raycastTarget = true;
            var bgRt = bg.rectTransform;
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;

            // RenderTexture + RawImage com proporção 16:9 preservada em qualquer tela (PC e celular)
            cutsceneTex = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
            cutsceneTex.Create();

            var videoGo = new GameObject("CutsceneVideo", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            videoGo.transform.SetParent(bg.transform, false);
            var videoRt = videoGo.GetComponent<RectTransform>();
            videoRt.anchorMin = Vector2.zero;
            videoRt.anchorMax = Vector2.one;
            videoRt.offsetMin = videoRt.offsetMax = Vector2.zero;
            var rawImg = videoGo.GetComponent<RawImage>();
            rawImg.texture = cutsceneTex;
            rawImg.color = Color.white;
            rawImg.raycastTarget = false;
            var fitter = videoGo.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 16f / 9f;

            // Botão Skip / Pular no canto inferior direito
            var skipSp = UiSprite("ui_button_9slice", 26f);
            var skipBg = Fill(bg.transform, -28, 28, 178, 52, new Color(0.10f, 0.08f, 0.14f, 0.86f), 1, 0, skipSp);
            var skipRt = skipBg.rectTransform;
            skipRt.anchorMin = skipRt.anchorMax = new Vector2(1f, 0f);
            skipRt.pivot = new Vector2(1f, 0f);
            skipRt.anchoredPosition = new Vector2(-28f, 28f);
            skipBg.raycastTarget = true;
            var skipBtn = skipBg.gameObject.AddComponent<Button>();
            skipBtn.targetGraphic = skipBg;
            skipBtn.onClick.AddListener(() =>
            {
                Sfx("ui_button", 0.55f, 0.98f, 1.03f);
                FinishCutscene();
            });
            Label("Pular  >>", skipBg.transform, 10, 2, 158, 48, 20, golden, true, true);

            // VideoPlayer + AudioSource dedicada (áudio original em inglês do vídeo)
            var playerGo = new GameObject("CutscenePlayer");
            playerGo.transform.SetParent(transform, false);
            cutsceneAudio = playerGo.AddComponent<AudioSource>();
            cutsceneAudio.playOnAwake = false;
            cutsceneAudio.spatialBlend = 0f;
            cutsceneAudio.volume = 1f;
            cutsceneAudio.ignoreListenerPause = false;

            cutscenePlayer = playerGo.AddComponent<VideoPlayer>();
            cutscenePlayer.playOnAwake = false;
            cutscenePlayer.isLooping = false;
            cutscenePlayer.source = VideoSource.Url;
            cutscenePlayer.url = new Uri(fullPath).AbsoluteUri;
            cutscenePlayer.renderMode = VideoRenderMode.RenderTexture;
            cutscenePlayer.targetTexture = cutsceneTex;
            cutscenePlayer.aspectRatio = VideoAspectRatio.FitInside;
            cutscenePlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
            cutscenePlayer.EnableAudioTrack(0, true);
            cutscenePlayer.SetTargetAudioSource(0, cutsceneAudio);
            cutscenePlayer.started += _ => cutsceneStartedPlaying = true;
            cutscenePlayer.loopPointReached += _ => FinishCutscene();
            cutscenePlayer.errorReceived += (_, msg) =>
            {
                Debug.LogWarning("Cutscene video error: " + msg);
                FinishCutscene();
            };
            cutscenePlayer.prepareCompleted += vp =>
            {
                if (cutsceneClosing) return;
                if (vp.width > 0 && vp.height > 0 && fitter)
                    fitter.aspectRatio = (float)vp.width / vp.height;
                vp.Play();
            };
            cutscenePlayer.Prepare();
        }

        void UpdateCutscene(float dt)
        {
            if (mode != 8 || cutsceneClosing) return;
            cutsceneElapsed += dt;

            // Atalhos de teclado no PC (ESC ou Espaço) após breve proteção contra clique acidental
            if (cutsceneElapsed > 0.45f && Keyboard.current != null &&
                (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
            {
                FinishCutscene();
                return;
            }

            // Fallback de segurança caso o decoder não consiga iniciar em 6s
            if (!cutsceneStartedPlaying && cutsceneElapsed > 6f)
            {
                Debug.LogWarning("Cutscene timeout waiting to start playback.");
                FinishCutscene();
            }
        }

        void FinishCutscene()
        {
            if (cutsceneClosing) return;
            cutsceneClosing = true;

            if (cutsceneMarkSeen && journal != null && !string.IsNullOrEmpty(cutsceneThemeId))
            {
                journal.MarkCutsceneSeen(cutsceneThemeId);
                if (SavingAllowed) journal.Write();
            }

            var next = cutsceneOnDone;
            cutsceneOnDone = null;
            cutsceneThemeId = null;

            CleanupCutsceneObjects();
            musicMuted = false;
            next?.Invoke();
        }

        void CleanupCutsceneObjects()
        {
            if (cutscenePlayer)
            {
                try { cutscenePlayer.Stop(); } catch { }
                Destroy(cutscenePlayer.gameObject);
                cutscenePlayer = null;
                cutsceneAudio = null;
            }
            if (cutsceneTex)
            {
                cutsceneTex.Release();
                Destroy(cutsceneTex);
                cutsceneTex = null;
            }
        }
    }
}
