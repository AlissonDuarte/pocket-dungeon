using UnityEngine;

namespace PocketDungeon
{
    // Respiro antes da tela de aprimoramento: o inimigo termina de cair, o herói "upa" e só então a escolha abre.
    public sealed partial class PocketGame
    {
        bool rewardPending, rewardShown;
        float rewardAge, rewardFall;
        RectTransform rewardBanner;

        const float RewardShow = 1.8f; // tempo do efeito de evolução antes da escolha

        void QueueReward(int area)
        {
            // Chefes menores demoram mais para tombar que os inimigos comuns.
            rewardFall = book.areas[area].type == "mini" ? 2.4f : 1.3f;
            rewardAge = 0; rewardPending = true; rewardShown = false;
        }

        void TickReward(float dt)
        {
            if (!rewardPending || mode != 1) return;
            rewardAge += dt;
            if (rewardAge < rewardFall) return;
            if (!rewardShown) { rewardShown = true; ShowRewardFx(); }
            float t = rewardAge - rewardFall;
            if (rewardBanner)
                rewardBanner.localScale = Vector3.one * (1f + .6f * Mathf.Pow(1f - Mathf.Clamp01(t / .25f), 2));
            if (t < RewardShow) return;
            rewardPending = false;
            if (rewardBanner) Destroy(rewardBanner.gameObject);
            mode = 3; DrawBlessings(pendingChoices);
        }

        void ShowRewardFx()
        {
            Color gold = new Color(1f, .78f, .28f), light = new Color(1f, .95f, .72f);
            Vector3 p = hero.position;
            SpawnEnergyPillar(p, gold, light, 1.1f, 5.5f, 1.5f);
            FadeQuad(p + Vector3.up * .09f, RuneTexture(), gold * 1.9f, 4.2f, RewardShow, .9f);
            SpellBurst(p, gold, 3.2f);
            VfxRadialSparks(p + Vector3.up, gold, light, 30);
            VfxHealBurst(p);
            shake = Mathf.Max(shake, .18f);
            Sfx("bless");

            var title = Label("VOCÊ EVOLUIU!", ui, 0, 0, 800, 90, 54, light, true, true);
            rewardBanner = title.rectTransform;
            rewardBanner.anchorMin = rewardBanner.anchorMax = rewardBanner.pivot = new Vector2(.5f, .5f);
            rewardBanner.anchoredPosition = new Vector2(0, 170);
        }
    }
}
