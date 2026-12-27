using System.Collections.Generic;

namespace PocketDungeon
{
    // Árvore de build: 21 poderes (3 níveis), 15 fusões, 4 botões. Cada nível do herói vale uma escolha.
    // Sem dependência de cena: os testes usam direto.
    public static class PocketTree
    {
        public const int MaxLevel = 15, MaxButtons = 4, Powers = 21;

        public sealed class Father { public string name, color; }
        public sealed class Power
        {
            public string id, branch, name, desc, more, last;
            public int father;
            public float cooldown;
            public string Line(int level) => level == 1 ? desc : level == 2 ? more : last;
        }
        public sealed class Fusion { public int a, b; public string name, desc; public float cooldown; }

        public static readonly Father[] Fathers =
        {
            new() { name = "Guerreiro", color = "E8743B" }, new() { name = "Paladino", color = "E8C75A" },
            new() { name = "Mago", color = "8C7BFF" }, new() { name = "Shaman", color = "35B8E8" },
            new() { name = "Caçador", color = "8FCB4A" }, new() { name = "Ladino", color = "3FC9A0" },
            new() { name = "Bruxo", color = "D1459A" }
        };

        static Power P(string id, string branch, string name, float cd, string desc, string more, string last)
            => new() { id = id, branch = branch, name = name, cooldown = cd, desc = desc, more = more, last = last };

        public static readonly Power[] All = Build(
            P("ap", "Armas Pesadas", "Corte Giratório", 6f, "Gira e atinge todos ao redor.", "Giro Duplo: segunda volta, mais fraca.", "Puxão: arrasta os inimigos para você."),
            P("es", "Escudo", "Muralha", 12f, "Reduz 40% do dano por 5 s.", "Devolve parte do dano.", "Anda sem perder o bloqueio."),
            P("vg", "Vigor", "Segundo Fôlego", 16f, "Recupera vida quando ferido.", "Continua curando por 8 s.", "Teimosia: se for morrer, usa sozinho uma vez por sala."),
            P("pr", "Protetor", "Martelo da Justiça", 8f, "Arremessa um martelo que atordoa.", "Salta para um segundo alvo.", "Atordoa por mais tempo."),
            P("cb", "Combatente", "Golpe Sagrado", 6f, "Golpe que cura um pouco.", "Acerta em arco.", "Cura muito mais."),
            P("sc", "Sacerdócio", "Toque Curativo", 10f, "Cura rápida.", "Pode curar em dobro.", "Deixa um pequeno escudo."),
            P("ar", "Arcano", "Míssil Arcano", 3f, "Rápido e barato.", "Três de uma vez.", "Os mísseis seguem o alvo."),
            P("fg", "Fogo", "Bola de Fogo", 7f, "Explode e queima.", "Duas bolas menores.", "Explosão Maior: pega o dobro da área."),
            P("ge", "Gelo", "Nova Congelante", 10f, "Congela quem está perto.", "Congela por mais tempo.", "Os congelados explodem."),
            P("rs", "Restauração", "Chuva Restauradora", 15f, "Cura quem está na área por 6 s.", "Remove veneno.", "A chuva segue você."),
            P("el", "Elementais", "Raio Encadeado", 8f, "Salta até 3 inimigos.", "Salta até 6.", "Atordoa no último salto."),
            P("or", "Orbes", "Orbe de Fogo", 14f, "Totem flutuante que queima quem chega perto.", "O orbe persegue.", "Cresce a cada morte."),
            P("pc", "Precisão", "Tiro Perfurante", 6f, "Atravessa em linha.", "Faz sangrar.", "Ignora armadura."),
            P("cd", "Cadência", "Rajada", 7f, "4 disparos.", "7 disparos.", "Atira andando."),
            P("fu", "Furacão", "Furacão", 14f, "Gira disparando e perfura.", "Puxa os inimigos.", "Move-se com você."),
            P("sg", "Sangramento", "Dança de Lâminas", 9f, "Cortes que fazem sangrar.", "Mais cortes.", "Cura com o sangramento."),
            P("vn", "Veneno", "Frasco Tóxico", 11f, "Nuvem que envenena e deixa lento.", "Os inimigos quase param.", "Reduz a armadura."),
            P("so", "Sombras", "Bomba de Fumaça", 14f, "Você some e ganha esquiva.", "Cega quem está dentro.", "Recarrega muito mais rápido."),
            P("mn", "Magia Negra", "Raio Negro", 7f, "Dano direto alto.", "Devolve vida.", "Atinge dois alvos."),
            P("md", "Maldições", "Terror", 12f, "Atordoa por 2 s.", "Atinge o grupo.", "Atordoa por mais tempo."),
            P("mt", "Meteoros", "Chuva de Meteoros", 18f, "Meteoros caem por 5 s.", "Mais meteoros.", "A chuva segue o inimigo."));

        static Power[] Build(params Power[] list)
        {
            for (int i = 0; i < list.Length; i++) list[i].father = i / 3;
            return list;
        }

        public static int Index(string id)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].id == id) return i;
            return -1;
        }

        static Fusion F(string a, string b, string name, float cd, string desc)
            => new() { a = Index(a), b = Index(b), name = name, cooldown = cd, desc = desc };

        // A ordem importa: ao completar o nível 3, vale a primeira fusão possível.
        public static readonly Fusion[] Fusions =
        {
            F("ap", "fg", "Fúria em Chamas", 16f, "Luta envolto em fogo e a arma incendeia."),
            F("es", "ge", "Muralha Glacial", 15f, "Escudo de gelo que congela quem encostar."),
            F("es", "pr", "Falange Sagrada", 12f, "Avança com um escudo de luz e atordoa."),
            F("cb", "mn", "Lâmina Profana", 15f, "A arma une luz e trevas e ignora armadura."),
            F("sc", "rs", "Maré da Alvorada", 14f, "Onda de luz e água que fere e cura."),
            F("vg", "rs", "Coração da Montanha", 18f, "Fica enorme e regenera parado."),
            F("ar", "pc", "Flecha Arcana", 8f, "Disparo que atravessa tudo e explode."),
            F("fg", "mt", "Fim dos Tempos", 20f, "Uma rocha em chamas negras cai na sala."),
            F("ge", "fu", "Furacão de Gelo", 15f, "Gira disparando lâminas de gelo."),
            F("el", "cd", "Rajada Trovejante", 9f, "Quatro disparos que saltam como raio."),
            F("or", "so", "Totem da Névoa", 17f, "Um orbe solta névoa e esconde você."),
            F("sg", "ap", "Carnificina", 11f, "Giro pesado que faz todos sangrarem."),
            F("vn", "fg", "Pira Tóxica", 13f, "A nuvem de veneno explode em fogo."),
            F("so", "ar", "Passo Fantasma", 8f, "Teletransporte que deixa uma sombra explosiva."),
            F("md", "pr", "Sentença do Carrasco", 14f, "Marca o alvo e o martelo o derruba.")
        };

        public struct Slot { public bool fusion; public int index; public string Id => (fusion ? "f:" : "t:") + index; }

        public sealed class State
        {
            public readonly int[] level = new int[Powers];
            public readonly int[] fusedIn = new int[Powers];
            public readonly List<Slot> bar = new();
            public int chosen;
            public bool Fused(int fusion) => fusedIn[Fusions[fusion].a] == fusion;
            public bool CanChoose(int power, int heroLevel)
                => power >= 0 && power < Powers && chosen < Points(heroLevel) && level[power] < 3
                   && (level[power] > 0 || bar.Count < MaxButtons);
        }

        public static int Points(int heroLevel) => heroLevel < 1 ? 1 : heroLevel > MaxLevel ? MaxLevel : heroLevel;

        public static State Read(IList<string> history, int heroLevel = MaxLevel)
        {
            var s = new State();
            for (int i = 0; i < Powers; i++) s.fusedIn[i] = -1;
            if (history == null) return s;
            foreach (var id in history)
            {
                int p = Index(id);
                if (!s.CanChoose(p, heroLevel)) continue;
                s.chosen++;
                if (++s.level[p] == 1) s.bar.Add(new Slot { index = p });
                if (s.level[p] != 3) continue;
                for (int f = 0; f < Fusions.Length; f++)
                {
                    var fusion = Fusions[f];
                    int other = fusion.a == p ? fusion.b : fusion.b == p ? fusion.a : -1;
                    if (other < 0 || s.level[other] < 3 || s.fusedIn[other] >= 0 || s.fusedIn[p] >= 0) continue;
                    s.fusedIn[p] = s.fusedIn[other] = f;
                    int first = s.bar.FindIndex(x => !x.fusion && (x.index == p || x.index == other));
                    s.bar.RemoveAll(x => !x.fusion && (x.index == p || x.index == other));
                    s.bar.Insert(first, new Slot { fusion = true, index = f });
                    break;
                }
            }
            return s;
        }
    }
}
