using System;
using System.Collections.Generic;
using System.IO;
using PocketDungeon.Hud;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;

namespace PocketDungeon.Hud.Editor
{
    // Roda a HUD_Sandbox sem janela: captura nas proporções pedidas, mede alocação e confere toque/sobreposição.
    [InitializeOnLoad]
    public static class HudSandboxCheck
    {
        const string Key = "hud.sandbox.check";
        static int frame, shot, errors; static RenderTexture rt; static string folder;
        static readonly (string name, int w, int h)[] Sizes = { ("16x9", 1920, 1080), ("195x9", 2340, 1080), ("20x9", 2400, 1080), ("4x3", 1600, 1200) };

        static HudSandboxCheck() => Hook();

        // O projeto entra em jogo sem recarregar o domínio; com recarga, o construtor estático religa.
        static void Hook()
        {
            if (!SessionState.GetBool(Key, false) || folder != null) return;
            folder = SessionState.GetString(Key + ".out", "");
            Application.logMessageReceived += (m, s, t) => { if ((t is LogType.Error or LogType.Exception or LogType.Assert) && !(s ?? "").Contains("UnityEditor.Search")) errors++; };
            EditorApplication.update += Step;
        }

        public static void Run()
        {
            var args = Environment.GetCommandLineArgs(); int i = Array.IndexOf(args, "-hudout");
            SessionState.SetString(Key + ".out", i > 0 ? args[i + 1] : "hud_out"); SessionState.SetBool(Key, true);
            EditorSceneManager.OpenScene("Assets/UI/Scenes/HUD_Sandbox.unity"); Hook();
            EditorApplication.EnterPlaymode();
        }

        static void Step()
        {
            if (!EditorApplication.isPlaying) return;
            frame++;
            var hud = UnityEngine.Object.FindFirstObjectByType<HudRoot>(); var tester = UnityEngine.Object.FindFirstObjectByType<HUDMockTester>();
            if (!hud || !tester || frame < 10) return;
            try
            {
                if (shot < Sizes.Length)
                {
                    int at = (frame - 10) % 12;
                    if (at == 0) Aim(hud, Sizes[shot].w, Sizes[shot].h);
                    if (at == 8) { HudEvents.Cooldowns[0].Publish(new HudCooldown(1.9f, 5)); HudEvents.Cooldowns[3].Publish(new HudCooldown(0, 4, true)); tester.Critical(); tester.Gold(); HudEvents.RaisePopup(new HudPopup(HudPopupKind.HeroDamage, 34, new Vector3(-180, -20), Color.white)); }
                    if (at == 11) { Shoot(Sizes[shot].name); Report(hud, Sizes[shot].name); shot++; }
                    return;
                }
                Measure(hud);
            }
            catch (Exception e) { Debug.LogException(e); }
            Debug.Log($"HUD SANDBOX {(errors == 0 ? "OK" : "FAIL")} erros={errors}");
            SessionState.SetBool(Key, false); EditorApplication.Exit(errors == 0 ? 0 : 1);
        }

        static void Aim(HudRoot hud, int w, int h)
        {
            var cam = Camera.main; if (rt) rt.Release(); rt = new RenderTexture(w, h, 24); cam.targetTexture = rt;
            hud.canvas.worldCamera = cam; hud.canvas.renderMode = RenderMode.ScreenSpaceCamera; hud.canvas.planeDistance = 5;
            var dbg = GameObject.Find("DebugCanvas").GetComponent<Canvas>(); dbg.worldCamera = cam; dbg.renderMode = RenderMode.ScreenSpaceCamera; dbg.planeDistance = 4;
        }

        static void Shoot(string name)
        {
            Canvas.ForceUpdateCanvases(); Camera.main.Render(); RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); RenderTexture.active = null;
            Directory.CreateDirectory(folder); File.WriteAllBytes($"{folder}/sandbox_{name}.png", t.EncodeToPNG());
        }

        static Rect Area(RectTransform r, RectTransform space)
        {
            var c = new Vector3[4]; r.GetWorldCorners(c); Vector2 a = space.InverseTransformPoint(c[0]), b = space.InverseTransformPoint(c[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        static void Report(HudRoot hud, string name)
        {
            var space = (RectTransform)hud.canvas.transform; var size = space.rect.size;
            // O centro da tela (40% x 42%) tem de ficar livre.
            var center = new Rect(-size.x * .2f, -size.y * .21f, size.x * .4f, size.y * .42f);
            var hits = new List<(string, Rect, bool)>(); int decorative = 0;
            foreach (var g in hud.GetComponentsInChildren<Graphic>())
            {
                if (g.GetComponentInParent<FloatingCombatText>()) continue;
                var a = Area(g.rectTransform, space);
                if (!(g is HitArea)) { if (g.raycastTarget) decorative++; if (g.enabled && a.Overlaps(center) && !g.GetComponentInParent<Mask>()) Debug.LogError($"HUD {name}: {g.name} invade o centro"); continue; }
                if (g.GetComponent<VirtualJoystick>()) continue;
                hits.Add((g.transform.parent.parent.name + "/" + g.transform.parent.name, a, ((HitArea)g).Round));
                if (a.width < 95 || a.height < 90) Debug.LogError($"HUD {name}: alvo pequeno {g.transform.parent.name} {a.width:0}x{a.height:0}");
            }
            if (decorative > 0) Debug.LogError($"HUD {name}: {decorative} decorativos com raycast");
            for (int i = 0; i < hits.Count; i++) for (int j = i + 1; j < hits.Count; j++)
            {
                var (na, a, ra) = hits[i]; var (nb, b, rb) = hits[j];
                bool over = ra && rb ? Vector2.Distance(a.center, b.center) < (a.width + b.width) / 2 - 10 : a.Overlaps(b);
                if (over) Debug.LogError($"HUD {name}: toque sobreposto {na} x {nb}");
            }
            Debug.Log($"HUD {name}: canvas {size.x:0}x{size.y:0}, {hits.Count} alvos conferidos");
        }

        static void Measure(HudRoot hud)
        {
            var alloc = Recorder.Get("GC.Alloc"); alloc.FilterToCurrentThread();
            void Round(int i)
            {
                HudEvents.Health.Publish(new HudGauge(100 + i % 200, 380, i % 2 * 30)); HudEvents.Mana.Publish(new HudGauge(i % 120, 120)); HudEvents.Experience.Publish(new HudGauge(i * 7 % 1000, 1000));
                HudEvents.Gold.Publish(i); HudEvents.Crystals.Publish(i); HudEvents.Level.Publish(1 + i % 60); HudEvents.Charge.Publish(new HudGauge(i % 101, 100));
                for (int k = 0; k < HudEvents.ActionSlots; k++) { HudEvents.Cooldowns[k].Publish(new HudCooldown(i * .013f % 5, 5)); HudEvents.Stock[k].Publish(i % 4); }
                HudEvents.RaisePopup(new HudPopup((HudPopupKind)(i % 8), i, Vector3.zero, Color.white)); hud.floating.Tick(.016f);
                hud.map.Center(new Vector2(i % 10 * .1f, .5f)); hud.map.BeginPins(); hud.map.Pin(new Vector2(.5f, .5f), false); hud.map.EndPins();
            }
            for (int i = 0; i < 400; i++) Round(i);
            alloc.enabled = false; alloc.enabled = true;
            for (int i = 400; i < 1000; i++) Round(i);
            alloc.enabled = false; int count = alloc.sampleBlockCount;
            // No editor o TextMeshPro guarda uma cópia do texto a cada SetText; a medida que vale é a do jogo (--capture-hud).
            Debug.Log($"HUD ALLOC (editor, inclui copia do TMP): {count} em 600 quadros");
        }
    }
}
