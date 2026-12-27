using System;
using System.Collections.Generic;

namespace PocketDungeon
{
    // Build: até 4 poderes de qualquer classe, cada um com 1 de 2 melhorias,
    // e um bônus para quem leva 2 ou 4 poderes da mesma classe.
    public static class PocketTree
    {
        public const int MaxLevel = 15, MaxButtons = 4, ClassCount = 3, SpecsPerClass = 3, PowersPerSpec = 4;
        public const int PerClass = SpecsPerClass * PowersPerSpec;

        // Nível que abre cada botão de combate e cada melhoria.
        public static readonly int[] SlotLevel = { 1, 2, 4, 6 };
        public static readonly int[] UpgradeLevel = { 8, 10, 12, 14 };

        public sealed class Class { public string name, color, pair, full; }
        public sealed class Spec { public string name; public int cls; }

        // Bônus somados das classes. Frações: .08f = 8%.
        public struct Bonus
        {
            public float damage, attack, magic, crit, critDamage, health, armor, evade, move, rate, cooldown;
            public float lifesteal, regen, reflect, healing, killHeal, castBarrier, castHeal;
            public float burnHit, slowHit, stunHit, bleedHit, chainHit;
            public float vsBurn, vsSlow, vsStun, execute;
            public bool secondWind;
        }

        public sealed class Power
        {
            public string id, name, desc, icon, tag;
            public string[] pathName, pathDesc;
            public int index, spec;
            public float cooldown;
            public int Class => index / PerClass;
        }

        public static readonly Class[] Classes =
        {
            new() { name = "Guerreiro", color = "C79C6E", pair = "+15% de vida máxima", full = "-10% de dano recebido e escapa da morte uma vez por sala" },
            new() { name = "Mago", color = "40C7EB", pair = "+15% de poder mágico", full = "poderes recarregam 15% mais rápido" },
            new() { name = "Xamã", color = "3D8BFF", pair = "regenera vida e cura 20% mais", full = "ataques podem soltar raios em cadeia" }
        };

        public static readonly Spec[] Specs =
        {
            new() { name = "Armas", cls = 0 }, new() { name = "Fúria", cls = 0 }, new() { name = "Proteção", cls = 0 },
            new() { name = "Fogo", cls = 1 }, new() { name = "Gelo", cls = 1 }, new() { name = "Arcano", cls = 1 },
            new() { name = "Elemental", cls = 2 }, new() { name = "Aperfeiçoamento", cls = 2 }, new() { name = "Restauração", cls = 2 }
        };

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
                P("meteoro", "Meteoro", 20f, "spell_sk3", "Uma rocha em brasa cai do céu sobre o alvo.",
                    "Cataclismo", "Um impacto muito mais forte.", "Chuva", "Três meteoros menores caem depois."),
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
                    "Transbordar", "Recupera 45% da vida.", "Tromba d'Água", "Salta mais longe e fere o dobro.")
            };
            for (int i = 0; i < all.Length; i++)
            {
                all[i].index = i;
                all[i].spec = i / PowersPerSpec;
                all[i].tag = Specs[all[i].spec].name;
            }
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
            public readonly List<int> bar = new(); // índices dos poderes, na ordem dos botões
            public readonly int[] path = new int[All.Length]; // 0 sem melhoria, 1 ou 2
            public int upgrades;
            public Bonus bonus;
            public bool Has(int power) => bar.Contains(power);
            public int ClassCountOf(int cls)
            {
                int n = 0;
                foreach (int p in bar) if (All[p].Class == cls) n++;
                return n;
            }
        }

        public static int Open(int[] levels, int heroLevel)
        {
            int n = 0;
            while (n < levels.Length && heroLevel >= levels[n]) n++;
            return n;
        }

        // O save guarda "poder" (equipar) e "poder:1" / "poder:2" (melhoria); reler valida botões e níveis.
        public static State Read(IList<string> history, int heroLevel = MaxLevel)
        {
            var s = new State();
            if (history == null) return s;
            int slots = Open(SlotLevel, heroLevel), upgrades = Open(UpgradeLevel, heroLevel);
            foreach (var entry in history)
            {
                if (string.IsNullOrEmpty(entry)) continue;
                int colon = entry.IndexOf(':');
                int power = Index(colon < 0 ? entry : entry.Substring(0, colon));
                if (power < 0) continue;
                if (colon < 0) { if (!s.Has(power) && s.bar.Count < slots) s.bar.Add(power); continue; }
                int path = entry.EndsWith(":2") ? 2 : 1;
                if (!s.Has(power) || (s.path[power] == 0 && s.upgrades >= upgrades)) continue;
                if (s.path[power] == 0) s.upgrades++;
                s.path[power] = path;
            }
            int war = s.ClassCountOf(0), mage = s.ClassCountOf(1), shaman = s.ClassCountOf(2);
            if (war >= 2) s.bonus.health = .15f;
            if (war >= 4) { s.bonus.armor = .10f; s.bonus.secondWind = true; }
            if (mage >= 2) s.bonus.magic = .15f;
            if (mage >= 4) s.bonus.cooldown = .15f;
            if (shaman >= 2) { s.bonus.regen = .005f; s.bonus.healing = .20f; }
            if (shaman >= 4) s.bonus.chainHit = .15f;
            return s;
        }
    }
}
