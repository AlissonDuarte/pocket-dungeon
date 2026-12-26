using System;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        void TestSustain(Action<bool, string> check)
        {
            journal = new Journal();
            OpenBook(0);

            // 1) Chances (Monte Carlo, fixed seed).
            var rng = new System.Random(20261226);
            (float heal, float shield) Rates(float ratio)
            {
                const int n = 200000; int h = 0, s = 0;
                for (int i = 0; i < n; i++) { int k = RollSustain(ratio, (float)rng.NextDouble()); if (k == 1) h++; else if (k == 2) s++; }
                return (h / (float)n, s / (float)n);
            }
            var mid = Rates(.6f); var low = Rates(.2f); var full = Rates(1f);
            check(Mathf.Abs(mid.heal - .12f) < .004f && Mathf.Abs(mid.shield - .06f) < .003f, $"Chance normal: cura {mid.heal:P1} (12%), escudo {mid.shield:P1} (6%)");
            check(Mathf.Abs(low.heal - .24f) < .005f && Mathf.Abs(low.shield - .12f) < .004f, $"Piedade abaixo de 35%: cura {low.heal:P1} (24%), escudo {low.shield:P1} (12%)");
            check(full.heal == 0 && Mathf.Abs(full.shield - .18f) < .004f, $"Vida cheia: cura {full.heal:P1} (0%), escudo {full.shield:P1} (18%)");
            check(RollSustain(.349f, .2f) == 1 && RollSustain(.35f, .2f) == 0, "Linha da piedade em 35%");

            // 2) Drop rules on a real foe.
            var spot = hero.position;
            var common = atlas.enemies.First(e => !e.elite).id;
            health = MaxNow * .5f; time = 100; lastOrbTime = -99;
            Spawn(common, spot + Vector3.forward * 3); var foe = foes.Last();
            SustainDrop(foe, foe.body.position, .05f);
            check(orbs.Count == 1 && !orbs[0].shield, "Rolagem baixa solta orbe de cura");
            SustainDrop(foe, foe.body.position, 0f);
            check(orbs.Count == 1, "Limite de 1 orbe a cada 4 s");
            time += 3.9f; SustainDrop(foe, foe.body.position, 0f);
            check(orbs.Count == 1, "Ainda bloqueado aos 3,9 s");
            time += .2f; SustainDrop(foe, foe.body.position, .13f);
            check(orbs.Count == 2 && orbs[1].shield, "Depois de 4 s volta a cair (escudo)");
            time += 5; health = MaxNow; SustainDrop(foe, foe.body.position, .05f);
            check(orbs.Count == 3 && orbs[2].shield, "Vida cheia: a cura vira escudo");
            ResetSustain();

            // Elite and boss: guaranteed, even inside the 4 s gap.
            health = MaxNow * .5f; time += 10; lastOrbTime = time;
            Spawn("*" + common, spot + Vector3.forward * 3); var elite = foes.Last();
            Damage(elite, elite.hp + 1);
            check(elite.elite && orbs.Count == 1, $"Elite sempre solta 1 orbe ({orbs.Count})");
            ResetSustain(); lastOrbTime = time;
            Spawn(book.boss, spot + Vector3.forward * 3, true); var boss = foes.Last();
            if (boss.boss) Damage(boss, boss.hp + 1);
            check(boss.boss && orbs.Count == 2, $"Chefe solta 2 orbes ({orbs.Count})");
            ResetSustain();

            // 3) Magnet at 1.5 m and despawn at 10 s.
            health = MaxNow * .5f;
            DropOrb(hero.position + Vector3.right * 3f, false);
            var far = orbs[0].ground;
            for (int i = 0; i < 30; i++) UpdateSustain(.02f);
            check(orbs.Count == 1 && Distance(orbs[0].ground, far) < .01f && Mathf.Approximately(health, MaxNow * .5f), "Orbe a 3 m não é puxado");
            orbs[0].ground = hero.position + Vector3.right * 1.45f;
            orbs[0].ground.y = board.Height(orbs[0].ground.x, orbs[0].ground.z);
            float before = health;
            for (int i = 0; i < 60 && orbs.Count > 0; i++) UpdateSustain(.02f);
            check(orbs.Count == 0 && Mathf.Abs(health - before - MaxNow * .12f) < .01f, $"Puxado a 1,5 m e cura 12% da vida máxima (+{health - before:0.0} de {MaxNow:0})");

            DropOrb(hero.position + Vector3.right * 6f, true);
            bool blinked = false;
            for (int i = 0; i < 495; i++) { UpdateSustain(.02f); if (orbs.Count > 0 && !orbs[0].visual.gameObject.activeSelf) blinked = true; }
            check(orbs.Count == 1, "Orbe ainda existe aos 9,9 s");
            check(blinked, "Orbe pisca antes de sumir");
            for (int i = 0; i < 10; i++) UpdateSustain(.02f);
            check(orbs.Count == 0, "Orbe some aos 10 s");

            // 4) Shield: 15% each, capped at 30%, absorbs damage, lasts 20 s.
            orbShield = 0;
            void Grab() { DropOrb(hero.position, true); for (int i = 0; i < 10 && orbs.Count > 0; i++) UpdateSustain(.02f); }
            Grab();
            check(Mathf.Abs(orbShield - MaxNow * .15f) < .01f, $"Escudo de 15% ({orbShield:0.0})");
            Grab(); Grab();
            check(Mathf.Abs(orbShield - MaxNow * .30f) < .01f, $"Escudo somado não passa de 30% ({orbShield:0.0} de {MaxNow * .3f:0.0})");
            health = MaxNow * .8f; invincible = 0; action = 0; barrier = 0;
            float hp = health, shieldBefore = orbShield;
            Receive(MaxNow * .1f, hero.position + Vector3.forward);
            check(Mathf.Approximately(health, hp) && orbShield < shieldBefore, $"Escudo absorve o golpe (vida {hp:0}→{health:0}, escudo {shieldBefore:0}→{orbShield:0})");
            DrawPlayStatus();
            check(shieldBar && shieldBar.gameObject.activeSelf, "Barra azul aparece no HUD");
            orbShield = 0; orbShieldTime = 0; Grab();
            for (int i = 0; i < 995; i++) UpdateSustain(.02f);
            check(orbShield > 0, "Escudo dura até 19,9 s");
            for (int i = 0; i < 15; i++) UpdateSustain(.02f);
            DrawPlayStatus();
            check(orbShield == 0 && !shieldBar.gameObject.activeSelf, "Escudo acaba aos 20 s e a barra some");
            ResetSustain();
        }

        void TestSwampWater(Action<bool, string> check)
        {
            journal = new Journal();
            OpenBook(1);
            bool Water(Tile t) => t.c == "m" && !t.bridge && !constructionColliders.ContainsKey(t.Key);
            var pool = book.cells.Where(Water).OrderByDescending(t =>
                book.cells.Count(o => Water(o) && Mathf.Abs(o.x - t.x) <= 2 && Mathf.Abs(o.z - t.z) <= 2 && Mathf.Abs(board.Center(o).y - board.Center(t).y) < 1)).FirstOrDefault();
            check(pool != null, "Pântano tem água");
            if (pool == null) return;
            foreach (var f in foes) { f.hp = 0; if (f.body) Destroy(f.body.gameObject); }
            foes.Clear();
            hero.position = board.Center(pool);
            health = MaxNow * .2f; waterWarned = false; time = 50; lastOrbTime = -99;
            float clock = 0; int peak = 0;
            void Step(float seconds)
            {
                for (float s = 0; s < seconds - .001f; s += .05f)
                {
                    clock += .05f; time += .05f; UpdateSwampWater(.05f);
                    peak = Mathf.Max(peak, WaterAlive + rises.Count);
                }
            }

            Step(.95f);
            check(heroWet && rises.Count == 0 && WaterAlive == 0, "Carência de 1 s: nada surge antes");
            check(notice.StartsWith("A água atrai criaturas"), "Aviso na primeira vez na água");
            DrawPlayStatus();
            check(rippleEdges != null && rippleEdges[0].gameObject.activeSelf, "Borda de ondulação no HUD na água");
            Step(.1f);
            check(rises.Count == 1 && WaterAlive == 0, "Bolhas avisam antes do surgimento");
            Step(.6f);
            check(WaterAlive == 1, $"1 criatura surge 0,6 s depois das bolhas ({WaterAlive})");
            var first = foes.First(f => f.summoned);
            float d = Distance(first.body.position, hero.position);
            check(d >= 4f && d <= 8f, $"Surge na água a {d:0.0} m");
            Step(2f);
            check(WaterAlive == 2, $"Mais 1 a cada 2 s ({WaterAlive})");

            // Kill what is alive at low life with the orb timer clear: no orb, coin or experience.
            Step(8.95f - clock);
            int orbsBefore = orbs.Count, lootBefore = loot.Count, xpBefore = journal.xp + journal.level * 1000, kills = 0;
            foreach (var f in foes.Where(f => f.summoned && f.hp > 0).ToArray()) { lastOrbTime = -99; Damage(f, f.hp + 1); kills++; }
            check(kills >= 3 && orbs.Count == orbsBefore && loot.Count == lootBefore && journal.xp + journal.level * 1000 == xpBefore,
                $"Monstros da água não soltam orbe, moeda nem XP ({kills} abates)");
            Step(.1f);
            check(rises.Count == 2, $"Depois de 8 s seguidos surgem 2 por vez ({rises.Count})");
            Step(.6f);
            check(WaterAlive == 2, $"Os 2 surgem juntos ({WaterAlive})");
            Step(20f);
            check(peak <= WaterCap && WaterAlive == WaterCap, $"Teto de 4 vivos vindos da água (pico {peak}, vivos {WaterAlive})");
            float mean = foes.Where(f => f.summoned && f.hp > 0).Average(f => Distance(f.body.position, hero.position));

            // Leave the water while bubbles are pending.
            var one = foes.First(f => f.summoned && f.hp > 0); Damage(one, one.hp + 1);
            for (int i = 0; i < 50 && rises.Count == 0; i++) Step(.05f);
            check(rises.Count > 0, "Há surgimento pendente antes de sair");
            var dry = book.cells.Where(t => (t.c != "m" || t.bridge) && t.c != "o" && string.IsNullOrEmpty(t.up) && !constructionColliders.ContainsKey(t.Key))
                .OrderBy(t => Distance(board.Center(t), hero.position)).First();
            hero.position = board.Center(dry);
            int summonedBefore = waterSummoned;
            Step(.05f);
            check(!heroWet && rises.Count == 0, "Ao sair, as bolhas pendentes somem na hora");
            DrawPlayStatus();
            check(!rippleEdges[0].gameObject.activeSelf, "Borda de ondulação some fora da água");
            Step(3f);
            check(waterSummoned == summonedBefore, "Nenhum surgimento novo fora da água");

            // Those alive back off and vanish after 6 s out of combat; one in combat stays.
            var alive = foes.Where(f => f.summoned && f.hp > 0).ToArray();
            int index = 0;
            foreach (var f in alive)
            {
                f.windup = 0; f.hurtAt = -99; f.retreat = 0;
                float angle = index++ * 2.1f;
                f.body.position = hero.position + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (f == alive[0] ? 1.5f : 4.5f);
            }
            Step(5.9f);
            check(alive.Skip(1).All(f => f.hp > 0 && f.fleeing), "Fora de combate, recuam (ainda vivos aos 5,9 s)");
            Step(.3f);
            check(alive.Skip(1).All(f => f.hp <= 0), "Somem depois de 6 s fora de combate");
            check(alive[0].hp > 0 && !alive[0].fleeing, "Quem está em combate não some");
            check(!foes.Any(x => x.hp > 0 && !x.summoned), "Criaturas da água não seguram o fim da onda");
            check(true, $"Info: distância média dos surgimentos {mean:0.0} m; total chamados {waterSummoned}");
            ResetSustain();
        }
    }
}
