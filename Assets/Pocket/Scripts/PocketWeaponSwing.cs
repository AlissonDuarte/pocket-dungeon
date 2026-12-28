using UnityEngine;

namespace PocketDungeon
{
    // Golpes das armas longas e pesadas (Martelo, Lança, Alabarda) desenhados quadro a quadro:
    // onde fica o punho, para onde aponta o cabo e quanto o tronco gira.
    // Tempo u: 0..1 vai da guarda até o impacto; 1..2 é a continuação e a volta.
    // Posições em "braços" a partir do meio dos ombros (x direita, y cima, z frente).
    public static class PocketSwing
    {
        public struct Frame
        {
            public Vector3 pos, dir, plane;
            public float yaw, pitch, weight;
        }

        readonly struct Key
        {
            public readonly float u, yaw, pitch;
            public readonly Vector3 pos, dir;
            public Key(float u, float x, float y, float z, float dx, float dy, float dz, float yaw, float pitch)
            {
                this.u = u; pos = new Vector3(x, y, z); dir = new Vector3(dx, dy, dz).normalized; this.yaw = yaw; this.pitch = pitch;
            }
        }

        // Estocada: recua o cabo na altura da cintura e dispara reto para a frente.
        static readonly Key[] Thrust =
        {
            new(0f,    .15f,-.35f, .55f,  -.20f, .80f, .45f,   0, 0),
            new(.48f,  .55f,-.22f,-.15f,  -.06f, .04f, 1f,    42, -6),
            new(.76f,  .55f,-.22f,-.20f,  -.06f, .04f, 1f,    46, -8),
            new(1.00f, .10f,-.12f,1.10f,  -.04f,-.02f, 1f,   -30, 18),
            new(1.38f, .08f,-.14f,1.15f,  -.04f,-.05f, 1f,   -32, 20),
            new(2f,    .15f,-.35f, .55f,  -.20f, .80f, .45f,   0, 0),
        };

        // De cima para baixo: arma atrás da cabeça, passa por cima e desce no chão à frente.
        static readonly Key[] Chop =
        {
            new(0f,    .15f,-.35f, .55f,  -.20f, .80f, .45f,    0, 0),
            new(.45f,  .30f, .65f, .10f,   .10f, .75f,-.65f,   14, -22),
            new(.74f,  .28f, .72f,-.05f,   .08f, .30f,-.95f,   18, -28),
            new(.90f,  .20f, .68f, .55f,   .02f, 1f,   .25f,    4,  0),
            new(1.06f, .08f,-.45f, .88f,  0f,   -.48f, .88f,  -10, 36),
            new(1.45f, .08f,-.50f, .86f,  0f,   -.52f, .85f,  -10, 38),
            new(2f,    .15f,-.35f, .55f,  -.20f, .80f, .45f,    0, 0),
        };

        // Varredura lateral: da direita para a esquerda, com o tronco inteiro.
        static readonly Key[] Sweep =
        {
            new(0f,    .15f,-.35f, .55f,  -.20f, .80f, .45f,    0, 0),
            new(.48f,  .72f, .00f,-.05f,   .80f, .22f,-.55f,   55, -6),
            new(.74f,  .75f, .02f,-.10f,   .65f, .24f,-.72f,   62, -8),
            new(.92f,  .55f,-.12f, .70f,   .95f, .00f, .30f,   25,  6),
            new(1.05f, .00f,-.16f, .95f,  -.05f,-.05f, 1f,    -12, 14),
            new(1.20f,-.45f,-.16f, .65f,  -.96f,-.05f, .28f,  -45, 10),
            new(1.45f,-.52f,-.20f, .35f,  -.80f,-.02f,-.60f,  -60,  6),
            new(2f,    .15f,-.35f, .55f,  -.20f, .80f, .45f,    0, 0),
        };

        public static bool Uses(int kind) => kind is 2 or 4 or 5;

        public static bool Sample(int kind, int combo, float u, out Frame frame)
        {
            frame = default;
            if (!Uses(kind)) return false;
            // Alabarda: estoca, desce de cima, varre. Lança: estoca, varre, estocada funda. Martelo: esmaga, rebate, esmaga.
            Key[] keys = kind == 5 ? (combo == 0 ? Thrust : combo == 1 ? Chop : Sweep)
                : kind == 4 ? (combo == 1 ? Sweep : Thrust)
                : (combo == 1 ? Sweep : Chop);
            bool mirror = kind == 2 && combo == 1;          // o martelo rebate da esquerda para a direita
            float power = combo == 2 ? 1.2f : 1f;
            u = Mathf.Clamp(u, 0f, 2f);
            int i = 0;
            while (i < keys.Length - 2 && u > keys[i + 1].u) i++;
            var a = keys[i]; var b = keys[i + 1];
            float t = Mathf.Clamp01((u - a.u) / (b.u - a.u));
            // no golpe (perto do impacto) a velocidade é constante; fora dele, suaviza.
            if (!(a.u >= .74f && b.u <= 1.25f)) t = Mathf.SmoothStep(0f, 1f, t);
            frame.pos = Vector3.Lerp(a.pos, b.pos, t);
            frame.dir = Vector3.Slerp(a.dir, b.dir, t);
            frame.yaw = Mathf.Lerp(a.yaw, b.yaw, t) * power;
            frame.pitch = Mathf.Lerp(a.pitch, b.pitch, t) * power;
            frame.plane = keys == Sweep ? Vector3.down : Vector3.right;
            if (mirror)
            {
                frame.pos.x = -frame.pos.x; frame.dir.x = -frame.dir.x; frame.yaw = -frame.yaw; frame.plane = Vector3.up;
            }
            frame.weight = Mathf.SmoothStep(0f, 1f, Mathf.Min(u / .3f, (2f - u) / .35f));
            return true;
        }
    }
}
