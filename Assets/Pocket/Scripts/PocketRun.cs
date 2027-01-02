using System;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        sealed class Interactive
        {
            public string kind;
            public Vector3 position;
            public int area, id;
            public GameObject model;
            public bool used;
        }
        const int MaxRunBlessings = 2;
        int runBoonOffers, combatRoomsCleared;

        static readonly string[] Blessings={"brasa","gelo","sede","furia","pedra","espinhos","eco","vento","tinta"};
        static readonly string[] Boons={"Lâmina em Brasa","Passo Gélido","Sede de Batalha","Fúria","Pele de Pedra","Escudo de Espinhos","Eco","Pés de Vento","Tinta Viva"};

        // Pool de passivas com sinergia para cada tipo de arma (duração: apenas a run atual).
        static string[] WeaponBoonPool(ArmKind kind) => kind switch
        {
            ArmKind.Sword => new[] { "furia", "brasa", "eco", "espinhos" },
            ArmKind.Axe => new[] { "furia", "sede", "eco", "pedra" },
            ArmKind.Hammer => new[] { "eco", "pedra", "espinhos", "furia" },
            ArmKind.Daggers => new[] { "vento", "brasa", "sede", "tinta" },
            ArmKind.Spear => new[] { "eco", "vento", "furia", "gelo" },
            ArmKind.Halberd => new[] { "eco", "sede", "espinhos", "furia" },
            ArmKind.Bow => new[] { "vento", "gelo", "brasa", "tinta" },
            ArmKind.Staff => new[] { "tinta", "gelo", "brasa", "eco" },
            ArmKind.Wand => new[] { "tinta", "vento", "brasa", "gelo" },
            ArmKind.Fists => new[] { "sede", "vento", "eco", "pedra" },
            _ => Blessings
        };
        void AddItem(string kind,Vector3 p,int area,int id,string model,Color tint)
        {
            if (string.IsNullOrEmpty(model))
            {
                model = kind switch
                {
                    "carrinho" => "hex/wheelbarrow",
                    "alavanca" => "bits/post_lantern",
                    "relíquia" => "models/crown",
                    "salto" => "bits/shrine_candles",
                    "placa" => "dungeon/floor_tile_small_decorated",
                    _ => null
                };
            }
            else if (model == "worlds/pedestal")
            {
                model = selectedBook switch
                {
                    1 => "bits/shrine_candles",
                    2 => "dungeon/crates_stacked",
                    7 => "dungeon/shelf_small_candles",
                    _ => "bits/shrine_candles"
                };
            }
            if (selectedBook == 5)
            {
                model = kind switch
                {
                    "jaula" => "forest/gaiola",
                    _ => model
                };
            }
            float size = kind == "portal" ? 3.0f : kind == "jaula" ? 1.8f : kind == "placa" ? 0.14f : 1.15f;
            bool fitFoot = kind == "placa";
            var go = selectedBook == 5 && kind == "placa"
                ? ForestModule("laje_runica", p - Vector3.up * .028f, world, new Vector3(1.47f, .10f, 1.47f), 0f)
                : selectedBook == 5 && kind == "portal"
                ? ForestModule("arco_pedra", p, world, new Vector3(2.8f, 3.2f, .95f), 0f)
                : kind == "guia" ? NativeModel(model, p, world, .9f, 0) : Model(model, p, world, size, 0, fitFootprint: fitFoot, maxFootprint: fitFoot ? 1.45f : 1.6f);
            if (kind == "guia" && go && SetupCharacterAnim(go)) PlayChar(go.transform, "Idle_A", .95f);
            if (kind == "pedestal" && selectedBook == 1)
                Model("polytope/PT_Fruit_Tree_01_stump", p, world, 0.55f, id * 55f, maxFootprint: 1.35f);
            if (kind == "salto")
                PlaceDecal("decal_heroi_anel", p + Vector3.up * 0.03f, 2.1f, 0f, new Color(0.75f, 0.58f, 1f, 0.85f), world);
            if (!go)
                go = Primitive(kind is "placa" or "salto" ? PrimitiveType.Cylinder : PrimitiveType.Cube, kind,
                    p + Vector3.up * (kind == "placa" ? .04f : .31f), kind == "placa" ? new Vector3(1.3f, .06f, 1.3f) : new Vector3(.82f, .62f, .82f), tint, world);
            items.Add(new Interactive { kind = kind, position = p, area = area, id = id, model = go });
        }
        void UpdateProgress(float dt)
        {
            if(mode!=1)return;
            var tile=board.Tiles[Board.Key(hero.position)];
            if(tile.area>=0&&tile.area!=currentArea)
            {
                currentArea=tile.area;
                visited.Add(currentArea);
                areaClock=0;
                Say(book.areas[currentArea].name);
            }
            areaClock+=dt;
            Zone zone=book.areas[currentArea];
            RenderSettings.fogDensity=zone.dark?Mathf.Lerp(RenderSettings.fogDensity,.13f,dt*2):Mathf.Lerp(RenderSettings.fogDensity,fogDistance,dt*2);
            if(!cleared.Contains(currentArea)&&fighting<0)
            {
                if(zone.type=="chefe"){if(!MandatoryDone)return;BeginBossBonuses();fighting=currentArea;wave=0;Spawn(book.boss,ZoneCenter(currentArea),true);}
                else if(zone.type=="enigma"&&items.Any(x=>x.kind=="placa"&&x.area==currentArea&&!x.used))
                {
                    LearnPlates(currentArea);
                    UpdatePlates(dt);
                }
                else if(zone.type=="jaulas"&&items.Any(x=>x.kind=="alavanca"&&x.area==currentArea&&!x.used))
                    Say("Encontre a alavanca",.2f);
                else if(zone.waves?.Length>0){fighting=currentArea;wave=0;NextWave();}
                else if(zone.type!="bau")Complete(currentArea);
            }
            if(fighting>=0&&!foes.Any(x=>x.hp>0&&!x.summoned))
            {
                var active=book.areas[fighting];
                if(active.type=="chefe"||wave>=active.waves.Length)
                {
                    if(active.hold<=0||areaClock>=active.hold||active.type=="chefe")
                    {
                        bool boss=active.type=="chefe";
                        int index=fighting;fighting=-1;
                        Complete(index);
                        if(!boss && index!=0)
                        {
                            combatRoomsCleared++;
                            bool firstOffer = runBoonOffers == 0 && combatRoomsCleared >= 2;
                            bool secondOffer = runBoonOffers == 1 && (combatRoomsCleared >= 4 || (active.type == "mini" && combatRoomsCleared >= 3));
                            if((firstOffer || secondOffer) && runBoonOffers < MaxRunBlessings && blessings.Count < MaxRunBlessings)
                                OfferBlessings(index);
                        }
                        if(boss)Say("Chefe vencido. Entre no portal.",5);
                    }
                    else if(wave>0&&areaClock%5<dt)Spawn(active.waves[0].kinds[0],SpawnSpot(fighting));
                }
                else NextWave();
            }
            foreach(var pair in gates)
            {
                bool visible=!GateOpen(pair.Key);
                if(pair.Value.activeSelf!=visible)pair.Value.SetActive(visible);
            }
            UpdateMacroWards();
        }

        void NextWave()
        {
            foreach(var kind in book.areas[fighting].waves[wave++].kinds)Spawn(kind,SpawnSpot(fighting));
            Say($"Onda {wave}/{book.areas[fighting].waves.Length}");
        }
        Vector3 SpawnSpot(int index)
        {
            var available=book.cells.Where(t=>t.area==index&&t.c!="o"&&string.IsNullOrEmpty(t.up)&&!constructionColliders.ContainsKey(t.Key)).ToArray();
            if(available.Length==0)return hero.position;
            var options=available.Where(t=>Distance(board.Center(t),hero.position)>3.5f).ToArray();
            if(options.Length==0)options=available;
            if (HasMacroTerrain)
            {
                // A territory can span a whole basin. Keep its wave close to the
                // player so a continuation never waits on a distant enemy.
                options = options.OrderBy(tile =>
                    {
                        Vector3 position = board.Center(tile);
                        return Distance(position,hero.position) + Mathf.Abs(position.y-hero.position.y)*5;
                    })
                    .Take(10).ToArray();
            }
            return board.Center(options[UnityEngine.Random.Range(0,options.Length)]);
        }
        void Complete(int area)
        {
            if(!cleared.Add(area))return;
            CountGrimoireRoom();
            for(int i=0;i<book.quests.Length;i++)
                if(book.quests[i].source==area)
                    AddItem("relíquia",ZoneCenter(area),area,i,null,Ink("F4CD71"));
        }
        Interactive NextInteractable()
        {
            return items.Where(x=>!x.used&&Distance(x.position,hero.position)<2.45f&&Mathf.Abs(x.position.y-hero.position.y)<1.4f&&
                    x.kind!="jaula"&&(x.kind!="pedestal"||carried.Contains(x.id)))
                .OrderBy(x=>x.kind is "relíquia" or "pedestal" or "baú" or "alavanca" or "portal"?0:(x.kind is "salto" or "carrinho"?2:1))
                .ThenBy(x=>Distance(x.position,hero.position)).FirstOrDefault();
        }
        void UseNearest()
        {
            var item=NextInteractable();
            if(UseMission(item)){TriggerNpcReaction(hero.position);return;}
            if(item==null)return;
            if (item.kind == "guia") { TriggerNpcReaction(item.position); Say(GeographyAdvice[selectedBook], 7f); return; }
            switch(item.kind)
            {
                case "baú":
                    DropChestLoot(item.position, book.areas[item.area].type is "bau" or "tesouro");health=Mathf.Min(MaxNow,health+18);VfxHealBurst(hero.position);item.used=true;Say("Suprimentos recolhidos");Sfx("scene_chest");
                    if(book.areas[item.area].type=="bau")Complete(item.area);
                    break;
                case "relíquia":
                    carried.Add(item.id);item.used=true;item.model.SetActive(false);Say(book.quests[item.id].item+" recolhido");Sfx("ui_coin");
                    break;
                case "pedestal":
                    carried.Remove(item.id);delivered.Add(item.id);item.used=true;Say(book.quests[item.id].item+" encaixado");Sfx("scene_door");
                    break;
                case "placa":
                    LearnPlates(item.area);
                    PressPlate(item);
                    break;
                case "alavanca":
                    item.used=true;
                    foreach(var cage in items.Where(x=>x.area==item.area&&x.kind=="jaula")){cage.used=true;cage.model.SetActive(false);}
                    Say("Jaulas abertas");Sfx("scene_lever");break;
                case "fogueira":case "fonte":
                    health=Mathf.Min(MaxNow,health+32);poison=chill=0;areaClock=Mathf.Min(areaClock,15);
                    VfxHealBurst(hero.position);Sfx("hero_heal");
                    item.used=item.kind=="fonte";Say("Vida recuperada");break;
                case "salto":
                    Travel(ZoneCenter(item.id),false);break;
                case "carrinho":
                    var station=items.FirstOrDefault(x=>x.kind=="carrinho"&&x.id!=item.id);
                    if(station!=null){Travel(station.position,true);Say("Travessia do túnel");}break;
                case "portal":
                    if(book.areas.Any(z=>z.type=="chefe"&&cleared.Contains(Array.IndexOf(book.areas,z))))Finish(true);break;
            }
        }
        void Say(string line,float seconds=2.3f){notice=line;statusClock=seconds;}
        void Finish(bool victory)
        {
            if(mode==4)return;
            mode=4;won=victory;journal.run="";
            if(victory)
            {
                int seconds=Mathf.CeilToInt(time);
                if(journal.best[selectedBook]==0)journal.attributesFree++;
                if(journal.best[selectedBook]==0||journal.best[selectedBook]>seconds)journal.best[selectedBook]=seconds;
                journal.unlocked=Mathf.Max(journal.unlocked,Mathf.Min(8,selectedBook+2));
                journal.ink+=15+difficulty*8;journal.gold+=25+difficulty*15;
                journal.AwardGear(UnityEngine.Random.Range(0,3),selectedBook,difficulty);
            }
            if(SavingAllowed)journal.Write();
            Sfx(victory ? "ui_victory" : "ui_defeat");
            DrawResult();
        }
        void OfferBlessings(int area)
        {
            if (runBoonOffers >= MaxRunBlessings || blessings.Count >= MaxRunBlessings) return;
            var available = Enumerable.Range(0, Blessings.Length).Where(x => !blessings.Contains(Blessings[x])).ToList();
            if (available.Count == 0) return;

            // Seleciona aleatoriamente do pool: até 2 passivas ligadas à arma equipada + 1 do restante.
            var synergyKeys = new System.Collections.Generic.HashSet<string>(WeaponBoonPool(Kind));
            var synergy = available.Where(x => synergyKeys.Contains(Blessings[x])).OrderBy(_ => UnityEngine.Random.value).Take(2).ToList();
            var picked = new System.Collections.Generic.List<int>(synergy);
            var rest = available.Where(x => !picked.Contains(x)).OrderBy(_ => UnityEngine.Random.value).Take(3 - picked.Count);
            picked.AddRange(rest);
            var choices = picked.OrderBy(_ => UnityEngine.Random.value).ToArray();

            runBoonOffers++;
            pendingChoices = choices;
            QueueReward(area);
        }
        void Bless(int index)
        {
            blessings.Add(Blessings[index]);
            // Grimórios agora são magias ativas conjuráveis pelo botão próprio.
            if(Blessings[index]=="pedra"){float extra=doubledBlessing=="pedra"?2:1;maxHealth+=25*extra;health=Mathf.Min(MaxNow,health+40*extra);}
            mode=1;BuildPlayUI();Sfx("ui_upgrade_choice");
        }
    }
}
