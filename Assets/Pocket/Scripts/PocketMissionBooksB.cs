using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // Books 5 to 8. Each entry only wires the shared modules together.
    public sealed partial class PocketGame
    {
        readonly HashSet<int> revealedAreas = new();
        readonly List<Vector3> warmHearths = new();
        Mission coreQuest, pageQuest;
        bool coreGear, scribePage;
        float flame;

        void RevealArea(int area) { revealedAreas.Add(area); mapVisited = -1; }

        void IceMissions()
        {
            var ice = Quest("5.1", "Bloco no Lago Congelado", "Empurre o bloco de gelo até a placa em 3 movimentos.", MissionRank.Mandatory, 1, 60);
            var puzzle = FindSlidePuzzle(4);
            if (puzzle != null) BuildSlidePuzzle(ice, puzzle);
            else
            {
                Vector3 from = Spot(4); var rail = PathBetween(from, SpotNear(from, 4, 12));
                var cube = Put(ice, "bloco de gelo", null, from, 1, "Empurrar bloco"); IceCube(cube);
                PushRail(ice, cube, rail, () => CompleteMission(ice));
            }

            var ember = Quest("5.2", "A Chama do Vigia", "Leve a tocha ao braseiro. Dano enfraquece a chama.", MissionRank.Optional, 2, 0, 25);
            Vector3 post = Spot(1); GameObject torch = null; int bruises = 0;
            var watcher = Put(ember, "vigia", "models/guardian", post, 1.5f, Talkative);
            Primitive(PrimitiveType.Sphere, "Gorro", post + Vector3.up * 1.5f, new Vector3(.6f, .34f, .6f), Ink("A8453C"), watcher.model.transform);
            watcher.use = () =>
            {
                if (flame > 0) { Say("A brasa ainda vive. O braseiro fica na ala sul.", 3); return; }
                flame = 100; bruises = missionDamageTaken;
                if (!ember.found) Advance(ember, "Leve esta brasa ao braseiro da ala sul. Evite apanhar!");
                if (!torch)
                {
                    torch = new GameObject("Tocha carregada"); torch.transform.SetParent(hero, false);
                    torch.transform.position = hero.position;
                    var stick = Primitive(PrimitiveType.Cylinder, "Cabo", hero.position + new Vector3(-.5f, .95f, 0), new Vector3(.09f, .42f, .09f), Ink("7A5234"), torch.transform);
                    stick.transform.rotation = Quaternion.Euler(0, 0, 14);
                    Tint(Primitive(PrimitiveType.Sphere, "Brasa", hero.position + new Vector3(-.6f, 1.5f, 0), new Vector3(.3f, .42f, .3f), Ink("FFA23D"), torch.transform), Ink("FFA23D"), true);
                    Lamp(hero.position + new Vector3(-.6f, 1.7f, 0), Ink("FFA23D"), 7, 3, torch.transform);
                }
                torch.SetActive(true);
            };
            var hearth = Put(ember, "braseiro", "worlds/brazier", Spot(7), 1.4f, "Acender braseiro");
            hearth.use = () =>
            {
                if (flame <= 0) { Say("O braseiro está frio. O vigia da ala oeste guarda uma brasa.", 3); return; }
                flame = 0; torch.SetActive(false); hearth.use = null; hearth.prompt = "";
                freezeProof = 9999; chill = 0; warmHearths.Add(hearth.position);
                Tint(Primitive(PrimitiveType.Sphere, "Fogo", hearth.position + Vector3.up * 1.35f, new Vector3(.6f, .8f, .6f), Ink("FF9A3D"), world), Ink("FF9A3D"), true);
                Lamp(hearth.position + Vector3.up * 2, Ink("FFA24A"), 10, 4, world);
                CompleteMission(ember);
            };
            ember.tick = _ =>
            {
                if (flame <= 0) return;
                if (missionDamageTaken > bruises)
                {
                    flame -= 25 * (missionDamageTaken - bruises); bruises = missionDamageTaken;
                    if (flame <= 0) { torch.SetActive(false); Say("A chama apagou. Volte ao vigia.", 4); return; }
                    Say($"A chama enfraqueceu: {flame:0}%", 2);
                }
                torch.transform.localScale = Vector3.one * Mathf.Lerp(.55f, 1, flame / 100);
            };

            var trout = Quest("5.3", "Pescaria no Buraco do Gelo", "Pesque no tempo certo.", MissionRank.Optional);
            Vector3 hole = Spot(4, true);
            var fishingHole = Put(trout, "buraco do gelo", null, hole, 1, "Pescar");
            Primitive(PrimitiveType.Cylinder, "Borda", hole + Vector3.up * .04f, new Vector3(2.2f, .04f, 2.2f), Ink("E8F7FF"), fishingHole.model.transform);
            Primitive(PrimitiveType.Cylinder, "Água", hole + Vector3.up * .07f, new Vector3(1.7f, .03f, 1.7f), Ink("1E4C78"), fishingHole.model.transform);
            fishingHole.use = () => { Discover(trout); StartBar("Buraco do Gelo", 1, .2f, 1, won =>
            {
                if (!won) { Say("A linha voltou vazia. Tente outra vez.", 3); return; }
                fishingHole.use = null; bool fish = Roll(2) == 1; trout.coins = fish ? 0 : 70;
                if (fish) health = MaxNow;
                CompleteMission(trout); Say(fish ? "Truta Cristalina! Vida cheia" : "Um baú gelado! +70 moedas", 5);
            }); };

            var pairs = Quest("5.4", "Pares da Geada", "Pise nas lajes e combine 3 pares de runas.", MissionRank.Optional, 3, 0, 20);
            string[] runes = { "A", "O", "X" }; Color[] hues = { Ink("6FD6FF"), Ink("C79BFF"), Ink("FFD36B") };
            var deck = Shuffled(6); var slabs = new Trigger[6]; var faces = new TextMesh[6]; int first = -1, wrongA = -1, wrongB = -1; float hide = 0;
            for (int i = 0; i < 6; i++)
            {
                int index = i, rune = deck[i] % 3; Vector3 p = Spot(6);
                var slab = slabs[i] = Put(pairs, "laje " + rune, null, p, 1); var disc = Slab(slab, Ink("9CC9DF"), 2.1f);
                faces[i] = Sign(slab.model.transform, p + Vector3.up * .14f, runes[rune], hues[rune], .3f, true); faces[i].gameObject.SetActive(false);
                slab.step = () =>
                {
                    if (hide > 0 || index == first) return;
                    pairs.found = true; faces[index].gameObject.SetActive(true); Chime(rune * 2);
                    if (first < 0) { first = index; if (pairs.step == 0) Say(pairs.text, 3); return; }
                    if (deck[first] % 3 != rune) { wrongA = first; wrongB = index; first = -1; hide = .9f; return; }
                    slabs[first].live = slab.live = false; Tint(disc, hues[rune], true); Tint(slabs[first].model.transform.GetChild(0).gameObject, hues[rune], true);
                    first = -1; Advance(pairs);
                };
            }
            pairs.target = () => first < 0 ? slabs.First(x => x.live).position :
                slabs.First(x => x.live && x != slabs[first] && x.tag == slabs[first].tag).position;
            pairs.nextLine = () => first < 0 ? "Pise em uma laje para revelar a runa." : "Pise na laje com a mesma runa.";
            pairs.tick = dt =>
            {
                if (hide <= 0) return;
                hide -= dt; if (hide > 0) return;
                faces[wrongA].gameObject.SetActive(false); faces[wrongB].gameObject.SetActive(false);
            };
            pairs.finish = () => AwardItem(false);

            var statue = Quest("5.5", "Estátua Congelada", "Quebre o gelo do guerreiro.", MissionRank.Event);
            Vector3 frozen = Spot(2); int cracks = 0; Trigger figure = null;
            figure = Put(statue, "estátua", "skeletons/Skeleton_Warrior", frozen, 1.7f);
            foreach (var (at, size) in new[] { (new Vector3(-.7f, 0, .25f), 1.7f), (new Vector3(.7f, 0, .2f), 1.5f), (new Vector3(0, 0, .7f), 2.1f) })
                Model("worlds/ice_spire", frozen + at, figure.model.transform, size, at.x * 90, maxFootprint: 1f);
            Model("dungeon/chest", frozen + new Vector3(0, 0, -1.05f), figure.model.transform, .7f, 0);
            figure.hit = () =>
            {
                Sfx("status_freeze"); Burst(frozen + Vector3.up, Ink("CFF2FF"), 7);
                if (++cracks < 3) { Discover(statue, $"O gelo rachou: {cracks}/3"); return; }
                Retire(figure);
                if (Roll(2) == 1) { DropChestLoot(frozen, false); AwardItem(false); CompleteMission(statue); return; }
                Ambush(statue, frozen, "*yeti"); Say("Um Yeti Furioso estava preso junto!", 4);
            };
            statue.tick = _ => { if (!Beaten(statue)) return; statue.coins = 50; AwardItem(true); CompleteMission(statue); };

            var owl = Quest("5.6", "Olhar da Coruja", "Pare e veja para onde a coruja olha.", MissionRank.Secret, 2);
            int yetiRoom = Array.FindIndex(book.areas, a => a.type == "mini"), vault = Array.FindIndex(book.areas, a => a.type == "tesouro");
            if (yetiRoom < 0) yetiRoom = 5;
            foreach (var (roost, room, name) in new[] { (1, yetiRoom, "do Yeti Ancião"), (7, vault, "do tesouro") })
            {
                Vector3 p = Spot(roost, true); var bird = Put(owl, "coruja " + room, null, p, 1);
                Model("bits/tree_dead_small", p + new Vector3(.55f, 0, .3f), bird.model.transform, 1.8f, 0, maxFootprint: 1.7f);
                var head = new GameObject("Coruja").transform; head.SetParent(bird.model.transform); head.position = p + Vector3.up * .95f;
                Animal(new Trigger { model = head.gameObject, position = head.position }, "coruja", 1.1f);
                Primitive(PrimitiveType.Cylinder, "Galho", p + new Vector3(.2f, .92f, .1f), new Vector3(.13f, .6f, .13f), Ink("6B4F3D"), bird.model.transform).transform.rotation = Quaternion.Euler(0, 0, 90);
                Vector3 gaze = Flat(ZoneCenter(room) - p).normalized; float glint = 0;
                owl.tick += dt =>
                {
                    if (!bird.live) return;
                    head.rotation = Quaternion.LookRotation(gaze); glint -= dt;
                    float range = Distance(p, hero.position);
                    if (range < 10 && glint <= 0) { glint = .8f; Mote(p + gaze * 1.7f + Vector3.up * 1.4f, Ink("FFF2B0"), 1.2f); }
                    if (range > 4 || stillTime < 1.5f) return;
                    bird.live = false; RevealArea(room);
                    for (int i = 1; i < 7; i++) Mote(p + gaze * i * 1.3f + Vector3.up, Ink("FFF2B0"), 3, .22f);
                    Advance(owl, "A coruja olha para a sala " + name + ". Marcada no mapa."); 
                };
            }

            var hare = Quest("5.7", "Passos da Lebre Branca", "Pise só onde a lebre pulou.", MissionRank.Secret, 1, 0, 25);
            Vector3 form = Spot(3), ledge = Spot(4, true); var hops = PathBetween(form, ledge); float drop = 0;
            var bunny = Put(hare, "lebre", null, form, 1); Animal(bunny, "lebre");
            Trigger hoard = null;
            hoard = Put(hare, "baú da lebre", "dungeon/chest", SpotNear(ledge, 4, 4), .95f, "Abrir baú", () => { Retire(hoard, false); Sfx("scene_chest"); DropChestLoot(hoard.position + Vector3.back * 1.2f, false); CompleteMission(hare); }); Conceal(hoard);
            var hop = Lead(bunny, hops, 4.2f, 7, () => { Reveal(hoard); Discover(hare, "A lebre achou uma saliência secreta."); }); hop.bob = .7f; hop.lost = 14; WakeGuide(hare, hop, 5);
            hop.pass = leg => { Mote(hops[leg] + Vector3.up * .08f, Ink("F6DFE6"), 8, .3f); };
            hare.tick += dt =>
            {
                if (!hop.active || hop.ended) return;
                drop -= dt; float off = hops.Take(hop.leg + 2).Min(p => Distance(p, hero.position));
                if (off < 2.9f || drop > 0) return;
                drop = 1.6f; Schedule(hero.position, Vector3.forward, 1.5f, 1.5f, .8f, 8 * DamageScale, false, false); Say("Gelo fino! Volte às pegadas da lebre.", 2);
            };

            var snow = Quest("5.8", "Boneco de Neve do Cartógrafo", "Ache cenoura, cachecol e pedrinhas.", MissionRank.Secret, 4);
            string[] bits = { "cenoura", "cachecol", "pedrinhas" }; string[] paint = { "F08A35", "C9474F", "2B2736" }; int[] rooms = { 1, 7, 6 };
            for (int i = 0; i < 3; i++)
            {
                var bit = KeyItem(snow, bits[i], null, Spot(rooms[i], true), 1, "Você achou: " + bits[i] + ".", () => Advance(snow));
                var shape = Primitive(i == 0 ? PrimitiveType.Capsule : i == 1 ? PrimitiveType.Cube : PrimitiveType.Sphere, bits[i], bit.position + Vector3.up * .25f, i == 0 ? new Vector3(.2f, .4f, .2f) : i == 1 ? new Vector3(.9f, .12f, .3f) : new Vector3(.32f, .24f, .32f), Ink(paint[i]), bit.model.transform);
                shape.transform.rotation = Quaternion.Euler(0, 30, i == 0 ? 70 : 0);
            }
            Vector3 fire = items.Where(x => x.kind == "fogueira").Select(x => x.position).DefaultIfEmpty(ZoneCenter(8)).First();
            Trigger mound = null;
            mound = Put(snow, "monte de neve", null, SpotNear(fire, -2, 4), 1, "Montar boneco", () =>
            {
                if (snow.step < 3) { if (snow.found) Say($"Faltam peças: {snow.step}/3", 3); else Say("Um monte de neve pela metade.", 3); return; }
                Retire(mound); Snowman(mound.position, world, 1); CompleteMission(snow); UnlockCosmetic("boneco_neve");
            });
            Primitive(PrimitiveType.Sphere, "Neve", mound.position + Vector3.up * .3f, new Vector3(1.1f, .8f, 1.1f), Ink("F4FAFF"), mound.model.transform);
        }

        void IceCube(Trigger prop)
        {
            var body = Primitive(PrimitiveType.Cube, "Bloco de gelo", prop.position + Vector3.up * .75f, new Vector3(1.7f, 1.5f, 1.7f), Ink("8FD8F5"), prop.model.transform);
            Tint(body, Ink("8FD8F5"), false);
            Primitive(PrimitiveType.Cube, "Neve", prop.position + Vector3.up * 1.53f, new Vector3(1.8f, .14f, 1.8f), Ink("F2FBFF"), prop.model.transform);
        }

        SlidingBlock slideBlock;
        void BuildSlidePuzzle(Mission mission, SlidingBlock block)
        {
            slideBlock = block; Vector3 At(Vector2Int k) => board.Center(board.Tiles[k]);
            var walk = block.start; missionSpots.Add(At(walk));
            foreach (var d in block.solution)
            {
                missionSpots.Add(At(walk - d)); var end = Slide(block, walk, d);
                while (walk != end) { walk += d; missionSpots.Add(At(walk)); }
            }
            var cube = block.prop = Put(mission, "bloco de gelo", null, At(block.start), 1, "Empurrar bloco"); IceCube(cube); cube.radius = 4.4f;
            var goal = Put(mission, "placa da ponte", null, At(block.plate), 1); Tint(Slab(goal, Ink("FFD36B"), 2.6f), Ink("FFD36B"), true);
            foreach (var stop in block.stops)
                if (board.Tiles.TryGetValue(stop, out var tile) && block.floor.Contains(stop)) { missionSpots.Add(board.Center(tile)); Model("worlds/stones", board.Center(tile), world, 1.25f, 20, maxFootprint: 2.6f); }
            void Restart() { block.cell = block.start; block.moves = 0; block.moving = false; MoveProp(cube, At(block.start)); }
            var reset = Put(mission, "reiniciar bloco", null, SpotNear(At(block.start), 4, 8), 1, "Reiniciar bloco", () => { Restart(); Sfx("ui_page"); }); Slab(reset, Ink("7C9BB5"), 1.5f);
            Sign(reset.model.transform, reset.position + Vector3.up * .15f, "R", parchment, .2f, true);
            cube.use = () =>
            {
                if (block.moving) return;
                var d = Cardinal(cube.position - hero.position); var end = Slide(block, block.cell, d);
                if (end == block.cell) { Say("O bloco não anda para esse lado.", 2); return; }
                block.moves++; block.cell = end; block.motionTo = At(end); block.moving = true; Sfx("hero_charge"); mission.found = true;
            };
            mission.target = () => cube.position;
            mission.tick = dt =>
            {
                if (!block.moving) return;
                MoveProp(cube, Vector3.MoveTowards(cube.position, block.motionTo, dt * 9));
                if ((cube.position - block.motionTo).sqrMagnitude > .001f) return;
                block.moving = false; Sfx("trap_rocks", .50f, .95f, 1.05f);
                if (block.cell == block.plate) { Retire(cube, false); CompleteMission(mission); return; }
                if (block.moves >= 3) { Restart(); Say("Três movimentos. O bloco voltou ao começo.", 3); }
                else Say($"Movimento {block.moves}/3", 2);
            };
        }

        void ForestMissions()
        {
            var round = Quest("6.1", "A Ronda do Coveiro", "Acompanhe o coveiro e acenda 3 lampiões.", MissionRank.Mandatory, 3, 65);
            Vector3 hut = Spot(1), mid = Spot(6), last = Spot(9);
            var trail = PathBetween(hut, mid); int one = Mathf.Max(2, trail.Count / 2), two = trail.Count - 1;
            trail.AddRange(PathBetween(mid, last).Skip(1)); int three = trail.Count - 1;
            var keeper = Put(round, "coveiro", "models/guardian", hut, 1.55f, Talkative);
            Primitive(PrimitiveType.Cylinder, "Aba", hut + Vector3.up * 1.52f, new Vector3(.9f, .04f, .9f), Ink("2E3245"), keeper.model.transform);
            Primitive(PrimitiveType.Cylinder, "Copa", hut + Vector3.up * 1.7f, new Vector3(.5f, .2f, .5f), Ink("2E3245"), keeper.model.transform);
            Tint(Primitive(PrimitiveType.Sphere, "Lanterna fria", hut + new Vector3(.55f, .8f, .2f), Vector3.one * .28f, Ink("8FD8FF"), keeper.model.transform), Ink("8FD8FF"), true);
            Lamp(hut + new Vector3(.5f, 1.7f, 0), Ink("8FD8FF"), 9, 3, keeper.model.transform);
            var lanterns = new Dictionary<int, Vector3>();
            foreach (int stop in new[] { one, two, three }) { lanterns[stop] = trail[stop] + new Vector3(1.3f, 0, .7f); Model("bits/post_lantern", lanterns[stop], world, 2.3f, 0, maxFootprint: 1.3f); }
            var patrol = Lead(keeper, trail, 3.6f, 7.5f, null, true);
            patrol.pass = leg =>
            {
                if (!lanterns.TryGetValue(leg, out var lamp)) return;
                patrol.pause = .8f; Lamp(lamp + Vector3.up * 2, Ink("FFC06A"), 9, 3.4f, world);
                Tint(Primitive(PrimitiveType.Sphere, "Lampião aceso", lamp + Vector3.up * 1.95f, Vector3.one * .26f, Ink("FFC06A"), world), Ink("FFC06A"), true);
                Advance(round, $"Lampião aceso: {round.step + 1}/3");
            };
            keeper.use = () => { keeper.use = null; keeper.prompt = ""; patrol.active = true; Discover(round, "Fique na minha luz. Ela segura metade do susto."); };
            round.target = () => keeper.position;
            round.tick = _ => { if (patrol.active && Distance(keeper.position, hero.position) < 6) lanternGuard = true; };
            round.finish = () => { fogDistance *= .55f; Say("A névoa do Ent Ancião se dissipou  ·  +65 moedas", 5); };

            var tracks = Quest("6.2", "Pegadas do Lobisomem", "Siga as pegadas sem pisar em galhos secos.", MissionRank.Optional, 1, 85, 25);
            Vector3 scent = Spot(2), lair = Spot(3, true); var prints = PathBetween(scent, lair); int noise = 0;
            Put(tracks, "pegadas", null, scent, 1).step = () => Discover(tracks);
            for (int i = 0; i < prints.Count; i++)
            {
                Vector3 on = prints[i], ahead = i + 1 < prints.Count ? prints[i + 1] - on : on - prints[i - 1], side = Vector3.Cross(Vector3.up, Flat(ahead).normalized);
                for (int j = 0; j < 2; j++)
                    Tint(Primitive(PrimitiveType.Cylinder, "Pegada", on + ahead * (j * .5f) + side * (j == 0 ? .28f : -.28f) + Vector3.up * .06f, new Vector3(.42f, .02f, .55f), Ink("8BE8D0"), world), Ink("8BE8D0"), true);
                if (i % 2 == 0 || i >= prints.Count - 1) continue;
                Vector3 p = on + side * (i % 4 == 1 ? 1.35f : -1.35f); Trigger twig = null;
                twig = Put(tracks, "galho", null, p, 1); twig.stepRadius = .85f;
                for (int j = 0; j < 3; j++) Primitive(PrimitiveType.Cylinder, "Galho", p + Vector3.up * .09f, new Vector3(.09f, .6f, .09f), Ink("9A6B45"), twig.model.transform).transform.rotation = Quaternion.Euler(0, j * 55, 90);
                twig.step = () =>
                {
                    Retire(twig); noise++;
                    if (noise == 2) { Ambush(tracks, hero.position, "lobisomem"); Discover(tracks, "Crac! O lobisomem acordou."); } else Discover(tracks, "Crac! Mais um galho e ele acorda.");
                };
            }
            Trigger charm = null;
            charm = Put(tracks, "amuleto do covil", "bits/ribcage", lair, 1.1f, "Pegar amuleto", () =>
            {
                if (tracks.foes.Any(f => f.hp > 0)) { Say("O lobisomem guarda o amuleto!", 3); return; }
                Retire(charm, false); CompleteMission(tracks);
            });
            Tint(Primitive(PrimitiveType.Sphere, "Amuleto", lair + new Vector3(0, .9f, -.5f), Vector3.one * .3f, Ink("8BE8D0"), charm.model.transform), Ink("8BE8D0"), true);

            var ring = Quest("6.3", "Círculo de Cogumelos", "Fique parado no anel por 3 segundos.", MissionRank.Event);
            Vector3 circle = Spot(2, true), glade = Spot(8, true); bool gone = false; float hum = 0;
            var fairy = Put(ring, "anel de cogumelos", null, circle, 1);
            for (int i = 0; i < 7; i++) { float a = i * Mathf.PI * 2 / 7; Model("worlds/night_shrooms", circle + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 1.55f, fairy.model.transform, .55f, i * 50, maxFootprint: .7f); }
            Lamp(circle + Vector3.up * 1.4f, Ink("8FE8C8"), 5, 1.6f, fairy.model.transform);
            var home = Put(ring, "anel de volta", null, SpotNear(glade, 8, 4), 1, "Voltar pelo anel", () => Travel(circle + Vector3.back * 2.2f, false));
            Tint(Slab(home, Ink("8FE8C8"), 1.8f), Ink("8FE8C8"), true); Conceal(home);
            ring.tick = dt =>
            {
                if (gone) { if (Beaten(ring)) { AwardItem(false); CompleteMission(ring); } return; }
                if (Distance(circle, hero.position) > 1.7f || stillTime <= .2f) return;
                hum -= dt; if (hum <= 0) { hum = .6f; Mote(circle + Vector3.up * (.4f + stillTime * .4f), Ink("8FE8C8")); Chime(Mathf.FloorToInt(stillTime * 2)); }
                if (stillTime < 3) return;
                gone = true; Discover(ring, "O anel girou o mundo..."); Travel(glade, false); Reveal(home);
                if (Roll(2) == 1)
                {
                    ring.crystals = 20; health = MaxNow; CompleteMission(ring); Say("Fonte secreta: vida cheia  +20 cristais", 5);
                    Tint(Primitive(PrimitiveType.Cylinder, "Fonte", glade + Vector3.up * .06f, new Vector3(2.6f, .05f, 2.6f), Ink("6FD6E8"), world), Ink("6FD6E8"), true); return;
                }
                foreach (var foe in Ambush(ring, glade, "minion", "minion", "minion")) Reskin(foe, "swamp/swamp_shrooms", 1.4f);
                Say("Cogumelos de Esporos! Defenda-se.", 4);
            };

            var crow = Quest("6.4", "Aviso do Corvo-Sentinela", "O corvo grasnou 3 vezes. Bata antes de abrir!", MissionRank.Secret);
            Vector3 lure = Spot(4); int caws = 0; float cawClock = 0; Trigger mimic = null;
            mimic = Put(crow, "baú do corvo", "dungeon/chest", lure, 1, "Abrir baú");
            var raven = new GameObject("Corvo").transform; raven.SetParent(mimic.model.transform); raven.position = lure + Vector3.up * .8f;
            Animal(new Trigger { model = raven.gameObject, position = raven.position }, "corvo", .9f);
            void Bite(bool surprise)
            {
                Retire(mimic); Discover(crow, surprise ? "Golpe surpresa no Mímico!" : "Era um Mímico!");
                var foe = Ambush(crow, lure, "*minion").FirstOrDefault(); if (foe == null) return;
                foe.body.position = lure; Reskin(foe, "dungeon/chest", 1.25f);
                foreach (float x in new[] { -.3f, 0, .3f }) Primitive(PrimitiveType.Cube, "Dente", lure + new Vector3(x, .72f, -.6f), new Vector3(.13f, .22f, .1f), Color.white, foe.body);
                if (surprise) { foe.hp *= .5f; ApplyFoeStun(foe, 3); SfxMonsterHit(); } else Receive(10, lure, foe);
            }
            mimic.use = () => Bite(false); mimic.hit = () => Bite(true);
            crow.tick = dt =>
            {
                if (Beaten(crow)) { DropChestLoot(lure, true); AwardItem(false); CompleteMission(crow); return; }
                if (!mimic.live || caws >= 3) return;
                cawClock -= dt; if (cawClock > 0 || Distance(lure, hero.position) > 7) return;
                caws++; cawClock = .75f; Say(new string('.', caws) + " Craa!", 1); Burst(lure + Vector3.up * 1.8f, Ink("3B3950"), 4);
            };

            var moths = Quest("6.5", "Mariposas das Árvores Vivas", "As mariposas rodeiam uma árvore que respira.", MissionRank.Secret);
            Vector3 bark = Spot(5); var tree = Put(moths, "árvore viva", "bits/tree_dead_large", bark, 3.1f, footprint: 2.8f); var swarm = new List<Transform>(); float woke = 0;
            for (int i = 0; i < 3; i++) { var moth = new Trigger { model = new GameObject("Mariposa"), position = bark }; moth.model.transform.SetParent(tree.model.transform); moth.model.transform.position = bark; Animal(moth, "mariposa"); swarm.Add(moth.model.transform); }
            void Wake(bool surprise)
            {
                Retire(tree); Discover(moths, surprise ? "Surpresa! A árvore era um Ent." : "A árvore acordou!");
                var foe = Ambush(moths, bark, "ent").FirstOrDefault(); if (foe == null) return;
                foe.body.position = bark; if (surprise) { foe.hp *= .5f; foe.stun = 3; }
            }
            tree.hit = () => Wake(true);
            moths.tick = dt =>
            {
                if (Beaten(moths)) { DropChestLoot(bark, true); CompleteMission(moths); return; }
                if (!tree.live) return;
                for (int i = 0; i < 3; i++) { float a = time * 1.6f + i * 2.1f; swarm[i].position = bark + new Vector3(Mathf.Cos(a) * 1.5f, .25f + Mathf.Sin(a * 2) * .3f, Mathf.Sin(a) * 1.5f); }
                woke = Distance(bark, hero.position) < 2.4f ? woke + dt : 0; if (woke > 2.5f) Wake(false);
            };

            var choir = Quest("6.6", "Roda dos Cogumelos Cantantes", "Pise nos cogumelos na ordem do eco.", MissionRank.Secret, 4);
            Color[] blues = { Ink("5FB4FF"), Ink("7F8CFF"), Ink("5FE0F0"), Ink("A98CFF") }; var caps = new Trigger[4]; var bulbs = new GameObject[4]; Sequence tune = null; float rest = 0;
            for (int i = 0; i < 4; i++)
            {
                int index = i; Vector3 p = Spot(7); var cap = caps[i] = Put(choir, "cogumelo " + i, null, p, 1);
                Primitive(PrimitiveType.Cylinder, "Pé", p + Vector3.up * .16f, new Vector3(.4f, .16f, .4f), Ink("E6EDF5"), cap.model.transform);
                bulbs[i] = Primitive(PrimitiveType.Sphere, "Chapéu", p + Vector3.up * .38f, new Vector3(1.25f, .5f, 1.25f), blues[i], cap.model.transform);
                cap.step = () => { if (!tune.heard) return; choir.found = true; PressSequence(tune, index); };
            }
            tune = MakeSequence(choir, caps, bulbs, blues, Shuffled(4), () => { CompleteMission(choir); UnlockCosmetic("esporos_azuis"); });
            Vector3 heart = (caps[0].position + caps[1].position + caps[2].position + caps[3].position) / 4;
            choir.target = () => !tune.heard ? heart : tune.keys[tune.order[Mathf.Min(tune.at,tune.order.Length-1)]].position;
            choir.nextLine = () => !tune.heard ? "Pare e observe a sequência." : tune.playing >= 0 ? "Aguarde o fim da sequência." : "Pise no próximo cogumelo.";
            choir.tick = dt =>
            {
                UpdateSequence(tune, dt); rest -= dt;
                if (tune.playing >= 0 || tune.at > 0 || rest > 0 || caps.Min(c => Distance(c.position, hero.position)) > 9 || stillTime < .8f) return;
                rest = 9; PlaySequence(tune);
            };
        }

        void VolcanoMissions()
        {
            var gates = Quest("7.1", "Comportas de Basalto", "Empurre o bloco a oeste e puxe a corrente a leste.", MissionRank.Mandatory, 2, 70);
            Vector3 quarry = Spot(8), socket = SpotNear(quarry, 8, 11);
            var basalt = Put(gates, "bloco de basalto", null, quarry, 1, "Empurrar bloco");
            Primitive(PrimitiveType.Cube, "Basalto", quarry + Vector3.up * .8f, new Vector3(1.8f, 1.6f, 1.8f), Ink("4A4048"), basalt.model.transform);
            Tint(Primitive(PrimitiveType.Cube, "Veio", quarry + Vector3.up * .8f, new Vector3(1.84f, .14f, 1.84f), Ink("FF7A3C"), basalt.model.transform), Ink("FF7A3C"), true);
            var plate = Put(gates, "encaixe", null, socket, 1); Tint(Slab(plate, Ink("FFB45A"), 2.6f), Ink("FFB45A"), true);
            basalt.radius = 2.8f; PushRail(gates, basalt, PathBetween(quarry, socket), () => Advance(gates, "Comporta oeste aberta. Falta a corrente a leste."));
            Trigger chain = null; gates.stage = () => basalt.live ? 0 : chain != null && chain.live ? 1 : 2;
            chain = Lever(gates, "corrente", Spot(6), () => { Retire(chain, false); Advance(gates, "Corrente puxada. Falta o bloco a oeste."); }); chain.prompt = "Puxar corrente";
            gates.target = () => basalt.live && (!chain.live || Distance(basalt.position, hero.position) < Distance(chain.position, hero.position)) ? basalt.position : chain.position;

            coreGear = false;
            var forge = coreQuest = Quest("7.2", "Peças do Autômato", "Traga uma engrenagem de núcleo ao Fole-Manso.", MissionRank.Optional, 2);
            Vector3 shop = Spot(1); var bellows = Put(forge, "fole-manso", "worlds/automaton", shop, 1.6f, Talkative);
            bellows.use = () =>
            {
                if (!coreGear) { Discover(forge, "Perdi uma engrenagem! Autômatos e salamandras engolem essas coisas."); return; }
                bellows.use = null; forgeBonus = true; CompleteMission(forge); Say("Forja portátil: +15% de dano até o fim da fase", 5);
                Model("worlds/lava_anvil", shop + new Vector3(1.5f, 0, .6f), world, .9f, 0, maxFootprint: 1.3f);
            };

            var magma = Quest("7.3", "Pescaria de Obsidiana", "Puxe quando a pepita brilhar.", MissionRank.Optional, 1, 95, 20);
            Vector3 shore = Spot(5, true); var pit = Put(magma, "poço de lava", null, shore, 1, "Pescar na lava");
            Primitive(PrimitiveType.Cylinder, "Borda", shore + Vector3.up * .05f, new Vector3(2.3f, .05f, 2.3f), Ink("4A4048"), pit.model.transform);
            Tint(Primitive(PrimitiveType.Cylinder, "Lava", shore + Vector3.up * .09f, new Vector3(1.75f, .03f, 1.75f), Ink("FF7A2E"), pit.model.transform), Ink("FF7A2E"), true);
            pit.use = () => { Discover(magma); StartBar("Pescaria de Obsidiana", 1.5f, .18f, 1, won => { if (!won) { Say("A pepita afundou. Tente de novo.", 3); return; } pit.use = null; CompleteMission(magma); }); };

            var anvil = Quest("7.4", "A Bigorna Amaldiçoada", "Um pacto: menos vida, golpes em chamas.", MissionRank.Event);
            var cursed = Put(anvil, "bigorna", "worlds/lava_anvil", Spot(8, true), 1.2f, "Tocar a bigorna"); Tint(Slab(cursed, Ink("D8402E"), 2.3f), Ink("D8402E"), true);
            cursed.use = () => { Discover(anvil); Talk("Bigorna Amaldiçoada", "Perca 20% da vida máxima nesta fase. Seus golpes passam a queimar.", ("Aceitar", () => { cursed.use = null; CurseAnvil(); CompleteMission(anvil); Say("Seus golpes agora queimam", 4); }), ("Recuar", null)); };

            var spark = Quest("7.5", "Caminho da Lagartixa de Fogo", "Siga as pedras que a lagartixa acende.", MissionRank.Secret, 1, 0, 35);
            Vector3 nook = Spot(7), islet = Spot(7, true); var stones = PathBetween(nook, islet); var gecko = Put(spark, "lagartixa", null, nook, 1); Animal(gecko, "lagartixa", 1.1f);
            Trigger cache = null; cache = Put(spark, "cristais da ilhota", "worlds/crystal", SpotNear(islet, 7, 4), 1.5f, "Pegar cristais", () => { Retire(cache); CompleteMission(spark); }); Conceal(cache);
            var run = Lead(gecko, stones, 4.6f, 7, () => { Reveal(cache); Discover(spark, "As pedras seguras levam a uma ilhota de cristais."); }); run.lost = 14; WakeGuide(spark, run, 5);
            run.pass = leg => Tint(Primitive(PrimitiveType.Cylinder, "Pedra segura", stones[leg] + Vector3.up * .05f, new Vector3(1.5f, .05f, 1.5f), Ink("E8884A"), world), Ink("E8884A"), true);

            var bowl = Quest("7.6", "Boliche do Tatu de Cinzas", "Bata de leve no tatu.", MissionRank.Secret, 1, 75);
            Vector3 lane = Spot(6, true), pins = SpotNear(lane, 6, 14); var tatu = Put(bowl, "tatu", null, lane, 1); Animal(tatu, "tatu", 1.15f);
            var crates = new List<GameObject>(); foreach (float x in new[] { -.8f, 0, .8f }) crates.Add(Model(x == 0 ? "dungeon/barrel_large" : "dungeon/box_stacked", pins + new Vector3(x, 0, Mathf.Abs(x)), world, 1.2f, x * 30, maxFootprint: 1.1f));
            var ball = Lead(tatu, PathBetween(lane, pins), 11, 999, () => { foreach (var crate in crates) if (crate) crate.SetActive(false); Boom(pins); CompleteMission(bowl); Say("Strike! +75 moedas", 4); }); ball.bob = .25f;
            tatu.hit = () => { tatu.hit = null; ball.active = true; Sfx("hero_charge"); };

            var gold = Quest("7.7", "O Anel no Rio de Lava", "Um anel sussurra o seu nome.", MissionRank.Secret);
            Vector3 rock = Spot(3, true); var band = Put(gold, "anel", null, rock, 1, "Tocar o anel");
            Primitive(PrimitiveType.Cylinder, "Pedra", rock + Vector3.up * .3f, new Vector3(1.1f, .3f, 1.1f), Ink("4A4048"), band.model.transform);
            for (int i = 0; i < 10; i++) { float a = i * Mathf.PI / 5; Tint(Primitive(PrimitiveType.Sphere, "Anel", rock + new Vector3(Mathf.Cos(a) * .24f, 1 + Mathf.Sin(a) * .24f, 0), Vector3.one * .12f, Ink("FFD24A"), band.model.transform), Ink("FFD24A"), true); }
            band.use = () => { Discover(gold); Talk("O Anel", "Ele é bonito, é seu e quer muito ser guardado. A lava está logo ali.", ("Jogar na lava", () =>
            {
                Retire(band); CompleteMission(gold); UnlockCosmetic("aura_brasa");
                for (int i = 0; i < 5; i++) Burst(rock + new Vector3((i - 2) * 1.3f, 2.4f + i % 2, 0), Ink(i % 2 == 0 ? "FFD24A" : "FF6B4A"), 8);
            }), ("Guardar", () => Say("O anel escorrega do bolso e volta à pedra. Suspeito.", 4))); };
        }

        void DropCoreGear(Vector3 point)
        {
            if (coreQuest == null || !coreQuest.Active || coreGear || coreQuest.props.Any(p => p.tag == "engrenagem" && p.live)) return;
            KeyItem(coreQuest, "engrenagem", "bits/Parts_Cog", point, .7f, "Engrenagem de núcleo! O Fole-Manso procura uma dessas.", () => { coreGear = true; if (coreQuest.step == 0) Advance(coreQuest, "Leve a engrenagem ao Fole-Manso."); });
        }

        void DropScribePage(Vector3 point)
        {
            if (pageQuest == null || !pageQuest.Active || scribePage || pageQuest.props.Any(p => p.tag == "página do escriba" && p.live)) return;
            KeyItem(pageQuest, "página do escriba", "worlds/tower_page", point, .8f, "Página do Escriba recuperada.", () => { scribePage = true; Advance(pageQuest); });
        }

        void TowerMissions()
        {
            var seals = Quest("8.1", "Os Três Selos de Tinta", "Ache 2 tomos e toque os pedestais na ordem do tapete.", MissionRank.Mandatory, 5, 80);
            Color[] inks = { Ink("4F8BE8"), Ink("D9534F"), Ink("E8B33D") }; var stands = new Trigger[3]; var gems = new GameObject[3]; var order = Shuffled(3); Sequence press = null; int tomes = 0;
            foreach (int area in new[] { 2, 5 })
            {
                var tome = KeyItem(seals, "tomo " + area, "models/book", Spot(area), .9f, "Tomo de tinta recuperado.", () => { tomes++; Advance(seals, tomes < 2 ? "Falta mais um tomo." : "Toque os pedestais na ordem do tapete."); });
                Tint(Slab(tome, Ink("8E6BD8"), 1.5f), Ink("8E6BD8"), true);
            }
            Vector3 rug = Spot(9); var carpet = Primitive(PrimitiveType.Cube, "Tapete", rug + Vector3.up * .04f, new Vector3(3.4f, .05f, 1.5f), Ink("7A3148"), world);
            for (int i = 0; i < 3; i++)
            {
                int index = i; Vector3 p = Spot(9);
                Tint(Primitive(PrimitiveType.Cylinder, "Ordem " + (i + 1), rug + new Vector3(i - 1, .09f, 0), new Vector3(.75f, .03f, .75f), inks[order[i]], world), inks[order[i]], true);
                Sign(carpet.transform.parent, rug + new Vector3(i - 1, .16f, 0), (i + 1).ToString(), Ink("2A1D35"), .13f, true);
                stands[i] = Put(seals, "pedestal " + i, "dungeon/pillar_decorated", p, 1.05f, "Tocar pedestal", footprint: 1.2f);
                gems[i] = Primitive(PrimitiveType.Sphere, "Selo", p + Vector3.up * 1.3f, Vector3.one * .5f, inks[i], stands[i].model.transform);
                stands[i].use = () => { if (tomes < 2) { Say("Os pedestais pedem 2 tomos de tinta.", 3); return; } PressSequence(press, index); };
            }
            press = MakeSequence(seals, stands, gems, inks, order, () => { foreach (var stand in stands) Retire(stand, false); CompleteMission(seals); }); press.before = 2;
            seals.target = () => tomes < 2 ? seals.props.Where(p => p.live && p.tag.StartsWith("tomo")).OrderBy(p => Distance(p.position, hero.position)).First().position : stands[order[Mathf.Min(press.at, 2)]].position;

            scribePage = false; bool scribe = false;
            var pages = pageQuest = Quest("8.2", "As Páginas do Rascunho", "Recupere 2 páginas: uma com o Escriba, outra na estante.", MissionRank.Optional, 3, 0, 25);
            var draft = Put(pages, "rascunho", "worlds/tower_page", Spot(1), 1.5f, Talkative); draft.radius = 2.6f;
            draft.use = () =>
            {
                if (pages.step < 2) { Discover(pages, "Me arrancaram 2 páginas! O Escriba levou uma. A outra virou marcador na estante."); return; }
                draft.use = null; mapRevealed = true; mapVisited = -1; CompleteMission(pages); Say("O mapa inteiro da Torre foi revelado  +25 cristais", 5);
            };
            Trigger shelf = null; shelf = Put(pages, "estante da página", "dungeon/shelf_small_candles", Spot(6, true), 1.5f, "Vasculhar estante", () => { Retire(shelf, false); Advance(pages, "Página da estante recuperada."); });
            pages.tick = _ =>
            {
                if (!pages.found || scribe || scribePage || fighting >= 0 || Distance(ZoneCenter(4), hero.position) > 11 || pages.props.Any(p => p.tag == "página do escriba")) return;
                scribe = true; Ambush(pages, ZoneCenter(4), "*livro"); Say("O Escriba! Ele tem a página.", 3);
            };

            var oracle = Quest("8.3", "O Dado do Bibliotecário", "Role 11 ou mais no d20.", MissionRank.Optional);
            var talker = Put(oracle, "livro falante", "worlds/bookling", Spot(8), 1.3f, "Falar com o livro");
            talker.use = () =>
            {
                Discover(oracle); if (blessings.Count == 0) { Say("Volte com uma bênção ativa. Eu só aposto com material de qualidade.", 4); return; }
                Talk("O Bibliotecário", "Role 11 ou mais e dobro uma bênção sua. Menos que isso, eu troco por outra e pago 30 moedas.", ("Rolar", () => RollD20("Dado do Bibliotecário", value =>
                {
                    talker.use = null;
                    if (value >= 11) { DoubleBlessing(); CompleteMission(oracle); Say("Bênção dobrada: " + BoonName(doubledBlessing), 5); }
                    else { var old = blessings.ToArray(); SwapBlessing(); oracle.coins = 30; CompleteMission(oracle); Say("Bênção trocada: " + BoonName(blessings.Except(old).DefaultIfEmpty(old[0]).First()) + "  +30 moedas", 5); }
                })), ("Agora não", null));
            };

            var forbidden = Quest("8.4", "O Livro Proibido", "Magia forte por 45 segundos ou 2 salas.", MissionRank.Event);
            Vector3 lectern = Spot(5, true); var tomeOfDoom = Put(forbidden, "livro proibido", "dungeon/pillar_decorated", lectern, .9f, "Abrir livro", footprint: 1.2f);
            var floating = Model("models/book", lectern + Vector3.up * 1.35f, tomeOfDoom.model.transform, .75f, 25); Lamp(lectern + Vector3.up * 2, Ink("B46BFF"), 6, 2.4f, tomeOfDoom.model.transform);
            tomeOfDoom.use = () => { tomeOfDoom.use = null; if (floating) floating.SetActive(false); Discover(forbidden); StartGrimoire(); Ambush(forbidden, lectern, "livro", "livro", "*morcego"); CompleteMission(forbidden); Say("Magia proibida no botão Skill por 45 s. Eles mordem!", 5); };

            var quill = Quest("8.5", "Rascunho da Pena e Tinteiro", "Repita a ordem que a pena desenhou.", MissionRank.Secret, 3);
            Color[] marks = { Ink("6FA8FF"), Ink("7FE0B0"), Ink("FF9ACB") }; string[] glyphs = { "+", "=", "%" }; var glyphKeys = new Trigger[3]; var glyphLamps = new GameObject[3]; Sequence script = null; float pauseInk = 0;
            for (int i = 0; i < 3; i++)
            {
                int index = i; Vector3 p = Spot(6); glyphKeys[i] = Put(quill, "runa " + i, null, p, 1, "Tocar runa");
                glyphLamps[i] = Slab(glyphKeys[i], marks[i], 1.9f); Sign(glyphKeys[i].model.transform, p + Vector3.up * .15f, glyphs[i], Ink("2A1D35"), .28f, true);
                glyphKeys[i].use = () => { if (!script.heard) { Say("A runa está seca. Alguém devia desenhar a ordem.", 3); return; } Discover(quill, "Runas acesas na ordem da pena."); PressSequence(script, index); };
            }
            Vector3 inkwell = Spot(6); var pen = Put(quill, "pena", null, inkwell, 1); Animal(pen, "pena"); Vector3 penGoal = inkwell;
            var safe = SecretWall(quill, "cofre da torre", Spot(6, true), () => { AwardItem(false); CompleteMission(quill); }, false);
            script = MakeSequence(quill, glyphKeys, glyphLamps, marks, Shuffled(3), () => secretOpeners[safe]());
            quill.target = () => !script.heard ? inkwell : script.keys[script.order[Mathf.Min(script.at,script.order.Length-1)]].position;
            quill.nextLine = () => !script.heard ? "Pare e observe a sequência." : script.playing >= 0 ? "Aguarde o fim da sequência." : "Toque a próxima runa.";
            quill.tick = dt =>
            {
                UpdateSequence(script, dt); pauseInk -= dt;
                penGoal = script.playing > 0 ? glyphKeys[script.order[script.playing - 1]].position : inkwell;
                MoveProp(pen, Vector3.MoveTowards(pen.position, penGoal, dt * 14));
                if (script.playing < 0 && script.at == 0 && pauseInk <= 0 && Distance(inkwell, hero.position) < 6 && stillTime > .6f) { pauseInk = 8; PlaySequence(script); }
            };

            var note = Quest("8.6", "Bilhete da Coruja de Origami", "Desdobre o bilhete.", MissionRank.Secret);
            Vector3 nest = Spot(4, true); var paper = Put(note, "coruja de origami", null, nest, 1, "Desdobrar coruja");
            var red = Primitive(PrimitiveType.Cube, "Livro vermelho", nest + Vector3.up * .22f, new Vector3(1.25f, .3f, .9f), Ink("B8363B"), paper.model.transform); red.transform.rotation = Quaternion.Euler(0, 24, 7);
            var bird2 = new GameObject("Coruja").transform; bird2.SetParent(paper.model.transform); bird2.position = nest + Vector3.up * .4f; Animal(new Trigger { model = bird2.gameObject, position = bird2.position }, "origami", 1.1f);
            paper.use = () => Talk("Bilhete dobrado", "\"O Cartógrafo mapeou o mundo inteiro e se perde indo ao banheiro. Olhe a estante do seu quarto.\"", ("Guardar bilhete", () => { Retire(paper); CompleteMission(note); UnlockCosmetic("corujinha_ombro"); }));
        }
    }
}
