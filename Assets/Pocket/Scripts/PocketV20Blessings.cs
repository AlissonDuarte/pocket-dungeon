using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // v20: Rich, legible blessing/upgrade selection cards with bespoke icons, category badges,
    // exact Portuguese descriptions and automated QA + headless capture verification.
    public sealed partial class PocketGame
    {
        struct BoonInfo
        {
            public string key;
            public string title;
            public string category;
            public string description;
            public string accentHex;
        }

        static readonly BoonInfo[] BoonCatalog =
        {
            new BoonInfo {
                key = "brasa", title = "Lâmina em Brasa", category = "ATAQUE",
                description = "Seus golpes incendeiam inimigos por 3 s, causando +30% do dano por segundo.",
                accentHex = "FF7A38"
            },
            new BoonInfo {
                key = "gelo", title = "Passo Gélido", category = "ESQUIVA",
                description = "Ao esquivar, libera uma onda gélida de 2 m que causa dano aos inimigos próximos.",
                accentHex = "66DCFF"
            },
            new BoonInfo {
                key = "sede", title = "Sede de Batalha", category = "CURA",
                description = "Recupera +3 de vida imediatamente a cada inimigo abatido em combate.",
                accentHex = "F25C66"
            },
            new BoonInfo {
                key = "furia", title = "Fúria", category = "ATAQUE",
                description = "+20% de dano em todos os seus golpes durante esta run.",
                accentHex = "FF5247"
            },
            new BoonInfo {
                key = "pedra", title = "Pele de Pedra", category = "VIDA",
                description = "+25 de vida máxima e recupera +40 de vida na hora.",
                accentHex = "66D98B"
            },
            new BoonInfo {
                key = "espinhos", title = "Escudo de Espinhos", category = "DEFESA",
                description = "Ao bloquear um golpe, reflete 70% do dano de volta ao atacante.",
                accentHex = "59B5FF"
            },
            new BoonInfo {
                key = "eco", title = "Eco", category = "COMBO",
                description = "O 3º golpe do combo dispara uma onda de impacto com +40% de dano extra.",
                accentHex = "B980FF"
            },
            new BoonInfo {
                key = "vento", title = "Pés de Vento", category = "VELOCIDADE",
                description = "-25% no tempo de recarga da esquiva para se mover com mais agilidade.",
                accentHex = "5CE6D0"
            },
            new BoonInfo {
                key = "tinta", title = "Tinta Viva", category = "ESPECIAL",
                description = "+40% de recarga do golpe especial a cada acerto nos inimigos.",
                accentHex = "FFD257"
            }
        };

        // ---------- Crisp 128x128 SDF icons for every blessing ----------
        static Sprite FlameBoonIcon => Drawn("boon_brasa", 128, p =>
        {
            float outer = Shape(p, 0f, .92f, .44f, .34f, .62f, -.12f, .46f, -.64f, 0f, -.88f, -.46f, -.64f, -.62f, -.12f, -.38f, .38f) - .06f;
            float tip = Shape(p, .16f, .70f, .54f, .24f, .28f, .02f) - .05f;
            float core = Shape(p, 0f, .22f, .22f, -.22f, .16f, -.54f, 0f, -.66f, -.16f, -.54f, -.22f, -.22f) - .03f;
            return Mathf.Max(Mathf.Min(outer, tip), -core);
        });

        static Sprite FrostBoonIcon => Drawn("boon_gelo", 128, p =>
        {
            float d = float.MaxValue;
            for (int k = 0; k < 3; k++)
            {
                float a = k * Mathf.PI / 3f;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vector2 perp = new Vector2(-dir.y, dir.x);
                d = Mathf.Min(d, Rod(p, -dir * .82f, dir * .82f, .075f));
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector2 branch = dir * (s * .46f);
                    d = Mathf.Min(d, Rod(p, branch, branch + (dir * s + perp) * .26f, .055f));
                    d = Mathf.Min(d, Rod(p, branch, branch + (dir * s - perp) * .26f, .055f));
                }
            }
            float center = p.magnitude - .18f;
            return Mathf.Min(d, center);
        });

        static Sprite StoneHeartIcon => Drawn("boon_pedra", 128, p =>
        {
            float hex = Shape(p, 0f, .88f, .76f, .44f, .76f, -.44f, 0f, -.88f, -.76f, -.44f, -.76f, .44f) - .03f;
            float inner = Shape(p, 0f, .64f, .55f, .32f, .55f, -.32f, 0f, -.64f, -.55f, -.32f, -.55f, .32f);
            float rim = Mathf.Max(hex, -inner);
            float crossV = Slab(p, .11f, .40f, .04f);
            float crossH = Slab(p, .40f, .11f, .04f);
            return Mathf.Min(rim, Mathf.Min(crossV, crossH));
        });

        static Sprite SpikedShieldIcon => Drawn("boon_espinhos", 128, p =>
        {
            float body = Shape(p, 0f, .66f, .56f, .48f, .48f, -.22f, 0f, -.74f, -.48f, -.22f, -.56f, .48f) - .03f;
            float inner = Shape(p, 0f, .46f, .38f, .32f, .32f, -.16f, 0f, -.52f, -.32f, -.16f, -.38f, .32f);
            float rim = Mathf.Max(body, -inner);
            float sTop = Shape(p, -.12f, .62f, 0f, .94f, .12f, .62f);
            float sL1 = Shape(p, -.52f, .46f, -.88f, .56f, -.56f, .24f);
            float sR1 = Shape(p, .52f, .46f, .88f, .56f, .56f, .24f);
            float sL2 = Shape(p, -.46f, -.04f, -.82f, -.14f, -.40f, -.28f);
            float sR2 = Shape(p, .46f, -.04f, .82f, -.14f, .40f, -.28f);
            float center = p.magnitude - .15f;
            return Mathf.Min(Mathf.Min(rim, center), Mathf.Min(sTop, Mathf.Min(Mathf.Min(sL1, sR1), Mathf.Min(sL2, sR2))));
        });

        static Sprite EchoBoonIcon => Drawn("boon_eco", 128, p =>
        {
            float r1 = Mathf.Abs(p.magnitude - .82f) - .065f;
            float r2 = Mathf.Abs(p.magnitude - .52f) - .065f;
            float core = p.magnitude - .22f;
            return Mathf.Min(core, Mathf.Min(r1, r2));
        });

        static Sprite BoonIcon(string key) => key switch
        {
            "brasa" => FlameBoonIcon,
            "gelo" => FrostBoonIcon,
            "sede" => HeartIcon,
            "furia" => SwordIcon,
            "pedra" => StoneHeartIcon,
            "espinhos" => SpikedShieldIcon,
            "eco" => EchoBoonIcon,
            "vento" => DodgeIcon,
            "tinta" => ChargeIcon,
            _ => ChargeIcon
        };

        static BoonInfo GetBoonInfo(int index)
        {
            if (index >= 0 && index < BoonCatalog.Length) return BoonCatalog[index];
            string k = (index >= 0 && index < Blessings.Length) ? Blessings[index] : "furia";
            string t = (index >= 0 && index < Boons.Length) ? Boons[index] : "Aprimoramento";
            return new BoonInfo { key = k, title = t, category = "BÊNÇÃO", description = "Fortalece o Viajante nesta masmorra.", accentHex = "F2B632" };
        }

        RectTransform blessingsOverlay;

        void DrawBlessingsV20(int[] choices)
        {
            if (blessingsOverlay) Destroy(blessingsOverlay.gameObject);

            // Dimmed full-screen backdrop that blocks accidental HUD taps behind the popup.
            var shade = Fill(ui, 0, 0, 0, 0, new Color(.03f, .02f, .06f, .68f));
            shade.name = "BlessingsOverlay";
            shade.raycastTarget = true;
            blessingsOverlay = shade.rectTransform;
            blessingsOverlay.anchorMin = Vector2.zero;
            blessingsOverlay.anchorMax = Vector2.one;
            blessingsOverlay.offsetMin = blessingsOverlay.offsetMax = Vector2.zero;

            const float panelW = 1180f, panelH = 576f;
            var body = SlicedPanel(blessingsOverlay, -panelW * .5f, -panelH * .5f, panelW, panelH, new Color(1f, 1f, 1f, .96f), .5f, .5f).rectTransform;
            body.name = "BlessingsPanel";

            // Header
            bool spells = choices != null && choices.Length > 0 && choices[0] < 0;
            Label(spells ? "Escolha sua magia" : "Escolha um Aprimoramento", body, 40, 24, panelW - 80, 48, 36, parchment, true, true);
            Label(spells ? "Ela age sozinha durante toda a partida" : $"Passiva da run · sinergia com {Arm.name} ({Mathf.Min(runBoonOffers, MaxRunBlessings)}/{MaxRunBlessings})", body, 40, 74, panelW - 80, 30, 18, golden, false, true);

            // Cards row (centered for 1, 2 or 3 choices)
            int count = Mathf.Clamp(choices?.Length ?? 0, 0, 3);
            const float cardW = 344f, cardH = 408f, gap = 28f;
            float totalW = count * cardW + Mathf.Max(0, count - 1) * gap;
            float startX = (panelW - totalW) * .5f;
            const float startY = 126f;

            var btnSp = UiSprite("ui_button_9slice", 26f);

            for (int i = 0; i < count; i++)
            {
                int id = choices[i];
                BoonInfo info = id < 0 ? SpellCatalog[-id - 1] : GetBoonInfo(id);
                Color accent = Ink(info.accentHex);
                float cx = startX + i * (cardW + gap);

                // Outer frame / clickable card
                var cardBg = Fill(body, cx, startY, cardW, cardH, new Color(.145f, .112f, .195f, .97f), 0, 1, Card);
                cardBg.name = $"BlessingCard_{info.key}";
                cardBg.raycastTarget = true;
                var button = cardBg.gameObject.AddComponent<Button>();
                button.targetGraphic = cardBg;
                var colors = button.colors;
                colors.normalColor = Color.white;
                colors.highlightedColor = new Color(1.14f, 1.10f, 1.18f, 1f);
                colors.pressedColor = new Color(.88f, .85f, .94f, 1f);
                button.colors = colors;
                button.onClick.AddListener(() => { if (id < 0) ChooseSpell(-id); else Bless(id); });

                // Top accent bar
                Fill(cardBg.transform, 14, 10, cardW - 28, 6, accent, 0, 1, Pill);

                // Category badge
                const float badgeW = 148f, badgeH = 28f;
                var badgeBg = Fill(cardBg.transform, (cardW - badgeW) * .5f, 28, badgeW, badgeH, new Color(accent.r * .28f, accent.g * .28f, accent.b * .28f, .95f), 0, 1, Pill);
                Label(info.category, badgeBg.transform, 0, 0, badgeW, badgeH, 14, new Color(Mathf.Lerp(accent.r, 1f, .45f), Mathf.Lerp(accent.g, 1f, .45f), Mathf.Lerp(accent.b, 1f, .45f), 1f), true, true);

                // Icon medallion (centered near top-middle of card)
                var iconSlot = R("IconMedallion", cardBg.transform, (cardW - 110f) * .5f, 68f, 110f, 110f);
                Piece("IconGlow", iconSlot, Vector2.zero, 112f, new Color(accent.r, accent.g, accent.b, .26f), Disc);
                Piece("IconBase", iconSlot, Vector2.zero, 96f, new Color(.08f, .06f, .12f, .95f), Disc);
                Piece("IconRing", iconSlot, Vector2.zero, 98f, accent, Hoop);
                Sprite iconSp = BoonIcon(info.key);
                Piece("IconShadow", iconSlot, new Vector2(0, -2f), 58f, new Color(0f, 0f, 0f, .45f), iconSp);
                var iconImg = Piece("IconGraphic", iconSlot, Vector2.zero, 58f, Color.Lerp(accent, Color.white, .55f), iconSp);
                iconImg.name = $"BlessingIcon_{info.key}";

                // Title
                var titleLbl = Label(info.title, cardBg.transform, 16, 188, cardW - 32, 34, 23, parchment, true, true);
                titleLbl.name = $"BlessingTitle_{info.key}";

                // Subtle divider
                Fill(cardBg.transform, 42, 228, cardW - 84, 2, new Color(accent.r, accent.g, accent.b, .42f));

                // Clear Portuguese description with exact numbers
                var descLbl = Label(info.description, cardBg.transform, 20, 240, cardW - 40, 102, 17, new Color(.96f, .93f, .86f, 1f), false, true);
                descLbl.name = $"BlessingDesc_{info.key}";
                descLbl.alignment = TextAnchor.UpperCenter;
                descLbl.horizontalOverflow = HorizontalWrapMode.Wrap;
                descLbl.verticalOverflow = VerticalWrapMode.Overflow;
                descLbl.lineSpacing = 1.18f;

                // Bottom CTA button visual inside the card
                const float ctaW = 216f, ctaH = 42f;
                var cta = Fill(cardBg.transform, (cardW - ctaW) * .5f, cardH - ctaH - 16, ctaW, ctaH,
                    btnSp ? new Color(Mathf.Lerp(.38f, accent.r, .55f), Mathf.Lerp(.30f, accent.g, .55f), Mathf.Lerp(.42f, accent.b, .55f), .96f)
                          : new Color(accent.r * .45f, accent.g * .45f, accent.b * .45f, .96f),
                    0, 1, btnSp ? btnSp : Pill);
                Label("ESCOLHER", cta.transform, 0, 0, ctaW, ctaH, 16, Color.white, true, true);
            }
        }

        // ---------- v20 Headless Capture ----------
        IEnumerator V20Film(string folder)
        {
            OpenBook(0);
            for (int a = 0; a < book.areas.Length; a++) cleared.Add(a);
            EnterZone(1);
            foreach (var old in foes) if (old.body) Destroy(old.body.gameObject);
            foes.Clear();
            CameraFollow(true);
            yield return Film(6);

            // Show 3 varied blessings: Attack (brasa), Life (pedra), Defense (espinhos)
            mode = 3;
            DrawBlessings(new[] { 0, 4, 5 });
            Canvas.ForceUpdateCanvases();
            yield return null;
            Still(folder, "v20_aprimoramento");

            // Also capture a second trio (furia, vento, eco) for internal verification
            DrawBlessings(new[] { 3, 7, 6 });
            Canvas.ForceUpdateCanvases();
            yield return null;
            Still(folder, "v20_aprimoramento_extra");

            view.targetTexture = null;
            Debug.Log("POCKET V20 OK");
            Application.Quit();
        }

        // ---------- v20 Automated QA Test ----------
        void TestV20(Action<bool, string> Check)
        {
            Check(BoonCatalog.Length == Blessings.Length, $"Catálogo de aprimoramentos cobre todas as {Blessings.Length} bênçãos ({BoonCatalog.Length})");
            for (int i = 0; i < Blessings.Length; i++)
            {
                var info = GetBoonInfo(i);
                var sp = BoonIcon(info.key);
                bool valid = info.key == Blessings[i]
                    && !string.IsNullOrWhiteSpace(info.title)
                    && !string.IsNullOrWhiteSpace(info.category)
                    && !string.IsNullOrWhiteSpace(info.description)
                    && info.description.Length >= 25
                    && sp != null && sp.texture != null;
                Check(valid, $"Aprimoramento '{info.key}': título='{info.title}', categoria='{info.category}', ícone={(sp != null ? "OK" : "NULL")}, desc='{info.description}'");
            }

            // Open a book and trigger the actual blessing popup UI, then verify every card's Image + Texts exist and are visible
            OpenBook(0);
            int[] sample = { 0, 4, 5 };
            mode = 3;
            DrawBlessings(sample);
            Canvas.ForceUpdateCanvases();

            bool overlayOk = blessingsOverlay != null && blessingsOverlay.gameObject.activeInHierarchy;
            Check(overlayOk, "Overlay de aprimoramentos criado e ativo na tela");

            int cardsOk = 0;
            foreach (int id in sample)
            {
                string key = Blessings[id];
                var card = blessingsOverlay ? blessingsOverlay.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == $"BlessingCard_{key}") : null;
                var icon = card ? card.GetComponentsInChildren<Image>(true).FirstOrDefault(img => img.name == $"BlessingIcon_{key}") : null;
                var title = card ? card.GetComponentsInChildren<Text>(true).FirstOrDefault(tx => tx.name == $"BlessingTitle_{key}") : null;
                var desc = card ? card.GetComponentsInChildren<Text>(true).FirstOrDefault(tx => tx.name == $"BlessingDesc_{key}") : null;
                var btn = card ? card.GetComponent<Button>() : null;

                bool okCard = card != null && btn != null
                    && icon != null && icon.sprite != null && icon.color.a > 0.5f
                    && title != null && !string.IsNullOrWhiteSpace(title.text) && title.color.a > 0.8f
                    && desc != null && !string.IsNullOrWhiteSpace(desc.text) && desc.color.a > 0.8f;
                if (okCard) cardsOk++;
                Check(okCard, $"Card UI '{key}': botão={(btn != null)}, ícone={(icon?.sprite != null)}, título='{title?.text}', descLen={desc?.text?.Length ?? 0}");
            }
            Check(cardsOk == sample.Length, $"Todos os {sample.Length} cards renderizados com ícone, título e descrição legíveis");

            // Clicking a blessing closes overlay and applies the boon
            float hpBefore = maxHealth;
            Bless(4); // Pele de Pedra (+25 vida máxima)
            Check(mode == 1 && blessings.Contains("pedra") && maxHealth >= hpBefore + 24.5f,
                $"Selecionar 'Pele de Pedra' fecha o popup (mode={mode}) e aplica +25 vida máxima ({hpBefore:0} -> {maxHealth:0})");
        }
    }
}
