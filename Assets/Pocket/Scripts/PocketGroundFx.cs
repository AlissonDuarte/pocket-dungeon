using System;
using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon
{
    // Marcas de chão próprias de cada tipo de efeito. O círculo de runas ficou só no Solo Sagrado.
    public partial class PocketGame
    {
        static readonly Dictionary<string, Texture2D> groundFx = new();
        const int GroundSize = 384;

        static Texture2D GroundTex(string name, Action<float[]> paint)
        {
            if (groundFx.TryGetValue(name, out var cached) && cached) return cached;
            var alpha = new float[GroundSize * GroundSize];
            paint(alpha);
            return groundFx[name] = FromAlpha("PocketChao_" + name, alpha, GroundSize, GroundSize);
        }

        // Pinta por fórmula: raio de 0 a 1 e ângulo em voltas (0 a 1).
        static void Shade(float[] alpha, Func<float, float, float, float, float> f)
        {
            for (int y = 0; y < GroundSize; y++)
                for (int x = 0; x < GroundSize; x++)
                {
                    float u = x / (GroundSize - 1f) * 2f - 1f, v = y / (GroundSize - 1f) * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    if (r >= 1f) continue;
                    float a = Mathf.Repeat(Mathf.Atan2(v, u) / (Mathf.PI * 2f), 1f);
                    float value = f(u, v, r, a) * Mathf.Clamp01((1f - r) * 25f);
                    int i = y * GroundSize + x;
                    if (value > alpha[i]) alpha[i] = value;
                }
        }

        static Vector2 Turn(float turn, float radius) => new Vector2(Mathf.Cos(turn * Mathf.PI * 2), Mathf.Sin(turn * Mathf.PI * 2)) * radius;

        static float Band(float x, float centre, float half) => Mathf.Exp(-(x - centre) * (x - centre) / (half * half));

        // Degrau suave entre dois limites (o Mathf.SmoothStep faz outra coisa).
        static float Step(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        // Curva que afina da raiz até a ponta.
        static void Curve(float[] alpha, Vector2 a, Vector2 bend, Vector2 b, float from, float to)
        {
            var last = a;
            for (int i = 1; i <= 16; i++)
            {
                float t = i / 16f;
                var next = Vector2.Lerp(Vector2.Lerp(a, bend, t), Vector2.Lerp(bend, b, t), t);
                Stroke(alpha, GroundSize, last, next, Mathf.Lerp(from, to, t));
                last = next;
            }
        }

        // Linha quebrada que afina da raiz até a ponta.
        static void Taper(float[] alpha, Vector2 a, Vector2 b, float from, float to, int steps, System.Random rng, float jitter)
        {
            var side = new Vector2(-(b - a).y, (b - a).x).normalized;
            var last = a;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                var next = Vector2.Lerp(a, b, t) + side * ((float)rng.NextDouble() * 2f - 1f) * jitter;
                Stroke(alpha, GroundSize, last, next, Mathf.Lerp(from, to, t));
                last = next;
            }
        }

        static float Next(System.Random rng, float from, float to) => from + (float)rng.NextDouble() * (to - from);

        // Entrada de chefe e pancada no chão: rachaduras irregulares.
        static Texture2D CrackTex() => GroundTex("rachadura", alpha =>
        {
            var rng = new System.Random(11);
            for (int i = 0; i < 9; i++)
            {
                float turn = i / 9f + Next(rng, -.035f, .035f), reach = Next(rng, .62f, .95f);
                var mid = Turn(turn + Next(rng, -.03f, .03f), reach * .52f);
                var end = Turn(turn + Next(rng, -.05f, .05f), reach);
                Taper(alpha, Turn(turn, .12f), mid, .045f, .024f, 4, rng, .045f);
                Taper(alpha, mid, end, .024f, .003f, 4, rng, .05f);
                Taper(alpha, mid, Turn(turn + (i % 2 == 0 ? .08f : -.08f), reach * .82f), .016f, .002f, 3, rng, .035f);
            }
            for (int i = 0; i < 26; i++)
            {
                var p = Turn(Next(rng, 0, 1), Next(rng, .25f, .9f));
                Stroke(alpha, GroundSize, p, p + Turn(Next(rng, 0, 1), .025f), Next(rng, .008f, .022f));
            }
            Shade(alpha, (u, v, r, a) => .5f * Mathf.Clamp01(1f - r / .3f));
        });

        // Impacto de poder: respingo de estilhaços jogados para fora.
        static Texture2D ImpactTex() => GroundTex("impacto", alpha =>
        {
            var rng = new System.Random(23);
            for (int i = 0; i < 70; i++)
            {
                float turn = Next(rng, 0, 1), inner = Next(rng, .3f, .7f);
                Taper(alpha, Turn(turn, inner), Turn(turn, inner + Next(rng, .06f, .28f)), Next(rng, .012f, .035f), .002f, 3, rng, .004f);
            }
            Shade(alpha, (u, v, r, a) =>
            {
                float ragged = .42f + .07f * Mathf.PerlinNoise(a * 26f, 3.1f) - .035f;
                return .75f * Band(r, ragged, .05f) + .3f * Mathf.Clamp01(1f - r / ragged);
            });
        });

        // Morte de chefe: a coisa se parte em cacos pontiagudos.
        static Texture2D ShardTex() => GroundTex("cacos", alpha =>
        {
            var rng = new System.Random(37);
            for (int i = 0; i < 26; i++)
            {
                float turn = i / 26f + Next(rng, -.02f, .02f), at = Next(rng, .26f, .66f), size = Next(rng, .14f, .3f), wide = Next(rng, .02f, .05f);
                Vector2 tip = Turn(turn, Mathf.Min(.97f, at + size)), back = Turn(turn, at - .03f);
                Vector2 side = Turn(turn + .25f, wide), mid = Turn(turn, at + size * .28f);
                Vector2 left = mid + side, right = mid - side * Next(rng, .5f, 1f);
                Fill(alpha, tip, left, back, 1f);
                Fill(alpha, tip, back, right, .55f);
            }
            Shade(alpha, (u, v, r, a) => .5f * Band(r, 0, .26f));
        });

        static void Fill(float[] alpha, Vector2 a, Vector2 b, Vector2 c, float value)
        {
            static float Cross(Vector2 p, Vector2 q) => p.x * q.y - p.y * q.x;
            Shade(alpha, (u, v, r, turn) =>
            {
                var p = new Vector2(u, v);
                float x = Cross(b - a, p - a), y = Cross(c - b, p - b), z = Cross(a - c, p - c);
                return (x >= 0 && y >= 0 && z >= 0) || (x <= 0 && y <= 0 && z <= 0) ? value : 0f;
            });
        }

        // Aura de chefe: coroa de garras curvas que gira aos pés dele.
        static Texture2D ThornTex() => GroundTex("garras", alpha =>
        {
            var rng = new System.Random(41);
            const int claws = 13;
            for (int i = 0; i < claws; i++)
            {
                float turn = i / (float)claws + Next(rng, -.012f, .012f), reach = Next(rng, .82f, .96f);
                Curve(alpha, Turn(turn, .6f), Turn(turn + .02f, .84f), Turn(turn + .11f, reach), .065f, .002f);
            }
            Shade(alpha, (u, v, r, a) => .7f * Band(r, .6f, .028f) + .2f * Band(r, .55f, .14f));
        });

        // Troca de fase: onda de fúria, um anel torto com labaredas para fora.
        static Texture2D SurgeTex() => GroundTex("furia", alpha => Shade(alpha, (u, v, r, a) =>
        {
            float n = Mathf.PerlinNoise(u * 4.3f + 7f, v * 4.3f + 2f);
            float wave = .62f + (n - .5f) * .3f;
            float spikes = Mathf.Pow(Mathf.PerlinNoise(a * 38f, .7f), 3f) * .55f;
            float flare = r > wave ? Mathf.Clamp01(1f - (r - wave) / (spikes + .02f)) * .75f : 0f;
            return Band(r, wave, .035f) + flare + .55f * Band(r, wave * .62f + (n - .5f) * .1f, .02f);
        }));

        // Área prestes a explodir: disco liso com borda nítida.
        static Texture2D AreaTex() => GroundTex("area", alpha => Shade(alpha, (u, v, r, a) =>
        {
            float fill = r < .92f ? .14f + .42f * Mathf.Pow(r / .92f, 3f) : 0f;
            return fill + Band(r, .92f, .035f);
        }));

        // Fogo: anel de labaredas irregulares.
        static Texture2D FlameTex() => GroundTex("chama", alpha => Shade(alpha, (u, v, r, a) =>
        {
            float turn = (a - r * .16f) * Mathf.PI * 2f, cx = Mathf.Cos(turn), cy = Mathf.Sin(turn);
            float big = Mathf.PerlinNoise(cx * 3.1f + 9f, cy * 3.1f + 9f), small = Mathf.PerlinNoise(cx * 8f + 20f, cy * 8f + 20f);
            float edge = .5f + Mathf.Pow(big, 2f) * .55f + Mathf.Pow(small, 2f) * .25f;
            if (r > edge) return .0f;
            float body = Step(.36f, .62f, r) * Step(0f, .16f, edge - r);
            float lick = .35f + .65f * Step(.3f, .65f, Mathf.PerlinNoise(u * 6f + 12f, v * 6f + 12f));
            return body * lick + .6f * Band(r, .58f, .035f);
        }));

        // Gelo: geada com cristais ramificados crescendo da borda.
        static Texture2D FrostTex() => GroundTex("geada", alpha =>
        {
            var rng = new System.Random(53);
            for (int i = 0; i < 24; i++)
            {
                float turn = i / 24f + Next(rng, -.018f, .018f);
                Vector2 from = Turn(turn, Next(rng, .82f, .94f)), to = Turn(turn + Next(rng, -.045f, .045f), Next(rng, .3f, .66f));
                Taper(alpha, from, to, .022f, .003f, 3, rng, .008f);
                var back = (from - to) * .34f;
                for (int k = 1; k <= 2; k++)
                {
                    var joint = Vector2.Lerp(from, to, k * .3f);
                    float lean = Mathf.Atan2(back.y, back.x) / (Mathf.PI * 2f);
                    Stroke(alpha, GroundSize, joint, joint - Turn(lean + .17f, back.magnitude * .5f), .009f);
                    Stroke(alpha, GroundSize, joint, joint - Turn(lean - .17f, back.magnitude * .5f), .009f);
                }
            }
            Shade(alpha, (u, v, r, a) =>
            {
                float n = Mathf.PerlinNoise(u * 5f + 13f, v * 5f + 19f);
                return Step(.6f, .92f, r) * n * .4f + .4f * Band(r, .9f, .018f);
            });
        });

        // Arcano e água: redemoinho de três braços.
        static Texture2D SwirlTex() => GroundTex("redemoinho", alpha =>
        {
            var rng = new System.Random(59);
            for (int i = 0; i < 46; i++)
            {
                var p = Turn(Next(rng, 0, 1), Next(rng, .25f, .92f));
                Stroke(alpha, GroundSize, p, p, Next(rng, .012f, .028f));
            }
            Shade(alpha, (u, v, r, a) =>
            {
                float arm = Mathf.Abs(Mathf.Repeat(a * 3f - r * 2.1f, 1f) - .5f) * 2f;
                float line = Mathf.Pow(1f - arm, 2f) * Step(.05f, .3f, r) * Mathf.Clamp01((.96f - r) / .35f);
                return line + .5f * Band(r, 0, .18f);
            });
        });

        // Defesa: favos de escudo.
        static Texture2D HexTex() => GroundTex("escudo", alpha => Shade(alpha, (u, v, r, a) =>
        {
            const float cell = .25f;
            float qx = u / cell, qy = v / cell, sx = 1f, sy = 1.7320508f;
            float ax = Mathf.Repeat(qx, sx) - sx * .5f, ay = Mathf.Repeat(qy, sy) - sy * .5f;
            float bx = Mathf.Repeat(qx - sx * .5f, sx) - sx * .5f, by = Mathf.Repeat(qy - sy * .5f, sy) - sy * .5f;
            bool first = ax * ax + ay * ay < bx * bx + by * by;
            float hx = Mathf.Abs(first ? ax : bx), hy = Mathf.Abs(first ? ay : by);
            float edge = .5f - Mathf.Max(hx, hx * .5f + hy * .8660254f);
            float line = 1f - Step(.02f, .09f, edge);
            return line * (.25f + .75f * Step(.2f, .85f, r)) * Mathf.Clamp01((.9f - r) / .08f) + .8f * Band(r, .93f, .025f);
        }));

        // Guerreiro: três cortes em meia-lua girando.
        static Texture2D SlashTex() => GroundTex("cortes", alpha => Shade(alpha, (u, v, r, a) =>
        {
            float value = 0f;
            for (int i = 0; i < 3; i++)
            {
                float t = Mathf.Repeat(a - i / 3f, 1f) / .42f;
                if (t > 1f) continue;
                float thick = .11f * t * t * Mathf.Clamp01((1f - t) * 7f);
                float radius = .66f + .14f * t + i * .03f;
                float d = radius - r;
                if (d > -.015f && thick > .004f) value = Mathf.Max(value, Mathf.Clamp01((d + .015f) / .015f) * Mathf.Clamp01(1f - d / thick) * t);
                value = Mathf.Max(value, .35f * t * Band(r, radius - .2f, .012f));
            }
            return value;
        }));

        // Recompensa: coroa de louros.
        static Texture2D LaurelTex() => GroundTex("louros", alpha =>
        {
            var rng = new System.Random(61);
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 11; i++)
                {
                    float t = i / 10f;
                    float turn = .75f + side * (.03f + t * .39f), next = turn + side * .045f;
                    var stem = Turn(turn, .68f);
                    Stroke(alpha, GroundSize, stem, Turn(next, .68f), .018f);
                    float big = Mathf.Lerp(.055f, .032f, t);
                    foreach (var lean in new[] { -.13f, .13f })
                    {
                        var tip = Turn(next + side * .02f, .68f + lean);
                        var belly = Vector2.Lerp(stem, tip, .5f);
                        Taper(alpha, stem, belly, .012f, big, 6, rng, 0);
                        Taper(alpha, belly, tip, big, .004f, 6, rng, 0);
                    }
                }
            Shade(alpha, (u, v, r, a) => .28f * Band(r, .3f, .3f));
        });

        // Placas e feixe de luz: poça de sol, anéis suaves.
        static Texture2D PoolTex() => GroundTex("sol", alpha => Shade(alpha, (u, v, r, a) =>
        {
            float rays = .8f + .2f * Mathf.PerlinNoise(a * 30f, 5.5f);
            return .7f * Band(r, 0, .3f) + .85f * Band(r, .55f, .025f) + .55f * Band(r, .82f, .045f) * rays + .12f * Band(r, .55f, .3f);
        }));
    }
}
