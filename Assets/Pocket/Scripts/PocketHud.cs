using System;
using System.Collections.Generic;
using PocketDungeon.Hud;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Ponte entre a partida e o HUD (Assets/UI). O jogo publica estados em HudEvents e recebe os toques de volta.
    public sealed partial class PocketGame
    {
        HudRoot hud;
        Canvas[] hudLayers = Array.Empty<Canvas>();
        bool hudSolo; // gravação vertical: só os números de combate
        readonly SkillButton[] hudSkills = new SkillButton[SpellSlotCount];

        void CreateHud()
        {
            if (hud) return;
            hud = Instantiate(Resources.Load<GameObject>("HUD_Root"), transform).GetComponent<HudRoot>();
            hud.name = "HUD_Root";
            hud.floating.view = view;
            hudLayers = hud.GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < SpellSlotCount; i++) hudSkills[i] = Array.Find(hud.combat.skills, s => (int)s.action == i);
            HudEvents.Pressed += HudPressed; HudEvents.Steered += HudSteered;
            Canvas.preWillRenderCanvases += FollowHud;
            hud.Show(false);
        }

        void OnDestroy()
        {
            Canvas.preWillRenderCanvases -= FollowHud;
            HudEvents.Pressed -= HudPressed; HudEvents.Steered -= HudSteered;
        }

        // O HUD usa a mesma câmera, ordem e visibilidade do canvas do jogo.
        void FollowHud()
        {
            if (!hud || !canvas || hudSolo || !hud.gameObject.activeInHierarchy) return;
            hud.Follow(canvas);
            bool on = canvas.isActiveAndEnabled;
            foreach (var layer in hudLayers) if (layer && layer.enabled != on) layer.enabled = on;
        }

        void HideHud()
        {
            if (!hud) return;
            hud.map.SetMap(null);
            foreach (Transform child in hud.extras) { child.gameObject.SetActive(false); Destroy(child.gameObject); }
            hud.Show(false);
        }

        void HudNumbersOnly()
        {
            hudSolo = true;
            hud.staticCanvas.gameObject.SetActive(false); hud.extras.gameObject.SetActive(false);
            foreach (var module in hud.GetComponentsInChildren<HudModule>(true)) module.gameObject.SetActive(false);
            hud.canvas.renderMode = RenderMode.ScreenSpaceCamera; hud.canvas.worldCamera = view; hud.canvas.planeDistance = 1;
            hud.scaler.enabled = false; hud.canvas.scaleFactor = 1.15f;
        }

        // ---------- Toques ----------
        bool touchSwap, touchLifePotion, touchManaPotion;

        void HudSteered(Vector2 tilt) => touchMove = tilt;
        void HudPressed(HudAction action, bool down)
        {
            if (action == HudAction.Attack) { touchAttack = down && mode == 1; return; }
            if (!down || mode != 1) return;
            switch (action)
            {
                case HudAction.Skill1: case HudAction.Skill2: case HudAction.Skill3: case HudAction.Skill4: touchSpell[(int)action] = true; break;
                case HudAction.Dodge: touchDodge = true; break;
                case HudAction.Interact: touchUse = true; break;
                case HudAction.Special: touchSpecial = true; if (special < 100) Say("O especial carrega com os golpes."); break;
                case HudAction.Swap: touchSwap = true; break;
                case HudAction.PotionLife: touchLifePotion = true; break;
                case HudAction.PotionMana: touchManaPotion = true; break;
                case HudAction.Objective: StopTouches(); OpenQuestPanel(); break;
                case HudAction.Scroll: StopTouches(); mode = 5; ConfirmRecall(); break;
                case HudAction.Bag: StopTouches(); mode = 5; DrawBag(); break;
            }
        }

        // ---------- Poções, pergaminho, mochila e troca de arma ----------
        const float PotionRest = 8f, SwapRest = .5f;
        int lifePotions = 3, manaPotions = 2;
        float lifePotionRest, manaPotionRest, swapRest;

        void ResetConsumables()
        {
            lifePotions = 3; manaPotions = 2; lifePotionRest = manaPotionRest = swapRest = 0;
            touchSwap = touchLifePotion = touchManaPotion = false;
        }

        void TickConsumables(float dt, UnityEngine.InputSystem.Keyboard kb)
        {
            lifePotionRest = Mathf.Max(0, lifePotionRest - dt); manaPotionRest = Mathf.Max(0, manaPotionRest - dt); swapRest = Mathf.Max(0, swapRest - dt);
            bool life = touchLifePotion || (kb != null && kb.digit5Key.wasPressedThisFrame);
            bool blue = touchManaPotion || (kb != null && kb.digit6Key.wasPressedThisFrame);
            bool swap = touchSwap || (kb != null && kb.tabKey.wasPressedThisFrame);
            touchSwap = touchLifePotion = touchManaPotion = false;
            if (toadTime > 0 || IsHeroIncapacitated) return;
            if (life) DrinkLife();
            if (blue) DrinkMana();
            if (swap) SwapArm();
        }

        void DrinkLife()
        {
            if (lifePotionRest > 0) return;
            if (lifePotions <= 0) { Say("Sem poções de vida."); return; }
            if (health >= MaxNow - .5f) { Say("Sua vida já está cheia."); return; }
            lifePotions--; lifePotionRest = PotionRest;
            float before = health; TreeHeal(.35f);
            HudEvents.RaisePopup(new HudPopup(HudPopupKind.Heal, Mathf.CeilToInt(health - before), hero.position + Vector3.up * 2.2f, HealInk));
        }

        void DrinkMana()
        {
            if (manaPotionRest > 0) return;
            if (!UsesMana) { Say("Suas habilidades não gastam mana."); return; }
            if (manaPotions <= 0) { Say("Sem poções de mana."); return; }
            if (mana >= MaxMana - .5f) { Say("Sua mana já está cheia."); return; }
            manaPotions--; manaPotionRest = PotionRest;
            GainMana(MaxMana * .5f); Sfx("hero_heal", .7f, 1.12f, 1.2f);
        }

        // Passa pelas armas que o jogador já tem; a espada inicial também entra na volta.
        void SwapArm()
        {
            if (swapRest > 0 || action != 0) return;
            var owned = new List<string> { "" };
            foreach (var w in Wares) if (w.kind < ShieldTab && OwnsWare(w)) owned.Add(w.id);
            if (owned.Count < 2) { Say("Você só tem esta arma. A forja tem outras."); return; }
            string next = owned[(Mathf.Max(0, owned.IndexOf(runArm ?? "")) + 1) % owned.Count];
            float before = EffMaxHealth();
            journal.arm = runArm = next; journal.Write();
            RefreshHeroWeapons();
            maxHealth = Mathf.Max(1, maxHealth + EffMaxHealth() - before); health = Mathf.Min(health, maxHealth);
            swapRest = SwapRest; Sfx("ui_button", .7f);
            Say(ArmName, 1.6f);
        }
        string ArmName => FindWare(runArm)?.name ?? "Arma inicial";

        void ResumePlay() { mode = 1; BuildPlayUI(); }

        void ConfirmRecall()
        {
            ClearUI();
            var body = Panel(520, 300);
            Label("Pergaminho de retorno", body, 24, 20, 472, 50, 30, parchment, true, true);
            Label(journal.saveRunOff ? "Voltar à Biblioteca agora encerra a partida." : "Voltar à Biblioteca? A partida fica salva.", body, 30, 78, 460, 60, 20, golden, false, true);
            Primary("Voltar à Biblioteca", body, 60, 146, 400, 62, () => { SaveRun(); OpenHub(); }, size: 22);
            Secondary("Continuar", body, 60, 218, 400, 58, ResumePlay, 20);
        }

        void DrawBag()
        {
            ClearUI();
            var body = Panel(760, 500);
            Label("Mochila", body, 24, 18, 712, 50, 32, parchment, true, true);
            void Row(float y, Sprite icon, Color tint, string title, string text)
            {
                Fill(body, 30, y, 700, 66, new Color(1, 1, 1, .05f), 0, 1, Card);
                var art = Fill(body, 42, y + 9, 48, 48, tint, 0, 1, icon); art.preserveAspect = true;
                Label(title, body, 108, y + 8, 300, 50, 21, parchment, true);
                Fit(Label(text, body, 400, y + 8, 318, 50, 19, golden), 13);
            }
            Row(82, AttackArt, Color.white, ArmName, "Arma em uso");
            Row(156, ShieldIcon, new Color(.62f, .76f, .95f), RunShield?.name ?? "Sem escudo", AllowsShield(runArm) ? "Escudo" : "Arma de duas mãos");
            Row(230, hud.consumables.slots[0].icon.sprite, Color.white, "Poções", $"Vida x{lifePotions}   ·   Mana x{manaPotions}");
            var passives = ActivePassives();
            Row(304, SparkIcon, golden, "Passivas", passives.Count > 0 ? string.Join(" · ", passives) : "Nenhuma ativa");
            Secondary("Trocar arma", body, 30, 398, 220, 66, () => { swapRest = 0; SwapArm(); DrawBag(); }, 20);
            Secondary("Diário", body, 270, 398, 200, 66, () => { mode = 1; OpenQuestPanel(); }, 20);
            Primary("Voltar ao livro", body, 490, 398, 240, 66, ResumePlay, size: 21);
        }

        // ---------- Botões extras e barras de chefe ----------
        static readonly Color HudDark = new(.09f, .08f, .11f, .94f);

        Image HudRound(string name, float y, Sprite frame, Action press)
        {
            var face = Fill(hud.extras, -378, y, 96, 96, HudDark, 1, 1, hud.disc);
            face.name = name; face.raycastTarget = true;
            var rim = Fill(face.transform, 0, 0, 96, 96, Color.white, 0, 1, frame); rim.type = Image.Type.Simple; rim.raycastTarget = false;
            var button = face.gameObject.AddComponent<Button>(); button.targetGraphic = face;
            button.onClick.AddListener(() => press());
            face.rectTransform.pivot = new Vector2(.5f, .5f); face.rectTransform.anchoredPosition = new Vector2(-330, -y - 48);
            face.gameObject.AddComponent<PressFeedback>();
            return face;
        }

        void BuildHudExtras()
        {
            var pause = HudRound("Pausa", 16, hud.stoneFrame, () => { if (mode == 1) { StopTouches(); mode = 5; DrawPause(); } });
            pauseRect = pause.rectTransform;
            Fill(pause.transform, 34, 31, 10, 34, parchment, 0, 1, Card).raycastTarget = false;
            Fill(pause.transform, 52, 31, 10, 34, parchment, 0, 1, Card).raycastTarget = false;

            var cam = HudRound("CameraChefe", 116, hud.bronzeFrame, () => { if (mode == 1) ToggleBossCam(); });
            bossCamBtnRect = cam.rectTransform;
            bossCamBtnLabel = Label("CÂM", cam.transform, 0, 0, 96, 94, 19, golden, true, true);
            cam.gameObject.SetActive(false);

            bossPanel = BossPlate(112, new Color(.79f, .635f, .29f), new Color(.847f, .643f, .275f), out bossName, out bossFill);
            bossPanel2 = BossPlate(212, new Color(.608f, .349f, .816f), new Color(.706f, .424f, .91f), out bossName2, out bossFill2);
        }

        RectTransform BossPlate(float y, Color rim, Color medal, out Text name, out Image fill)
        {
            var frame = Fill(hud.extras, -312, y, 540, 74, rim, .5f, 1, Card);
            frame.gameObject.AddComponent<PocketGradient>().bottom = .55f;
            var panel = frame.rectTransform; panel.localScale = Vector3.one * 1.2f;
            var inner = Fill(panel, 3, 3, 534, 68, new Color(.09f, .065f, .12f, .97f), 0, 1, Card);
            Decorate(inner);
            name = Fit(Titled(Label("", panel, 50, 6, 480, 32, 22, parchment, true, true)), 14);
            var rail = Fill(panel, 52, 42, 474, 22, new Color(.54f, .416f, .188f), 0, 1, Pill).rectTransform;
            Fill(rail, 2, 2, 470, 18, new Color(.05f, .03f, .07f, 1f), 0, 1, Pill);
            fill = Fill(rail, 4, 4, BossWidth, 14, BossInk, 0, 1, Pill);
            fill.gameObject.AddComponent<PocketGradient>().top = 1.4f;
            Medal(panel, -30, 5, 64, medal, StoreIcon("boss_skull") ?? GemIcon);
            foreach (var g in panel.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
            panel.gameObject.SetActive(false);
            return panel;
        }

        const float BossWidth = 466;
        static readonly Color BossInk = new(.608f, .349f, .816f), MiniBossInk = new(.851f, .42f, .153f);
        RectTransform bossPanel, bossPanel2, pauseRect; Text bossName, bossName2; Image bossFill, bossFill2;
        RectTransform bossCamBtnRect; Text bossCamBtnLabel;

        static void SetActive(Component c, bool on) { if (c && c.gameObject.activeSelf != on) c.gameObject.SetActive(on); }

        void DrawBosses()
        {
            Opponent boss = null, second = null, mini = null;
            foreach (var e in foes)
            {
                if (e.hp <= 0) continue;
                if (e.boss) { if (boss == null) boss = e; else second ??= e; }
                else if (mini == null && IsMiniBoss(e)) mini = e;
            }
            var first = boss ?? mini;
            SetActive(bossPanel, first != null); SetActive(bossPanel2, second != null);
            hud.header.BossOpen(first != null);
            Fill(first, bossName, bossFill); Fill(second, bossName2, bossFill2);
            void Fill(Opponent foe, Text name, Image bar)
            {
                if (foe == null || !bar) return;
                Stretch(bar.rectTransform, BossWidth * Mathf.Clamp01(foe.hp / foe.max));
                bar.color = foe.boss ? BossInk : MiniBossInk;
                name.text = string.IsNullOrWhiteSpace(foe.data.title) ? foe.data.id : foe.data.title;
            }
            bool cam = boss != null && fighting >= 0 && book != null && fighting < book.areas.Length && book.areas[fighting].type == "chefe";
            SetActive(bossCamBtnRect, cam);
            if (cam && bossCamBtnLabel) bossCamBtnLabel.text = BossTopCamera ? "CÂM\nCIMA" : "CÂM\nATRÁS";
            // O aviso desce quando há barras de chefe acima dele.
            var at = new Vector2(-360, second != null ? -262 : first != null ? -182 : -171);
            if (hint.rectTransform.anchoredPosition != at) hint.rectTransform.anchoredPosition = at;
        }

        // ---------- Estado da partida -> HUD ----------
        string hintPrompt, hintShown;
        float objectiveClock; string objectiveMission;

        void DrawPlayStatus()
        {
            if (mode != 1 || !hint || !hud) return;
            PublishVitals(); PublishBuffs(); DrawSustainUI(); DrawBosses(); RefreshAutoBotHudToggle();
            if (missionPrompt != hintPrompt) { hintPrompt = missionPrompt; hintShown = string.IsNullOrEmpty(missionPrompt) ? "" : "Interagir: " + missionPrompt; }
            hint.text = statusClock > 0 ? notice : hintShown;
            DrawMissionHelper(); DrawQuestMarks(); DrawTouchControls(); RefreshMinimap();
        }

        void PublishVitals()
        {
            HudEvents.Health.Publish(new HudGauge(Mathf.CeilToInt(Mathf.Max(0, health)), Mathf.CeilToInt(MaxNow), orbShield > .5f ? Mathf.CeilToInt(orbShield) : 0));
            HudEvents.Mana.Publish(new HudGauge(Mathf.FloorToInt(mana), Mathf.CeilToInt(MaxMana), manaFlash > .01f ? 1 : 0, UsesMana));
            HudEvents.Charge.Publish(new HudGauge(Mathf.FloorToInt(special), 100));
            HudEvents.Experience.Publish(new HudGauge(journal.xp, Mathf.Max(1, journal.level * 90), journal.level >= PocketTree.MaxLevel ? 1 : 0));
            HudEvents.Level.Publish(journal.level); HudEvents.Gold.Publish(journal.gold); HudEvents.Crystals.Publish(journal.earnedCrystals);
            HudEvents.Place.Publish(new HudPlace(book.areas[currentArea].name, currentArea + 1, book.areas.Length, fighting >= 0 && wave > 0 ? wave : 0));
            HudEvents.Stock[(int)HudAction.PotionLife].Publish(lifePotions); HudEvents.Stock[(int)HudAction.PotionMana].Publish(manaPotions);
            HudEvents.Stock[(int)HudAction.Scroll].Publish(1);
            HudEvents.Cooldowns[(int)HudAction.PotionLife].Publish(new HudCooldown(lifePotionRest, PotionRest));
            HudEvents.Cooldowns[(int)HudAction.PotionMana].Publish(new HudCooldown(manaPotionRest, PotionRest));
        }

        static readonly Dictionary<string, HudBuff> boonBadges = new();
        readonly Dictionary<string, HudBuff> boonPair = new();
        HudBuff BoonBadge(string key, int index)
        {
            bool twice = doubledBlessing == key;
            var store = twice ? boonPair : boonBadges;
            if (store.TryGetValue(key, out var ready) && ready.icon) return ready;
            int art = key switch { "brasa" => 0, "pedra" => 1, "furia" => 2, "vento" => 3, _ => -1 };
            return store[key] = new HudBuff(art >= 0 ? hud.buffArt[art] : BoonIcon(key), Ink(GetBoonInfo(index).accentHex), twice ? 2 : 0, art >= 0);
        }

        void PublishBuffs()
        {
            int used = 0;
            void Add(in HudBuff badge) { if (used < HudEvents.BuffSlots) HudEvents.Buffs[used++].Publish(badge); }
            if (poison > 0) Add(new HudBuff(DropIcon, new Color32(116, 196, 82, 255), 0));
            if (chill > 0) Add(new HudBuff(FrostBoonIcon, new Color32(112, 196, 240, 255), 0));
            if (barrier > .5f) Add(new HudBuff(hud.buffArt[1], Color.white, 0, true));
            if (steelWindow > 0) Add(new HudBuff(SwordIcon, new Color32(196, 206, 220, 255), steelStacks));
            if (radiant > 0) Add(new HudBuff(SparkIcon, new Color32(255, 214, 104, 255), 0));
            if (grimoireBuffTime > 0) Add(new HudBuff(GrimoireIcon, new Color32(176, 124, 240, 255), 0));
            for (int i = 0; i < Blessings.Length; i++) if (blessings.Contains(Blessings[i])) Add(BoonBadge(Blessings[i], i));
            while (used < HudEvents.BuffSlots) HudEvents.Buffs[used++].Publish(default);
        }
        static Sprite DropIcon => Drawn("gota", 96, DropShape);
        static readonly Func<Vector2, float> DropShape = p =>
            Mathf.Min((p - new Vector2(0, -.26f)).magnitude - .56f, Shape(p, 0, .92f, .50f, -.02f, -.50f, -.02f));

        void DrawMissionHelper()
        {
            var tracked = ActiveTrackedMission();
            objectiveClock -= Time.unscaledDeltaTime;
            if (!captureMode && tracked?.id == objectiveMission && objectiveClock > 0) return;
            objectiveClock = .25f; objectiveMission = tracked?.id;
            if (tracked == null) { HudEvents.Objective.Publish(new HudObjective("", "", 0, 0, false)); return; }
            var target = NextHint(RequestedMission());
            var lore = LoreFor(tracked);
            int goal = lore?.etapas != null ? lore.etapas.Length : 1;
            HudEvents.Objective.Publish(new HudObjective(target.prerequisite ?? tracked.title, target.line, CurrentStepIndex(tracked, lore), goal, true,
                Mathf.RoundToInt(Distance(hero.position, target.at))));
        }

        // ---------- Controles ----------
        TouchButton swapButton;

        void BuildTouchControls()
        {
            SyncRunSpellSlots();
            attackButton = Bind(hud.combat.attack); dodgeButton = Bind(hud.combat.dodge); useButton = Bind(hud.combat.interact); swapButton = Bind(hud.combat.swap);
            useButton.root = (RectTransform)hud.combat.interact.body.transform;
            for (int i = 0; i < SpellSlotCount; i++) spellButtons[i] = Bind(hudSkills[i]);
            stickBase = hud.movement.joystick.stick; minimap = hud.map.ring;
            static TouchButton Bind(SkillButton b) => new() { root = (RectTransform)b.transform, icon = b.icon };
        }

        static readonly string[] PaintedSkills = { "investida", "golpeamplo", "pancada", "trovoada" };
        

        void DrawTouchControls()
        {
            if (!hud) return;
            hud.movement.joystick.Mirror(captureMode ? touchMove : Vector2.ClampMagnitude(lastSteer, 1));
            var sword = Kind == ArmKind.Sword;
            Skill(HudAction.Attack, new HudSkill(sword ? hud.swordArt : AttackArt, Color.white, "", true, sword));
            Skill(HudAction.Dodge, new HudSkill(hud.dodgeArt, Color.white, "", true, true));
            Skill(HudAction.Swap, new HudSkill(hud.swapArt, Color.white, "", true, true));
            Skill(HudAction.Interact, new HudSkill(HandIcon, Color.white, "", !string.IsNullOrEmpty(missionPrompt)));
            Rest(HudAction.Attack, new HudCooldown(0, 1, attackHeld || action == 1, toadTime > 0));
            Rest(HudAction.Dodge, new HudCooldown(dodgeDelay, 1.1f, action == 3));
            Rest(HudAction.Swap, new HudCooldown(swapRest, SwapRest));
            Rest(HudAction.Interact, new HudCooldown(0, 1));
            for (int i = 0; i < SpellSlotCount; i++)
            {
                var entry = FindSpellEntry(runSpellSlots[i]);
                if (entry == null) { Skill((HudAction)i, default); continue; }
                int art = entry.art;
                Skill((HudAction)i, new HudSkill(art >= 0 ? hud.skillArt[art] : SpellIconSprite(entry), entry.ink, entry.shortName, true, art >= 0));
                float left = Mathf.Max(0, slotCd[i]);
                bool broke = left <= 0 && !HasManaFor(entry);
                Rest((HudAction)i, new HudCooldown(left, Mathf.Max(slotCdMax[i], .1f), false, broke || toadTime > 0, broke ? SpellManaCost(entry) : 0));
            }
            static void Skill(HudAction a, in HudSkill s) => HudEvents.Skills[(int)a].Publish(s);
            static void Rest(HudAction a, in HudCooldown c) => HudEvents.Cooldowns[(int)a].Publish(c);
        }

        // ---------- Minimapa ----------
        bool mapHasBoss; Vector2 mapBossUv;

        void DrawMapPins()
        {
            hud.map.Center(MapUv(hero.position));
            hud.map.BeginPins();
            if (mapHasBoss) hud.map.Pin(mapBossUv, true);
            foreach (var item in items) if (!item.used && item.kind == "baú") hud.map.Pin(MapUv(item.position), false);
            hud.map.EndPins();
        }

        void FindMapBoss()
        {
            mapHasBoss = false;
            for (int i = 0; i < book.areas.Length; i++)
                if (book.areas[i].type == "chefe" && !cleared.Contains(i)) { mapHasBoss = true; mapBossUv = MapUv(ZoneCenter(i)); break; }
        }

        // ---------- Números de combate ----------
        static readonly Color32 HealInk = new(140, 255, 138, 255), HeroHurtInk = new(255, 107, 94, 255), SpringInk = new(107, 240, 138, 255), ToxicInk = new(124, 255, 138, 255);
        static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        void PopNumber(Vector3 p, float amount, Color color, float size, string mark = "")
        {
            bool dodge = mark.Length > 1;
            if (!world || (amount < .5f && !dodge)) return;
            Color32 ink = color;
            var kind = dodge ? HudPopupKind.Dodge
                : Same(ink, HeroHurtInk) ? HudPopupKind.HeroDamage
                : Same(ink, HealInk) || Same(ink, SpringInk) ? HudPopupKind.Heal
                : Same(ink, OrbBlue) ? HudPopupKind.Shield
                : mark == "!" && !Same(ink, ToxicInk) ? HudPopupKind.Critical : HudPopupKind.Damage;
            HudEvents.RaisePopup(new HudPopup(kind, Mathf.CeilToInt(amount), p, ink));
        }

        void RefreshPopups() { if (hud) hud.floating.Tick(0); }

        void PopGain(int coins, int crystals)
        {
            if (!hero) return;
            var at = hero.position + Vector3.up * 2.4f;
            if (coins > 0) HudEvents.RaisePopup(new HudPopup(HudPopupKind.Gold, coins, at, Color.white));
            if (crystals > 0) HudEvents.RaisePopup(new HudPopup(HudPopupKind.Crystals, crystals, at, Color.white));
        }
    }
}
