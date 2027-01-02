using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Fotos e conferência das telas de menu em proporções de celular: --capture-mobile <pasta>. Nunca usa o save real.
    public sealed partial class PocketGame
    {
        IEnumerator CaptureMobile(string folder)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "tmp_journal.json");
            if (File.Exists(file)) File.Delete(file);
            Journal.OverrideFilePath = file;
            captureMode = true; PocketTween.Instant = true;
            int bad = 0;
            void Check(bool ok, string what) { if (!ok) bad++; Debug.Log($"POCKET MOBILE {(ok ? "OK" : "FALHA")} {what}"); }
            Button Find(string text) => ui.GetComponentsInChildren<Button>().FirstOrDefault(b => b.interactable && b.GetComponentsInChildren<Text>().Any(t => t.text.StartsWith(text, StringComparison.OrdinalIgnoreCase)));
            bool Press(string text) { var b = Find(text); if (b) b.onClick.Invoke(); return b; }

            OpenHub();
            yield return null; yield return null;
            var sizes = new[] { new Vector2Int(2400, 1080), new Vector2Int(1600, 900), new Vector2Int(1600, 1200) };
            foreach (var size in sizes)
            {
                string tag = size.x == 2400 ? "20x9" : size.y == 900 ? "16x9" : "4x3";
                var target = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                view.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = view; canvas.planeDistance = 1;
                yield return null; yield return null;
                journal = new Journal { gold = 79, level = 15, attributesFree = 47 };
                journal.UpgradeTree(); journal.EnsureArmorSlots();
                journal.attributes = new[] { 4, 10, 0, 0, 20, 0, 0, 0 };
                journal.attributesFree = 47; treeSchool = -1; treeSelected = ""; selectedArmorSlot = 2; attributeTab = 0;
                IEnumerator Shot(string name, Action draw)
                {
                    draw();
                    yield return null; yield return null;
                    Canvas.ForceUpdateCanvases();
                    view.Render();
                    SaveTarget(target, Path.Combine(folder, $"{tag}_{name}.png"));
                    foreach (string problem in TouchProblems()) Check(false, $"{tag} {name}: {problem}");
                }
                frostReady = false; PoseHubCamera(0, true);
                yield return Shot("hub", DrawHub);
                yield return Shot("atributos", DrawStatusPoints);
                yield return Shot("atributos_pendente", () => { AddPending(1, 5); AddPending(0, 6); DrawStatusPoints(0, 1); });
                yield return Shot("atributos_elemental", () => { attributeTab = 1; DrawStatusPoints(); });
                Array.Clear(pendingPoints, 0, pendingPoints.Length); attributeTab = 0;
                yield return Shot("grimorios", DrawBuild);
                journal.gold = 1500; journal.build = new[] { "mortal", "bola" }; journal.books = new[] { "mortal", "mortal+", "bola" };
                yield return Shot("grimorios_equipado", () => { treeSchool = 0; treeSelected = "t:" + PocketTree.Index("mortal"); DrawBuild(); });
                journal.gold = 79;
                yield return Shot("loja", DrawArmorShop);
                journal.gold = 1500;
                yield return Shot("loja_capa", () => { for (int s = 0; s < 4; s++) BuyArmorPiece(FindArmorPiece("paladino_solar", s)); selectedArmorSlot = 3; shopYaw = 150; DrawArmorShop(FindArmorSet("paladino_solar")); });
                yield return Shot("arsenal", DrawArsenal);
                yield return Shot("forja", DrawForge);
                yield return Shot("extras", DrawExtras);
                yield return Shot("config", DrawSettingsModal);
                yield return Shot("heroi", DrawHeroIdentityModal);
                yield return Shot("zerar", ConfirmReset);
                var spent = journal.attributes; journal.attributes = Enumerable.Repeat(20, PocketTree.AttrCount).ToArray();
                yield return Shot("preparo", () => DrawSpellLoadout("Livro: Cripta do Aprendiz", "Entrar na Dungeon", DrawHub, DrawHub));
                journal.attributes = spent;
                yield return Shot("pausa", DrawPause);
                var opened = book; book = atlas.books[0];
                yield return Shot("resultado", DrawResult);
                book = opened;
                view.targetTexture = null;
                target.Release(); Destroy(target);
            }

            // Regras: o que os botões fazem de verdade, apertando-os.
            journal = new Journal { gold = 200, level = 15 };
            journal.UpgradeTree(); journal.EnsureArmorSlots();
            journal.attributes = new int[PocketTree.AttrCount]; journal.attributesFree = 10; attributeTab = 0;
            DrawStatusPoints();
            Check(Press("+1") && journal.attributes[0] == 0 && pendingPoints[0] == 1, "+1 só marca, sem gravar");
            Check(Press("+5") && pendingPoints[0] == 6 && FreePoints == 4, "+5 soma");
            Check(SheetStats(true)[1] > SheetStats(false)[1] && journal.attributes[0] == 0, "prévia do dano não grava");
            Check(Press("Voltar") && journal.attributes[0] == 0 && pendingPoints.Sum() == 0, "voltar descarta");
            DrawStatusPoints(); Press("+5"); Press("+5"); Press("+5");
            Check(pendingPoints.Sum() == 10 && Find("+1") == null, "não passa dos pontos livres");
            Check(Press("Confirmar") && journal.attributes[0] == 10 && journal.attributesFree == 0, "confirmar aplica");
            Check(Press("Redistribuir") && journal.attributes[0] == 0 && journal.attributesFree == 10, "redistribuir devolve");
            selectedArmorSlot = 2; DrawArmorShop();
            int gold = journal.gold;
            Check(Press("Comprar") && journal.gold < gold && !string.IsNullOrEmpty(EquippedArmorSetForSlot(2)), "comprar debita e equipa");
            Check(Press("Remover") && string.IsNullOrEmpty(EquippedArmorSetForSlot(2)), "remover peça");
            Check(Press("Equipar") && !string.IsNullOrEmpty(EquippedArmorSetForSlot(2)), "equipar peça");
            EquipArmorPiece("", 2); journal.gold = 0; DrawArmorShop();
            Check(Find("Comprar") == null, "sem ouro não compra");
            string note = ui.GetComponentsInChildren<Text>().Any(t => t.text.StartsWith("Comprar") && t.color == Warn) ? "" : "sem vermelho";
            Check(note == "", "preço em vermelho sem ouro");
            journal.gold = 5000; journal.build = Array.Empty<string>(); journal.books = Array.Empty<string>(); journal.attributes = Enumerable.Repeat(20, PocketTree.AttrCount).ToArray();
            treeSchool = 0; treeSelected = ""; DrawBuild();
            bool got = Press("COMPRAR") || Press("PEGAR");
            Check(got && TreeState.Equipped == 1, "comprar grimório equipa");
            Check(Press("Desequipar\ntudo") || Press("Desequipar tudo"), "botão desequipar tudo");
            Check(TreeState.Equipped == 0, "desequipou tudo");
            Check(Press("EQUIPAR") && TreeState.Equipped == 1, "equipar grimório");
            // Gestos: arrastar gira o herói na loja e troca a aba dos atributos.
            void Drag(string owner, float dx)
            {
                var trigger = ui.GetComponentsInChildren<EventTrigger>().First();
                var e = new PointerEventData(EventSystem.current) { pressPosition = new Vector2(Screen.width * .5f, 300), position = new Vector2(Screen.width * .5f + dx, 300), delta = new Vector2(dx, 0) };
                foreach (var kind in new[] { EventTriggerType.PointerDown, EventTriggerType.Drag, EventTriggerType.PointerUp })
                    foreach (var entry in trigger.triggers.Where(t => t.eventID == kind).ToList()) entry.callback.Invoke(e);
            }
            DrawArmorShop(); float yaw = shopYaw; Drag("loja", 200); Check(Mathf.Abs(shopYaw - yaw) > 20, "arrastar gira o herói");
            attributeTab = 0; DrawStatusPoints(); Drag("atributos", -Screen.width * .3f); Check(attributeTab == 1, "deslizar abre a aba elemental");

            // Modo normal, com transições: a cena para de ser desenhada sob o vidro e volta ao sair.
            view.targetTexture = null; canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            captureMode = false; PocketTween.Instant = false; screenKey = "";
            DrawHub(); yield return null;
            int seen = view.cullingMask;
            float AlphaNow() => ui.GetComponentsInChildren<CanvasGroup>().Select(g => g.alpha).DefaultIfEmpty(1).Min();
            DrawBuild(); float first = AlphaNow();
            Check(view.cullingMask == 0 && frost, "cena pausada sob o vidro");
            yield return new WaitForSecondsRealtime(.5f);
            Check(first < 1 && AlphaNow() > .99f, $"transição entra e termina ({first:0.00})");
            DrawStatusPoints(); DrawStatusPoints(0, 1); yield return new WaitForSecondsRealtime(.4f);
            Check(AlphaNow() > .99f, "redesenhar não esconde a tela");
            DrawArmorShop(); Check(view.cullingMask == seen, "loja volta a desenhar a cena");
            shopYaw = 120; yield return new WaitForSecondsRealtime(1.2f);
            Check(Mathf.Abs(Mathf.DeltaAngle(shopYawNow, 120)) < 5, "herói acompanha o giro");
            DrawArsenal(); DrawHub(); Check(view.cullingMask == seen && seen != 0, "hub volta a desenhar a cena");
            OpenBook(0, 12345); yield return new WaitForSecondsRealtime(.5f);
            Check(view.cullingMask != 0 && mode != 0, "partida abre com a cena visível");
            DrawPause(); yield return null; Check(Find("Continuar") || ui.GetComponentsInChildren<Button>().Length > 1, "pausa abre");
            Debug.Log(bad == 0 ? "POCKET MOBILE TUDO OK" : $"POCKET MOBILE {bad} FALHAS");
            Application.Quit(bad == 0 ? 0 : 1);
        }

        static void SaveTarget(RenderTexture target, string path)
        {
            var before = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            RenderTexture.active = before;
            Destroy(image);
        }

        // Botões pequenos demais para o dedo ou fora da tela (o que está em rolagem pode sair).
        List<string> TouchProblems()
        {
            var found = new List<string>();
            var corners = new Vector3[4];
            foreach (var b in ui.GetComponentsInChildren<Button>())
            {
                var rect = (RectTransform)b.transform;
                string name = b.GetComponentInChildren<Text>() is Text t ? t.text.Replace('\n', ' ') : b.name;
                float scale = rect.lossyScale.x / ui.lossyScale.x, pad = 0, w, h;
                if (b.targetGraphic is Image face) pad = 1;
                var reach = pad > 0 ? ((Image)b.targetGraphic).raycastPadding : Vector4.zero;
                w = (rect.rect.width - reach.x - reach.z) * scale; h = (rect.rect.height - reach.y - reach.w) * scale;
                if (Mathf.Min(w, h) < 87) found.Add($"toque pequeno '{name}' {w:0}x{h:0}");
                if (b.GetComponentInParent<ScrollRect>()) continue;
                rect.GetWorldCorners(corners);
                foreach (var c in corners)
                {
                    var p = (Vector2)ui.InverseTransformPoint(c);
                    if (p.x < ui.rect.xMin - 2 || p.x > ui.rect.xMax + 2 || p.y < ui.rect.yMin - 2 || p.y > ui.rect.yMax + 2) { found.Add($"fora da tela '{name}'"); break; }
                }
            }
            return found;
        }
    }
}
