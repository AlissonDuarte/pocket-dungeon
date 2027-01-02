using System;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Tela da biblioteca: estante (25%), cenário livre no meio e a masmorra escolhida (30%).
    public sealed partial class PocketGame
    {
        void DrawHubScreen()
        {
            ClearUI();
            hubSelectedBook = Mathf.Clamp(hubSelectedBook, 0, atlas.books.Length - 1);
            bool arriving = screenKey != "hub";
            if (captureMode) PoseHubCamera(0, true);
            Stretched(Fill(ui, 0, 0, 0, 0, Color.white, 0, 0, HubVignetteSprite()).rectTransform);
            var root = Stage("hub", out float w, out float h);

            // Topo: quem é e o que tem.
            Label("A BIBLIOTECA DE BOLSO", root, 4, 0, w * .5f, 44, 32, parchment, true);
            Label(string.IsNullOrWhiteSpace(journal.heroName) ? HeroDisplayName : $"{HeroDisplayName} · {(journal.heroine ? "Guardiã" : "Guardião")}", root, 6, 44, w * .5f, 30, 20, golden, true);
            const float chipH = 64;
            var gear = Fill(root, w - Touch, 0, Touch, 76, new Color(.10f, .085f, .15f, .88f), 0, 1, Card);
            Piece("Config", gear.transform, Vector2.zero, 42, parchment, HubIcon("gear"));
            Tap(gear, DrawSettingsModal);
            Chip(root, w - Touch - 12 - 148, 6, 148, chipH, HubIcon("crest"), Ink("7FD8F5"), $"Nv. {journal.level}", 22, golden);
            Chip(root, w - Touch - 24 - 148 * 2, 6, 148, chipH, HubIcon("ink_bottle"), Ink("B79BFF"), journal.ink.ToString());
            Chip(root, w - Touch - 36 - 148 * 3, 6, 148, chipH, CoinIcon, Ink("FFCB4D"), journal.gold.ToString());

            const float navH = 96, top = 90;
            float column = h - top - navH - 16;
            DrawShelf(root, 0, top, Mathf.Max(326, w * .25f), column, arriving);
            float side = Mathf.Max(392, w * .30f);
            DrawChosenBook(root, w - side, top, side, column);
            DrawHubNav(root, 0, h - navH, w, navH);

            hubFadeOverlay = Fill(ui, 0, 0, 0, 0, new Color(.03f, .02f, .05f, 0), 0, 0);
            Stretched(hubFadeOverlay.rectTransform);
        }

        void DrawShelf(RectTransform root, float x, float y, float w, float h, bool arriving)
        {
            int count = atlas.books.Length, done = 0;
            for (int i = 0; i < count; i++) if (journal.best[i] > 0) done++;
            var panel = Fill(root, x, y, w, h, BoardInk, 0, 1, Card);
            panel.raycastTarget = true;
            Fit(Label($"ESTANTE DE TOMOS ({done}/{count})", panel.transform, 18, 8, w - 36, 36, 20, golden, true), 15);

            const float item = Touch, step = item + 10, more = 52;
            float window = h - 50 - more, total = count * step - 10;
            if (arriving) Reveal("estante", hubSelectedBook * step, item, window, total);
            var list = ScrollArea("estante", panel.transform, 12, 50, w - 20, window, w - 20, total);
            float cardW = w - 36;
            for (int i = 0; i < count; i++)
            {
                int id = i;
                bool ready = previewUnlocked || i < journal.unlocked, whole = journal.best[i] > 0, picked = i == hubSelectedBook;
                var card = CardBox(list, 0, i * step, cardW, item, picked, picked ? new Color(.25f, .19f, .33f, .97f) : null);
                var disc = Fill(card.transform, 12, 14, 60, 60, new Color(.05f, .04f, .08f, .9f), 0, 1, Disc);
                Piece("Emblema", disc.transform, Vector2.zero, 38, !ready ? OffText : whole ? Ink("F4CE74") : HubBiomeColor(i), HubIcon($"book_{i}"));
                Fit(Label(atlas.books[i].title, card.transform, 84, 9, cardW - 96, 38, 22, ready ? parchment : OffText, true), 15);
                Color tone = !ready ? OffText : whole ? Ink("F2C86B") : Ink("D3A0FF");
                Fill(card.transform, 84, 52, 22, 22, tone, 0, 1, !ready ? LockIcon : whole ? HubIcon("seal_intact") : BrokenSealIcon).preserveAspect = true;
                Label(!ready ? "Bloqueado" : whole ? "Selado" : "Selo rompido", card.transform, 112, 48, cardW - 124, 30, 17, tone, true);
                if (ready) Tap(card, () => SelectHubBook(id));
            }

            var next = Fill(panel.transform, 12, h - more + 4, w - 24, more - 8, new Color(0, 0, 0, 0));
            Caption(next, "Ver mais", 19, SoftInk, DownIcon, golden);
            Tap(next, () =>
            {
                float at = list.anchoredPosition.y, end = Mathf.Max(0, total - window);
                list.anchoredPosition = new Vector2(0, at >= end - 4 ? 0 : Mathf.Min(end, at + step * 3));
                scrollSpots["estante"] = list.anchoredPosition;
            });
        }

        void DrawChosenBook(RectTransform root, float x, float y, float w, float h)
        {
            int sel = hubSelectedBook;
            bool ready = previewUnlocked || sel < journal.unlocked, whole = journal.best[sel] > 0;
            Color tone = whole ? Ink("F2C86B") : Ink("D3A0FF");
            var panel = CardBox(root, x, y, w, h, true, BoardInk);
            panel.raycastTarget = true;
            var body = panel.transform;
            const float pad = 20;
            float inner = w - pad * 2;

            var disc = Fill(body, pad, 16, 76, 76, new Color(.05f, .04f, .08f, .95f), 0, 1, Disc);
            Piece("Emblema", disc.transform, Vector2.zero, 50, whole ? Ink("F0C45A") : HubBiomeColor(sel), HubIcon($"book_{sel}"));
            Fit(Label(atlas.books[sel].title, body, pad + 90, 14, inner - 90, 44, 30, parchment, true), 18);
            Fit(Label(whole ? $"SELADO · MELHOR {TimeSpan.FromSeconds(journal.best[sel]):mm\\:ss}" : "SELO ROMPIDO · CORRUPÇÃO ATIVA", body, pad + 90, 58, inner - 90, 30, 17, tone, true), 12);

            // De baixo para cima: o botão principal fica sempre no mesmo lugar, ao alcance do polegar.
            const float cta = 96, row = 76, gap = 14;
            float at = h - 18 - cta;
            Primary(whole ? "ENTRAR NO LIVRO" : "RESTAURAR SELO", body, pad, at, inner, cta, () => { if (ready) BeginEnterBookTransition(sel); }, size: 30, icon: PlayIcon, on: ready);
            var saved = StoredRun();
            bool cinema = ready && HasBookCutscene(sel) && HasSeenBookCutscene(sel);
            if (saved != null || cinema)
            {
                at -= gap + row;
                float half = saved != null && cinema ? (inner - gap) * .5f : inner;
                if (cinema) Secondary("Cinematic", body, pad, at, half, row, () => PlayBookCutscene(sel, () => OpenHub(), markSeen: true), 21, HubIcon("cinematic"));
                if (saved != null)
                    Secondary(half < inner ? "Continuar" : $"Continuar · {atlas.books[saved.book].title}", body, w - pad - half, at, half, row,
                        () => { Sfx("ui_page"); ResumeRun(); }, 21, line: Gain);
            }
            at -= gap + row;
            string[] names = { "Normal", "Difícil", "Pesadelo" };
            float third = (inner - 16) / 3;
            for (int i = 0; i < 3; i++)
            {
                int level = i;
                bool on = difficulty == i;
                var option = CardBox(body, pad + i * (third + 8), at, third, row, on, on ? new Color(.40f, .29f, .12f, .98f) : new Color(.16f, .14f, .22f, .92f));
                Fit(Label(names[i], option.transform, 6, 0, third - 12, row, 22, on ? Color.white : SoftInk, true, true), 14);
                Tap(option, () => { difficulty = level; DrawHub(); });
            }
            at -= 30;
            Label("DIFICULDADE", body, pad, at, inner, 26, 17, SoftInk, true);

            var text = Fit(Label(BookLoreBlurbs[sel], body, pad, 102, inner, at - 108, 21, parchment), 15);
            text.alignment = TextAnchor.UpperLeft;
        }

        void DrawHubNav(RectTransform root, float x, float y, float w, float h)
        {
            var bar = Fill(root, x, y, w, h, BoardInk, 0, 1, Card);
            bar.raycastTarget = true;
            var items = new (string name, Sprite icon, Action go)[]
            {
                ("Herói", PersonIcon, DrawHeroIdentityModal), ("Build", GrimoireIcon, DrawBuild), ("Arsenal", SwordIcon, DrawArsenal),
                ("Armaduras", ShieldIcon, DrawArmorShop), ("Forja", AnvilIcon, DrawForge), ("Extras", GiftIcon, DrawExtras)
            };
            float each = w / items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                var (name, icon, go) = items[i];
                var tab = Fill(bar.transform, i * each + 5, 5, each - 10, h - 10, new Color(.17f, .145f, .24f, .75f), 0, 1, Card);
                Fill(tab.transform, (each - 10) * .5f - 21, 8, 42, 42, golden, 0, 1, icon).preserveAspect = true;
                Label(name, tab.transform, 4, 50, each - 18, 32, 20, parchment, true, true);
                if (i == 1 && journal.attributesFree > 0) Badge(tab.transform, (each - 10) * .5f + 20, 6, journal.attributesFree);
                Tap(tab, go);
            }
        }

        // Bolinha de aviso com número.
        void Badge(Transform parent, float x, float y, int count)
        {
            var dot = Fill(parent, x, y, 34, 30, Ink("E5484D"), 0, 1, Pill);
            Plain(Label(count > 99 ? "99" : count.ToString(), dot.transform, 0, 0, 34, 29, 17, Color.white, true, true));
        }

        // ---------- Câmera da biblioteca ----------
        bool shopOpen;
        float shopYaw = 18f, shopYawNow = 18f;
        Vector3 hubLookNow;
        const float ShopCenter = .19f; // meio dos 38% livres à esquerda

        // Na loja o herói fica inteiro no terço esquerdo; fora dela vale o enquadramento de sempre.
        void HubCameraGoal(out Vector3 at, out Vector3 look, out float lens)
        {
            at = hubCamBasePos; look = hubCamBaseLook; lens = 46f;
            if (!shopOpen || !hubHero) return;
            lens = 30f;
            const float far = 5.4f;
            float half = Mathf.Tan(lens * .5f * Mathf.Deg2Rad) * far, aspect = ui.rect.width / Mathf.Max(1f, ui.rect.height);
            float shift = (1 - 2 * ShopCenter) * half * aspect;
            at = hubHero.position + new Vector3(shift, 1.28f, -far);
            look = at + new Vector3(0, -.04f, 1) * far;
        }

        void PoseHubCamera(float dt, bool snap = false)
        {
            if (!view) return;
            HubCameraGoal(out var at, out var look, out float lens);
            float k = snap ? 1 : Mathf.Clamp01(dt * (shopOpen ? 9f : 5f));
            if (hubLookNow == Vector3.zero) hubLookNow = look;
            var breathe = snap ? Vector3.zero : new Vector3(Mathf.Sin(hubAmbientClock * .45f) * .14f, Mathf.Cos(hubAmbientClock * .35f) * .06f, 0) * (shopOpen ? .15f : 1f);
            view.transform.position = Vector3.Lerp(view.transform.position, at + breathe, k);
            hubLookNow = Vector3.Lerp(hubLookNow, look, k);
            view.transform.LookAt(hubLookNow);
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, lens, k);
            if (!hubHero) return;
            shopYawNow = Mathf.Lerp(shopYawNow, shopOpen ? shopYaw : 26f, snap ? 1 : Mathf.Clamp01(dt * 12f));
            hubHero.rotation = Quaternion.Euler(0, shopYawNow, 0);
        }
    }
}
