using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    /// <summary>
    /// Dinâmicas e skills reutilizáveis do Livro 8 (Torre do Cartógrafo):
    /// - 8.0 Escriba Bestial (mini-chefe): veloz, desenha figuras geométricas no chão e invoca 3 cópias
    ///   simultâneas para fechar um polígono com o jogador dentro (Explosão de Mana).
    /// - 8.1 O Cartógrafo (chefe principal): golpe arcano que inverte controles, clone idêntico com
    ///   teleporte/sumiço e mesma vida (2 barras na tela) em 66% HP, e explosões arcanas com
    ///   puxão/empurrão sempre direcionado para o círculo que vai explodir em 33% HP.
    /// </summary>
    public sealed partial class PocketGame
    {
        // ---------- STATUS DO HERÓI: CONTROLES INVERTIDOS ----------
        float heroControlsInverted;
        float heroInvertVfxClock;

        // ---------- 8.0 ESCRIBA BESTIAL: FIGURAS GEOMÉTRICAS + 3 CÓPIAS ----------
        sealed class GeometricFigure
        {
            public Opponent owner;
            public readonly List<Opponent> copies = new();
            public Vector3[] vertices;
            public Vector3 center;
            public float progress;      // 0..1 ao longo dos lados
            public float duration;
            public float damage;
            public GameObject visualRoot;
            public readonly List<LineRenderer> lines = new();
            public readonly List<GameObject> nodes = new();
            public bool closed;
        }
        readonly List<GeometricFigure> activeFigures = new();
        readonly HashSet<Opponent> scribeCopySet = new();
        float scribeFigureCd;

        // ---------- 8.1 O CARTÓGRAFO: CLONE IDÊNTICO + EXPLOSÕES COM PUXÃO/EMPURRÃO ----------
        readonly HashSet<Opponent> cartographerClones = new();
        float cartographerCloneCd;
        float cartographerInvertCd;
        float cartographerPullBoomCd;

        Vector3 cartoForceTarget;
        float cartoForceTime;
        bool cartoForceIsPush;
        float cartoForceVfxClock;

        sealed class CartoArcaneCircle
        {
            public Vector3 pos;
            public float radius;
            public float remaining;
        }
        readonly List<CartoArcaneCircle> cartoArcaneCircles = new();

        void ResetCartographerReworkState()
        {
            heroControlsInverted = 0f;
            heroInvertVfxClock = 0f;

            foreach (var fig in activeFigures)
                if (fig.visualRoot) Destroy(fig.visualRoot);
            activeFigures.Clear();
            scribeCopySet.Clear();
            scribeFigureCd = 2.6f;

            cartographerClones.Clear();
            cartographerCloneCd = 0f;
            cartographerInvertCd = 3.2f;
            cartographerPullBoomCd = 2.5f;

            cartoForceTime = 0f;
            cartoForceVfxClock = 0f;
            cartoArcaneCircles.Clear();
        }

        bool IsCartographerClone(Opponent foe) => foe != null && cartographerClones.Contains(foe);
        bool IsScribeCopy(Opponent foe) => foe != null && scribeCopySet.Contains(foe);

        void OnCartographerEnemyDied(Opponent foe)
        {
            if (foe == null) return;

            if (scribeCopySet.Remove(foe))
            {
                // Se todas as cópias caírem, a figura fica mais lenta, dando recompensa por focar cópias
                return;
            }

            // Se o Escriba Bestial real morrer, dissolve todas as cópias e figuras ativas
            if (foe.data?.id == "escriba_bestial" && !IsScribeCopy(foe))
            {
                foreach (var c in scribeCopySet.ToArray())
                {
                    if (c != null && c.hp > 0)
                    {
                        c.hp = 0f;
                        if (c.body)
                        {
                            VfxSpecialBurst(c.body.position + Vector3.up * 0.6f, Ink("66E0FF"), Ink("9B59FF"), 1.6f);
                            Destroy(c.body.gameObject);
                        }
                    }
                }
                scribeCopySet.Clear();
                foreach (var fig in activeFigures)
                    if (fig.visualRoot) Destroy(fig.visualRoot);
                activeFigures.Clear();
            }

            // Se uma cópia do Cartógrafo morrer
            if (cartographerClones.Remove(foe))
            {
                Say("A cópia ilusória do Cartógrafo se desfez!", 2.0f);
                cartographerCloneCd = 13.5f;
                return;
            }

            // Se o Cartógrafo REAL morrer, desfaz qualquer cópia ativa para encerrar a luta
            if (foe.boss && foe.data?.id == "cartografo" && !IsCartographerClone(foe))
            {
                foreach (var cl in cartographerClones.ToArray())
                {
                    if (cl != null && cl.hp > 0)
                    {
                        cl.hp = 0f;
                        if (cl.body)
                        {
                            VfxSpecialBurst(cl.body.position + Vector3.up * 1.1f, Ink("B266FF"), Ink("44D8FF"), 2.4f);
                            Destroy(cl.body.gameObject);
                        }
                    }
                }
                cartographerClones.Clear();
                cartoForceTime = 0f;
                cartoArcaneCircles.Clear();
            }
        }

        void OnCartographerStrikeDetonated(Strike s, bool hitHero)
        {
            if (s == null || s.player) return;

            // 8.1 Golpe arcano do Cartógrafo: inverte os botões de controle!
            if (hitHero && s.powerKind == "cartographer_invert_bolt")
            {
                heroControlsInverted = Mathf.Max(heroControlsInverted, 4.5f);
                heroInvertVfxClock = 0f;
                Say("Controles invertidos pelo Cartógrafo! (Cima ↔ Baixo, Esq ↔ Dir)", 2.6f);
                VfxSpecialBurst(hero.position + Vector3.up * 1.1f, Ink("E86BFF"), Ink("5C2BFF"), 2.2f);
                shake = Mathf.Max(shake, 0.22f);
            }
        }

        bool TryCustomCartographerBossAttack(Opponent enemy, Vector3 p, Vector3 axis, float damage)
        {
            if (enemy == null || !enemy.boss || enemy.data?.id != "cartografo") return false;

            float haste = 1f + (enemy.phase - 1) * 0.12f;
            float hpRatio = enemy.max > 0f ? enemy.hp / enemy.max : 1f;
            bool isClone = IsCartographerClone(enemy);
            float dmgMult = isClone ? 0.72f : 1f;

            // Consome golpe pré-selecionado em StartBossWindup (mesmas probabilidades e limiares!)
            string chosen = ConsumePendingBossMove(enemy, p);
            if (!isClone && hpRatio <= 0.33f && cartographerPullBoomCd <= 0f)
                chosen = "arcane_pull_boom";

            if (chosen == "arcane_pull_boom" && !isClone && hpRatio <= 0.33f && cartographerPullBoomCd <= 0f)
            {
                TriggerCartographerPullExplosions(enemy, p, damage);
                return true;
            }
            if (chosen == "invert_bolt")
            {
                // Golpe arcano de inversão de controles (rápido e legível)
                FireCartographerInvertBolt(enemy, p, axis, damage * 0.85f * dmgMult, haste);
                return true;
            }
            if (chosen == "arcane_blast")
            {
                // Explosão arcana direcionada na posição prevista do herói + anel geométrico
                Vector3 target = hero ? hero.position : p + axis * 4.5f;
                Schedule(target, axis, 2.55f, 0f, 0.92f / haste, damage * 1.05f * dmgMult, false, false, StrikeStyle.Arcane);
                OnEnemyStrikeScheduled(strikes[^1], enemy, "cartographer_arcane_blast", true);
                if (enemy.phase >= 2)
                {
                    Vector3 side = Vector3.Cross(Vector3.up, axis).normalized;
                    Schedule(target + side * 3.1f, axis, 2.0f, 0f, 1.15f / haste, damage * 0.85f * dmgMult, false, false, StrikeStyle.Arcane);
                    Schedule(target - side * 3.1f, axis, 2.0f, 0f, 1.15f / haste, damage * 0.85f * dmgMult, false, false, StrikeStyle.Arcane);
                }
                NotifyBossMoveExecuted(enemy, "arcane_blast", 0.92f / haste);
                return true;
            }
            if (chosen == "compass_nova" || Distance(p, hero.position) < 4.4f)
            {
                // Pulso de compasso arcano perto do Cartógrafo
                Schedule(p, axis, 3.8f, 0f, 0.78f / haste, damage * dmgMult, false, false, StrikeStyle.Arcane);
                OnEnemyStrikeScheduled(strikes[^1], enemy, "cartographer_compass_nova", true);
                NotifyBossMoveExecuted(enemy, "compass_nova", 0.78f / haste);
                return true;
            }
            // Dobra geométrica de página (assinatura visual do Cartógrafo)
            var room = book.cells.Where(x => x.area == fighting && x.c != "o").ToArray();
            if (room.Length > 0)
            {
                int middle = room.Min(t => t.x) + room.Max(t => t.x);
                bool first = (hero ? hero.position.x : p.x) * 2f > middle * Board.Cell;
                foreach (var t in room)
                {
                    var q = board.Center(t) - Vector3.forward * 1.92f;
                    Schedule(q, Vector3.forward, 1.92f, 3.84f, (t.x * 2 > middle) == first ? 1.45f : 2.65f, damage * 0.9f * dmgMult, false, true, StrikeStyle.Arcane);
                }
                NotifyBossMoveExecuted(enemy, "half", 1.45f);
                Say("O Cartógrafo dobra o mapa!", 1.8f);
                return true;
            }
            return false;
        }

        void FireCartographerInvertBolt(Opponent caster, Vector3 p, Vector3 axis, float dmg, float haste)
        {
            Schedule(p, axis, 1.15f, 12.5f, 0.56f / haste, dmg, false, true, StrikeStyle.Arcane);
            OnEnemyStrikeScheduled(strikes[^1], caster, "cartographer_invert_bolt", true);
            NotifyBossMoveExecuted(caster, "invert_bolt", 0.56f / haste);
            if (caster.model) FlashModel(caster.model, new Color(2.4f, 0.6f, 3.2f), 0.35f);
            Sfx("hero_spell_cast", 0.85f, 1.15f, 1.25f);
        }

        void UpdateCartographerRework(float dt)
        {
            // 1) Atualiza status de controles invertidos do herói
            if (heroControlsInverted > 0f)
            {
                heroControlsInverted = Mathf.Max(0f, heroControlsInverted - dt);
                heroInvertVfxClock -= dt;
                if (heroInvertVfxClock <= 0f && hero)
                {
                    heroInvertVfxClock = 0.24f;
                    VfxRadialSparks(hero.position + Vector3.up * 2.05f, Ink("E86BFF"), Ink("5C2BFF"), 6);
                }
            }

            // 2) Atualiza figuras geométricas do Escriba Bestial
            UpdateGeometricFigures(dt);

            // 3) Atualiza círculos arcanos + força direcionada (puxar/empurrar) do Cartógrafo
            UpdateCartographerPullExplosions(dt);

            if (scribeFigureCd > 0f) scribeFigureCd -= dt;
            if (cartographerCloneCd > 0f) cartographerCloneCd -= dt;
            if (cartographerInvertCd > 0f) cartographerInvertCd -= dt;
            if (cartographerPullBoomCd > 0f) cartographerPullBoomCd -= dt;

            // 4) Skills reutilizáveis do Escriba Bestial e do Cartógrafo
            foreach (var foe in foes.ToArray())
            {
                if (foe == null || foe.hp <= 0 || !foe.body) continue;
                string id = foe.data.id;
                Vector3 p = foe.body.position;
                Vector3 toHero = hero ? Flat(hero.position - p) : Vector3.forward;
                float dist = toHero.magnitude;
                Vector3 axis = dist > 0.01f ? toHero / dist : Vector3.forward;
                float baseDmg = foe.data.dmg * book.dmg * DamageScale * EnemyPassiveDamageMult(foe);

                // --- 8.0 ESCRIBA BESTIAL (mini-chefe real) ---
                if (id == "escriba_bestial" && !IsScribeCopy(foe) && IsMiniBoss(foe))
                {
                    if (scribeFigureCd <= 0f && activeFigures.Count == 0 && hero && fighting >= 0)
                    {
                        StartScribeGeometricEnclosure(foe, baseDmg);
                        scribeFigureCd = 9.5f;
                    }
                }

                // --- 8.1 O CARTÓGRAFO (chefe real) ---
                if (foe.boss && id == "cartografo" && !IsCartographerClone(foe))
                {
                    float hpRatio = foe.max > 0f ? foe.hp / foe.max : 1f;

                    // Golpe arcano de inversão de controles em cooldown próprio (além do ciclo de ataques)
                    if (cartographerInvertCd <= 0f && hero && dist <= 13f && foe.windup <= 0f)
                    {
                        cartographerInvertCd = 7.8f;
                        FireCartographerInvertBolt(foe, p, axis, baseDmg * 0.85f, 1f + (foe.phase - 1) * 0.12f);
                    }

                    // 66% HP (reutilizável): some e reaparece em outro lugar junto com cópia idêntica de mesma vida!
                    if (hpRatio <= 0.66f && cartographerClones.Count == 0 && cartographerCloneCd <= 0f && fighting >= 0)
                    {
                        TriggerCartographerCloneSwap(foe);
                    }

                    // 33% HP (reutilizável): explosões arcanas pela sala + puxar/empurrar sempre apontando para a explosão!
                    if (hpRatio <= 0.33f && cartographerPullBoomCd <= 0f && fighting >= 0)
                    {
                        TriggerCartographerPullExplosions(foe, p, baseDmg);
                    }
                }
            }
        }

        // ---------- 8.0 ESCRIBA BESTIAL: FIGURA GEOMÉTRICA + 3 CÓPIAS SIMULTÂNEAS ----------
        void StartScribeGeometricEnclosure(Opponent scribe, float baseDmg)
        {
            Vector3 center = hero ? hero.position : scribe.body.position;
            float radius = 4.2f;
            float baseAngle = UnityEngine.Random.Range(0f, 90f);

            // 4 vértices formando um losango/quadrado inclinado ao redor do jogador
            var verts = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                float ang = (baseAngle + i * 90f) * Mathf.Deg2Rad;
                Vector3 candidate = center + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * radius;
                verts[i] = ClampToWalkableRoom(candidate, center);
            }

            // Posiciona o Escriba real no vértice 0 e cria 3 cópias nos vértices 1, 2 e 3
            scribe.body.position = verts[0];
            VfxSpecialBurst(verts[0] + Vector3.up * 0.5f, Ink("66E0FF"), Ink("D166FF"), 1.5f);

            var fig = new GeometricFigure
            {
                owner = scribe,
                vertices = verts,
                center = center,
                progress = 0f,
                duration = 3.6f,
                damage = baseDmg * 1.85f,
                visualRoot = new GameObject("FiguraGeometricaEscriba")
            };
            fig.visualRoot.transform.SetParent(world, false);

            var lineMat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default"));
            lineMat.color = Ink("4CE8FF");

            for (int i = 0; i < 4; i++)
            {
                // Nó brilhante em cada vértice
                var node = Primitive(PrimitiveType.Cylinder, "Vertice_" + i,
                    verts[i] + Vector3.up * 0.08f, new Vector3(0.55f, 0.06f, 0.55f), Ink("D166FF"), fig.visualRoot.transform);
                fig.nodes.Add(node);

                // Linha de tinta arcana conectando vértice i -> (i+1)%4
                var lGo = new GameObject("Aresta_" + i);
                lGo.transform.SetParent(fig.visualRoot.transform, false);
                var lr = lGo.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = 0.22f;
                lr.endWidth = 0.22f;
                lr.useWorldSpace = true;
                lr.sharedMaterial = lineMat;
                lr.startColor = Ink("4CE8FF");
                lr.endColor = Ink("E05CFF");
                lr.SetPosition(0, verts[i] + Vector3.up * 0.14f);
                lr.SetPosition(1, verts[i] + Vector3.up * 0.14f);
                fig.lines.Add(lr);

                if (i > 0)
                {
                    int before = foes.Count;
                    Spawn("escriba_bestial", verts[i], boss: false);
                    if (foes.Count > before)
                    {
                        var copy = foes[^1];
                        copy.summoned = true;
                        copy.hp = copy.max = Mathf.Max(45f, scribe.max * 0.22f);
                        if (copy.model) TintRenderers(copy.model.gameObject, Ink("7EE8FF"));
                        scribeCopySet.Add(copy);
                        fig.copies.Add(copy);
                        VfxSpecialBurst(verts[i] + Vector3.up * 0.5f, Ink("66E0FF"), Ink("D166FF"), 1.3f);
                    }
                }
            }

            activeFigures.Add(fig);
            Say("Escriba Bestial invoca 3 cópias para fechar o selo geométrico! Saia da área!", 2.5f);
            Sfx("hero_spell_cast", 0.95f, 1.15f, 1.25f);
        }

        void UpdateGeometricFigures(float dt)
        {
            for (int i = activeFigures.Count - 1; i >= 0; i--)
            {
                var fig = activeFigures[i];
                if (fig.owner == null || fig.owner.hp <= 0 || !fig.owner.body)
                {
                    if (fig.visualRoot) Destroy(fig.visualRoot);
                    activeFigures.RemoveAt(i);
                    continue;
                }

                // Se cópias forem abatidas, o desenho desacelera (contra-jogo extra!)
                int aliveDrawers = 1 + fig.copies.Count(c => c != null && c.hp > 0 && c.body);
                float speedScale = Mathf.Clamp(aliveDrawers / 4f, 0.35f, 1f);
                fig.progress = Mathf.Clamp01(fig.progress + (dt / fig.duration) * speedScale);

                // Move o Escriba e cada cópia viva desenhando seu lado simultaneamente!
                for (int s = 0; s < 4; s++)
                {
                    Vector3 a = fig.vertices[s];
                    Vector3 b = fig.vertices[(s + 1) % 4];
                    Vector3 cur = Vector3.Lerp(a, b, fig.progress);

                    Opponent drawer = s == 0 ? fig.owner : (s - 1 < fig.copies.Count ? fig.copies[s - 1] : null);
                    if (drawer != null && drawer.hp > 0 && drawer.body)
                    {
                        drawer.body.position = cur;
                        Vector3 look = Flat(b - a);
                        if (look.sqrMagnitude > 0.01f)
                            drawer.body.rotation = Quaternion.LookRotation(look.normalized);
                    }

                    if (s < fig.lines.Count && fig.lines[s])
                    {
                        fig.lines[s].SetPosition(0, a + Vector3.up * 0.14f);
                        fig.lines[s].SetPosition(1, cur + Vector3.up * 0.14f);
                    }
                }

                if (fig.progress >= 1f && !fig.closed)
                {
                    fig.closed = true;
                    bool playerInside = hero && PointInPolygonXZ(hero.position, fig.vertices);
                    Vector3 burstCenter = Vector3.zero;
                    foreach (var v in fig.vertices) burstCenter += v;
                    burstCenter /= fig.vertices.Length;

                    VfxSpecialBurst(burstCenter + Vector3.up * 0.6f, Ink("4CE8FF"), Ink("E05CFF"), 4.4f);
                    foreach (var v in fig.vertices)
                        VfxRadialSparks(v + Vector3.up * 0.5f, Ink("4CE8FF"), Ink("E05CFF"), 10);
                    shake = Mathf.Max(shake, 0.34f);

                    if (playerInside)
                    {
                        invincible = 0f;
                        Receive(fig.damage, burstCenter, fig.owner);
                        Say("Explosão de Mana! O Escriba fechou a figura em você!", 2.4f);
                    }
                    else
                    {
                        Say("Você escapou antes da figura geométrica fechar!", 1.8f);
                    }

                    // Dissolve as cópias após concluir a figura
                    foreach (var c in fig.copies)
                    {
                        if (c != null && c.hp > 0)
                        {
                            scribeCopySet.Remove(c);
                            c.hp = 0f;
                            if (c.body) Destroy(c.body.gameObject);
                        }
                    }
                    if (fig.visualRoot) Destroy(fig.visualRoot);
                    activeFigures.RemoveAt(i);
                }
            }
        }

        static bool PointInPolygonXZ(Vector3 pt, Vector3[] poly)
        {
            bool inside = false;
            int n = poly.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                bool intersect = ((poly[i].z > pt.z) != (poly[j].z > pt.z)) &&
                    (pt.x < (poly[j].x - poly[i].x) * (pt.z - poly[i].z) / ((poly[j].z - poly[i].z) + 1e-6f) + poly[i].x);
                if (intersect) inside = !inside;
            }
            return inside;
        }

        Vector3 ClampToWalkableRoom(Vector3 want, Vector3 fallback)
        {
            if (board == null || book == null || fighting < 0) return want;
            if (board.Tiles.TryGetValue(Board.Key(want), out var tile) && tile.area == fighting && tile.c != "o")
                return want;
            var best = book.cells.Where(t => t.area == fighting && t.c != "o")
                .OrderBy(t => Distance(board.Center(t), want)).FirstOrDefault();
            return best != null ? board.Center(best) : fallback;
        }

        // ---------- 8.1 O CARTÓGRAFO: CÓPIA IDÊNTICA + SUMIÇO/TELEPORTE (66% HP) ----------
        void TriggerCartographerCloneSwap(Opponent boss)
        {
            Vector3 oldPos = boss.body.position;
            VfxSpecialBurst(oldPos + Vector3.up * 1.2f, Ink("B266FF"), Ink("4CE8FF"), 2.8f);

            // Escolhe 2 posições opostas na arena para o real e a cópia aparecerem ao mesmo tempo
            Vector3 spotA = SpawnSpot(fighting);
            Vector3 spotB = SpawnSpot(fighting);
            for (int tries = 0; tries < 10 && Distance(spotA, spotB) < 6.0f; tries++)
                spotB = SpawnSpot(fighting);

            bool flip = UnityEngine.Random.value > 0.5f;
            Vector3 realPos = flip ? spotA : spotB;
            Vector3 clonePos = flip ? spotB : spotA;

            // O Cartógrafo real some e reaparece no novo lugar
            boss.body.position = realPos;
            boss.windup = 0f;
            boss.rest = 0.65f;
            PlayBossSpecialClip(boss, "Boss_Phase", 0.95f);
            VfxSpecialBurst(realPos + Vector3.up * 1.2f, Ink("B266FF"), Ink("4CE8FF"), 2.4f);

            // Cria a cópia com a MESMA aparência e a MESMA vida!
            int before = foes.Count;
            Spawn("cartografo", clonePos, boss: true);
            if (foes.Count > before)
            {
                var clone = foes[^1];
                clone.summoned = true;
                clone.hp = boss.hp;
                clone.max = boss.max;
                clone.phase = boss.phase;
                cartographerClones.Add(clone);
                VfxSpecialBurst(clonePos + Vector3.up * 1.2f, Ink("B266FF"), Ink("4CE8FF"), 2.4f);
            }

            cartographerCloneCd = 16f;
            Say("O Cartógrafo desapareceu e criou uma cópia idêntica! Descubra qual é o real!", 2.8f);
            Sfx("monster_boss_roar", 0.9f, 1.05f, 1.15f);
        }

        // ---------- 8.1 O CARTÓGRAFO: EXPLOSÕES ARCANAS + PUXAR/EMPURRAR DIRECIONADO (33% HP) ----------
        void TriggerCartographerPullExplosions(Opponent boss, Vector3 p, float baseDmg)
        {
            cartographerPullBoomCd = 7.2f;
            cartoArcaneCircles.Clear();

            // Cria 3 círculos de explosão arcana pela sala (1 próximo ao jogador, 2 em pontos estratégicos)
            Vector3 heroPos = hero ? hero.position : p;
            Vector3[] offsets =
            {
                Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f) * Vector3.forward * 4.2f,
                Quaternion.Euler(0f, UnityEngine.Random.Range(90f, 160f), 0f) * Vector3.forward * 5.0f,
                Quaternion.Euler(0f, UnityEngine.Random.Range(210f, 290f), 0f) * Vector3.forward * 5.0f
            };

            Vector3 chosenTarget = heroPos;
            float bestDist = float.MaxValue;
            for (int i = 0; i < offsets.Length; i++)
            {
                Vector3 cPos = ClampToWalkableRoom(heroPos + offsets[i], SpawnSpot(fighting));
                float delay = 1.55f + i * 0.12f;
                Schedule(cPos, Vector3.forward, 2.75f, 0f, delay, baseDmg * 1.25f, false, false, StrikeStyle.Arcane);
                OnEnemyStrikeScheduled(strikes[^1], boss, "cartographer_arcane_boom", true);
                cartoArcaneCircles.Add(new CartoArcaneCircle { pos = cPos, radius = 2.75f, remaining = delay });

                float d = Distance(heroPos, cPos);
                if (d < bestDist) { bestDist = d; chosenTarget = cPos; }
            }

            // Puxar ou empurrar SEMPRE aponta para o círculo onde vai explodir!
            cartoForceTarget = chosenTarget;
            cartoForceTime = 1.30f;
            // Se o círculo escolhido está mais perto do boss do que o herói, puxa; caso contrário, empurra!
            cartoForceIsPush = Distance(p, chosenTarget) > Distance(p, heroPos);
            PlayBossSpecialClip(boss, "Boss_Pull", 1.45f);
            Say(cartoForceIsPush
                ? "O Cartógrafo empurra você para a explosão arcana!"
                : "O Cartógrafo puxa você para a explosão arcana!", 2.2f);
            Sfx("hero_spell_cast", 0.95f, 0.85f, 0.95f);
        }

        void UpdateCartographerPullExplosions(float dt)
        {
            for (int i = cartoArcaneCircles.Count - 1; i >= 0; i--)
            {
                cartoArcaneCircles[i].remaining -= dt;
                if (cartoArcaneCircles[i].remaining <= 0f)
                    cartoArcaneCircles.RemoveAt(i);
            }

            if (cartoForceTime <= 0f || !hero) return;
            cartoForceTime -= dt;

            // Recalcula o círculo ativo mais próximo para garantir que a força sempre aponte para onde vai explodir
            if (cartoArcaneCircles.Count > 0)
            {
                var nearest = cartoArcaneCircles.OrderBy(c => Distance(hero.position, c.pos)).First();
                cartoForceTarget = nearest.pos;
            }

            Vector3 dir = Flat(cartoForceTarget - hero.position);
            if (dir.magnitude > 0.35f)
            {
                // Força forte mas escapável com esquiva ou corrida na direção oposta
                hero.position = Move(hero.position, dir.normalized * (5.8f * dt));
            }

            cartoForceVfxClock -= dt;
            if (cartoForceVfxClock <= 0f)
            {
                cartoForceVfxClock = 0.16f;
                VfxRadialSparks(hero.position + Vector3.up * 0.9f, Ink("4CE8FF"), Ink("B266FF"), 6);
                VfxRadialSparks(cartoForceTarget + Vector3.up * 0.35f, Ink("E86BFF"), Ink("4CE8FF"), 6);
            }
        }
    }
}
