using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    // Books 1 to 4. Each entry only wires the shared modules together.
    public sealed partial class PocketGame
    {
        const string Talkative = "Falar";
        bool mudFish;
        int riddleAnswer;

        void CryptMissions()
        {
            var key = Quest("1.1", "Chave do Ossário", "Ache a chave no beco leste e abra o portão do Rei.", MissionRank.Mandatory, 2, 35);
            bool hasKey = false;
            Trigger lockGate = null;
            var ossuary = KeyItem(key, "chave", null, Spot(2), 1, "Chave do Ossário recuperada.", () => { hasKey = true; Advance(key, "Leve a chave ao portão do Rei."); });
            KeyShape(ossuary, Ink("FFD468"));
            lockGate = Put(key, "portão", "dungeon/sword_shield", MainSeal(), 1.1f, "Abrir portão", () =>
            {
                if (!hasKey) { Discover(key, "Trancado. A chave está no beco leste."); return; }
                Retire(lockGate); Sfx("scene_door"); Advance(key);
            });
            key.target = () => hasKey ? lockGate.position : ossuary.position;

            var squire = Quest("1.2", "O Escudeiro Medroso", "Quebre o cadeado e leve o escudeiro à sala segura.", MissionRank.Optional, 2);
            Vector3 cell = Spot(4);
            var boy = PutNpc(squire, "escudeiro", "npc_escudeiro", "adventurers/Rogue", cell, .6f, 1.3f); // v15: KayKit squire, Hi3D swap point
            var bars = new GameObject("Cela").transform; bars.SetParent(world);
            // v15: an open-top iron cell (the Godot cage has a solid roof that hides the squire from the camera).
            Color iron = Ink("6F6B78");
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2 / 14;
                Primitive(PrimitiveType.Cylinder, "Barra", cell + new Vector3(Mathf.Cos(a) * .95f, 1.05f, Mathf.Sin(a) * .95f), new Vector3(.07f, 1.05f, .07f), iron, bars);
            }
            for (int i = 0; i < 14; i++)
            {
                float a = (i + .5f) * Mathf.PI * 2 / 14; var at = new Vector3(Mathf.Cos(a) * .95f, 0, Mathf.Sin(a) * .95f);
                foreach (float h in new[] { .12f, 2.08f })
                {
                    var ring = Primitive(PrimitiveType.Cube, "Aro", cell + at + Vector3.up * h, new Vector3(.45f, .09f, .1f), Ink("4D4A55"), bars);
                    ring.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(at.x, at.z) * Mathf.Rad2Deg, 0);
                }
            }
            Primitive(PrimitiveType.Cylinder, "Base da cela", cell + Vector3.up * .03f, new Vector3(2.1f, .03f, 2.1f), Ink("3E3A40"), bars);
            bool free = false;
            var road = PathBetween(cell, SpotNear(ZoneCenter(8), 8, 5));
            var walk = Lead(boy, road, 3.2f, 8, () => { PlayLote1("squire_talk", 0.86f, 0.98f, 1.02f); Talk("Escudeiro", "Cheguei inteiro! Leve um presente para o Rei Esqueleto.",
                ("Poção de cura", () => { squireGift = 1; CompleteMission(squire); }),
                ("Escudo +20", () => { squireGift = 2; CompleteMission(squire); })); }, true);
            Trigger padlock = null;
            void Release(string line)
            {
                if (free) return;
                free = true; Retire(padlock); bars.gameObject.SetActive(false); boy.use = null; boy.prompt = "";
                walk.active = true; Sfx("scene_door"); PlayLote1("squire_saved", 0.90f, 0.98f, 1.02f); Advance(squire, line);
            }
            padlock = Put(squire, "cadeado", null, cell + new Vector3(0, 0, -1.05f), 1);
            {
                var lockRoot = padlock.model.transform; Vector3 lp = padlock.position + Vector3.up * .95f;
                Tint(Primitive(PrimitiveType.Cube, "Cadeado", lp, new Vector3(.36f, .32f, .16f), Ink("E2B04C"), lockRoot), Ink("E2B04C"), true);
                Primitive(PrimitiveType.Cube, "Fechadura", lp + new Vector3(0, -.02f, -.085f), new Vector3(.07f, .12f, .02f), Ink("2A2018"), lockRoot);
                var shackle = Primitive(PrimitiveType.Cylinder, "Argola", lp + Vector3.up * .22f, new Vector3(.26f, .025f, .26f), Ink("B9B4AA"), lockRoot);
                shackle.transform.rotation = Quaternion.Euler(90, 0, 0);
                Primitive(PrimitiveType.Cylinder, "Corrente", lp + Vector3.up * .5f, new Vector3(.05f, .3f, .05f), Ink("6D6A78"), lockRoot);
            }
            int blows = 0;
            padlock.hit = () => { if (++blows >= 2) Release("Livre! Fique perto dele até a sala segura."); else { Discover(squire, "O cadeado cedeu um pouco."); Sfx("scene_lever"); } };
            boy.use = () => { if (cleared.Contains(3)) Release("A chave do Carcereiro serviu. Leve-o à sala segura."); else { PlayLote1("squire_scared", 0.88f, 0.98f, 1.02f); Discover(squire, "Me tira daqui! Bata no cadeado ou traga a chave do Carcereiro."); } };

            var memory = Quest("1.3", "A Lembrança do Aprendiz", "Ache o amuleto no caixão com velas e devolva ao fantasma.", MissionRank.Optional, 2);
            bool amulet = false;
            var ghost = PutNpc(memory, "fantasma", "npc_aprendiz", "worlds/ghost", Spot(1), 1f, 1.85f);
            ghost.use = () =>
            {
                if (!amulet) { PlayLote1("apprentice_ghost_talk", 0.88f, 0.98f, 1.02f); Discover(memory, "Meu amuleto ficou no caixão marcado por velas..."); return; }
                PlayLote1("apprentice_ghost_farewell", 0.92f, 0.98f, 1.02f);
                Retire(ghost); undeadBonus = true; CompleteMission(memory); Say("+15% de dano contra mortos-vivos até o fim da fase", 5);
            };
            int marked = UnityEngine.Random.Range(0, 3);
            for (int i = 0; i < 3; i++)
            {
                bool right = i == marked; Trigger coffin = null;
                Vector3 p = Spot(6);
                coffin = Put(memory, right ? "caixão certo" : "caixão", "bits/coffin_decorated", p, .9f, "Abrir caixão", () =>
                {
                    if (!memory.found) { Say("Um lamento mantém a tampa fechada.", 3); return; }
                    Retire(coffin, false);
                    if (!right) { Say("Só poeira.", 2); return; }
                    amulet = true; Advance(memory, "Amuleto achado. Volte ao fantasma."); Sfx("ui_coin");
                }, footprint: 2.4f);
                if (right) Model("dungeon/candle_triple", p + new Vector3(.9f, 0, -.7f), coffin.model.transform, .6f, 0);
            }

            var bells = Quest("1.4", "Os Sinos da Catacumba", "Ouça a lápide e toque os sinos na mesma ordem.", MissionRank.Optional, 3, 50, 12);
            Color[] tones = { Ink("E05A5A"), Ink("5AB8E0"), Ink("F0C24B") };
            var bellKeys = new Trigger[3]; var bellLamps = new GameObject[3];
            Sequence song = null;
            var stone = Put(bells, "lápide musical", "bits/gravestone", Spot(3), 1.3f, "Ouvir", () => { Discover(bells); PlaySequence(song); });
            for (int i = 0; i < 3; i++)
            {
                int index = i; Vector3 p = Spot(3);
                bellKeys[i] = Put(bells, "sino " + i, null, p, 1, "Tocar sino", () =>
                {
                    if (!song.heard) { Discover(bells, "O sino pede uma ordem. Ouça a lápide."); PlayBellNote(index); return; }
                    PressSequence(song, index);
                });
                var root = bellKeys[i].model.transform;
                Primitive(PrimitiveType.Cube, "Viga", p + Vector3.up * 1.75f, new Vector3(1.2f, .13f, .16f), Ink("6B4A35"), root);
                foreach (float x in new[] { -.55f, .55f }) Primitive(PrimitiveType.Cube, "Poste", p + new Vector3(x, .88f, 0), new Vector3(.13f, 1.75f, .13f), Ink("6B4A35"), root);
                bellLamps[i] = Primitive(PrimitiveType.Sphere, "Sino", p + Vector3.up * 1.25f, new Vector3(.62f, .7f, .62f), tones[i], root);
                Primitive(PrimitiveType.Cylinder, "Aba do sino", p + Vector3.up * .98f, new Vector3(.74f, .05f, .74f), Ink("C9963E"), root);
            }
            var sideCrypt = SecretWall(bells, "cripta lateral", Spot(3, true), () => CompleteMission(bells), false);
            song = MakeSequence(bells, bellKeys, bellLamps, tones, Shuffled(3), () => secretOpeners[sideCrypt]());
            bells.target = () => stone.position; // puzzle: leads to the tombstone, never to the right bell
            bells.nextLine = () => !song.heard ? "Ouça a lápide musical." : song.playing >= 0 ? "Escute a sequência até o fim." : $"Repita a melodia: sino {Mathf.Min(song.at + 1, 3)} de 3.";
            bells.tick = dt => UpdateSequence(song, dt);

            var sleeper = Quest("1.5", "Dorminhoco de Ossos", "Ande devagar até o baú. Não acorde o gigante.", MissionRank.Optional);
            Vector3 bed = Spot(6);
            var giant = Put(sleeper, "gigante", "skeletons/Skeleton_Warrior", bed, 2.5f, footprint: 3.4f);
            giant.model.transform.rotation = Quaternion.Euler(-78, 25, 0); giant.model.transform.position = bed + Vector3.up * .35f;
            var snore = Sign(world, bed + Vector3.up * 2.1f, "Z z z", Ink("BFD8FF"), .22f);
            Trigger bounty = null;
            bounty = Put(sleeper, "baú vigiado", "dungeon/chest", SpotNear(bed, 6, 4), .95f, "Abrir devagar", () =>
            {
                Retire(bounty, false); Sfx("scene_chest"); AwardItem(false); CompleteMission(sleeper); Burst(bounty.position + Vector3.up, Ink("FFD27A"));
            });
            float noise = 0;
            sleeper.tick = dt =>
            {
                float range = Mathf.Min(Distance(bed, hero.position), Distance(bounty.position, hero.position));
                snore.color = new Color(.75f, .85f, 1, .55f + Mathf.Sin(time * 2) * .4f);
                if (range < 9 && !sleeper.found) Discover(sleeper);
                if (range > 5.5f || foes.Count > 0) { noise = 0; return; }
                noise = Loud ? noise + dt : Mathf.Max(0, noise - dt);
                if (noise < .35f) return;
                giant.model.SetActive(false); snore.gameObject.SetActive(false);
                Fail(sleeper, "O gigante acordou! O baú se trancou."); Ambush(sleeper, bed, "*guerreiro"); PlayLote1("sleeper_wake", 1.02f, 0.98f, 1.02f);
            };


            var golden = Quest("1.6", "O Caixão Dourado", "Sobreviva à emboscada do caixão.", MissionRank.Event);
            Trigger casket = null; Vector3 shrine = Spot(5);
            casket = Put(golden, "caixão dourado", "bits/coffin_decorated", shrine, 1.05f, "Abrir caixão dourado", () =>
            {
                casket.use = null; Discover(golden, "Emboscada! Sobreviva."); Ambush(golden, shrine, "rato", "rato", "rato", "morcego", "morcego"); Sfx("scene_door");
            }, footprint: 2.6f);
            Tint(Slab(casket, Ink("F2C14E"), 2.7f), Ink("F2C14E"), true);
            TintRenderers(casket.model, Ink("F2C14E")); GoldenCoffinFx(casket.model.transform, shrine);
            golden.tick = _ => { if (Beaten(golden)) { AwardItem(true); CompleteMission(golden); } };

            var candle = Quest("1.7", "Guia do Escaravelho-Vela", "Siga a luz pequena e quebre a rachadura.", MissionRank.Secret, 1, 0, 25);
            Vector3 crack = Spot(7, true), nest = Spot(7);
            var fake = SecretWall(candle, "rachadura", crack, () => CompleteMission(candle));
            var beetles = new List<Trigger>();
            for (int i = 0; i < 3; i++)
            {
                var beetle = Put(candle, "escaravelho " + i, null, i == 0 ? nest : SpotNear(nest, 7, 4), 1);
                Animal(beetle, "besouro", .9f); beetles.Add(beetle);
                beetle.hit = () => { beetle.model.SetActive(false); Fail(candle, "A luz do escaravelho se apagou."); };
            }
            var pilot = Lead(beetles[0], PathBetween(nest, crack), 2.1f, 8, () =>
            {
                foreach (var beetle in beetles) beetle.hit = null;
                Discover(candle, "O escaravelho parou diante de uma rachadura."); fake.radius = 3;
            });
            WakeGuide(candle, pilot, 5);

            var dice20 = Quest("1.8", "O Dado Esquecido do Mestre", "Bata na lápide do dado.", MissionRank.Secret, 3);
            Trigger tomb = null; Vector3 grave = Spot(4, true);
            tomb = Put(dice20, "lápide do dado", "bits/gravestone", grave, 1.25f);
            Sign(tomb.model.transform, grave + new Vector3(0, .85f, -.42f), "20", Ink("8B2F47"), .11f);
            tomb.hit = () =>
            {
                Sfx("trap_rocks", .50f, .95f, 1.05f); Burst(grave + Vector3.up, Ink("C9C2B5"), 5);
                if (++dice20.step < 3) return;
                Retire(tomb);
                Model("dungeon/table_medium_decorated_A", grave, world, 1.05f, 0, maxFootprint: 2.2f);
                for (int i = 0; i < 3; i++) Model("dungeon/stool", grave + Quaternion.Euler(0, i * 120, 0) * Vector3.back * 1.5f, world, .5f, i * 120);
                CompleteMission(dice20); UnlockCosmetic("capa_quadriculada");
            };
        }

        void SwampMissions()
        {
            mudFish = false;
            var seals = Quest("2.1", "Os Dois Selos das Ilhas", "Traga os selos de Musgo e Âmbar aos pedestais centrais.", MissionRank.Mandatory, 4, 45);
            string[] names = { "Selo de Musgo", "Selo de Âmbar" }; int[] isles = { 2, 5 }; Color[] shades = { Ink("7FC45A"), Ink("F2A93B") };
            var held = new bool[2]; var seal = new Trigger[2]; var altar = new Trigger[2];
            for (int i = 0; i < 2; i++)
            {
                int index = i;
                seal[i] = KeyItem(seals, names[i], null, Spot(isles[i]), 1, names[i] + " recuperado.", () => { held[index] = true; Advance(seals, names[index] + ": leve ao pedestal central."); });
                var sealModel = Model("worlds/seal", seal[i].position + Vector3.up * .25f, seal[i].model.transform, .8f, 20 + i * 140);
                if (sealModel) { TintRenderers(sealModel, Color.Lerp(shades[i], Color.white, .25f)); Tint(Primitive(PrimitiveType.Cylinder, names[i] + " brilho", seal[i].position + Vector3.up * .05f, new Vector3(1.1f, .02f, 1.1f), shades[i], seal[i].model.transform), shades[i], true); }
                else
                {
                    Tint(Primitive(PrimitiveType.Cylinder, names[i], seal[i].position + Vector3.up * .7f, new Vector3(.75f, .09f, .75f), shades[i], seal[i].model.transform), shades[i], true);
                    seal[i].model.transform.GetChild(0).rotation = Quaternion.Euler(65, 0, 0);
                }
                altar[i] = Put(seals, "pedestal " + i, "worlds/pedestal", Spot(1), 1.0f, "Encaixar selo");
                Slab(altar[i], shades[i], 1.8f);
                altar[i].use = () =>
                {
                    if (!held[index]) { Say($"Falta o {names[index]}.", 3); return; }
                    Retire(altar[index], false); Advance(seals);
                    var lit = Model("worlds/seal", altar[index].position + Vector3.up * 1.0f, world, .75f, 0);
                    if (lit) TintRenderers(lit, Color.Lerp(shades[index], Color.white, .35f));
                    else Tint(Primitive(PrimitiveType.Cylinder, "Selo aceso", altar[index].position + Vector3.up * 1.05f, new Vector3(.7f, .07f, .7f), shades[index], world), shades[index], true);
                    Glow(altar[index].position + Vector3.up * 1.6f, shades[index], 4.5f, 1.4f);
                };
            }
            seals.target = () =>
            {
                if (!seal.Any(s => s.live)) for (int i = 0; i < 2; i++) if (held[i] && altar[i].live) return altar[i].position;
                return seal.Where(s => s.live).Select(s => s.position).DefaultIfEmpty(altar[0].position).First();
            };
            seals.stage = () => seal[0].live ? 0 : seal[1].live ? 1 : 2;

            var cure = Quest("2.2", "O Antídoto do Herborista", "Colha 3 ervas do lodo e volte ao herborista.", MissionRank.Optional, 4, 0, 18);
            var herbalist = PutNpc(cure, "herborista", "npc_herborista", "adventurers/Mage", Spot(1), .62f, 1.5f); // v15: KayKit herbalist, Hi3D swap point
            herbalist.use = () =>
            {
                if (cure.step < 3) { Discover(cure, "Traga 3 ervas da ilha oeste. Faço um frasco contra o ácido."); return; }
                herbalist.use = null; acidFlask = true; CompleteMission(cure);
            };
            for (int i = 0; i < 3; i++)
            {
                var herb = KeyItem(cure, "erva " + i, "polytope/PT_Poppy_02", Spot(2), .95f, "Erva colhida.", () => Advance(cure));
                Tint(Slab(herb, Ink("8BD45F"), .9f), Ink("8BD45F"), true);
            }

            var planks = Quest("2.3", "Pontes que Afundam", "Puxe a alavanca e pise nas 3 pontes em 15 segundos.", MissionRank.Optional, 3, 65, 15);
            Vector3 at = Spot(6); float clock = 0; var pads = new Trigger[3];
            var lever = Lever(planks, "alavanca das pontes", at, () =>
            {
                if (clock > 0) return;
                Discover(planks); clock = 15; planks.step = 0; foreach (var pad in pads) Reveal(pad);
            });
            Trigger prize = null;
            for (int i = 0; i < 3; i++)
            {
                at = SpotNear(at, 6, 7); var pad = pads[i] = Put(planks, "ponte " + i, null, at, 1);
                for (int j = -1; j <= 1; j++) Primitive(PrimitiveType.Cube, "Tábua", at + new Vector3(0, .09f, j * .68f), new Vector3(2.4f, .13f, .58f), Ink("C08A4E"), pad.model.transform);
                pad.stepRadius = 1.5f;
                pad.step = () =>
                {
                    if (clock <= 0) return;
                    pad.live = false; planks.step++; Chime(planks.step);
                    if (planks.step < 3) return;
                    clock = 0; Reveal(prize); Say("O baú subiu com a ponte!", 3);
                };
                Conceal(pad);
            }
            prize = Put(planks, "baú das pontes", "dungeon/chest", SpotNear(at, 6, 4), .95f, "Abrir baú");
            prize.use = () => { Retire(prize, false); Sfx("scene_chest"); CompleteMission(planks); };
            Conceal(prize);
            planks.tick = dt =>
            {
                if (clock <= 0) return;
                clock -= dt; Say($"Pontes afundam em {Mathf.CeilToInt(clock)}  ·  {planks.step}/3", .3f);
                if (clock > 0) return;
                planks.step = 0; foreach (var pad in pads) Conceal(pad); Say("As pontes afundaram. Puxe de novo.", 3);
            };

            var wild = Quest("2.4", "Caldeirão de Magia Selvagem", "Jogue uma moeda no caldeirão da Bruxa.", MissionRank.Event);
            Trigger pot = null;
            pot = Put(wild, "caldeirão", "swamp/cauldron", Spot(7), 1.35f, "Jogar 1 moeda", () =>
            {
                if (!cleared.Contains(7)) { Say("A Bruxa vigia o caldeirão. Vença-a primeiro.", 3); return; }
                Discover(wild);
                if (journal.gold < 1) { Say("Você precisa de 1 moeda.", 3); return; }
                journal.gold--; pot.use = null; int luck = Roll(3);
                CompleteMission(wild); Burst(pot.position + Vector3.up * 1.4f, Ink("A5F25E"), 14);
                if (luck == 1) { attackTime90 = 90; Say("Fúria borbulhante: +30% de ataque por 90 s", 5); }
                else if (luck == 2) { health = MaxNow; Sfx("hero_heal"); Say("O caldo curou toda a sua vida", 5); }
                else { BecomeToad(); Say("Croac! Sapo por 5 s. A esquiva ainda funciona.", 5); }
            });

            var fishing = Quest("2.5", "Pescaria do Peixe-Lama", "Pesque quando o peixe pular.", MissionRank.Secret);
            Vector3 pool = Spot(8, true);
            var puddle = Put(fishing, "poça", null, pool, 1, "Pescar");
            Primitive(PrimitiveType.Cylinder, "Poça", pool + Vector3.up * .03f, new Vector3(2.5f, .025f, 2.5f), Ink("3E5A45"), puddle.model.transform);
            var jumper = new Trigger { model = new GameObject("Peixe-Lama"), position = pool }; jumper.model.transform.SetParent(world); jumper.model.transform.position = pool;
            Animal(jumper, "peixe");
            puddle.use = () => StartBar("Pescaria do Peixe-Lama", .85f, .22f, 1, won =>
            {
                if (!won) { Say("O peixe escapou. Tente de novo.", 3); return; }
                mudFish = true;
                if (fishing.done) { Say("Peixe-lama na sacola. Alguém pode gostar dele.", 3); return; }
                int luck = Roll(3);
                fishing.coins = luck == 1 ? 10 : luck == 2 ? 60 : 0; fishing.crystals = luck == 3 ? 20 : 0;
                CompleteMission(fishing);
                Say(luck == 1 ? "Bota velha com 10 moedas, e um peixe-lama junto" : luck == 2 ? "Peixe Dourado! +60 moedas e um peixe-lama" : "Cristal do fundo! +20 cristais e um peixe-lama", 5);
            });
            fishing.tick = _ => HopFish(jumper, pool);

            var trio = Quest("2.6", "Trio de Libélulas", "Um toco vazio espera por um peixe.", MissionRank.Secret, 2);
            Vector3 dawn = Spot(4, true), hoard = Spot(3, true);
            var flies = Put(trio, "libélulas", null, dawn, 1);
            for (int i = 0; i < 3; i++) { var part = new Trigger { model = new GameObject("Libélula"), position = dawn + new Vector3((i - 1) * .8f, i % 2 * .4f, i % 2 * .5f) }; part.model.transform.SetParent(flies.model.transform); Animal(part, "libelula"); }
            var flight = Lead(flies, PathBetween(dawn, hoard), 3.4f, 7, () => Say("As libélulas pousaram num baú escondido.", 3));
            flight.lost = 15; flight.bob = .25f; WakeGuide(trio, flight, 5);
            Trigger cache = null;
            cache = Put(trio, "baú das libélulas", "dungeon/chest", hoard, .95f, "Abrir baú", () =>
            {
                Retire(cache, false); Sfx("scene_chest"); DropChestLoot(cache.position + Vector3.back * 1.2f, false); Advance(trio, "Ao lado, um toco com marcas de sapo. Ele parece com fome.");
            });
            var stump = Put(trio, "toco", "swamp/swamp_stump", SpotNear(hoard, 3, 4), .85f, "Jogar peixe");
            stump.use = () =>
            {
                if (!mudFish) { Discover(trio, "O toco cheira a peixe-lama. Falta trazer um."); return; }
                if (!cache.live) { mudFish = false; stump.use = null; CompleteMission(trio); UnlockCosmetic("sapo_cavalheiro"); Model(Swap("pet_sapo_cartola", "swamp/frog"), stump.position + Vector3.up * .85f, world, 1.15f, 180); Sfx("monster_toad_croak"); }
                else Say("Um baú ainda está fechado por perto.", 3);
            };
        }

        void HopFish(Trigger fish, Vector3 pool)
        {
            float t = Mathf.Repeat(time * .55f, 1), air = Mathf.Clamp01((t - .55f) / .45f);
            fish.model.SetActive(air > 0);
            fish.model.transform.position = pool + new Vector3(Mathf.Lerp(-.7f, .7f, air), Mathf.Sin(air * Mathf.PI) * 1.25f, 0);
            fish.model.transform.rotation = Quaternion.Euler(Mathf.Lerp(-60, 60, air), 90, 0);
        }

        Trigger Lever(Mission mission, string tag, Vector3 p, Action pull)
        {
            var lever = Put(mission, tag, null, p, 1, "Puxar alavanca"); Transform arm = null;
            Primitive(PrimitiveType.Cube, "Base", p + Vector3.up * .18f, new Vector3(.8f, .36f, .6f), Ink("6E6672"), lever.model.transform);
            arm = Primitive(PrimitiveType.Cylinder, "Haste", p + Vector3.up * .8f, new Vector3(.12f, .55f, .12f), Ink("B88A4C"), lever.model.transform).transform;
            var knob = Primitive(PrimitiveType.Sphere, "Punho", p + Vector3.up * 1.35f, Vector3.one * .28f, Ink("E2574C"), lever.model.transform).transform;
            arm.rotation = Quaternion.Euler(0, 0, 25); arm.position += Vector3.left * .22f; knob.position += Vector3.left * .45f;
            lever.use = () => { arm.rotation = Quaternion.Euler(0, 0, -25); Sfx("scene_lever"); pull(); };
            return lever;
        }

        void MineMissions()
        {
            var cart = Quest("3.1", "Desvio do Vagonete", "Puxe a alavanca e empurre o vagonete até o entulho.", MissionRank.Mandatory, 3, 50);
            Vector3 dock = Spot(8), rubble = MainSeal(); Guide push = null; Trigger wagon = null;
            var points = Lever(cart, "alavanca do desvio", Spot(7), () => { });
            points.use += () => { if (cart.step > 0) return; Retire(points, false); Advance(cart, "Trilho virado. Empurre o vagonete de pólvora."); };
            wagon = Put(cart, "vagonete", "hex/wheelbarrow", dock, 1.15f, "Empurrar", () =>
            {
                if (cart.step == 0) { Discover(cart, "O trilho está virado. Puxe a alavanca na sala a oeste."); return; }
                if (push.active) return;
                push.active = true; wagon.prompt = "Empurrando"; Sfx("scene_door"); Advance(cart, "Fique junto do vagonete.");
            });
            Model("dungeon/barrel_small", dock + Vector3.up * .55f, wagon.model.transform, .75f, 0);
            push = Lead(wagon, PathBetween(dock, rubble), 3.8f, 5, () => { Boom(wagon.position); Retire(wagon); Advance(cart); });
            cart.target = () => cart.step == 0 ? points.position : wagon.position;

            var vein = Quest("3.2", "O Veio do Prospector", "Empurre o carrinho de minério até a oficina.", MissionRank.Optional, 2, 50);
            Vector3 camp = Spot(1); Guide haul = null; Trigger ore = null;
            var miner = Put(vein, "prospector", "models/guardian", camp, 1.45f, Talkative);
            Primitive(PrimitiveType.Cylinder, "Capacete", camp + Vector3.up * 1.46f, new Vector3(.62f, .1f, .62f), Ink("E3B23C"), miner.model.transform);
            Vector3 load = SpotNear(camp, 1, 4);
            miner.use = () => Discover(vein, "Leve meu minério adiante. Os goblins adoram dinamite!");
            ore = Put(vein, "carrinho de minério", "hex/wheelbarrow", load, 1.1f, "Empurrar", () =>
            {
                if (!vein.found) { Say("Um velho prospector vigia o carrinho.", 3); return; }
                if (haul.active) return;
                haul.active = true; Advance(vein, "Fique junto e proteja o carrinho.");
            });
            Model("polytope/PT_Ore_Rock_01", load + Vector3.up * .5f, ore.model.transform, .55f, 0, maxFootprint: .9f);
            haul = Lead(ore, PathBetween(load, Spot(3)), 3.6f, 5, () => { stoneBonus = true; CompleteMission(vein); Say("+20% de dano contra pedra e armadura  ·  +50 moedas", 5); }, true);
            bool raid = false;
            haul.pass = leg => { if (raid || leg < haul.path.Count / 2) return; raid = true; Ambush(vein, ore.position, "bombeiro", "bombeiro"); Say("Goblins dinamitadores!", 3); };

            var bet = Quest("3.3", "Aposta do Goblin Mascarado", "Aposte 30 moedas. Tire 12 ou mais no d20.", MissionRank.Optional);
            Vector3 den = Spot(6); var masked = Put(bet, "goblin mascarado", "worlds/goblin", den, 1.45f, Talkative);
            Primitive(PrimitiveType.Cube, "Máscara", den + new Vector3(0, 1.12f, -.36f), new Vector3(.5f, .3f, .08f), Ink("7D3FA0"), masked.model.transform);
            masked.use = () =>
            {
                Discover(bet);
                Talk("Goblin Mascarado", "Trinta moedas no d20. Doze ou mais, a peça é sua. Vinte paga dobrado. Um... melhor não.", ("Apostar 30", () =>
                {
                    if (journal.gold < 30) { Say("Você precisa de 30 moedas.", 3); return; }
                    journal.gold -= 30;
                    RollD20("Aposta do goblin", value =>
                    {
                        if (value >= 12) { masked.use = null; bet.coins = value == 20 ? 100 : 0; AwardItem(true); CompleteMission(bet); return; }
                        SaveMissionReward();
                        if (value == 1) { Ambush(bet, den, "morcego", "morcego", "morcego"); Say("Um! Três morcegos saíram do chapéu.", 4); }
                        else Say($"Deu {value}. O goblin ri e guarda as moedas.", 4);
                    });
                }), ("Agora não", null));
            };

            var blast = Quest("3.4", "Parede de Dinamite", "Exploda a parede de cristal com o barril aceso.", MissionRank.Event, 1, 40);
            Vector3 face = Spot(4), fuse = SpotNear(face, 4, 9), exit = Spot(5); bool open = false;
            var crystalWall = Put(blast, "parede de cristal", "worlds/crystal", face, 2.6f, footprint: 3.2f);
            var shortcut = Put(blast, "atalho", "dungeon/wall_arched", face, 2.4f, "Usar atalho", () => Travel(exit + Vector3.back * 1.2f, false), footprint: 2.6f); Conceal(shortcut);
            var back = Put(blast, "atalho de volta", "dungeon/wall_arched", exit, 2.4f, "Voltar pelo atalho", () => Travel(face + Vector3.back * 1.2f, false), footprint: 2.6f); Conceal(back);
            void OpenShortcut() { if (open) return; open = true; Boom(face); Retire(crystalWall); Reveal(shortcut); Reveal(back); CompleteMission(blast); }
            crystalWall.blast = OpenShortcut;
            crystalWall.hit = () => { Discover(blast, "A lâmina nem arranha. Só uma explosão abre isto."); Sfx("hero_block"); };
            Guide roll = null; Trigger keg = null;
            keg = Put(blast, "barril aceso", "dungeon/barrel_large", fuse, 1.15f, "Empurrar barril", () => { Discover(blast); roll.active = true; keg.use = null; keg.prompt = ""; Sfx("hero_charge"); });
            Tint(Primitive(PrimitiveType.Sphere, "Pavio", fuse + Vector3.up * 1.28f, Vector3.one * .22f, Ink("FF9B3D"), keg.model.transform), Ink("FF9B3D"), true);
            roll = Lead(keg, PathBetween(fuse, face), 6, 99, () => { Retire(keg); OpenShortcut(); });

            var canary = Quest("3.5", "Alerta do Canário", "O canário pia mais rápido perto de algo oculto.", MissionRank.Secret, 1, 0, 20);
            Vector3 perch = Spot(1, true), hidden = Spot(3, true); bool carried = false; float chirp = 0;
            Trigger bird = null;
            bird = Put(canary, "canário", null, perch, 1, "Levar gaiola", () => { carried = true; bird.use = null; bird.prompt = ""; Say("O canário canta baixinho no seu ombro.", 3); });
            Animal(bird, "canario");
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; Primitive(PrimitiveType.Cylinder, "Gaiola", perch + new Vector3(Mathf.Cos(a) * .36f, .45f, Mathf.Sin(a) * .36f), new Vector3(.03f, .45f, .03f), Ink("D8B65A"), bird.model.transform); }
            SecretWall(canary, "parede falsa", hidden, () => CompleteMission(canary));
            canary.tick = dt =>
            {
                if (!carried) return;
                MoveProp(bird, hero.position + new Vector3(.55f, .95f, 0)); bird.position = new Vector3(0, -99, 0);
                float d = Distance(hidden, hero.position); chirp -= dt;
                if (d > 30 || chirp > 0) return;
                chirp = Mathf.Lerp(.22f, 1.7f, d / 30); chirps++; Chime(d < 8 ? 7 : 5); Mote(hero.position + new Vector3(.55f, 2.1f, 0), Ink("F6D64A"), .5f);
                if (d < 6 && !canary.found) Discover(canary, "O canário disparou! Há uma parede falsa aqui.");
            };

            var slug = Quest("3.6", "Rastro da Lesma de Cristal", "Siga o rastro brilhante até a veia.", MissionRank.Secret, 1, 0, 30);
            Vector3 burrow = Spot(7, true), lode = Spot(8, true); float drip = 0;
            var snail = Put(slug, "lesma", null, burrow, 1); Animal(snail, "lesma");
            Trigger gem = null;
            var crawl = Lead(snail, PathBetween(burrow, lode), 2.4f, 7, () => { Reveal(gem); Discover(slug, "O rastro termina numa veia de cristal."); });
            gem = Put(slug, "veia", "worlds/crystal", SpotNear(lode, 8, 4), 1.7f, "Minerar"); gem.use = gem.hit = () => { Retire(gem); CompleteMission(slug); }; Conceal(gem);
            WakeGuide(slug, crawl, 5);
            slug.tick += dt => { drip -= dt; if (!crawl.active || crawl.ended || drip > 0) return; drip = .22f; Mote(snail.position + Vector3.up * .08f, Ink("B48CF2"), 7, .16f); };

            var pick = Quest("3.7", "Picareta Encravada na Pedra", "Acerte 3 puxões no tempo certo.", MissionRank.Secret, 3);
            Vector3 rock = Spot(2, true); Trigger stuck = null;
            stuck = Put(pick, "rocha brilhante", "polytope/PT_Ore_Rock_01", rock, 1.3f, "Puxar picareta", () => StartBar("Picareta encravada", 1, .2f, 3, won =>
            {
                if (!won) { Say("Ela não saiu. Tente outra vez.", 3); return; }
                Retire(stuck, false); CompleteMission(pick); UnlockCosmetic("picareta_cristal");
            }));
            Primitive(PrimitiveType.Cylinder, "Cabo", rock + new Vector3(0, 1.55f, -.2f), new Vector3(.09f, .6f, .09f), Ink("7A5234"), stuck.model.transform).transform.rotation = Quaternion.Euler(0, 0, 24);
            Tint(Primitive(PrimitiveType.Cube, "Lâmina", rock + new Vector3(.2f, 1.1f, -.2f), new Vector3(.8f, .14f, .14f), Ink("6FE3F5"), stuck.model.transform), Ink("6FE3F5"), true);
        }
        int chirps;

        void Boom(Vector3 p)
        {
            Burst(p + Vector3.up * .6f, Ink("FFB347"), 16); Burst(p + Vector3.up * 1.4f, Ink("F2F0E8"), 10); Sfx("scene_barrel_explosion");
        }

        void SandMissions()
        {
            var sun = Quest("4.1", "Feixe do Sol Dourado", "Gire os 3 espelhos até o raio tocar o portão.", MissionRank.Mandatory, 3, 55);
            var glass = new Trigger[3]; var turns = new int[3]; var rays = new GameObject[3]; var aligned = new bool[3];
            var where = Enumerable.Range(0, 3).Select(_ => Spot(6)).OrderByDescending(p => Distance(p, MainSeal())).ToArray();
            Vector3 gate = MainSeal();
            for (int i = 0; i < 3; i++)
            {
                int index = i; Vector3 p = where[i], goal = i < 2 ? where[i + 1] : gate;
                float target = Quaternion.LookRotation(Flat(goal - p)).eulerAngles.y;
                turns[i] = 1 + UnityEngine.Random.Range(0, 3);
                glass[i] = Put(sun, "espelho " + i, "worlds/ruin_column", p, 1.05f, "Girar espelho", footprint: 1.2f);
                var disc = Primitive(PrimitiveType.Cylinder, "Espelho", p + Vector3.up * 1.6f, new Vector3(1.05f, .05f, 1.05f), Ink("FFE08A"), glass[i].model.transform);
                Tint(disc, Ink("FFE08A"), true);
                void Aim()
                {
                    if (rays[index]) Destroy(rays[index]);
                    float yaw = target + turns[index] * 45;
                    disc.transform.rotation = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(90, 0, 0);
                    rays[index] = Beam(p, aligned[index] ? goal : p + Quaternion.Euler(0, yaw, 0) * Vector3.forward * 3.4f, Ink(aligned[index] ? "FFE27A" : "D98A4A"));
                }
                Aim(); restoreHooks.Add(Aim);
                glass[i].use = () =>
                {
                    turns[index]--; Sfx("scene_lever"); aligned[index] = turns[index] <= 0; Aim();
                    if (aligned[index]) { Retire(glass[index], false); Advance(sun, $"Espelho alinhado: {sun.step + 1}/3"); } else Discover(sun);
                };
            }

            var diary = Quest("4.2", "O Diário do Explorador", "Proteja o explorador enquanto ele lê 3 obeliscos.", MissionRank.Optional, 3);
            Vector3 tent = Spot(1), second = Spot(5), third = Spot(6);
            var route = PathBetween(tent, second); int firstStop = Mathf.Max(2, route.Count / 2), secondStop = route.Count - 1;
            route.AddRange(PathBetween(second, third).Skip(1));
            var scholar = Put(diary, "explorador", "models/guardian", tent, 1.5f, Talkative);
            Primitive(PrimitiveType.Cylinder, "Chapéu", tent + Vector3.up * 1.48f, new Vector3(.85f, .04f, .85f), Ink("B98A4B"), scholar.model.transform);
            foreach (int stop in new[] { firstStop, secondStop, route.Count - 1 })
            {
                Vector3 p = route[stop] + new Vector3(1.25f, 0, .9f);
                Model("worlds/sand_obelisk", p, world, 2.5f, 0, maxFootprint: 1.2f);
            }
            var tour = Lead(scholar, route, 3.3f, 8, null, true);
            tour.pass = leg =>
            {
                if (leg != firstStop && leg != secondStop && leg != route.Count - 1) return;
                tour.pause = 1.6f; Advance(diary, $"Obelisco lido: {diary.step + 1}/3");
                if (diary.done) return;
                Ambush(diary, scholar.position, leg == firstStop ? "cobra" : "mumia", "cobra");
            };
            scholar.use = () => { scholar.use = null; scholar.prompt = ""; tour.active = true; Discover(diary, "O Faraó tem um ponto fraco. Proteja-me enquanto leio!"); };
            diary.finish = () => { pharaohBonus = true; Say("Ponto fraco: +20% de crítico contra o Faraó", 5); };

            var sphinx = Quest("4.3", "Charada da Esfinge", "Responda à esfinge.", MissionRank.Optional, 1, 0, 20);
            Vector3 throne = Spot(4); var beast = Put(sphinx, "esfinge", null, throne, 1, "Ouvir charada");
            SphinxShape(beast);
            (string ask, string[] answers, int right)[] riddles =
            {
                ("Quanto mais se tira, maior fica. O que é?", new[] { "O buraco", "A areia", "A fome" }, 0),
                ("Tem dentes, mas não morde. O que é?", new[] { "A serpente", "A múmia", "O pente" }, 2),
                ("Passa pela água e não se molha. O que é?", new[] { "O peixe", "A sombra", "O barco" }, 1)
            };
            beast.use = () =>
            {
                if (sphinx.foes.Any(f => f.hp > 0)) { Say("A esfinge espera o fim da luta.", 3); return; }
                Discover(sphinx); var riddle = riddles[UnityEngine.Random.Range(0, riddles.Length)]; riddleAnswer = riddle.right;
                Talk("Esfinge", riddle.ask, riddle.answers.Select((a, i) => (a, (Action)(() =>
                {
                    if (i == riddle.right) { beast.use = null; AwardItem(false, 2); CompleteMission(sphinx); }
                    else { Ambush(sphinx, throne, "escorpiao", "escorpiao"); Say("Errado! Vença os escorpiões e tente de novo.", 4); }
                }))).ToArray());
            };

            var scales = Quest("4.4", "Balança de Anúbis", "Entregue metade das moedas por um escudo de areia.", MissionRank.Event);
            Vector3 plinth = Spot(8); var balance = Put(scales, "balança", "bits/shrine_candles", plinth, 1.5f, "Tocar balança");
            Primitive(PrimitiveType.Cube, "Travessa", plinth + Vector3.up * 1.9f, new Vector3(1.7f, .09f, .09f), Ink("F2C14E"), balance.model.transform);
            foreach (float x in new[] { -.75f, .75f }) Primitive(PrimitiveType.Cylinder, "Prato", plinth + new Vector3(x, 1.5f, 0), new Vector3(.55f, .03f, .55f), Ink("F2C14E"), balance.model.transform);
            balance.use = () =>
            {
                Discover(scales);
                if (journal.gold < 40) { Say("Anúbis exige pelo menos 40 moedas no bolso.", 4); return; }
                Talk("Balança de Anúbis", $"Metade das suas moedas ({journal.gold / 2}) por um escudo que segura 3 golpes do chefe.", ("Depositar", () =>
                {
                    journal.gold -= journal.gold / 2; sandHits = 3; balance.use = null; CompleteMission(scales); Say("Escudo de areia pronto: 3 golpes do chefe", 5);
                }), ("Recusar", null));
            };

            var chase = Quest("4.5", "Caçada ao Escaravelho Dourado", "Não perca o escaravelho de vista.", MissionRank.Secret, 1, 85, 15);
            Vector3 dune = Spot(7), mid = Spot(7, true), mound = Spot(7);
            var beetle = Put(chase, "rola-ouro", null, dune, 1); Animal(beetle, "rola-ouro", 1.1f);
            var lane = PathBetween(dune, mid); lane.AddRange(PathBetween(mid, mound).Skip(1));
            Trigger dig = null;
            dig = Put(chase, "baú enterrado", "dungeon/chest", mound, .95f, "Abrir baú", () => { Retire(dig, false); CompleteMission(chase); }); Conceal(dig);
            var flee = Lead(beetle, lane, 4.7f, 99, () => { Retire(beetle); Reveal(dig); Discover(chase, "Ele cavou e revelou um baú!"); });
            flee.lost = 12; WakeGuide(chase, flee, 5);
            flee.vanish = () => { flee.leg = 0; MoveProp(beetle, dune); Say("O escaravelho sumiu na areia.", 3); };

            var lizard = Quest("4.6", "O Lagartinho da Placa", "Ande devagar perto do calango.", MissionRank.Secret, 1, 0, 25);
            Vector3 sunbath = Spot(2), plate = Spot(2), vault = Spot(2, true); float calm = 0, scared = 0;
            var gecko = Put(lizard, "calango", null, sunbath, 1); Animal(gecko, "calango", 1.2f);
            var tile = Put(lizard, "placa do calango", null, plate, 1); Slab(tile, Ink("C98F45"), 1.7f);
            var door = SecretWall(lizard, "porta secreta", vault, () => { AwardItem(false); CompleteMission(lizard); }, false);
            var dart = Lead(gecko, PathBetween(sunbath, plate), 5.5f, 99, () => { Tint(tile.model.transform.GetChild(0).gameObject, Ink("FFD468"), true); secretOpeners[door](); });
            lizard.tick = dt =>
            {
                if (dart.active) return;
                if (scared > 0) { scared -= dt; if (scared <= 0) gecko.model.SetActive(true); return; }
                float range = Distance(sunbath, hero.position);
                if (range > 6) { calm = 0; return; }
                if (Loud) { scared = 5; calm = 0; gecko.model.SetActive(false); Burst(sunbath + Vector3.up * .3f, Ink("E3C48A"), 5); return; }
                if (range < 4.2f) calm += dt;
                if (calm > 1.1f) dart.active = true;
            };

            var pyramid = Quest("4.7", "A Pirâmide Invertida", "Junte 3 fragmentos do mapa.", MissionRank.Secret, 4);
            Trigger cat = null;
            foreach (int area in new[] { 0, 1, 6 })
            {
                var scrap = KeyItem(pyramid, "fragmento " + area, "worlds/tower_page", Spot(area, true), .8f, "Fragmento de mapa.", () =>
                {
                    Advance(pyramid); if (pyramid.step == 3) { Reveal(cat); pyramid.text = "Procure o gato dourado na sala do enigma."; Say(pyramid.text, 4); }
                });
            }
            cat = Put(pyramid, "gato dourado", null, Spot(5, true), 1, "Tocar o gato", () => { cat.use = null; CompleteMission(pyramid); UnlockCosmetic("orelhas_bastet"); });
            CatShape(cat); Conceal(cat);
        }

        void SphinxShape(Trigger prop)
        {
            var root = prop.model.transform; Vector3 p = prop.position; Color stone = Ink("D8B172"), cloth = Ink("3E6FA8");
            Primitive(PrimitiveType.Cube, "Corpo", p + new Vector3(0, .6f, .5f), new Vector3(1, .9f, 1.8f), stone, root);
            foreach (float x in new[] { -.36f, .36f }) Primitive(PrimitiveType.Cube, "Pata", p + new Vector3(x, .18f, -.75f), new Vector3(.32f, .34f, 1), stone, root);
            Primitive(PrimitiveType.Cube, "Nemes", p + new Vector3(0, 1.45f, -.12f), new Vector3(1, .95f, .55f), cloth, root);
            Primitive(PrimitiveType.Sphere, "Rosto", p + new Vector3(0, 1.45f, -.34f), new Vector3(.62f, .7f, .5f), stone, root);
            foreach (float x in new[] { -.14f, .14f }) Tint(Primitive(PrimitiveType.Sphere, "Olho", p + new Vector3(x, 1.52f, -.57f), Vector3.one * .1f, Ink("7FE4FF"), root), Ink("7FE4FF"), true);
        }

        void CatShape(Trigger prop)
        {
            var root = prop.model.transform; Vector3 p = prop.position; Color gold = Ink("F2C14E");
            foreach (var (type, at, size) in new[] { (PrimitiveType.Sphere, new Vector3(0, .5f, 0), new Vector3(.6f, .95f, .6f)), (PrimitiveType.Sphere, new Vector3(0, 1.12f, -.08f), Vector3.one * .46f),
                (PrimitiveType.Cube, new Vector3(.14f, 1.36f, -.08f), new Vector3(.14f, .22f, .1f)), (PrimitiveType.Cube, new Vector3(-.14f, 1.36f, -.08f), new Vector3(.14f, .22f, .1f)), (PrimitiveType.Cylinder, new Vector3(0, .04f, 0), new Vector3(1.2f, .06f, 1.2f)) })
                Tint(Primitive(type, "Gato dourado", p + at, size, gold, root), gold, true);
        }
    }
}
