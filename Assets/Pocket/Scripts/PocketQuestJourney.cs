using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        // The opening leaf is outside the indexed mission/prop lists so older runs keep their IDs.
        Mission firstLeaf;
        Vector3 arrival;
        GameObject leafModel;
        bool Opening => firstLeaf != null && firstLeaf.Active;
        static readonly (string name, string line)[] LostLeaves = {
            ("O nome riscado", "Uma mão miúda riscou o próprio nome da lista dos mortos. A última letra ainda mancha seus dedos."),
            ("Tinta na correnteza", "As águas trouxeram de volta uma carta do herborista. Duas marcas na dobra cheiram a musgo e resina."),
            ("O turno que não acabou", "Alguém anotou a saída de todos os mineiros. No verso, as mesmas mãos pedem que ninguém feche o túnel."),
            ("A sombra do meio-dia", "Ao meio-dia, a sombra do templo caiu para os três lados. O guardião desenhou os reflexos antes de perder a vista."),
            ("A última brasa", "A vigia desenhou um lago no verso da escala de inverno. Sob a fina camada de gelo há uma placa de bronze."),
            ("O quarto lampião", "Três luzes guiam a ronda. Se uma quarta responder entre as árvores, diz a letra do coveiro, apague a sua."),
            ("Cinzas no inventário", "O livro da fundição lista duas comportas e uma única ordem. Se a forja respirar sozinha, fechem ambas."),
            ("A margem do mundo", "A folha reproduz a sala onde você está. No lugar da saída, o Cartógrafo desenhou três gotas de tinta.")
        };

        void PrepareFirstLeaf()
        {
            arrival = hero.position;
            var path = PathBetween(arrival, ZoneCenter(1));
            var spot = path.Where(p => Distance(p, arrival) >= 10 && board.Tiles[Board.Key(p)].area <= 0)
                .OrderBy(p => Mathf.Abs(Distance(p, arrival) - 14)).FirstOrDefault();
            if (Distance(spot, arrival) < 10 || !path.Contains(spot) || path.Count < 3)
                spot = OpenSpots(0, 1.5f).Select(t => board.Center(t)).Where(p => Distance(p, arrival) >= 10)
                    .OrderBy(p => Mathf.Abs(Distance(p, arrival) - 14) + .2f * Distance(p,ZoneCenter(1))).First();
            var leaf = LostLeaves[selectedBook];
            firstLeaf = new Mission {id = $"{selectedBook+1}.0", title = leaf.name, origin = spot, goal = 1,
                rank = MissionRank.Optional, text = "Aproxime-se da folha dourada para ler a pista."};
            leafModel = new GameObject("Folha perdida");
            leafModel.transform.SetParent(world);
            leafModel.transform.position = spot;
            var page = Model("worlds/tower_page", spot + Vector3.up * .55f, leafModel.transform, 1.1f, 25, true, 1.3f);
            if (page) TintRenderers(page, Ink("FFDF86"));
            else Primitive(PrimitiveType.Cube, "Carta", spot + Vector3.up * .65f, new Vector3(.7f,1,.05f), golden, leafModel.transform);
            AddQuestFloorBeacon(leafModel.transform, spot, "folha");
            routeReach = null;
        }

        void FinishFirstLeaf()
        {
            firstLeaf.found = firstLeaf.done = mandatory.found = true;
            firstLeaf.step = 1;
            if (leafModel) leafModel.SetActive(false);
            runDirty = true;
        }

        void CheckFirstLeaf()
        {
            if (!Opening || !hero || mode != 1 || time < 3 || Distance(arrival, hero.position) < 5) return;
            firstLeaf.found = true;
            // A player who took a different exit can still read the leaf in the diary.
            if (currentArea == 0 && (Distance(firstLeaf.origin, hero.position) > 2.8f ||
                Mathf.Abs(firstLeaf.origin.y - hero.position.y) > 1.7f)) return;
            FinishFirstLeaf();
            Sfx("ui_page");
            Say(firstLeaf.title + "  ·  Pista guardada no diário", 3);
        }

        IEnumerable<Mission> JournalQuests() => missions.Append(firstLeaf).Where(m => m != null && m.found);

        readonly struct QuestHint
        {
            public readonly Vector3 at;
            public readonly string line, prerequisite;
            public readonly bool wide; // "?" over a wide area, not over the exact object.
            public QuestHint(Vector3 point, string action, string first = null, bool area = false)
            { at = point; line = action; prerequisite = first; wide = area; }
        }

        HashSet<Vector2Int> routeReach;
        int routeState;
        bool RouteOpen(Vector3 point)
        {
            int state = MandatoryDone ? 1 : 0;
            for (int i = 0; i < book.quests.Length; i++)
                if (delivered.Contains(i)) state |= 2 << i;
            int boss = Array.FindIndex(book.areas, a => a.type == "chefe");
            if (cleared.Contains(boss)) state |= 1 << 16;
            if (fighting >= 0 && !cleared.Contains(fighting)) state |= (fighting + 1) << 18;
            if (routeReach == null || routeState != state)
            {
                routeReach = MacroWalkable(Board.Key(arrival),GateOpen);
                routeState = state;
            }
            return routeReach.Contains(Board.Key(point));
        }

        // Gate locks use the map's own source -> relic -> pedestal data.
        QuestHint? GateHint(Vector3 destination)
        {
            if (RouteOpen(destination)) return null;
            for (int i = 0; i < book.quests.Length; i++)
            {
                if (delivered.Contains(i)) continue;
                var q = book.quests[i];
                string need = q.item;
                if (carried.Contains(i))
                {
                    var altar = items.Find(p => p.kind == "pedestal" && p.id == i && !p.used);
                    if (altar != null && RouteOpen(altar.position))
                        return new QuestHint(altar.position, $"Encaixe {need} no pedestal em {book.areas[q.pedestal].name}.", need);
                    continue;
                }
                var drop = items.Find(p => p.kind == "relíquia" && p.id == i && !p.used);
                if (drop != null && RouteOpen(drop.position))
                    return new QuestHint(drop.position, $"Recolha {need} e leve ao pedestal.", need);
                var center = ZoneCenter(q.source);
                if (!RouteOpen(center) || cleared.Contains(q.source)) continue;
                var area = book.areas[q.source];
                var chest = items.Find(p => p.area == q.source && p.kind == "baú" && !p.used);
                if (chest != null && area.type == "bau")
                    return new QuestHint(chest.position, $"Abra o baú em {area.name} para revelar {need}.", need);
                if (area.type == "enigma")
                {
                    // Puzzle: lead to the room, never to the right plate.
                    if (puzzleArea == q.source && plateOrder != null && plateIndex < plateOrder.Length)
                        return new QuestHint(center, $"Pise as placas na ordem das luzes ({plateIndex+1}/{plateOrder.Length}).", need);
                    return new QuestHint(center, $"Vá até {area.name} e observe a ordem das luzes.", need);
                }
                return new QuestHint(center, $"Vença os guardiões em {area.name} para recuperar {need}.", need);
            }
            return null;
        }

        // One decision drives the pointer, journal, toast and dialogue.
        QuestHint NextHint(Mission requested)
        {
            if (requested == firstLeaf) return new QuestHint(firstLeaf.origin, firstLeaf.text);
            var m = RequiredMission(requested);
            if (fighting >= 0 && !cleared.Contains(fighting))
            {
                if (foes.Any(f => f.hp > 0 && f.body && !f.summoned))
                    return new QuestHint(ZoneCenter(fighting), "Derrote os inimigos para liberar a passagem.", book.areas[fighting].name);
            }
            var hint = DirectHint(m);
            var gate = GateHint(hint.at);
            if (gate.HasValue) return gate.Value;
            hint = VeilSecret(m, hint);
            return m != requested ? new QuestHint(hint.at, hint.line, m.title) : hint;
        }

        // Secrets: a "?" over the area, never over the exact object. Combat and escort keep the exact arrow.
        QuestHint VeilSecret(Mission m, QuestHint exact)
        {
            if (m.rank != MissionRank.Secret) return exact;
            if (m.foes.Any(f => f.hp > 0 && f.body) || guides.Exists(g => g.prop.owner == m && !g.ended && g.active)) return exact;
            float turn = m.id.Sum(c => c * 31) % 360 * Mathf.Deg2Rad;
            var shift = new Vector3(Mathf.Cos(turn), 0, Mathf.Sin(turn)) * SecretOffset;
            return new QuestHint(exact.at + shift, "Algo está escondido por aqui. Explore a área marcada.", exact.prerequisite, true);
        }
        const float SecretOffset = 2.2f, SecretRadius = 3.6f;

        QuestHint DirectHint(Mission m)
        {
            if (m.foes.Any(f => f.hp > 0 && f.body))
                return new QuestHint(m.origin, "Derrote os inimigos da emboscada.");
            var guide = guides.Find(g => g.prop.owner == m && !g.ended);
            if (guide != null && guide.active)
                return new QuestHint(guide.prop.position, m.id switch {
                    "1.2" => "Escolte o escudeiro até a saída da ala.",
                    "2.6" => "Siga as libélulas até o baú.",
                    "3.1" => "Fique junto do vagonete até a barreira.",
                    "3.2" => "Proteja o carrinho até a oficina.",
                    "4.2" => "Escolte o explorador até o próximo obelisco.",
                    "6.1" => "Acompanhe o coveiro até o próximo lampião.",
                    _ => m.text });
            Trigger Find(string tag) => m.props.Find(p => p.live && p.tag == tag);
            Trigger Closest(string prefix) => m.props.Where(p => p.live && p.tag.StartsWith(prefix))
                .OrderByDescending(p => RouteOpen(p.position)).ThenBy(p => Distance(p.position, hero.position)).FirstOrDefault();
            QuestHint At(Trigger p, string action) => new QuestHint(p?.position ?? m.origin, action);
            var story = StoryStep(m);
            switch (m.id)
            {
                case "1.2": return m.step == 0 ? At(Find("cadeado"), "Golpeie o cadeado para libertar o escudeiro.")
                    : At(Find("escudeiro"), "Escolte o escudeiro e escolha a recompensa.");
                case "1.3": return !m.found ? At(Find("fantasma"),"Fale com o fantasma do aprendiz.")
                    : m.step == 0 ? At(Find("caixão certo"),"Abra o caixão cercado de velas.")
                    : At(Find("fantasma"),"Devolva o amuleto ao fantasma.");
                case "1.5": return At(Find("baú vigiado"),"Caminhe devagar e abra o baú sem acordar o gigante.");
                case "2.2": return !m.found || m.step >= 3 ? At(Find("herborista"), m.step >= 3 ?
                    "Entregue as ervas ao herborista." : "Converse com o herborista.")
                    : At(Closest("erva "), $"Colha a próxima erva no Ninho dos Slimes ({m.step}/3).");
                case "2.3":
                    if (Find("baú das pontes") is Trigger prize) return At(prize,"Abra o baú que emergiu das pontes.");
                    if (Closest("ponte ") is Trigger plank) return At(plank,"Pise na próxima ponte antes que afunde.");
                    return At(Find("alavanca das pontes"),"Puxe a alavanca para erguer as pontes.");
                case "2.4":
                    if (!cleared.Contains(7)) return new QuestHint(ZoneCenter(7), "Vença a Bruxa do Lodo antes de usar o caldeirão.", "A Bruxa do Lodo");
                    if (journal.gold < 1 && items.Find(i => i.kind == "baú" && !i.used) is Interactive treasure)
                        return new QuestHint(treasure.position,"Procure uma moeda no baú para o caldeirão.","Uma moeda");
                    return At(Find("caldeirão"),"Jogue uma moeda no caldeirão da Bruxa.");
                case "2.5": return At(Find("poça"),"Pesque na poça e puxe quando o peixe saltar.");
                case "2.6": return m.step > 0 ? At(Find("toco"),"Leve o peixe-lama ao toco ao lado do baú.")
                    : guide == null ? At(Find("baú das libélulas"),"Abra o baú das libélulas.") : At(guide.prop,"Aproxime-se das libélulas.");
                case "3.2": return !m.found ? At(Find("prospector"),"Converse com o prospector.") :
                    At(Find("carrinho de minério"),"Empurre o carrinho de minério.");
                case "3.4": return At(Find("barril aceso"),"Empurre o barril aceso contra o cristal.");
                case "3.5": return Find("canário")?.use != null ? At(Find("canário"),"Leve a gaiola do canário.")
                    : At(Find("parede falsa"),"Golpeie a parede onde o canário canta mais forte.");
                case "4.1": // Puzzle: lead to the mirrors as a group, not to a particular one.
                    var mirrors = m.props.Where(p => p.live && p.tag.StartsWith("espelho")).ToList();
                    return new QuestHint(mirrors.Count > 0 ? mirrors.Aggregate(Vector3.zero, (sum, p) => sum + p.position) / mirrors.Count : m.origin,
                        $"Gire os espelhos até o feixe ficar dourado ({m.step}/3).");
                case "4.7": return m.step < 3 ? At(Closest("fragmento "), $"Recolha os pedaços do mapa ({m.step}/3).")
                    : At(Find("gato dourado"),"Toque o gato dourado na sala do enigma.");
                case "5.2": return flame > 0 ? At(Find("braseiro"),"Acenda o braseiro antes que a chama se apague.")
                    : At(Find("vigia"),"Peça uma brasa ao vigia.");
                case "5.8": return m.step < 3 ? At(m.props.Find(p => p.live && p.tag != "monte de neve"),"Recolha a próxima peça para o boneco.")
                    : At(Find("monte de neve"),"Monte o boneco perto da fogueira.");
                case "6.2": return !m.found ? At(Find("pegadas"),"Examine as pegadas.") : At(Find("amuleto do covil"),"Evite os galhos e recolha o amuleto do covil.");
                case "7.1": return Find("corrente") is Trigger chain ? At(chain,"Puxe a corrente na Linha de Fundição.") :
                    At(Find("bloco de basalto"),"Empurre o basalto até o encaixe.");
                case "7.2":
                    if (coreGear || !m.found) return At(Find("fole-manso"),coreGear ? "Entregue a engrenagem ao Fole-Manso." : "Fale com o Fole-Manso.");
                    if (Find("engrenagem") is Trigger cog) return At(cog,"Recolha a engrenagem de núcleo.");
                    var carrier = foes.Find(f => f.hp > 0 && f.body && f.data.id is "salamandra" or "automato");
                    return new QuestHint(carrier != null ? carrier.body.position : ZoneCenter(1),"Derrote um autômato ou uma salamandra.");
                case "8.2":
                    if (!m.found || m.step >= 2) return At(Find("rascunho"), m.found ? "Devolva as páginas ao Rascunho." : "Fale com o Rascunho.");
                    if (Find("página do escriba") is Trigger paper) return At(paper,"Recolha a página do Escriba.");
                    if (Find("estante da página") is Trigger shelf) return At(shelf,"Vasculhe a estante na Página da Noite.");
                    return new QuestHint(ZoneCenter(4),"Procure o Escriba no centro da Página do Sol.");
            }
            if (m.target != null) return new QuestHint(m.target(), m.nextLine?.Invoke() ?? story);
            if (guide != null) return At(guide.prop,story);
            var p = m.props.Find(x => x.live && (x.use != null || x.hit != null || x.step != null));
            return At(p ?? m.props.Find(x => x.live), story);
        }
    }
}
