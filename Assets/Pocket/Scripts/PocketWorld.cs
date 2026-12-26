using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        PocketDungeon.Art.BookArtProfile artProfile;
        Material primarySurface, secondarySurface;
        int shadowLightsPlaced;

        void Lighting(Theme look)
        {
            shadowLightsPlaced = 0;
            var sun=new GameObject("Luz principal",typeof(Light)).GetComponent<Light>();
            sun.transform.SetParent(world);sun.transform.rotation=Quaternion.Euler(48,-37,0);
            sun.type=LightType.Directional;sun.color=Ink(look?.sun??"FFE3B8");
            sun.intensity=look==null?0.78f:Mathf.Max(.55f,look.sun_energy)*1.15f;
            sun.shadows=LightShadows.Soft;
            var volume=new GameObject("Pós-processamento",typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetParent(world);volume.isGlobal=true;
            var tone=volume.profile.Add<Tonemapping>(true);tone.mode.Override(TonemappingMode.ACES);
            var bloom=volume.profile.Add<Bloom>(true);bloom.threshold.Override(1.02f);bloom.intensity.Override(.34f);
            var vig=volume.profile.Add<Vignette>(true);vig.intensity.Override(.26f);vig.smoothness.Override(.48f);
            var color=volume.profile.Add<ColorAdjustments>(true);color.contrast.Override(10);color.saturation.Override(7);
            view.GetUniversalAdditionalCameraData().renderPostProcessing=true;

            if (look == null)
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = Ink("6C5A8E");
                RenderSettings.ambientEquatorColor = Ink("4A395B");
                RenderSettings.ambientGroundColor = Ink("241A2E");
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor = Ink("221833");
                RenderSettings.fogStartDistance = 16f;
                RenderSettings.fogEndDistance = 48f;
                PocketDungeon.Art.BookArtApplier.ApplySkybox(Ink("271E42"), Ink("3B294B"), Ink("130E1F"), view, 1.5f);
                return;
            }

            artProfile=Resources.Load<PocketDungeon.Art.BookArtProfile>(
                $"Pocket/Profiles/Book{selectedBook+1:00}_{look.id}_ArtProfile");
            primarySurface=secondarySurface=null;
            if(!artProfile)
            {
                PocketDungeon.Art.BookArtApplier.ApplySkybox(Ink(look.ambient)*0.55f, Ink(look.sky), Ink(look.sky)*0.55f, view);
                return;
            }
            PocketDungeon.Art.BookArtApplier.Apply(artProfile,sun,view,volume);
            primarySurface=Resources.Load<Material>("Pocket/Surfaces/M_"+artProfile.primaryTexturePrefix);
            secondarySurface=Resources.Load<Material>("Pocket/Surfaces/M_"+artProfile.secondaryTexturePrefix);
            fogDistance=artProfile.fogDensity;
        }

        GameObject PlaceDecal(string decalName, Vector3 pos, float size, float yaw, Color tint, Transform parent)
        {
            var tex = Resources.Load<Texture2D>("Pocket/Decals/" + decalName);
            if (!tex) return null;
            string matKey = decalName + "_" + ColorUtility.ToHtmlStringRGBA(tint);
            if (!decalMaterials.TryGetValue(matKey, out var mat))
            {
                var baseMat = Resources.Load<Material>("Pocket/DecalAlpha");
                mat = baseMat ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                mat.SetTexture("_BaseMap", tex);
                mat.mainTexture = tex;
                mat.SetColor("_BaseColor", tint);
                mat.color = tint;
                mat.renderQueue = (int)RenderQueue.Transparent;
                decalMaterials[matKey] = mat;
            }
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Decal_" + decalName;
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(parent, true);
            quad.transform.SetPositionAndRotation(pos, Quaternion.Euler(90f, yaw, 0f));
            quad.transform.localScale = new Vector3(size, size, 1f);
            var r = quad.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return quad;
        }

        static readonly string[] SwampVeg = {
            "polytope/PT_Fruit_Tree_01_green", "polytope/PT_Generic_Shrub_01_green",
            "polytope/PT_Caesars_Mushroom_01", "polytope/PT_River_Rock_Pile_02", "polytope/PT_Grass_02"
        };
        static readonly string[] ForestVeg = {
            "polytope/PT_Pine_Tree_03_dead", "polytope/PT_Fruit_Tree_01_dead",
            "polytope/PT_Generic_Shrub_01_dead", "polytope/PT_Menhir_Rock_02", "polytope/PT_Caesars_Mushroom_01"
        };

        void BuildMap()
        {
            Lighting(theme);
            var staticRoot=new GameObject("Geometria modular").transform;staticRoot.SetParent(world);
            var rng=new System.Random(778+selectedBook*211);
            bool organicFloor = selectedBook is 1 or 2 or 4 or 5 or 6;
            string floorDecal = selectedBook is 1 or 5 ? "decal_pantano_lama" : "decal_rachadura_pedra";
            Color decalTint = selectedBook switch
            {
                1 => new Color(0.75f, 0.85f, 0.65f, 0.45f),
                4 => new Color(0.75f, 0.88f, 1.00f, 0.36f),
                5 => new Color(0.65f, 0.78f, 0.92f, 0.42f),
                6 => new Color(1.00f, 0.58f, 0.25f, 0.42f),
                _ => new Color(1f, 1f, 1f, 0.34f)
            };

            foreach(var t in book.cells)
            {
                var center=board.Center(t);
                bool incline=!string.IsNullOrEmpty(t.up);
                Color floor=Ink(t.c switch {"x"=>"4A633B","m"=>"584433","i"=>"6C9CB4","q"=>"B98A4D","a"=>"B04224","b"=>"893322",_=>theme.cliff});
                if(incline)
                {
                    Vector2Int rise=Board.Rise(t);
                    for (int st = 0; st < 4; st++)
                    {
                        float frac = (st - 1.5f) / 4f;
                        Vector3 stepPos = center + new Vector3(-rise.x * frac * 3.8f, frac * 1.9f - 0.16f, -rise.y * frac * 3.8f);
                        Vector3 stepScale = rise.x != 0 ? new Vector3(1.06f, 0.44f, 4.02f) : new Vector3(4.02f, 0.44f, 1.06f);
                        var stepBox = Box("Degrau", stepPos, stepScale, floor * (0.94f + st * 0.02f), staticRoot);
                        if (primarySurface) stepBox.GetComponent<Renderer>().sharedMaterial = primarySurface;
                    }
                }
                else if(t.bridge)
                {
                    for(int i=0;i<5;i++)Box("Tábua",center+new Vector3(0,-.17f,(i-2)*.8f),new Vector3(3.98f,.34f,.77f),Ink("816348"),staticRoot);
                }
                else
                {
                    var slab=Box("Base",center+Vector3.down*.62f,new Vector3(4.03f,1.13f,4.03f),floor,staticRoot);
                    var surface=t.c is "m" or "x" or "i" or "q" or "a" or "b"?secondarySurface:primarySurface;
                    var slabRenderer = slab.GetComponent<Renderer>();
                    if(surface)slabRenderer.sharedMaterial=surface;
                    PocketDungeon.Art.BookTileVariation.ApplyToTile(slabRenderer, t.Key, selectedBook + 1,
                        allowRandom90Rotation: organicFloor && surface == primarySurface, colorVariance: 0.065f);

                    if(t.c=="R")
                    {
                        string runeDecal = selectedBook == 7 ? "decal_torre_astrolabio" : "decal_heroi_anel";
                        PlaceDecal(runeDecal, center + Vector3.up * 0.022f, selectedBook == 7 ? 4.8f : 2.6f, 0f,
                            new Color(1f, 0.94f, 0.78f, 0.78f), staticRoot);
                    }
                    else if (t.c == "." && rng.NextDouble() < 0.17)
                    {
                        PlaceDecal(floorDecal, center + new Vector3((float)(rng.NextDouble() - 0.5) * 1.1f, 0.018f, (float)(rng.NextDouble() - 0.5) * 1.1f),
                            2.2f + (float)rng.NextDouble() * 1.2f, rng.Next(4) * 90f, decalTint, staticRoot);
                    }
                }

                bool edge=false;
                foreach(var d in Board.Directions)
                {
                    var neighbor=t.Key+d;
                    if(board.Connected(t.Key,neighbor))continue;
                    edge=true;
                    var outward=new Vector3(d.x,0,d.y);
                    var side=center+outward*2;
                    bool hasNeighborTile = board.Tiles.ContainsKey(neighbor);
                    bool southCameraEdge = d.y < 0;
                    bool openBiome = theme.style=="aberto";

                    // Desnível / degrau externo de fundação (regra de profundidade 3D)
                    if (!hasNeighborTile)
                    {
                        var terrace = Box("Patamar", side + outward * 0.55f + Vector3.down * 1.15f,
                            new Vector3(d.x != 0 ? 1.15f : 4.25f, 1.45f, d.y != 0 ? 1.15f : 4.25f), floor * 0.72f, staticRoot);
                        if (primarySurface) terrace.GetComponent<Renderer>().sharedMaterial = primarySurface;
                    }

                    if(!openBiome && (!hasNeighborTile || selectedBook==0))
                    {
                        float yaw = Vector3.SignedAngle(Vector3.forward, outward, Vector3.up);
                        if (southCameraEdge)
                        {
                            // Meia-parede na borda sul para nunca obstruir a câmera
                            if (!Model("dungeon/wall_half", side, staticRoot, 1.05f, yaw, fitFootprint: true, maxFootprint: 4.15f))
                                Box("Mureta", side + Vector3.up * 0.42f, new Vector3(d.x != 0 ? .42f : 4.04f, .85f, d.y != 0 ? .42f : 4.04f), floor * .64f, staticRoot);
                        }
                        else
                        {
                            string wallKey = selectedBook == 2 ? "dungeon/wall_cracked"
                                : selectedBook == 7 && rng.NextDouble() < 0.35 ? "dungeon/wall_arched"
                                : rng.NextDouble() < 0.22 ? "dungeon/wall_cracked" : "dungeon/wall";
                            float wallH = selectedBook == 0 ? 2.55f : 2.15f;
                            var wallGo = Model(wallKey, side, staticRoot, wallH, yaw, maxFootprint: 4.15f);
                            if (!wallGo)
                            {
                                var ledge = Box("Muralha", side + Vector3.up * (wallH * .5f - .06f),
                                    new Vector3(d.x != 0 ? .46f : 4.04f, wallH, d.y != 0 ? .46f : 4.04f), Ink(theme.cliff) * .68f, staticRoot);
                                if (primarySurface) ledge.GetComponent<Renderer>().sharedMaterial = selectedBook == 2 ? secondarySurface ?? primarySurface : primarySurface;
                            }
                            else if (selectedBook is 2 or 3 or 4 or 6 or 7)
                            {
                                // Tinge levemente as paredes modulares KayKit para casar com a pedra de cada bioma
                                Color wallTint = selectedBook switch
                                {
                                    2 => Ink("8C786A"),
                                    3 => Ink("E3BE8C"),
                                    4 => Ink("BBD4EC"),
                                    6 => Ink("7A5852"),
                                    _ => Ink("9A92C9")
                                };
                                TintRenderers(wallGo, wallTint);
                            }
                        }
                        if(rng.NextDouble()<.18)
                        {
                            string colKey = selectedBook is 3 or 7 ? "worlds/ruin_column" : "dungeon/pillar_decorated";
                            Model(colKey, side + outward * .16f, staticRoot, southCameraEdge ? 1.5f : 2.75f, rng.Next(4)*90, maxFootprint: 1.15f);
                        }
                    }
                    else if (openBiome && !hasNeighborTile)
                    {
                        // Pântano (1) e Floresta (5) ou Torre/Vulcão abertos: borda orgânica com Polytope + degraus
                        Box(" Degrau Borda", side + outward * .22f + Vector3.down * .42f,
                            new Vector3(d.x != 0 ? .68f : 4.05f, .95f, d.y != 0 ? .68f : 4.05f), floor * .78f, staticRoot);
                        if (!southCameraEdge && (selectedBook == 1 || selectedBook == 5) && rng.NextDouble() < 0.48)
                        {
                            var vegSet = selectedBook == 1 ? SwampVeg : ForestVeg;
                            string veg = vegSet[rng.Next(vegSet.Length)];
                            float vSize = veg.Contains("Tree") ? (2.6f + (float)rng.NextDouble() * 1.3f)
                                : veg.Contains("Menhir") ? 2.2f : (1.05f + (float)rng.NextDouble() * 0.65f);
                            Model(veg, side + outward * 0.35f, staticRoot, vSize, rng.Next(360), maxFootprint: 2.6f);
                        }
                        else if (selectedBook == 5 && rng.NextDouble() < 0.28)
                        {
                            float yaw = Vector3.SignedAngle(Vector3.forward, outward, Vector3.up);
                            Model("bits/fence_broken", side, staticRoot, 1.35f, yaw, maxFootprint: 3.8f);
                        }
                    }
                }

                if(t.c=="o"&&!Model(book.areas[t.area].pillar??theme.pillar,center,staticRoot,2.55f,0,maxFootprint:1.42f))
                    Box("Pilar",center+Vector3.up*1.4f,new Vector3(1.25f,2.8f,1.25f),floor,staticRoot);

                // Regra 70-25-5: clusters de borda sem bloquear o centro jogável
                if(edge && t.c=="." && rng.NextDouble()<.30)
                {
                    var list=theme.edge_props?.Length>0?theme.edge_props:theme.props;
                    if(list?.Length>0)
                    {
                        var prop=list[rng.Next(list.Length)];
                        var border=Board.Directions.First(d=>!board.Connected(t.Key,t.Key+d));
                        Vector3 edgePos=center+new Vector3(border.x,0,border.y)*1.58f;
                        Model(prop.model,edgePos,staticRoot,Mathf.Clamp(prop.scale,.65f,1.95f),rng.Next(360),maxFootprint:1.55f);
                        if ((selectedBook == 1 || selectedBook == 5) && rng.NextDouble() < 0.45)
                        {
                            string sat = selectedBook == 1 ? "polytope/PT_Caesars_Mushroom_01" : "polytope/PT_Generic_Shrub_01_dead";
                            Model(sat, edgePos + new Vector3(0.55f, 0f, -0.45f), staticRoot, 0.78f, rng.Next(360), maxFootprint: 1.0f);
                        }
                    }
                }
                BuildFeature(t,center);
                if(selectedBook==0&&edge&&t.c=="."&&rng.NextDouble()<.075)
                {
                    Model("dungeon/torch_lit",center+new Vector3(1.35f,0,1.35f),staticRoot,1.75f,0,maxFootprint:.75f);
                    Glow(center+new Vector3(1.35f,1.95f,1.35f),Ink("FFA458"),8.5f,3.6f, castShadows: shadowLightsPlaced < 4);
                }
            }

            // Na Torre do Cartógrafo (Livro 8), colocar decal_torre_astrolabio 1x no centro das salas principais
            if (selectedBook == 7)
            {
                for (int zi = 0; zi < book.areas.Length; zi++)
                {
                    string ztype = book.areas[zi].type;
                    if (book.areas[zi].key == "hub" || ztype == "chefe" || zi <= 2)
                        PlaceDecal("decal_torre_astrolabio", ZoneCenter(zi) + Vector3.up * 0.024f, 6.2f, zi * 30f,
                            new Color(1f, 0.94f, 0.78f, 0.82f), staticRoot);
                }
            }

            foreach(var link in book.joins.Where(l=>l.gate>=0))
            {
                var a=board.Center(link.a);var b=board.Center(link.b);
                var p=(a+b)*.5f;var side=Flat(b-a).normalized;
                Model(theme.arch??"bits/arch",p,staticRoot,3.2f,Vector3.SignedAngle(Vector3.forward,side,Vector3.up),maxFootprint:4.4f);
                var gate=Box("Portão",p+Vector3.up*1.35f,new Vector3(side.x!=0 ? .22f:3.7f,2.7f,side.z!=0 ? .22f:3.7f),Ink("483332"),world);
                gates[link.gate]=gate;gate.SetActive(!GateOpen(link.gate));
            }
            for(int i=0;i<book.quests.Length;i++)
            {
                var q=book.quests[i];
                var t=book.cells.Where(p=>p.area==q.pedestal&&p.c==".").OrderBy(p=>(p.Key-book.areas[q.pedestal].entry.Key).sqrMagnitude)
                    .Skip(3+i).FirstOrDefault();
                if(t!=null)AddItem("pedestal",board.Center(t),q.pedestal,i,"worlds/pedestal",Ink("A9834F"));
            }
            foreach(var jump in book.jumps)
                AddItem("salto",ZoneCenter(jump.source)+new Vector3(1.45f,0,-1.45f),jump.source,jump.destination,null,Ink("9E7FE3"));
            AddLandforms(rng,staticRoot);
            PopulateRoomLandmarks(staticRoot);
            StaticBatchingUtility.Combine(staticRoot.gameObject);
        }

        static void TintRenderers(GameObject go, Color tint)
        {
            var block = new MaterialPropertyBlock();
            int baseCol = Shader.PropertyToID("_BaseColor");
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.GetPropertyBlock(block);
                block.SetColor(baseCol, tint);
                r.SetPropertyBlock(block);
            }
        }

        void PopulateRoomLandmarks(Transform scenery)
        {
            for(int index=0;index<book.areas.Length;index++)
            {
                var zone=book.areas[index];
                var center=ZoneCenter(index);
                var candidates=book.cells.Where(t=>t.area==index&&t.c=="."&&string.IsNullOrEmpty(t.up))
                    .OrderByDescending(t=>Distance(board.Center(t),center)).ToArray();
                if(candidates.Length<2)continue;
                var set=theme.zoneProps?.FirstOrDefault(p=>p.zone==zone.key)?.props;
                if(set==null||set.Length==0)set=theme.hub_pillars?.Length>0&&zone.key=="hub"?theme.hub_pillars:theme.props;
                if(set==null||set.Length==0)continue;
                var used=new List<Vector3>();
                int limit=zone.key=="hub"?6:3;
                for(int i=0;i<candidates.Length&&used.Count<limit;i++)
                {
                    var tile=candidates[i];
                    var p=board.Center(tile);
                    if(used.Any(x=>Distance(x,p)<5)||items.Any(x=>Distance(x.position,p)<2.1f)
                        ||book.joins.Any(x=>x.a.Key==tile.Key||x.b.Key==tile.Key))continue;
                    var prop=set[(index+used.Count)%set.Length];
                    if(Model(prop.model,p,scenery,Mathf.Clamp(prop.scale,1.05f,2.65f),i*45,maxFootprint:2.4f))used.Add(p);
                }
                if(used.Count>0 && (index%2==0||zone.key=="hub"||index==1))
                {
                    Vector3 anchor=used[0]+new Vector3(.85f,0,.55f);
                    string beacon=theme.beacon_item??"dungeon/torch_lit";
                    Model(beacon,anchor,scenery,1.5f,0,maxFootprint:1.05f);
                    Color lightCol = selectedBook == 5 ? Ink("FFB86B") : Ink(theme.beacon_color??theme.flame);
                    Glow(anchor+Vector3.up*1.9f, lightCol, 9.5f, selectedBook == 5 ? 4.2f : 3.2f, castShadows: shadowLightsPlaced < 4);
                }
            }
        }

        void AddLandforms(System.Random rng,Transform parent)
        {
            mapBounds[0]=new Vector3(book.cells.Min(t=>t.x)*4,0,book.cells.Min(t=>t.z)*4);
            mapBounds[1]=new Vector3(book.cells.Max(t=>t.x)*4,0,book.cells.Max(t=>t.z)*4);
            Vector3 mid=(mapBounds[0]+mapBounds[1])*.5f;
            if(selectedBook!=0)
            {
                Color tint=Ink(selectedBook switch {1=>"1D3328",2=>"282126",3=>"8C6743",4=>"466982",5=>"16222E",6=>"381510",_=>"1E1A38"});
                var abyss = Box("Horizonte",mid+Vector3.down*4.6f,new Vector3(240,.85f,240),tint,parent);
                if (selectedBook is 1 or 4 && secondarySurface)
                    abyss.GetComponent<Renderer>().sharedMaterial = secondarySurface;

                var types=theme.vista_far?.Length>0?theme.vista_far:theme.trees?.Length>0?theme.trees:theme.props;
                for(int i=0;i<78;i++)
                {
                    var p=new Vector3(Mathf.Lerp(mapBounds[0].x-18,mapBounds[1].x+18,(float)rng.NextDouble()),-3.8f,
                        Mathf.Lerp(mapBounds[0].z-18,mapBounds[1].z+18,(float)rng.NextDouble()));
                    if(book.cells.Any(t=>(t.Key-Board.Key(p)).sqrMagnitude<8))continue;
                    if ((selectedBook == 1 || selectedBook == 5) && rng.NextDouble() < 0.65)
                    {
                        var vegSet = selectedBook == 1 ? SwampVeg : ForestVeg;
                        string veg = vegSet[rng.Next(vegSet.Length)];
                        Model(veg, p, parent, 3.6f + (float)rng.NextDouble() * 2.8f, rng.Next(360), maxFootprint: 6.5f);
                    }
                    else if (types?.Length > 0)
                    {
                        var prop=types[rng.Next(types.Length)];
                        Model(prop.model,p,parent,2.8f+(float)rng.NextDouble()*2.4f,rng.Next(360),maxFootprint:6.0f);
                    }
                }
            }
        }

        void BuildFeature(Tile t,Vector3 p)
        {
            if(t.area<0)return;
            switch(t.c)
            {
                case "C":AddItem("baú",p,t.area,0,"dungeon/chest",Ink("D8A66D"));break;
                case "L":AddItem("placa",p,t.area,0,null,Ink("9485B6"));break;
                case "A":if(book.areas[t.area].type=="jaulas")AddItem("alavanca",p,t.area,0,null,Ink("AF977B"));break;
                case "G":AddItem("jaula",p,t.area,0,"worlds/bars",Ink("6F6676"));break;
                case "B":AddItem("fogueira",p,t.area,0,"dungeon/torch_lit",Ink(theme.flame)); Glow(p+Vector3.up*1.4f,Ink(theme.flame),7f,3.0f, castShadows: shadowLightsPlaced < 4);break;
                case "W":AddItem("fonte",p,t.area,0,"dungeon/fountain",Ink("6DC5CE"));break;
                case "O":AddItem("portal",p,t.area,0,theme.arch??"bits/arch",Ink("BA8BE4"));break;
                case "T":case "t":AddItem("carrinho",p,t.area,t.c=="T"?1:0,null,Ink("886B49"));break;
            }
        }

        Vector3 ZoneCenter(int i)
        {
            var cells=book.cells.Where(t=>t.area==i&&t.c!="o").ToArray();
            var preferred=cells.FirstOrDefault(t=>t.c=="X");
            if(preferred!=null)return board.Center(preferred);
            Vector3 mid=Vector3.zero;
            foreach(var t in cells)mid+=board.Center(t);
            mid/=cells.Length;
            return board.Center(cells.OrderBy(t=>Distance(board.Center(t),mid)).First());
        }

        GameObject Model(string key,Vector3 position,Transform parent,float size,float yaw,bool fitFootprint=false,float maxFootprint=float.PositiveInfinity)
        {
            if(string.IsNullOrWhiteSpace(key))return null;
            key=key.Replace("res://assets/","").Replace(".gltf","").Replace(".glb","");
            if(!models.TryGetValue(key,out var asset))models[key]=asset=Resources.Load<GameObject>("Pocket/Models/"+key);
            if(!asset)return null;
            var result=Instantiate(asset,position,Quaternion.Euler(0,yaw,0)*asset.transform.localRotation,parent);
            result.name=asset.name;
            foreach(var hidden in result.GetComponentsInChildren<Renderer>(true))
                if(hidden.name.IndexOf("Icosphere",StringComparison.OrdinalIgnoreCase)>=0)
                    hidden.gameObject.SetActive(false);
            var rs=result.GetComponentsInChildren<Renderer>();
            if(rs.Length==0)return result;
            ApplyModelSurfaces(key,rs);
            Bounds bounds=rs[0].bounds;
            foreach(var r in rs)
            {
                bounds.Encapsulate(r.bounds);
                if(parent.name=="Geometria modular" || parent.name=="Biblioteca 3D")r.gameObject.isStatic=true;
            }
            float denom=fitFootprint?Mathf.Max(bounds.size.x,bounds.size.z):bounds.size.y;
            if(denom>.001f)
            {
                float horizontal=Mathf.Max(bounds.size.x,bounds.size.z);
                float scale=Mathf.Min(size/denom,maxFootprint/Mathf.Max(horizontal,.01f));
                result.transform.localScale*=scale;
                var adjust=position-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                result.transform.position+=adjust*scale;
            }
            return result;
        }
        GameObject Box(string name,Vector3 p,Vector3 size,Color color,Transform parent)
            =>Primitive(PrimitiveType.Cube,name,p,size,color,parent);
        GameObject Primitive(PrimitiveType type,string name,Vector3 p,Vector3 size,Color color,Transform parent)
        {
            var result=GameObject.CreatePrimitive(type);result.name=name;
            result.transform.SetParent(parent);result.transform.position=p;result.transform.localScale=size;
            Destroy(result.GetComponent<Collider>());
            result.GetComponent<Renderer>().sharedMaterial=MaterialFor(color);
            if(parent.name=="Geometria modular" || parent.name=="Biblioteca 3D")result.isStatic=true;
            return result;
        }
        Material MaterialFor(Color color)
        {
            string key=ColorUtility.ToHtmlStringRGBA(color);
            if(!materials.TryGetValue(key,out var mat))
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=color};
                mat.SetFloat("_Smoothness",.22f);
                mat.enableInstancing=true;
                materials[key]=mat;
            }
            return mat;
        }
        void Glow(Vector3 p,Color color,float range,float intensity,bool castShadows=false)
        {
            var light=new GameObject("Lume",typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(world);light.transform.position=p;
            light.type=LightType.Point;light.color=color;light.range=range;light.intensity=intensity;
            if (castShadows)
            {
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.72f;
                shadowLightsPlaced++;
            }
        }
    }
}
