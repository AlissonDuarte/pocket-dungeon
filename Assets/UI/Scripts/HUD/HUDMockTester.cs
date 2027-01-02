using UnityEngine;
using UnityEngine.InputSystem;


namespace PocketDungeon.Hud
{
    // Cena HUD_Sandbox: simula o jogo para testar o HUD sem rodar uma masmorra.
    // Teclas: 1-4 habilidades · J ataque · Espaço esquiva · D dano · C crítico · G ouro · X experiência · H poção · P mana · O objetivo
    public sealed class HUDMockTester : MonoBehaviour
    {
        public HudRoot hud;
        public Sprite[] skillArt; public string[] skillNames = { "Investida", "Trovoada", "Pancada", "Golpe Amplo" };
        public Sprite[] buffArt; public Sprite dodgeArt, swapArt, swordArt;
        public float[] skillTotals = { 5, 8, 6, 4 };
        readonly float[] left = new float[HudEvents.ActionSlots];
        int health = 312, mana = 110, gold = 142, crystals = 15, level = 15, xp = 740, lifePotions = 3, manaPotions = 2, step = 1;
        int charge = 40; bool attacking;
        const int MaxHealth = 380, MaxMana = 120;

        void Start()
        {
            HudEvents.Pressed += Press; HudEvents.Steered += Steer;
            for (int i = 0; i < 4; i++) HudEvents.Skills[i].Publish(new HudSkill(skillArt[i], Color.white, skillNames[i], true, true));
            HudEvents.Skills[(int)HudAction.Attack].Publish(new HudSkill(swordArt, Color.white, ""));
            HudEvents.Skills[(int)HudAction.Dodge].Publish(new HudSkill(dodgeArt, Color.white, "", true, true));
            HudEvents.Skills[(int)HudAction.Swap].Publish(new HudSkill(swapArt, Color.white, "", true, true));
            HudEvents.Skills[(int)HudAction.Interact].Publish(new HudSkill(null, Color.white, "", false));
            int[] stacks = { 3, 1, 2, 3 };
            for (int i = 0; i < buffArt.Length && i < HudEvents.BuffSlots; i++) HudEvents.Buffs[i].Publish(new HudBuff(buffArt[i], Color.white, stacks[i], true));
            left[0] = 2f;
            hud.map.SetMap(SampleMap());
            hud.map.BeginPins(); hud.map.Pin(new Vector2(.67f, .66f), false); hud.map.Pin(new Vector2(.34f, .34f), false); hud.map.Pin(new Vector2(.67f, .34f), true); hud.map.EndPins();
            hud.map.Center(new Vector2(.5f, .5f));
            Push();
        }
        void OnDestroy() { HudEvents.Pressed -= Press; HudEvents.Steered -= Steer; }

        void Steer(Vector2 tilt) { }

        public void Press(HudAction action, bool down)
        {
            if (action == HudAction.Attack) { attacking = down; if (down) Pop(HudPopupKind.Damage, Random.Range(24, 60), Color.white); return; }
            if (!down) return;
            int i = (int)action;
            if (i < 4) { if (left[i] <= 0) { left[i] = skillTotals[i]; mana = Mathf.Max(0, mana - 12); Critical(); } }
            else if (action == HudAction.Dodge) { if (left[i] <= 0) left[i] = 1.1f; }
            else if (action == HudAction.PotionLife && lifePotions > 0 && left[i] <= 0) { lifePotions--; left[i] = 6; health = Mathf.Min(MaxHealth, health + 130); Pop(HudPopupKind.Heal, 130, new Color(.5f, 1f, .55f)); }
            else if (action == HudAction.PotionMana && manaPotions > 0 && left[i] <= 0) { manaPotions--; left[i] = 6; mana = Mathf.Min(MaxMana, mana + 60); }
            else if (action == HudAction.Special && charge >= 100) { charge = 0; Critical(); }
            Push();
        }

        public void Damage() { health = Mathf.Max(1, health - 34); Pop(HudPopupKind.HeroDamage, 34, Color.white, new Vector3(0, -60)); Push(); }
        public void Critical() { Pop(HudPopupKind.Critical, 142, Color.white, new Vector3(Random.Range(-160, 160), 60)); charge = Mathf.Min(100, charge + 20); Push(); }
        public void Gold() { gold += 25; Pop(HudPopupKind.Gold, 25, Color.white, new Vector3(60, -20)); Push(); }
        public void Experience() { xp += 130; if (xp >= 1000) { xp -= 1000; level++; } Push(); }
        public void Refill() { lifePotions = 3; manaPotions = 2; health = MaxHealth; mana = MaxMana; Push(); }
        public void NextStep() { step = (step + 1) % 4; Push(); }

        static void Pop(HudPopupKind kind, int amount, Color color, Vector3 at = default) => HudEvents.RaisePopup(new HudPopup(kind, amount, at, color));

        void Push()
        {
            HudEvents.Health.Publish(new HudGauge(health, MaxHealth)); HudEvents.Mana.Publish(new HudGauge(mana, MaxMana));
            HudEvents.Charge.Publish(new HudGauge(charge, 100)); HudEvents.Level.Publish(level); HudEvents.Experience.Publish(new HudGauge(xp, 1000));
            HudEvents.Gold.Publish(gold); HudEvents.Crystals.Publish(crystals);
            HudEvents.Place.Publish(new HudPlace("Cripta do Aprendiz", 4, 8));
            HudEvents.Objective.Publish(new HudObjective("Selo Rompido", "Destrua os Núcleos", step, 3));
            HudEvents.Stock[(int)HudAction.PotionLife].Publish(lifePotions); HudEvents.Stock[(int)HudAction.PotionMana].Publish(manaPotions); HudEvents.Stock[(int)HudAction.Scroll].Publish(1);
        }

        void Update()
        {
            for (int i = 0; i < left.Length; i++)
            {
                left[i] = Mathf.Max(0, left[i] - Time.deltaTime);
                float total = i < 4 ? skillTotals[i] : i == (int)HudAction.Dodge ? 1.1f : 6f;
                HudEvents.Cooldowns[i].Publish(new HudCooldown(left[i], total, i == (int)HudAction.Attack && attacking));
            }
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) Press(HudAction.Skill1, true);
            if (kb.digit2Key.wasPressedThisFrame) Press(HudAction.Skill2, true);
            if (kb.digit3Key.wasPressedThisFrame) Press(HudAction.Skill3, true);
            if (kb.digit4Key.wasPressedThisFrame) Press(HudAction.Skill4, true);
            if (kb.jKey.wasPressedThisFrame) Press(HudAction.Attack, true);
            if (kb.jKey.wasReleasedThisFrame) Press(HudAction.Attack, false);
            if (kb.spaceKey.wasPressedThisFrame) Press(HudAction.Dodge, true);
            if (kb.hKey.wasPressedThisFrame) Press(HudAction.PotionLife, true);
            if (kb.pKey.wasPressedThisFrame) Press(HudAction.PotionMana, true);
            if (kb.dKey.wasPressedThisFrame) Damage();
            if (kb.cKey.wasPressedThisFrame) Critical();
            if (kb.gKey.wasPressedThisFrame) Gold();
            if (kb.xKey.wasPressedThisFrame) Experience();
            if (kb.oKey.wasPressedThisFrame) NextStep();
        }

        static Texture2D SampleMap()
        {
            const int n = 128; var px = new Color32[n * n];
            void Room(float cx, float cy, float half)
            {
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Max(Mathf.Abs(x / (float)n - cx), Mathf.Abs(y / (float)n - cy));
                    if (d < half) px[y * n + x] = d > half - .018f ? new Color32(92, 64, 36, 255) : new Color32(232, 212, 168, 255);
                }
            }
            Room(.5f, .5f, .1f); Room(.67f, .66f, .09f); Room(.34f, .34f, .09f); Room(.67f, .34f, .09f);
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; t.SetPixels32(px); t.Apply(); return t;
        }
    }
}
