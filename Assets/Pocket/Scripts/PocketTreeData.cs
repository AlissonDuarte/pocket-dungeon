using System;
using System.Collections.Generic;

namespace PocketDungeon
{
    // Build sem classes: a arma define o ataque, os atributos abrem os grimórios e até 4 ficam equipados.
    public static class PocketTree
    {
        public const int MaxLevel = 15, MaxButtons = 4;
        public const int For = 0, Vid = 1, Vel = 2, Int = 3, Nat = 4, Fog = 5, Gel = 6, Som = 7, AttrCount = 8;
        public const int StartPoints = 5, PointsPerLevel = 3, FirstPassive = 10, SecondPassive = 20;

        public static readonly string[] AttrNames = { "Força", "Vida", "Velocidade", "Inteligência", "Natureza", "Fogo", "Gelo", "Sombra" };
        public static readonly string[] AttrShort = { "FOR", "VID", "VEL", "INT", "NAT", "FOG", "GEL", "SOM" };
        public static readonly string[] AttrColors = { "D9A066", "E0525A", "7CF2D4", "6FA8FF", "8FCB4A", "FF8A3D", "9ADCFF", "B07CF0" };
        public static readonly string[] AttrPerPoint =
        {
            "+2% dano físico", "+3% vida", "+1% movimento e ataque", "+2% dano mágico",
            "+2% cura e raios", "+2% dano de fogo", "+2% dano de gelo", "+2% dano de sombra"
        };
        public static readonly string[,] AttrPassives =
        {
            { "Chance de atordoar", "Golpes atingem em área" }, { "Regenera vida", "Escapa da morte uma vez por sala" },
            { "Chance de esquivar", "Chance de ataque duplo" }, { "Recarga mais rápida", "Poderes podem ecoar" },
            { "Cura ao abater", "Raio em cadeia nos ataques" }, { "Ataques queimam", "Abates explodem" },
            { "Ataques deixam lento", "Ataques podem congelar" }, { "Rouba vida", "Invoca uma sombra" }
        };

        public enum School { Physical, Fire, Ice, Arcane, Lightning, Nature, Shadow }
        public static readonly string[] SchoolNames = { "Físico", "Fogo", "Gelo", "Arcano", "Raios", "Natureza", "Sombra" };
        public static readonly string[] SchoolColors = { "C79C6E", "FF8A3D", "9ADCFF", "C79BEA", "6FD8FF", "8FCB4A", "B07CF0" };

        // Passivas dos atributos. Frações: .08f = 8%.
        public struct Bonus
        {
            public float damage, attack, magic, crit, critDamage, health, armor, evade, move, rate, cooldown;
            public float lifesteal, regen, reflect, healing, killHeal, castBarrier, castHeal;
            public float burnHit, slowHit, stunHit, bleedHit, chainHit, freezeHit, doubleHit, echo;
            public float vsBurn, vsSlow, vsStun, execute;
            public bool secondWind, areaHit, killBlast, shadowPet;
        }

        public static Bonus Passives(int[] a)
        {
            var b = new Bonus();
            if (a == null) return b;
            b.healing = a[Nat] * .02f;
            if (a[For] >= FirstPassive) b.stunHit = .10f;
            b.areaHit = a[For] >= SecondPassive;
            if (a[Vid] >= FirstPassive) b.regen = .005f;
            b.secondWind = a[Vid] >= SecondPassive;
            if (a[Vel] >= FirstPassive) b.evade = .10f;
            if (a[Vel] >= SecondPassive) b.doubleHit = .15f;
            if (a[Int] >= FirstPassive) b.cooldown = .12f;
            if (a[Int] >= SecondPassive) b.echo = .15f;
            if (a[Nat] >= FirstPassive) b.killHeal = .04f;
            if (a[Nat] >= SecondPassive) b.chainHit = .15f;
            if (a[Fog] >= FirstPassive) b.burnHit = .25f;
            b.killBlast = a[Fog] >= SecondPassive;
            if (a[Gel] >= FirstPassive) b.slowHit = .30f;
            if (a[Gel] >= SecondPassive) b.freezeHit = .08f;
            if (a[Som] >= FirstPassive) b.lifesteal = .05f;
            b.shadowPet = a[Som] >= SecondPassive;
            return b;
        }

        public sealed class Power
        {
            public string id, name, desc, icon, tag;
            public string[] pathName, pathDesc;
            public int index, price;
            public int[] need = new int[AttrCount];
            public School school;
            public float cooldown;
            public string Color => SchoolColors[(int)school];
            public int UpgradePrice => price / 2;
            public bool Meets(int[] attr)
            {
                if (attr == null) return true;
                for (int i = 0; i < AttrCount; i++) if (attr[i] < need[i]) return false;
                return true;
            }
            public string Requirement()
            {
                var parts = new List<string>();
                for (int i = 0; i < AttrCount; i++) if (need[i] > 0) parts.Add($"{AttrNames[i]} {need[i]}");
                return string.Join(" · ", parts);
            }
        }

        static Power P(string id, string name, float cooldown, string icon, string desc,
            string pathA, string descA, string pathB, string descB)
            => new() { id = id, name = name, cooldown = cooldown, icon = icon, desc = desc,
                pathName = new[] { pathA, pathB }, pathDesc = new[] { descA, descB } };

        public static readonly Power[] All = Build();

        static Power[] Build()
        {
            var all = new[]
            {
                // ---------- Guerreiro · Armas ----------
                P("mortal", "Golpe Mortal", 6f, "spell_sk6", "Um golpe pesado à frente, sempre crítico, que deixa sangrando.",
                    "Sangria", "O sangramento dura mais e fere o dobro.", "Colheita", "Cada inimigo atingido cura 6% da vida."),
                P("investida", "Investida", 9f, "spell_charge", "Corre para a frente, fere e atordoa quem estiver no caminho.",
                    "Impacto", "Termina com uma onda de choque em volta.", "Couraça", "Ganha um escudo ao correr."),
                P("golpeamplo", "Golpe Amplo", 6f, "spell_sp5", "Corte largo que atinge vários inimigos e os empurra.",
                    "Volta Completa", "Acerta tudo em volta do herói.", "Quebra-Guarda", "Atordoa em vez de só empurrar."),
                P("laminas", "Tempestade de Lâminas", 18f, "spell_sk1", "Gira por alguns segundos, cortando tudo ao redor.",
                    "Vendaval", "Puxa os inimigos para dentro do giro.", "Sem Fim", "Gira por muito mais tempo."),
                // ---------- Guerreiro · Fúria ----------
                P("sede", "Sede de Sangue", 7f, "spell_sk5", "Golpe selvagem à frente que devolve 15% da sua vida.",
                    "Banquete", "Devolve 30% da vida.", "Ira", "O golpe fere muito mais."),
                P("redemoinho", "Redemoinho", 10f, "spell_feather", "Roda com a arma enquanto anda, atingindo várias vezes.",
                    "Ciclone", "Alcance bem maior.", "Rasgar", "Cada giro deixa sangrando."),
                P("salto", "Salto Heroico", 10f, "spell_sk4", "Salta para a frente e esmaga o chão onde cair.",
                    "Cratera", "Área e atordoamento maiores.", "Tremor", "O chão estoura uma segunda vez."),
                P("avatar", "Avatar", 26f, "spell_sp3", "Fica gigante por 12 s: bate mais forte e ganha um escudo.",
                    "Colosso", "Dura 18 s e o escudo é maior.", "Rugido", "Ao crescer, atordoa todos em volta."),
                // ---------- Guerreiro · Proteção ----------
                P("pancada", "Pancada de Escudo", 8f, "spell_guard", "Golpe de escudo que atordoa os inimigos à frente.",
                    "Concussão", "Atordoa por muito mais tempo.", "Escudo Erguido", "Ganha um escudo ao bater."),
                P("trovoada", "Trovoada", 9f, "spell_sp2", "Bate no chão: fere e deixa lentos todos em volta.",
                    "Abalo", "Área bem maior.", "Réplica", "Um segundo trovão logo depois."),
                P("refletir", "Refletir", 14f, "spell_barrier", "Por 5 s recebe menos dano e devolve os golpes.",
                    "Espelho", "Devolve o dobro do dano.", "Persistência", "Dura 8 s."),
                P("muralha", "Muralha", 22f, "spell_guard", "Por 6 s resiste a quase tudo e ganha um grande escudo.",
                    "Inabalável", "Dura 9 s.", "Espinhos", "Quem bater leva o golpe de volta."),
                // ---------- Mago · Fogo ----------
                P("bola", "Bola de Fogo", 5f, "spell_sp1", "Esfera em chamas que explode e queima.",
                    "Gigante", "Uma bola maior e muito mais forte.", "Trio", "Três bolas menores em leque."),
                P("pirobola", "Pirobola", 10f, "spell_sk2", "Uma bola enorme e lenta, com o dobro da força.",
                    "Supernova", "Explosão bem maior.", "Brasas", "Deixa o chão em chamas."),
                P("coluna", "Coluna de Chamas", 9f, "spell_sp6", "Uma coluna de fogo sobe sob o alvo e deixa o chão ardendo.",
                    "Vulcão", "A coluna sobe duas vezes.", "Base Larga", "Área bem maior."),
                P("meteoro", "Meteoro", 20f, "spell_sk3", "Uma rocha em brasa cai do céu e sai rolando, atropelando quem está na frente.",
                    "Cataclismo", "Rocha maior e muito mais forte.", "Chuva", "Três meteoros menores caem depois."),
                // ---------- Mago · Gelo ----------
                P("nova", "Nova Congelante", 10f, "spell_chains", "Congela quem está perto; o gelo estilhaça depois.",
                    "Zero Absoluto", "O gelo prende por muito mais tempo.", "Estilhaços", "A quebra do gelo fere o triplo."),
                P("lanca", "Lança de Gelo", 5f, "spell_lance", "Lança que atravessa e fere muito mais quem está preso ou lento.",
                    "Trio", "Três lanças em leque.", "Ponta Glacial", "Congela quem for atingido."),
                P("barreira", "Barreira de Gelo", 16f, "spell_barrier", "Escudo de gelo que congela quem encostar.",
                    "Geleira", "Escudo muito mais forte.", "Aura Fria", "Congela numa área bem maior."),
                P("nevasca", "Nevasca", 18f, "spell_echo", "Tempestade de gelo sobre uma área, ferindo e freando.",
                    "Grande Inverno", "Área bem maior.", "Granizo", "Fere o dobro."),
                // ---------- Mago · Arcano ----------
                P("misseis", "Mísseis Arcanos", 6f, "spell_sk2", "Cinco mísseis que perseguem os inimigos.",
                    "Enxame", "Nove mísseis.", "Carregados", "Cada míssil fere muito mais."),
                P("lampejo", "Lampejo", 8f, "spell_sp7", "Teletransporta-se para a frente e deixa uma explosão para trás.",
                    "Duplo Estouro", "Explode também na chegada.", "Véu", "Ganha um escudo ao reaparecer."),
                P("explosao", "Explosão Arcana", 8f, "spell_sp4", "Onda de energia que fere e empurra tudo em volta.",
                    "Singularidade", "Puxa os inimigos antes de explodir.", "Eco", "Uma segunda onda logo depois."),
                P("orbe", "Orbe Arcano", 17f, "spell_echo", "Um orbe gigante avança devagar, moendo tudo no caminho.",
                    "Voraz", "Mais largo e puxa com mais força.", "Colapso", "Explode no fim do caminho."),
                // ---------- Xamã · Elemental ----------
                P("raio", "Raio", 4f, "spell_sp2", "Um relâmpago no inimigo mais próximo.",
                    "Sobrecarga", "O raio fere muito mais.", "Bifurcado", "O raio salta para mais dois inimigos."),
                P("cadeia", "Cadeia de Raios", 8f, "spell_sk7", "O raio salta por até seis inimigos.",
                    "Sem Fim", "Salta por até dez inimigos.", "Estática", "Atordoa todos os atingidos."),
                P("totemfogo", "Totem Ígneo", 14f, "spell_sp6", "Planta um totem que queima quem chega perto.",
                    "Gêmeos", "Planta dois totens.", "Ancestral", "O totem dura 18 s."),
                P("tempestade", "Trovão e Tempestade", 22f, "spell_sk7", "Relâmpagos caem na sala inteira por 5 s.",
                    "Fúria do Céu", "Muito mais relâmpagos.", "Olho da Tempestade", "Cada relâmpago cura um pouco."),
                // ---------- Xamã · Aperfeiçoamento ----------
                P("golpetempestade", "Golpe da Tempestade", 6f, "spell_sk6", "Dois golpes rápidos que descarregam um raio.",
                    "Três Golpes", "Um golpe a mais.", "Descarga", "O raio salta entre inimigos."),
                P("lobo", "Lobo Espiritual", 16f, "spell_feather", "Um lobo espiritual caça ao seu lado por 10 s.",
                    "Alfa", "Morde mais forte e fica 16 s.", "Uivo", "Ao surgir, atordoa quem está perto."),
                P("choque", "Choque Gélido", 7f, "spell_chains", "Onda de gelo à frente que prende os inimigos.",
                    "Geada Funda", "Prende por muito mais tempo.", "Leque", "Onda bem mais aberta."),
                P("ferais", "Espíritos Ferais", 24f, "spell_sp5", "Dois lobos espirituais atacam juntos por 12 s.",
                    "Matilha", "Três lobos.", "Elo", "Os lobos curam você enquanto caçam."),
                // ---------- Xamã · Restauração ----------
                P("onda", "Onda Curativa", 10f, "spell_flowers", "Recupera 25% da vida.",
                    "Maré Cheia", "Recupera 40% da vida.", "Ressaca", "A água fere e empurra em volta."),
                P("totemcura", "Totem de Cura", 18f, "spell_flowers", "Planta um totem que cura quem fica perto por 10 s.",
                    "Fonte", "Cura o dobro.", "Abrigo", "Ao plantar, dá um escudo."),
                P("escudoterra", "Escudo de Terra", 16f, "spell_barrier", "Escudo de pedra que também regenera a vida.",
                    "Rocha", "Escudo muito mais forte.", "Raízes", "Prende quem está perto."),
                P("curacadeia", "Cura em Cadeia", 14f, "spell_sk7", "Cura muito, limpa veneno e frio e a água salta nos inimigos.",
                    "Transbordar", "Recupera 45% da vida.", "Tromba d'Água", "Salta mais longe e fere o dobro."),
                // ---------- Sombra ----------
                P("toque", "Toque Sombrio", 5f, "spell_sk2", "Dispara sombra que fere e devolve parte do dano como vida.",
                    "Sanguessuga", "Devolve o dobro de vida.", "Trio", "Dispara três sombras."),
                P("maldicao", "Maldição", 12f, "spell_chains", "Amaldiçoa os inimigos da área: recebem mais dano.",
                    "Praga", "A maldição também corrói.", "Grilhões", "Deixa os amaldiçoados lentos."),
                P("passo", "Passo das Sombras", 9f, "spell_sp7", "Some e reaparece golpeando pelas costas.",
                    "Emboscada", "O golpe fere muito mais.", "Fumaça", "Deixa uma nuvem que atordoa."),
                P("servo", "Servo das Sombras", 26f, "spell_sk3", "Invoca um guerreiro sombrio que luta por 15 s.",
                    "Legião", "Invoca dois.", "Pacto", "O servo cura você ao golpear.")
            };
            for (int i = 0; i < all.Length; i++) all[i].index = i;
            void Need(string id, School school, int price, params (int attr, int value)[] need)
            {
                var p = Array.Find(all, x => x.id == id);
                p.school = school; p.tag = SchoolNames[(int)school]; p.price = price;
                foreach (var (attr, value) in need) p.need[attr] = value;
            }
            Need("pancada", School.Physical, 300, (Vid, 8));
            Need("investida", School.Physical, 300, (For, 8));
            Need("golpeamplo", School.Physical, 300, (For, 10));
            Need("trovoada", School.Physical, 400, (For, 8), (Vid, 8));
            Need("mortal", School.Physical, 600, (For, 14));
            Need("sede", School.Physical, 600, (For, 12), (Vid, 8));
            Need("redemoinho", School.Physical, 700, (For, 12), (Vel, 10));
            Need("salto", School.Physical, 700, (For, 14), (Vel, 8));
            Need("refletir", School.Physical, 700, (Vid, 16));
            Need("laminas", School.Physical, 1200, (For, 18), (Vel, 14));
            Need("muralha", School.Physical, 1200, (Vid, 22), (For, 10));
            Need("avatar", School.Physical, 1500, (For, 18), (Vid, 14));
            Need("bola", School.Fire, 300, (Fog, 8));
            Need("pirobola", School.Fire, 600, (Fog, 14));
            Need("coluna", School.Fire, 700, (Fog, 14), (Int, 8));
            Need("meteoro", School.Fire, 1500, (Fog, 20), (Int, 14));
            Need("lanca", School.Ice, 300, (Gel, 8));
            Need("nova", School.Ice, 600, (Gel, 12), (Int, 10));
            Need("barreira", School.Ice, 700, (Gel, 14), (Vid, 8));
            Need("nevasca", School.Ice, 1500, (Gel, 20), (Int, 14));
            Need("misseis", School.Arcane, 300, (Int, 8));
            Need("lampejo", School.Arcane, 500, (Int, 10), (Vel, 8));
            Need("explosao", School.Arcane, 600, (Int, 14));
            Need("orbe", School.Arcane, 1500, (Int, 24));
            Need("raio", School.Lightning, 300, (Nat, 8));
            Need("golpetempestade", School.Lightning, 600, (For, 10), (Nat, 10));
            Need("cadeia", School.Lightning, 800, (Nat, 14), (Int, 10), (For, 8));
            Need("tempestade", School.Lightning, 1500, (Nat, 20), (Int, 14));
            Need("onda", School.Nature, 400, (Nat, 10), (Int, 8));
            Need("totemfogo", School.Nature, 400, (Nat, 8), (Fog, 8));
            Need("choque", School.Nature, 400, (Nat, 8), (Gel, 8));
            Need("lobo", School.Nature, 700, (Nat, 14));
            Need("totemcura", School.Nature, 700, (Nat, 14), (Int, 10));
            Need("escudoterra", School.Nature, 700, (Nat, 12), (Vid, 12));
            Need("curacadeia", School.Nature, 1000, (Nat, 18), (Int, 14));
            Need("ferais", School.Nature, 1500, (Nat, 22), (Vel, 10));
            Need("toque", School.Shadow, 300, (Som, 8));
            Need("maldicao", School.Shadow, 600, (Som, 14), (Int, 8));
            Need("passo", School.Shadow, 800, (Som, 12), (Vel, 14));
            Need("servo", School.Shadow, 1500, (Som, 20), (Int, 12));
            return all;
        }

        public static int Index(string id)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].id == id) return i;
            return -1;
        }

        public sealed class State
        {
            public readonly List<int> bar = new();    // grimórios ativos, na ordem dos botões
            public readonly List<int> locked = new(); // equipados, mas sem atributos para usar
            public readonly int[] path = new int[All.Length]; // 0 sem melhoria, 1 ou 2
            public Bonus bonus;
            public bool Has(int power) => bar.Contains(power) || locked.Contains(power);
            public int Equipped => bar.Count + locked.Count;
        }

        // O save guarda "poder" (equipar) e "poder:1" / "poder:2" (melhoria escolhida).
        // Com attr, um grimório cujo requisito não é atendido fica bloqueado.
        public static State Read(IList<string> history, int[] attr = null)
        {
            var s = new State { bonus = Passives(attr) };
            if (history == null) return s;
            foreach (var entry in history)
            {
                int power = string.IsNullOrEmpty(entry) || entry.IndexOf(':') >= 0 ? -1 : Index(entry);
                if (power >= 0 && !s.Has(power) && s.Equipped < MaxButtons) (All[power].Meets(attr) ? s.bar : s.locked).Add(power);
            }
            foreach (var entry in history)
            {
                int colon = string.IsNullOrEmpty(entry) ? -1 : entry.IndexOf(':');
                int power = colon < 0 ? -1 : Index(entry.Substring(0, colon));
                if (power >= 0 && s.Has(power)) s.path[power] = entry.EndsWith(":2") ? 2 : 1;
            }
            return s;
        }
    }
}
