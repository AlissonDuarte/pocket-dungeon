using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PocketDungeon.Hud;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Scripting;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Fotos e conferência do HUD dentro da partida: --capture-hud <pasta>. Nunca usa o save real.
    public sealed partial class PocketGame
    {
        IEnumerator CaptureHud(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "tmp_journal.json");
            if (File.Exists(file)) File.Delete(file);
            Journal.OverrideFilePath = file;
            captureMode = true; PocketTween.Instant = true;
            int bad = 0, errors = 0;
            void Check(bool ok, string what) { if (!ok) bad++; Debug.Log($"POCKET HUD {(ok ? "OK" : "FALHA")} {what}"); }
            Application.LogCallback watch = (text, _, kind) => { if (kind is LogType.Error or LogType.Exception or LogType.Assert) errors++; };
            Application.logMessageReceived += watch;
            void Hero(params string[] build)
            {
                journal = new Journal { gold = 1240, level = 9, xp = 430, earnedCrystals = 36 };
                journal.UpgradeTree(); journal.EnsureArmorSlots();
                journal.attributes = Enumerable.Repeat(20, PocketTree.AttrCount).ToArray();
                journal.build = build; journal.books = build;
            }
            Hero("investida", "golpeamplo", "bola", "trovoada");
            OpenBook(0, 12345);
            yield return null; yield return null;
            Check(hud && hud.gameObject.activeInHierarchy && mode == 1, "partida abre com o HUD novo");
            CameraFollow(true);
            FinishFirstLeaf(); var quest = missions.First(m => m.id == "1.2"); quest.found = true; ToggleTrackMission(quest); statusClock = 0;

            void Battle()
            {
                health = maxHealth * .62f; mana = MaxMana * .7f; special = 100; orbShield = maxHealth * .15f; lifePotions = 3; manaPotions = 2;
                slotCd[1] = 3.4f; slotCdMax[1] = 6; dodgeDelay = 0; missionPrompt = "Abrir o baú"; statusClock = 0;
                blessings.Add("brasa"); blessings.Add("vento"); poison = 2; touchMove = new Vector2(.5f, .6f);
                DrawPlayStatus();
                PopNumber(hero.position + new Vector3(2.2f, 2, 1), 142, Ink("FFD84A"), .15f, "!");
                PopNumber(hero.position + new Vector3(-2.2f, 2.4f, .5f), 57, Color.white, .11f);
                PopNumber(hero.position + Vector3.up * 2.3f, 34, Ink("FF6B5E"), .115f);
                hud.floating.Tick(.16f); PopGain(25, 0); hud.floating.Tick(.06f);
            }
            void Quiet() { blessings.Clear(); poison = 0; touchMove = Vector2.zero; missionPrompt = ""; orbShield = 0; health = maxHealth; slotCd[1] = 0; statusClock = 0; hud.floating.Tick(1); DrawPlayStatus(); }

            var sizes = new[] { new Vector2Int(1920, 1080), new Vector2Int(2340, 1080), new Vector2Int(2400, 1080), new Vector2Int(1600, 1200) };
            string[] tags = { "16x9", "19_5x9", "20x9", "4x3" };
            Opponent chief = null;
            for (int n = 0; n < 6; n++) // as fotos de chefe ficam por último: o efeito da entrada não some parado
            {
                int s = n < 4 ? n : (n - 4) * 2;
                var target = new RenderTexture(sizes[s].x, sizes[s].y, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                view.targetTexture = target; view.ResetAspect();
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = view; canvas.planeDistance = 1;
                IEnumerator Shot(string name, Action draw, bool play)
                {
                    draw();
                    yield return null; yield return null;
                    Canvas.ForceUpdateCanvases();
                    if (play) { hud.floating.Tick(0); foreach (string p in HudProblems()) Check(false, $"{tags[s]} {name}: {p}"); }
                    else foreach (string p in TouchProblems()) Check(false, $"{tags[s]} {name}: {p}");
                    view.Render();
                    SaveTarget(target, Path.Combine(folder, $"{tags[s]}_{name}.png"));
                }
                mode = 1; BuildPlayUI(); CameraFollow(true);
                yield return null; yield return null;
                if (n < 4) { yield return Shot("combate", Battle, true); yield return Shot("calmo", Quiet, true); }
                else
                {
                    yield return Shot("chefe", () =>
                    {
                        int at = foes.Count; Spawn(chief?.data.id ?? atlas.bosses[0].id, hero.position + new Vector3(3.5f, 0, 3.5f), true);
                        chief = foes.Count > at ? foes[at] : null; if (chief != null) { chief.hp = chief.max * .7f; if (chief.body) chief.body.rotation = Quaternion.Euler(0, 200, 0); }
                        DrawPlayStatus();
                    }, true);
                    if (chief != null) { foes.Remove(chief); if (chief.body) Destroy(chief.body.gameObject); }
                    yield return Shot("mochila", () => { mode = 5; DrawBag(); }, false);
                    yield return Shot("pergaminho", () => { mode = 5; ConfirmRecall(); }, false);
                    yield return Shot("pausa", () => { mode = 5; BuildPlayUI(); DrawPause(); }, false);
                }
                Quiet();
                view.targetTexture = null; target.Release(); Destroy(target);
            }

            // Regras: aperta os botões de verdade, pelo mesmo caminho do dedo.
            view.ResetAspect(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            mode = 1; BuildPlayUI(); yield return null; yield return null;
            string Tap(HudAction what, bool hold = false)
            {
                var button = hud.GetComponentsInChildren<HudActionButton>().FirstOrDefault(b => b.Action == what);
                if (!button) return "sem botão";
                var rect = (RectTransform)button.transform;
                var e = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
                var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(e, hits);
                var hit = hits.Count > 0 ? ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject) : null;
                if (hit != button.gameObject) return $"coberto por {(hits.Count > 0 ? hits[0].gameObject.name : "nada")}";
                ExecuteEvents.Execute(hit, e, ExecuteEvents.pointerDownHandler);
                if (!hold) ExecuteEvents.Execute(hit, e, ExecuteEvents.pointerUpHandler);
                return "";
            }
            void Step() { ReadInput(.02f, true); DrawPlayStatus(); }
            string fault;
            health = maxHealth * .4f; mana = 10; float was = health;
            fault = Tap(HudAction.PotionLife); Step(); Check(fault == "" && health > was && lifePotions == 2 && lifePotionRest > 7, $"poção de vida {fault}");
            fault = Tap(HudAction.PotionLife); Step(); Check(lifePotions == 2, $"poção em recarga não gasta {fault}");
            fault = Tap(HudAction.PotionMana); Step(); Check(fault == "" && mana > 20 && manaPotions == 1, $"poção de mana {fault}");
            var save = Capture(); Check(save.bonus.Any(b => b.field == "lifePotions" && b.value.Contains("2")), "poções entram na partida salva");
            string arm = runArm; fault = Tap(HudAction.Swap); Step(); Check(fault == "" && runArm == arm, $"sem outra arma não troca {fault}");
            var spare = Wares.First(w => w.kind < ShieldTab && w.kind != (int)ArmKind.Sword && w.tier <= 1);
            journal.armory = (journal.armory ?? Enumerable.Empty<string>()).Append(spare.id).ToArray();
            fault = Tap(HudAction.Swap); Step(); Check(fault == "" && runArm == spare.id && health <= maxHealth, $"troca para a outra arma {fault}");
            swapRest = 0; action = 0; Tap(HudAction.Swap); Step(); Check(string.IsNullOrEmpty(runArm), "troca volta para a inicial");
            fault = Tap(HudAction.Attack, true); Check(fault == "" && touchAttack, $"atacar segura {fault}"); Step(); Check(action == 1 || attackHeld, "ataque sai"); HudEvents.RaisePressed(HudAction.Attack, false); Check(!touchAttack, "soltar para o ataque");
            action = 0; actionTime = 0; mana = MaxMana;
            for (int i = 0; i < SpellSlotCount; i++) { slotCd[i] = 0; action = 0; mana = MaxMana; fault = Tap((HudAction)i); Check(fault == "" && touchSpell[i], $"habilidade {i + 1} {fault}"); Step(); Check(slotCd[i] > 0, $"habilidade {i + 1} entra em recarga"); }
            action = 0; dodgeDelay = 0; fault = Tap(HudAction.Dodge); Check(fault == "" && touchDodge, $"esquiva {fault}"); Step(); Check(dodgeDelay > 0, "esquiva sai");
            special = 100; action = 0; fault = Tap(HudAction.Special); Check(fault == "" && touchSpecial, $"especial pelo retrato {fault}"); Step(); Check(special < 100, "especial gasta a carga");
            missionPrompt = "Baú"; DrawPlayStatus(); yield return null; missionPrompt = "Baú"; DrawPlayStatus(); fault = Tap(HudAction.Interact); Check(fault == "" && touchUse, $"interagir {fault}"); touchUse = false;
            // Direcional.
            var pad = hud.movement.joystick; var zone = new PointerEventData(EventSystem.current) { pointerId = 3, position = RectTransformUtility.WorldToScreenPoint(null, pad.stick.position) };
            ExecuteEvents.Execute(pad.gameObject, zone, ExecuteEvents.pointerDownHandler); zone.position += new Vector2(Screen.width * .1f, 0);
            ExecuteEvents.Execute(pad.gameObject, zone, ExecuteEvents.dragHandler); Check(touchMove.x > .9f, $"direcional anda ({touchMove.x:0.00})");
            ExecuteEvents.Execute(pad.gameObject, zone, ExecuteEvents.pointerUpHandler); Check(touchMove == Vector2.zero, "soltar o direcional para");
            fault = Tap(HudAction.Bag); Check(fault == "" && mode == 5 && !hud.gameObject.activeSelf, $"mochila abre e pausa {fault}"); ResumePlay(); yield return null;
            fault = Tap(HudAction.Scroll); Check(fault == "" && mode == 5, $"pergaminho abre {fault}"); ResumePlay(); yield return null;
            fault = Tap(HudAction.Objective); Check(fault == "" && mode == 7, $"objetivo abre o diário {fault}"); CloseQuestPanel(); yield return null;
            Check(mode == 1 && hud.gameObject.activeSelf, "HUD volta ao fechar");
            foreach (var b in hud.extras.GetComponentsInChildren<Button>()) if (b.name == "Pausa") b.onClick.Invoke();
            Check(mode == 5, "pausa"); ResumePlay();

            // Um tempo de partida real, sem captura: sem erros e com o HUD vivo.
            captureMode = false; PocketTween.Instant = false; health = maxHealth;
            yield return new WaitForSecondsRealtime(3f);
            if (mode != 1) { Debug.Log($"POCKET HUD modo {mode} após a espera"); questDialogOpen = false; mode = 1; BuildPlayUI(); }
            captureMode = true;

            // Memória: atualiza tudo como num quadro cheio de mudanças e mede o que sobra no heap.
            long Cost(int rounds, Action<int> body)
            {
                body(0); body(1); body(2);
                GC.Collect(); var old = GarbageCollector.GCMode; GarbageCollector.GCMode = GarbageCollector.Mode.Disabled;
                long before = GC.GetTotalMemory(false);
                for (int i = 0; i < rounds; i++) body(i);
                long used = GC.GetTotalMemory(false) - before;
                GarbageCollector.GCMode = old; return used;
            }
            captureMode = false; // no modo de captura o objetivo é recalculado sempre
            for (int i = 0; i < 120; i++) { HudEvents.RaisePopup(new HudPopup(HudPopupKind.Critical, 100 + i, hero.position, Color.white)); hud.floating.Tick(.02f); }
            long vitals = Cost(4000, i => { health = maxHealth * (.3f + i % 50 * .01f); special = i % 100; mana = i % 90; lifePotionRest = i % 80 * .1f; PublishVitals(); });
            long controls = Cost(4000, i => { slotCd[0] = i % 60 * .1f; dodgeDelay = i % 11 * .1f; DrawTouchControls(); });
            long buffs = Cost(4000, i => { poison = i % 2; PublishBuffs(); });
            long floats = Cost(4000, i => { HudEvents.RaisePopup(new HudPopup((HudPopupKind)(i % 7), 10 + i % 200, hero.position, Color.white)); hud.floating.Tick(.016f); });
            long pins = Cost(4000, i => DrawMapPins());
            long idle = Cost(4000, i => DrawBosses());
            captureMode = true;
            Debug.Log($"POCKET HUD MEMORIA vitais={vitals} controles={controls} efeitos={buffs} numeros={floats} mapa={pins} chefes={idle} bytes em 4000 rodadas");
            // O heap cresce em páginas de 4 KB: até 64 KB em 4000 rodadas é ruído (16 B por rodada).
            Check(vitals < 65536 && controls < 65536 && buffs < 65536 && floats < 65536 && pins < 65536 && idle < 65536, "HUD não aloca por quadro");
            Check(errors == 0, $"console sem erros ({errors})");
            Application.logMessageReceived -= watch;
            Debug.Log(bad == 0 ? "POCKET HUD TUDO OK" : $"POCKET HUD {bad} FALHAS");
            Application.Quit(bad == 0 ? 0 : 1);
        }

        // Alvos pequenos, fora da tela, um sobre o outro ou invadindo o centro.
        List<string> HudProblems()
        {
            var found = new List<string>();
            var frame = (RectTransform)hud.transform; var all = frame.rect;
            var centre = new Rect(all.x + all.width * .32f, all.y + all.height * .30f, all.width * .36f, all.height * .38f);
            var corners = new Vector3[4];
            Rect Area(RectTransform rt, Vector4 reach = default)
            {
                rt.GetWorldCorners(corners);
                Vector2 a = frame.InverseTransformPoint(corners[0]), b = frame.InverseTransformPoint(corners[2]);
                return Rect.MinMaxRect(a.x + reach.x, a.y + reach.y, b.x - reach.z, b.y - reach.w);
            }
            var targets = new List<(string name, Rect at)>();
            foreach (var g in hud.GetComponentsInChildren<Graphic>())
            {
                if (!g.raycastTarget || g.GetComponent<VirtualJoystick>()) continue;
                targets.Add((g.name, Area(g.rectTransform, g.raycastPadding)));
            }
            for (int i = 0; i < targets.Count; i++)
            {
                var (name, at) = targets[i];
                if (Mathf.Min(at.width, at.height) < 84) found.Add($"toque pequeno {name} {at.width:0}x{at.height:0}");
                if (at.xMin < all.xMin - 14 || at.xMax > all.xMax + 14 || at.yMin < all.yMin - 14 || at.yMax > all.yMax + 14) found.Add($"fora da tela {name}");
                if (at.Overlaps(centre)) found.Add($"invade o centro {name}");
                for (int j = i + 1; j < targets.Count; j++)
                {
                    var b = targets[j].at;
                    // Botões redondos: compara círculos.
                    float gap = Vector2.Distance(at.center, b.center) - (Mathf.Min(at.width, at.height) + Mathf.Min(b.width, b.height)) * .5f;
                    if (at.Overlaps(b) && gap < -4) found.Add($"{name} sobre {targets[j].name} ({gap:0})");
                }
            }
            return found;
        }
    }
}
