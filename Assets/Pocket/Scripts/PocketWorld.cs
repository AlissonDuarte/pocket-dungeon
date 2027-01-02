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
        PocketDungeon.Art.BookAmbientParticles ambientParticles;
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
            var bloom=volume.profile.Add<Bloom>(true);bloom.threshold.Override(0.85f);bloom.intensity.Override(.55f);
            var vig=volume.profile.Add<Vignette>(true);vig.intensity.Override(.26f);vig.smoothness.Override(.48f);
            var color=volume.profile.Add<ColorAdjustments>(true);color.contrast.Override(10);color.saturation.Override(7);
            var cameraData = view.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.requiresDepthOption = look != null && selectedBook == 1 ? CameraOverrideOption.On : CameraOverrideOption.UsePipelineSettings;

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
            // Same light recipe as the original world: soft constant fill plus one warm sun from the front left.
            float glare=book.theme=="gelo"?.74f:1; // snow is already white: keep detail in it
            sun.color=Ink(look.sun);sun.intensity=look.sun_energy*glare;
            sun.transform.rotation=Quaternion.Euler(58,-35,0);
            sun.shadowBias=.04f;sun.shadowNormalBias=.35f;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=(Ink(look.ambient).linear*look.ambient_energy*glare).gamma;
            primarySurface=Resources.Load<Material>("Pocket/Surfaces/M_"+artProfile.primaryTexturePrefix);
            secondarySurface=Resources.Load<Material>("Pocket/Surfaces/M_"+artProfile.secondaryTexturePrefix);
            fogDistance=artProfile.fogDensity;
            if(selectedBook==0)primarySurface=null; // The Crypt wears the original stone tiles instead of cobble.
            WarmGrade(sun,volume);
        }

        // Dark amber look asked by the owner: a low orange sun and a dim fill, so the torches lead.
        // Ice and Forest stay cold outside; their torches bring the warmth. Unlit warnings keep full strength
        // because the darkening comes from the lights, not from the exposure.
        void WarmGrade(Light sun,Volume volume)
        {
            var (sunHex,sunPower,fillHex,fillPower,filterHex,exposure,skyHex)=selectedBook switch
            {
                0=>("FFAA66",.3f,"54403E",.6f,"FFE0BE",-.1f,"07050A"),
                1=>("EDB06A",.38f,"463E2C",.78f,"FFE0B8",.05f,"0C0C08"),
                2=>("FFA862",.38f,"4C3629",.85f,"FFDAB2",.05f,"0A0705"),
                3=>("FF9A52",.28f,"4A3022",.46f,"FFC890",-.72f,"1A0E0A"),
                4=>("A9B8E2",.3f,"34405A",.62f,"FFEEDC",-.3f,"0A1422"),
                5=>("B8C2E6",.46f,"3E4156",.62f,"FFEEDB",.04f,"100E1B"),
                6=>("FF9C54",.45f,"50302C",.82f,"FFD2B2",.05f,"120606"),
                _=>("FFC48C",.42f,"4A3C4C",.82f,"FFE0C0",.05f,"0E0810"),
            };
            sun.color=Ink(sunHex);sun.intensity=sunPower;
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=Ink(fillHex)*fillPower;
            if(RenderSettings.fog)RenderSettings.fogColor=Color.Lerp(RenderSettings.fogColor,Ink(skyHex),.85f);
            PocketDungeon.Art.BookArtApplier.ApplySkybox(Ink(skyHex)*1.25f,Ink(skyHex),Ink(skyHex)*.6f,view);
            var profile=volume.profile;
            if(!profile.TryGet<Tonemapping>(out var tone))tone=profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            if(!profile.TryGet<Bloom>(out var bloom))bloom=profile.Add<Bloom>(true);
            bloom.threshold.Override(1.1f);bloom.intensity.Override(.5f);
            if(!profile.TryGet<ColorAdjustments>(out var grade))grade=profile.Add<ColorAdjustments>(true);
            grade.colorFilter.Override(Ink(filterHex));
            grade.postExposure.Override(exposure+.35f); // ACES is darker than Godot's Filmic at the same light
            if(profile.TryGet<Vignette>(out var vig))vig.intensity.Override(Mathf.Max(vig.intensity.value,.3f));
            if(selectedBook==5)ForestGothicGrade(sun,profile);
        }

        // Floresta: base fria (lua azul-acinzentada + ambiente em gradiente) para que só as lanternas
        // âmbar e as runas ciano HDR acendam o Bloom.
        void ForestGothicGrade(Light sun,VolumeProfile profile)
        {
            sun.color=Ink("7B8FA8");sun.intensity=.65f;sun.shadows=LightShadows.Soft;
            view.allowHDR=true;
            view.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            if(!profile.TryGet<ScreenSpaceAmbientOcclusionVolumeOverride>(out var ao))
                ao=profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(true);
            ao.active=true;ao.SetAllOverridesTo(true);
            ao.intensity=.7f;ao.radius=.35f;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=Ink("242B3D")*1.55f;
            RenderSettings.ambientEquatorColor=Ink("1D1E2B")*1.55f;
            RenderSettings.ambientGroundColor=Ink("111218")*1.4f;
            if(RenderSettings.fog)RenderSettings.fogColor=Ink("1A1E2E");
            if(profile.TryGet<Bloom>(out var bloom))
            {bloom.threshold.Override(1.0f);bloom.intensity.Override(.55f);bloom.scatter.Override(.65f);}
            if(profile.TryGet<Tonemapping>(out var tone))tone.mode.Override(TonemappingMode.ACES);
            if(!profile.TryGet<Vignette>(out var vig))vig=profile.Add<Vignette>(true);
            vig.intensity.Override(.25f);vig.smoothness.Override(.4f);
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
            "polytope/PT_Fruit_Tree_01_dead", "polytope/PT_Fruit_Tree_01_stump",
            "polytope/PT_Generic_Shrub_01_green", "polytope/PT_Grass_02",
            "hex/waterplant_A", "hex/waterplant_B", "hex/waterplant_C",
            "polytope/PT_River_Rock_Pile_02", "bits/lantern_standing", "bits/Wood_Log_A"
        };
        static readonly string[] MineProps = {
            "polytope/PT_Ore_Rock_01", "polytope/PT_Ore_Rock_01_split",
            "bits/Stone_Chunks_Large", "bits/Stone_Chunks_Small",
            "bits/Wood_Log_Stack", "bits/Pallet_Wood_Covered_A",
            "dungeon/barrel_large", "dungeon/crates_stacked",
            "bits/Iron_Nuggets", "bits/Gold_Nuggets"
        };
        static readonly string[] SandProps = {
            "worlds/ruin_column", "dungeon/pillar_decorated",
            "bits/Stone_Bricks_Stack_Large", "bits/Stone_Bricks_Stack_Medium",
            "bits/Stone_Chunks_Large", "bits/Gold_Bars_Stack_Medium",
            "dungeon/coin_stack_large", "bits/Textiles_Stack_Large_Colored", "hex/flag_yellow"
        };
        static readonly string[] IceProps = {
            "polytope/PT_Pine_Tree_03_green", "polytope/PT_Pine_Tree_03_dead",
            "polytope/PT_Menhir_Rock_02", "polytope/PT_Generic_Rock_01",
            "bits/Wood_Log_Stack", "hex/flag_blue", "hex/weaponrack",
            "hex/bucket_arrows", "bits/Stone_Chunks_Small"
        };
        static readonly string[] ForestVeg = {
            "bits/tree_dead_large", "bits/tree_dead_large_decorated",
            "polytope/PT_Pine_Tree_03_dead", "bits/grave_A", "bits/grave_B",
            "bits/gravestone", "bits/post_lantern", "bits/fence_broken"
        };
        static readonly string[] VolcanoProps = {
            "bits/Iron_Bars_Stack_Large", "bits/Iron_Bars_Stack_Medium",
            "bits/Copper_Bars_Stack_Medium", "bits/Parts_Cog", "bits/Parts_Pile_Large",
            "bits/Fuel_B_Barrels", "bits/Fuel_C_Barrels", "bits/Stone_Chunks_Large",
            "hex/flag_red", "dungeon/torch_lit"
        };
        static readonly string[] TowerProps = {
            "dungeon/shelf_large", "dungeon/pillar_decorated", "worlds/ruin_column",
            "dungeon/table_long_tablecloth_decorated_A", "dungeon/table_medium_decorated_A",
            "dungeon/candle_triple", "dungeon/shelf_small_candles",
            "bits/Parts_Cog", "hex/flag_blue", "hex/flag_yellow"
        };

        void BuildMap()
        {
            Lighting(theme);
            var staticRoot=new GameObject("Geometria modular").transform;staticRoot.SetParent(world);
            var rng=new System.Random(778+selectedBook*211);
            var cryptRng=new System.Random(4242);
            torchSpots.Clear();
            bool organicFloor = selectedBook is 1 or 2 or 4 or 5 or 6;
            string floorDecal = selectedBook is 1 or 5 ? "decal_pantano_lama" : "decal_rachadura_pedra";
            Color decalTint = selectedBook switch
            {
                1 => new Color(0.61f, 0.44f, 0.32f, 0.70f),
                4 => new Color(0.75f, 0.88f, 1.00f, 0.42f),
                5 => new Color(0.62f, 0.78f, 0.92f, 0.52f),
                6 => new Color(1.00f, 0.58f, 0.25f, 0.45f),
                _ => new Color(1f, 1f, 1f, 0.40f)
            };

            var swampMudTiles = new List<Vector3>();
            var continuousTiles = new List<Tile>();
            ComputeSwampDecks();
            ComputeBridgeRopeEdges();
            torchFlameSpots.Clear();
            var forestSites = ForestLandmarkSites();
            foreach(var t in book.cells)
            {
                var center=board.Center(t);
                bool incline=!string.IsNullOrEmpty(t.up);
                if (HasMacroTerrain)
                {
                    AddMacroTile(t, center, staticRoot, continuousTiles, rng,
                        forestSites.TryGetValue(t.area, out var landmark) && landmark == t);
                    BuildFeature(t, center);
                    continue;
                }
                Color floor=Ink(t.c switch {"x"=>"4A633B","m"=>"584433","i"=>"6C9CB4","q"=>"B98A4D","a"=>"B04224","b"=>"893322",_=>theme.cliff});
                bool edgeTile = Board.Directions.Any(d => !board.Connected(t.Key, t.Key + d));

                if(incline && selectedBook==0)CryptStairs(t,center,staticRoot);
                else if(incline)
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
                    bool across = selectedBook != 0 &&
                        Board.Directions.Count(d => d.x != 0 && board.Connected(t.Key, t.Key + d)) >
                        Board.Directions.Count(d => d.y != 0 && board.Connected(t.Key, t.Key + d));
                    if (selectedBook == 6 && secondarySurface)
                    {
                        var river = Box("Rio sob a ponte", center + Vector3.down * 1.15f,
                            across ? new Vector3(4.06f,.2f,12.2f) : new Vector3(12.2f,.2f,4.06f),
                            Ink("BC4D21"), staticRoot);
                        river.GetComponent<Renderer>().sharedMaterial = secondarySurface;
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        float offset = (i - 2) * .8f;
                        Box("Ponte", center + new Vector3(across ? offset : 0, -.17f, across ? 0 : offset),
                            across ? new Vector3(.77f,.34f,3.98f) : new Vector3(3.98f,.34f,.77f),
                            Ink(selectedBook == 6 ? "584241" : "816348"), staticRoot);
                    }
                }
                else
                {
                    var slab=Box("Base",center+Vector3.down*.62f,new Vector3(4.03f,1.13f,4.03f),floor,staticRoot);
                    if (t.c == "x") pendingAcidTiles.Add(t);
                    bool useSecondary = t.c is "m" or "i" or "q" or "a" or "b";
                    var surface = useSecondary ? secondarySurface : primarySurface;
                    var slabRenderer = slab.GetComponent<Renderer>();
                    if(surface)slabRenderer.sharedMaterial=surface;
                    if(selectedBook==0&&!useSecondary)
                    {
                        int pick=Mathf.Abs(t.Key.x*73856093^t.Key.y*19349663)>>3;
                        float yaw = (pick/3%4)*90;
                        if(t.c=="."&&!edgeTile&&CryptFloorVariant(t,center,staticRoot,pick)){}
                        else
                        {
                            bool canRock = pick%3==2 && t.c is not ("x" or "s" or "L");
                            var floorGo = NativeModel(canRock?"dungeon/floor_tile_large_rocks":"dungeon/floor_tile_large",
                                center+Vector3.down*.045f,staticRoot,1,yaw);
                            if (canRock && floorGo) removableFloorRocks.Add((center, floorGo, staticRoot, yaw));
                        }
                    }
                    if (selectedBook == 1 && !useSecondary && primarySurface)
                        swampMudTiles.Add(center);
                    else if (UsesContinuousFloor(t))
                        continuousTiles.Add(t);
                    else
                        PocketDungeon.Art.BookTileVariation.ApplyToTile(slabRenderer, t.Key, selectedBook + 1,
                            allowRandom90Rotation: organicFloor && !useSecondary, colorVariance: 0.075f);

                    // Vulcão: passarelas floor_tile_grate + meio-fio escuro de basalto ao redor das poças de lava
                    if (selectedBook == 6)
                    {
                        if (t.c is "a" or "b")
                        {
                            foreach (var d in Board.Directions)
                            {
                                if (board.Tiles.TryGetValue(t.Key + d, out var adj) && adj.c is not ("a" or "b"))
                                    Box("BordaBasalto", center + new Vector3(d.x * 1.92f, 0.06f, d.y * 1.92f),
                                        new Vector3(d.x != 0 ? 0.28f : 4.06f, 0.20f, d.y != 0 ? 0.28f : 4.06f), Ink("1F1616"), staticRoot);
                            }
                        }
                        else if (t.c == "." && Board.Directions.Count(d => board.Tiles.TryGetValue(t.Key + d, out var neighbor) && (neighbor.c is "a" or "b")) >= 2)
                        {
                            Model("dungeon/floor_tile_grate", center + Vector3.up * 0.01f, staticRoot, 0.14f, 0f, fitFootprint: true, maxFootprint: 3.96f);
                        }
                    }

                    // Gelo: quebrar borda reta do lago rachado com pedras
                    if (selectedBook == 4 && t.c == "i")
                    {
                        foreach (var d in Board.Directions)
                        {
                            if (board.Tiles.TryGetValue(t.Key + d, out var adj) && adj.c != "i" && rng.NextDouble() < 0.45)
                                Model("polytope/PT_Generic_Rock_01", center + new Vector3(d.x * 1.85f, 0f, d.y * 1.85f), staticRoot,
                                    0.55f + (float)rng.NextDouble() * 0.45f, rng.Next(360), maxFootprint: 1.25f);
                        }
                    }

                    // Minas: tábuas/trilhos no chão ligando corredores
                    if (selectedBook == 2 && t.c == "." && !edgeTile && rng.NextDouble() < 0.22)
                    {
                        string plank = rng.NextDouble() < 0.5 ? "bits/Wood_Plank_A" : "bits/Wood_Plank_B";
                        Model(plank, center + Vector3.up * 0.01f, staticRoot, 0.12f, rng.Next(2) * 90f, fitFootprint: true, maxFootprint: 2.6f);
                    }

                    if(t.c=="R")
                    {
                        string runeDecal = selectedBook == 7 ? "decal_torre_astrolabio" : "decal_heroi_anel";
                        PlaceDecal(runeDecal, center + Vector3.up * 0.022f, selectedBook == 7 ? 5.2f : 2.6f, 0f,
                            new Color(1f, 0.94f, 0.78f, 0.80f), staticRoot);
                    }
                    else if (t.c == "." && selectedBook != 5 && rng.NextDouble() < (selectedBook == 1 ? 0.49 : 0.28))
                    {
                        // The dice are always rolled so the rest of the scenery keeps its places.
                        var cracks = PlaceDecal(floorDecal, center + new Vector3((float)(rng.NextDouble() - 0.5) * 1.2f, 0.018f, (float)(rng.NextDouble() - 0.5) * 1.2f),
                            2.4f + (float)rng.NextDouble() * 1.3f, rng.Next(4) * 90f, decalTint, staticRoot);
                        if (selectedBook == 0 && cracks) cracks.SetActive(false);
                    }
                }

                foreach(var d in Board.Directions)
                {
                    var neighbor=t.Key+d;
                    if(board.Connected(t.Key,neighbor))continue;
                    var outward=new Vector3(d.x,0,d.y);
                    var side=center+outward*2;
                    bool hasNeighborTile = board.Tiles.ContainsKey(neighbor);
                    bool southCameraEdge = d.y < 0;
                    bool openBiome = selectedBook is 1 or 4 or 5 || (selectedBook == 3 && t.area >= 0 && book.areas[t.area].key == "fosso") || (selectedBook == 6 && t.bridge); // Só Pântano e Floresta são matas abertas; Cripta, Minas, Areias, Gelo, Vulcão e Torre têm muralhas contínuas!

                    if (!hasNeighborTile && !t.bridge)
                    {
                        var terrace = Box("Patamar", side + outward * 0.55f + Vector3.down * 1.15f,
                            new Vector3(d.x != 0 ? 1.15f : 4.25f, 1.45f, d.y != 0 ? 1.15f : 4.25f), floor * 0.70f, staticRoot);
                        if (primarySurface) terrace.GetComponent<Renderer>().sharedMaterial = primarySurface;
                    }
                    if (selectedBook == 0) { CryptEdge(t, center, d, staticRoot, cryptRng); continue; }

                    if(!openBiome && (!hasNeighborTile || selectedBook==0))
                    {
                        float yaw = Vector3.SignedAngle(Vector3.forward, outward, Vector3.up);
                        if (southCameraEdge)
                        {
                            // Meia-parede contínua (4.06m de largura, zero vãos!)
                            var hw = PlaceWallSegment("dungeon/wall_half", side, staticRoot, 4.08f, 0.95f, yaw);
                            if (!hw) Box("Mureta", side + Vector3.up * 0.45f, new Vector3(d.x != 0 ? .44f : 4.06f, .92f, d.y != 0 ? .44f : 4.06f), floor * .64f, staticRoot);
                            else TintWallForBook(hw);
                        }
                        else
                        {
                            string wallKey = selectedBook switch
                            {
                                2 => rng.NextDouble() < 0.45 ? "dungeon/wall_scaffold" : "dungeon/wall_cracked",
                                3 => rng.NextDouble() < 0.50 ? "dungeon/wall_arched" : "dungeon/wall",
                                6 => rng.NextDouble() < 0.35 ? "dungeon/wall_gated" : "dungeon/wall",
                                7 => rng.NextDouble() < 0.55 ? "dungeon/wall_shelves" : "dungeon/wall_arched",
                                _ => rng.NextDouble() < 0.22 ? "dungeon/wall_cracked" : "dungeon/wall"
                            };
                            float wallH = selectedBook == 0 ? 2.55f : 2.35f;
                            var wallGo = PlaceWallSegment(wallKey, side, staticRoot, 4.08f, wallH, yaw);
                            if (!wallGo)
                            {
                                var ledge = Box("Muralha", side + Vector3.up * (wallH * .5f - .06f),
                                    new Vector3(d.x != 0 ? .46f : 4.06f, wallH, d.y != 0 ? .46f : 4.06f), Ink(theme.cliff) * .68f, staticRoot);
                                if (primarySurface) ledge.GetComponent<Renderer>().sharedMaterial = selectedBook == 2 ? secondarySurface ?? primarySurface : primarySurface;
                            }
                            else TintWallForBook(wallGo);
                        }

                        // Colunas nos cantos/encontros de parede para acabamento contínuo
                        if (((t.x + t.z) & 1) == 0 && rng.NextDouble() < 0.42)
                        {
                            string colKey = selectedBook is 3 or 7 ? "worlds/ruin_column" : "dungeon/pillar_decorated";
                            Model(colKey, side + outward * .12f, staticRoot, southCameraEdge ? 1.35f : 2.65f, rng.Next(4)*90, maxFootprint: 1.15f);
                        }
                    }
                    else if (openBiome && !hasNeighborTile && !t.bridge)
                    {
                        float yaw = Vector3.SignedAngle(Vector3.forward, outward, Vector3.up);
                        Box("Degrau Borda", side + outward * .24f + Vector3.down * .42f,
                            new Vector3(d.x != 0 ? .72f : 4.06f, .95f, d.y != 0 ? .72f : 4.06f), floor * .76f, staticRoot);

                        if (selectedBook == 5)
                        {
                            // Floresta Assombrada: cerca gótica contínua + árvores mortas GRANDES (4.2m a 5.4m!) nas bordas norte/laterais
                            Model("bits/fence_broken", side, staticRoot, 1.35f, yaw, fitFootprint: true, maxFootprint: 4.04f);
                            if (!southCameraEdge && rng.NextDouble() < 0.62)
                            {
                                string bigTree = rng.NextDouble() < 0.45 ? "bits/tree_dead_large_decorated"
                                    : rng.NextDouble() < 0.7 ? "bits/tree_dead_large" : "polytope/PT_Pine_Tree_03_dead";
                                Model(bigTree, side + outward * 0.65f, staticRoot, 4.3f + (float)rng.NextDouble() * 1.3f, rng.Next(360), maxFootprint: 3.8f);
                            }
                        }
                        else if (selectedBook == 1 && !southCameraEdge && rng.NextDouble() < 0.65)
                        {
                            // Pântano: árvores retorcidas, arbustos densos, juncos e pedras de rio ao longo da margem
                            string bankProp = rng.NextDouble() < 0.35 ? "polytope/PT_Fruit_Tree_01_dead"
                                : rng.NextDouble() < 0.68 ? "polytope/PT_Generic_Shrub_01_green" : "swamp/swamp_reeds";
                            float bSize = bankProp.Contains("Tree") ? 3.5f + (float)rng.NextDouble() * 1.1f : 1.35f + (float)rng.NextDouble() * 0.6f;
                            Model(bankProp, side + outward * 0.42f, staticRoot, bSize, rng.Next(360), maxFootprint: 3.0f);
                        }
                    }
                }

                if (selectedBook == 2 && t.c is "r" or "T" or "t")
                {
                    foreach (float x in new[] { -.64f, .64f })
                        Box("Trilho da mina", center + new Vector3(0,.075f,x), new Vector3(4.02f,.11f,.11f), Ink("7F8A95"), staticRoot);
                    for (int cross = -1; cross <= 1; cross++)
                        Box("Dormente", center + new Vector3(cross * 1.29f,.032f,0), new Vector3(.22f,.07f,1.68f), Ink("66492F"), staticRoot);
                }
                if(selectedBook==0&&t.area<0)CryptLinkPost(t,center,staticRoot,cryptRng);
                if(t.c=="o"&&selectedBook==0)
                {
                    // Godot: the pillar at its own size, shield and swords toward the camera.
                    if(!NativeModel(book.areas[t.area].pillar??theme.pillar,center,staticRoot,1,180))NativeModel("dungeon/pillar_decorated",center,staticRoot,1,180);
                }
                else if(t.c=="o"&&!Model(book.areas[t.area].pillar??theme.pillar,center,staticRoot,2.55f,0,maxFootprint:1.42f))
                    Model("dungeon/pillar_decorated",center,staticRoot,2.55f,0,maxFootprint:1.42f);

                BuildFeature(t,center);
            }

            // Torre do Cartógrafo: decal_torre_astrolabio 1x no centro das salas importantes + nuvens abaixo das bordas
            if (selectedBook == 7)
            {
                for (int zi = 0; zi < book.areas.Length; zi++)
                {
                    string ztype = book.areas[zi].type;
                    Vector3 zc = ZoneCenter(zi);
                    if (book.areas[zi].key == "hub" || ztype == "chefe" || zi <= 2)
                    {
                        PlaceDecal("decal_torre_astrolabio", zc + Vector3.up * 0.024f, 6.4f, zi * 30f,
                            new Color(1f, 0.94f, 0.78f, 0.85f), staticRoot);
                        Glow(zc + Vector3.up * 2.4f, Ink("66C7FF"), 11f, 2.6f, castShadows: false);
                    }
                }
            }

            ClearMapContracts();
            ClassifyGround();
            foreach(var link in book.joins.Where(l=>l.gate>=0))
            {
                var a=board.Center(link.a);var b=board.Center(link.b);
                var p=(a+b)*.5f;var side=Flat(b-a).normalized;
                float yaw = Vector3.SignedAngle(Vector3.forward, side, Vector3.up);
                if (UsesMapContracts)
                {
                    // Contrato de stamps: portao nunca sai sozinho (alas + entulho + vegetacao, so em socket valido).
                    var stampGate = BuildForestGateStamp(link, p, side, yaw, staticRoot);
                    stampGate ??= Box("Portão",p+Vector3.up*1.35f,new Vector3(side.x!=0 ? .22f:3.7f,2.7f,side.z!=0 ? .22f:3.7f),Ink("483332"),world);
                    gates[link.gate]=stampGate;stampGate.SetActive(!GateOpen(link.gate));
                    continue;
                }
                if (selectedBook == 5 && link.gate == 9)
                    ForestModule("portao_selos", p, staticRoot, new Vector3(5.8f, 4.3f, 1.8f), yaw);
                else
                    Model(theme.arch??"bits/arch",p,staticRoot,3.2f,yaw,maxFootprint:4.4f);
                GameObject gate = selectedBook == 5 && link.gate == 9
                    ? ForestModule("grade_funeraria", p, world, new Vector3(3.8f, 2.5f, .28f), yaw)
                    : null;
                gate ??= Box("Portão",p+Vector3.up*1.35f,new Vector3(side.x!=0 ? .22f:3.7f,2.7f,side.z!=0 ? .22f:3.7f),Ink("483332"),world);
                gates[link.gate]=gate;gate.SetActive(!GateOpen(link.gate));
                // Luzes pontuais ladeando portas (Minas / Cripta / Vulcão / Torre)
                if (selectedBook is 0 or 2 or 6 or 7)
                {
                    Color doorLight = selectedBook == 2 ? Ink("FFB347") : selectedBook == 6 ? Ink("FF5A14") : selectedBook == 7 ? Ink("FFE099") : Ink("FFA458");
                    Glow(p + Vector3.up * 2.3f, doorLight, 8.5f, 2.9f, castShadows: false);
                }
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

            if (HasMacroTerrain) { BuildMacroTerrain(rng, staticRoot); MacroTorchPosts(staticRoot); MacroBorders(staticRoot); }
            else AddLandforms(rng,staticRoot);
            BuildContinuousFloor(continuousTiles, staticRoot);
            if (swampMudTiles.Count > 0) BuildSwampMud(swampMudTiles, staticRoot);
            AddGeographyGuide();
            BuildRoomStructures(staticRoot);
            PopulateDenseRoomProps(rng, staticRoot);
            BuildSwampScenery(staticRoot);
            BuildMineScenery(staticRoot);
            BuildForestScenery(staticRoot, forestSites);
            if (UsesMapContracts && !Contract.legacyForest)
            {
                var density = new GameObject("Densidade do bioma").transform;
                density.SetParent(staticRoot, false);
                BuildBiomeDensityLayers(density);
            }
            if (selectedBook == 6) BuildV16Bridges(staticRoot);
            if (UsesMapContracts) { BuildMacroWards(); ValidateMapLayout(staticRoot); }
            BuildCryptScenery(staticRoot);
            BuildOrganicAcidPools(staticRoot);
            SpawnBossArenaStructures(rng);
            mapStaticRoot = staticRoot;
            BuildTorchVfx();
            BuildV17AmbientFauna();

            // Partículas ambientes procedurais URP v3 (1 chamada por livro)
            var vfxGo = new GameObject("ParticulasAmbiente");
            vfxGo.transform.SetParent(world, false);
            ambientParticles = vfxGo.AddComponent<PocketDungeon.Art.BookAmbientParticles>();
            ambientParticles.BuildForBook(selectedBook + 1, ZoneCenter(0), 18f);
        }

        GameObject PlaceWallSegment(string key, Vector3 side, Transform parent, float targetWidth, float targetHeight, float yaw)
        {
            var holder = new GameObject("SegParede");
            holder.transform.SetParent(parent, false);
            holder.transform.SetPositionAndRotation(side, Quaternion.Euler(0f, yaw, 0f));
            var piece = Model(key, side, holder.transform, targetWidth, yaw, fitFootprint: true, maxFootprint: targetWidth + 0.1f);
            if (!piece) { Destroy(holder); return null; }
            var rs = piece.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                if (b.size.y > 0.1f)
                {
                    float yRatio = targetHeight / b.size.y;
                    holder.transform.localScale = new Vector3(1f, yRatio, 1f);
                }
            }
            holder.isStatic = true;
            return piece;
        }

        void TintWallForBook(GameObject wallGo)
        {
            if (selectedBook == 0) return;
            Color wallTint = selectedBook switch
            {
                2 => Ink("8C7666"),
                3 => Ink("E6C28E"),
                4 => Ink("BCD6EE"),
                6 => Ink("66443F"),
                7 => Ink("9A94CE"),
                _ => Color.white
            };
            TintRenderers(wallGo, wallTint);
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

        void SpawnEmissiveMushroomCluster(Vector3 basePos, System.Random rng, Transform parent)
        {
            bool cyan = rng.NextDouble() < 0.55;
            Color glowCol = cyan ? Ink("4CE8C8") : Ink("9B6BFF");
            int count = rng.Next(3, 6);
            for (int k = 0; k < count; k++)
            {
                float r = k == 0 ? 0f : 0.42f + (float)rng.NextDouble() * 0.65f;
                float a = (float)(rng.NextDouble() * Math.PI * 2.0);
                Vector3 p = basePos + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                var mush = Model("polytope/PT_Caesars_Mushroom_01", p, parent, k == 0 ? 1.05f : 0.62f + (float)rng.NextDouble() * 0.32f, rng.Next(360), maxFootprint: 1.2f);
                if (mush)
                {
                    var block = new MaterialPropertyBlock();
                    foreach (var rend in mush.GetComponentsInChildren<Renderer>())
                    {
                        rend.GetPropertyBlock(block);
                        block.SetColor("_BaseColor", glowCol * 1.65f);
                        rend.SetPropertyBlock(block);
                    }
                }
            }
            Glow(basePos + Vector3.up * 0.9f, glowCol, 7.5f, 3.2f, castShadows: false);
        }

        Mesh swampMudMesh;

        void BuildSwampMud(List<Vector3> tiles, Transform parent)
        {
            const float halfWidth = 2.021f;
            const float uvScale = .14f;
            var vertices = new Vector3[tiles.Count * 4];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[tiles.Count * 6];
            for (int i = 0; i < tiles.Count; i++)
            {
                Vector3 center = tiles[i] - Vector3.up * .047f;
                int index = i * 4;
                vertices[index] = center + new Vector3(-halfWidth, 0, -halfWidth);
                vertices[index + 1] = center + new Vector3(-halfWidth, 0, halfWidth);
                vertices[index + 2] = center + new Vector3(halfWidth, 0, halfWidth);
                vertices[index + 3] = center + new Vector3(halfWidth, 0, -halfWidth);
                for (int j = index; j < index + 4; j++)
                    uvs[j] = new Vector2(vertices[j].x, vertices[j].z) * uvScale;
                int triangle = i * 6;
                triangles[triangle] = index;
                triangles[triangle + 1] = index + 1;
                triangles[triangle + 2] = index + 2;
                triangles[triangle + 3] = index;
                triangles[triangle + 4] = index + 2;
                triangles[triangle + 5] = index + 3;
            }
            swampMudMesh = new Mesh { name = "Lama cont?nua", vertices = vertices, uv = uvs, triangles = triangles };
            swampMudMesh.RecalculateNormals();
            swampMudMesh.RecalculateTangents();
            var mud = new GameObject("Lama cont?nua", typeof(MeshFilter), typeof(MeshRenderer));
            mud.transform.SetParent(parent, false);
            mud.GetComponent<MeshFilter>().sharedMesh = swampMudMesh;
            mud.GetComponent<MeshRenderer>().sharedMaterial = primarySurface;
        }

        readonly Mesh[] puddleMeshes = new Mesh[6];

        void SpawnSwampPuddle(Vector3 center, System.Random rng, Transform parent, float scale = 1f)
        {
            var water = PondWater();

            float radiusX = 1.05f + (float)rng.NextDouble() * 1.30f;
            float radiusZ = .70f + (float)rng.NextDouble() * .95f;
            int variant = rng.Next(puddleMeshes.Length);
            var puddle = new GameObject("Po?a rasa", typeof(MeshFilter), typeof(MeshRenderer));
            puddle.layer = PondLayer;
            puddle.transform.SetParent(parent);
            puddle.transform.SetPositionAndRotation(center, Quaternion.Euler(0, rng.Next(360), 0));
            puddle.transform.localScale = new Vector3(radiusX * scale, 1, radiusZ * scale);
            var mesh = puddleMeshes[variant];
            if (!mesh) puddleMeshes[variant] = mesh = CreatePuddleMesh(variant);
            puddle.GetComponent<MeshFilter>().sharedMesh = mesh;
            var surface = puddle.GetComponent<MeshRenderer>();
            surface.sharedMaterial = water;
            surface.shadowCastingMode = ShadowCastingMode.Off;

            float bank = (float)rng.NextDouble() * Mathf.PI * 2f;
            for (int k = 0; k < 5; k++)
            {
                float angle = bank + (k - 2) * .27f;
                var rim = puddle.transform.TransformPoint(new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (.70f + .07f * k));
                string prop = k == 0 ? "hex/waterlily_A" : k % 2 == 0 ? "polytope/PT_Grass_02" : "swamp/swamp_reeds";
                Model(prop, rim, parent, k == 0 ? .29f : .7f + .13f * k, rng.Next(360), maxFootprint: .75f);
            }
        }

        static Mesh CreatePuddleMesh(int variant)
        {
            const int sides = 28;
            var vertices = new Vector3[1 + sides * 2];
            var uv = new Vector2[vertices.Length];
            var triangles = new int[sides * 9];
            vertices[0] = Vector3.up * .072f;
            uv[0] = Vector2.one * .5f;
            for (int i = 0; i < sides; i++)
            {
                float angle = Mathf.PI * 2 * i / sides;
                float radius = 1f + .19f * Mathf.Sin(angle * 3 + variant) + .12f * Mathf.Cos(angle * 5 - variant * .8f);
                var point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                int inner = i + 1, outer = inner + sides;
                vertices[inner] = new Vector3(point.x * .77f, .072f, point.y * .77f);
                vertices[outer] = new Vector3(point.x, .026f, point.y);
                uv[inner] = Vector2.one * .5f + point * .38f;
                uv[outer] = Vector2.one * .5f + point * .5f;
                int next = (i + 1) % sides + 1;
                int offset = i * 9;
                triangles[offset] = 0; triangles[offset + 1] = next; triangles[offset + 2] = inner;
                triangles[offset + 3] = inner; triangles[offset + 4] = next; triangles[offset + 5] = outer;
                triangles[offset + 6] = next; triangles[offset + 7] = next + sides; triangles[offset + 8] = outer;
            }
            var mesh = new Mesh { name = "Margem irregular", vertices = vertices, uv = uv, triangles = triangles };
            var shoreFade = new Color32[vertices.Length];
            for (int i = 0; i < shoreFade.Length; i++)
                shoreFade[i] = new Color32(255, 255, 255, i <= sides ? (byte)255 : (byte)0);
            mesh.colors32 = shoreFade;
            mesh.normals = Enumerable.Repeat(Vector3.up, vertices.Length).ToArray();
            mesh.RecalculateTangents();
            return mesh;
        }

        string[] BookClusterPool() => selectedBook switch
        {
            1 => SwampVeg,
            2 => MineProps,
            3 => SandProps,
            4 => IceProps,
            5 => ForestVeg,
            6 => VolcanoProps,
            7 => TowerProps,
            _ => new[] { "dungeon/barrel_large", "dungeon/barrel_small_stack", "dungeon/crates_stacked", "dungeon/chest", "dungeon/pillar_decorated", "dungeon/shelf_small_candles" }
        };

        /// <summary>
        /// Densidade v3: 18 a 25 props agrupados em trios/quartetos nos cantos, paredes e portas de cada sala,
        /// mantendo o centro de combate 100% desobstruído (Regra 70/25/5).
        /// </summary>
        void PopulateDenseRoomProps(System.Random rng, Transform scenery)
        {
            string[] pool = BookClusterPool();
            for (int areaIdx = 0; areaIdx < book.areas.Length; areaIdx++)
            {
                var zone = book.areas[areaIdx];
                if (selectedBook == 5 && zone.key == "enigma") continue;
                var roomCells = book.cells.Where(t => t.area == areaIdx && t.c == "." && string.IsNullOrEmpty(t.up) && !t.bridge).ToArray();
                if (roomCells.Length < 4) continue;
                Vector3 center = ZoneCenter(areaIdx);

                var edgeCells = roomCells
                    .Where(t => Board.Directions.Any(d => !board.Connected(t.Key, t.Key + d)) && Distance(board.Center(t), center) > 2.4f)
                    .OrderByDescending(t => Board.Directions.Count(d => !board.Connected(t.Key, t.Key + d))) // prioriza cantos!
                    .ThenBy(_ => rng.Next())
                    .ToArray();
                if (edgeCells.Length == 0 && HasMacroTerrain)
                    edgeCells = roomCells.Where(t => Distance(board.Center(t), center) > 4f)
                        .OrderBy(t => Distance(board.Center(t), center)).Take(6).ToArray();
                if (edgeCells.Length == 0) continue;

                // Poças rasas + toras/raízes no Pântano (Livro 2)
                if (selectedBook == 1)
                {
                    if (zone.key == "hub")
                    {
                        SpawnSwampPuddle(center + new Vector3(-6.2f, 0, 3.3f), rng, scenery, 1.30f);
                        SpawnSwampPuddle(center + new Vector3(6.0f, 0, 3.9f), rng, scenery, 1.54f);
                        SpawnSwampPuddle(center + new Vector3(-5.4f, 0, -3.7f), rng, scenery, 1.40f);
                        SpawnSwampPuddle(center + new Vector3(5.4f, 0, -3.4f), rng, scenery, 1.32f);
                    }
                    else
                    {
                        int puddles = Mathf.Min(3, Mathf.Max(2, roomCells.Length / 14));
                        for (int p = 0; p < puddles && p < edgeCells.Length; p++)
                        {
                            Vector3 pPos = Vector3.Lerp(board.Center(edgeCells[p]), center, 0.32f);
                            if (!items.Any(x => Distance(x.position, pPos) < 2.4f))
                                SpawnSwampPuddle(pPos, rng, scenery);
                        }
                    }
                    for (int lg = 0; lg < 2 && lg < edgeCells.Length; lg++)
                    {
                        Vector3 lPos = board.Center(edgeCells[(lg * 3) % edgeCells.Length]);
                        Model(lg == 0 ? "polytope/PT_Fruit_Tree_01_logs" : "bits/Wood_Log_B", lPos, scenery, 2.35f, rng.Next(360), fitFootprint: true);
                        Model("swamp/swamp_stump", lPos + new Vector3(.75f, 0, -.64f), scenery, 1.10f, rng.Next(360), maxFootprint: 1.65f);
                        for (int tuft = 0; tuft < 3; tuft++)
                        {
                            var tuftPosition = lPos + new Vector3(-.60f + tuft * .54f, 0, .82f + (float)rng.NextDouble() * .38f);
                            Model("polytope/PT_Grass_02", tuftPosition, scenery, .9f + tuft * .15f, rng.Next(360), maxFootprint: .85f);
                        }
                    }
                }

                // Fungos luminosos acompanham o trecho úmido, onde ajudam a compor o bosque.
                if (selectedBook == 5 && zone.key == "fosso")
                {
                    int groups = Mathf.Min(2, edgeCells.Length);
                    for (int g = 0; g < groups; g++)
                    {
                        Vector3 gPos = board.Center(edgeCells[(g * Mathf.Max(1, edgeCells.Length / groups)) % edgeCells.Length]);
                        var border = Board.Directions.FirstOrDefault(d => !board.Connected(edgeCells[(g * Mathf.Max(1, edgeCells.Length / groups)) % edgeCells.Length].Key,
                            edgeCells[(g * Mathf.Max(1, edgeCells.Length / groups)) % edgeCells.Length].Key + d));
                        SpawnEmissiveMushroomCluster(gPos + new Vector3(border.x, 0f, border.y) * 1.15f, rng, scenery);
                    }
                }

                // Clusters densos (meta: 18 a 24 props por sala!)
                int targetProps = Mathf.Clamp(roomCells.Length / 2 + 8, 16, 24);
                int placed = 0;
                for (int ci = 0; ci < edgeCells.Length && placed < targetProps; ci++)
                {
                    var cell = edgeCells[ci];
                    Vector3 cellCenter = board.Center(cell);
                    if (items.Any(x => Distance(x.position, cellCenter) < 1.9f) ||
                        book.joins.Any(j => Distance(board.Center(j.a), cellCenter) < 2.2f || Distance(board.Center(j.b), cellCenter) < 2.2f))
                        continue;

                    var blockedDirs = Board.Directions.Where(d => !board.Connected(cell.Key, cell.Key + d)).ToArray();
                    Vector2Int wallDir = blockedDirs.Length > 0 ? blockedDirs[0] : Vector2Int.zero;
                    Vector3 anchorBase = cellCenter + new Vector3(wallDir.x, 0f, wallDir.y) * 1.38f;
                    if (blockedDirs.Length >= 2)
                        anchorBase += new Vector3(blockedDirs[1].x, 0f, blockedDirs[1].y) * 0.95f;

                    int clusterCount = Mathf.Min(rng.Next(2, 5), targetProps - placed);
                    for (int k = 0; k < clusterCount; k++)
                    {
                        string modelKey = pool[(areaIdx * 7 + ci * 3 + k) % pool.Length];
                        Vector3 offset = k == 0 ? Vector3.zero : new Vector3(
                            (float)(rng.NextDouble() - 0.5) * 1.55f, 0f, (float)(rng.NextDouble() - 0.5) * 1.55f);
                        Vector3 pos = anchorBase + offset;
                        if (Distance(pos, center) < 2.6f || constructionColliders.ContainsKey(Board.Key(pos))) continue;

                        float baseSize = modelKey.Contains("tree_dead_large") ? 4.4f
                            : modelKey.Contains("Tree") ? 3.2f
                            : modelKey.Contains("shelf_large") || modelKey.Contains("column") || modelKey.Contains("pillar") ? 2.65f
                            : modelKey.Contains("Menhir") ? 2.15f
                            : modelKey.Contains("table") || modelKey.Contains("flag") || modelKey.Contains("lantern") ? 1.55f
                            : k == 0 ? 1.28f : 0.86f;

                        var go = Model(modelKey, pos, scenery, baseSize, rng.Next(360), maxFootprint: modelKey.Contains("tree") || modelKey.Contains("Tree") ? 3.4f : 2.1f);
                        if (go)
                        {
                            if (selectedBook == 6 && modelKey.Contains("Stone_Chunks"))
                                TintRenderers(go, Ink("2B2020"));
                            removableDecorProps.Add((pos, go));
                            placed++;
                        }
                    }
                }

                // Luzes pontuais temáticas de destaque por sala
                Color accentLight = selectedBook switch
                {
                    1 => Ink("B8FF6B"), // lanternas verde-limão no Pântano
                    2 => Ink("4CE8FF"), // brilho ciano nos cristais das Minas
                    4 => Ink("FF8C2B"), // fogueiras âmbar no Gelo
                    5 => Ink("FFB057"), // lampiões âmbar na Floresta
                    6 => Ink("FF5A14"), // calor laranja sobre a lava no Vulcão
                    7 => Ink("FFE099"), // velas douradas na Torre
                    _ => Ink(theme.beacon_color ?? theme.flame)
                };
                Vector3 beaconPos = edgeCells.Length > 0 ? board.Center(edgeCells[0]) : center + new Vector3(2.5f, 0f, 2.5f);
                string beaconModel = selectedBook switch
                {
                    1 => "bits/lantern_standing",
                    4 => "dungeon/torch_lit",
                    5 => "bits/post_lantern",
                    7 => "dungeon/candle_triple",
                    _ => theme.beacon_item ?? "dungeon/torch_lit"
                };
                Model(beaconModel, beaconPos + new Vector3(0.6f, 0f, 0.6f), scenery, 1.55f, 0f, maxFootprint: 1.15f);
                Glow(beaconPos + new Vector3(0.6f, 2.0f, 0.6f), accentLight, 10.5f, selectedBook == 4 ? 3.4f : 3.6f, castShadows: shadowLightsPlaced < 4);
            }
        }

        void AddLandforms(System.Random rng,Transform parent)
        {
            mapBounds[0]=new Vector3(book.cells.Min(t=>t.x)*4,0,book.cells.Min(t=>t.z)*4);
            mapBounds[1]=new Vector3(book.cells.Max(t=>t.x)*4,0,book.cells.Max(t=>t.z)*4);
            Vector3 mid=(mapBounds[0]+mapBounds[1])*.5f;
            if(selectedBook!=0)
            {
                Color tint=Ink(selectedBook switch {1=>"1B3328",2=>"221B18",3=>"9E744B",4=>"466982",5=>"132030",6=>"3B120C",_=>"1A1B3D"});
                float bottom = book.cells.Min(tile => tile.low) * Board.Step - 4.6f;
                Vector3 dimensions = mapBounds[1] - mapBounds[0];
                var abyss = Box("Horizonte", mid + Vector3.up * bottom,
                    new Vector3(dimensions.x + 90f, .85f, dimensions.z + 90f), tint, parent);
                if (selectedBook == 1) abyss.GetComponent<Renderer>().sharedMaterial.SetFloat("_Smoothness", .83f);
                if (selectedBook == 4 && secondarySurface)
                    abyss.GetComponent<Renderer>().sharedMaterial = secondarySurface;

                var types=theme.vista_far?.Length>0?theme.vista_far:theme.trees?.Length>0?theme.trees:theme.props;
                for(int i=0;i<84;i++)
                {
                    var p=new Vector3(Mathf.Lerp(mapBounds[0].x-18,mapBounds[1].x+18,(float)rng.NextDouble()),
                        selectedBook == 7 ? -2.2f : bottom + .8f,
                        Mathf.Lerp(mapBounds[0].z-18,mapBounds[1].z+18,(float)rng.NextDouble()));
                    if(book.cells.Any(t=>(t.Key-Board.Key(p)).sqrMagnitude<7))continue;
                    if (selectedBook == 7 && rng.NextDouble() < 0.72)
                    {
                        string cloud = rng.NextDouble() < 0.5 ? "hex/cloud_big" : "hex/cloud_small";
                        Model(cloud, p, parent, 2.6f + (float)rng.NextDouble() * 2.2f, rng.Next(360), fitFootprint: true, maxFootprint: 7.5f);
                    }
                    else if ((selectedBook == 1 || selectedBook == 5 || selectedBook == 4) && rng.NextDouble() < 0.70)
                    {
                        string veg = selectedBook == 1 ? SwampVeg[rng.Next(4)]
                            : selectedBook == 4 ? "polytope/PT_Pine_Tree_03_green"
                            : ForestVeg[rng.Next(3)];
                        Model(veg, p, parent, 4.2f + (float)rng.NextDouble() * 2.8f, rng.Next(360), maxFootprint: 6.5f);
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
                case "L":AddItem("placa",p,t.area,0,"dungeon/floor_tile_small_decorated",Ink("9485B6"));break;
                case "A":if(book.areas[t.area].type=="jaulas")AddItem("alavanca",p,t.area,0,"bits/post_lantern",Ink("AF977B"));break;
                case "G":AddItem("jaula",p,t.area,0,"worlds/bars",Ink("6F6676"));break;
                case "B":AddItem("fogueira",p,t.area,0,"dungeon/torch_lit",Ink(theme.flame));
                    Glow(p+Vector3.up*1.4f,selectedBook==4?Ink("FF8C2B"):Ink(theme.flame),8.5f,3.4f, castShadows: shadowLightsPlaced < 4);
                    if (selectedBook == 4) Model("bits/Wood_Log_Stack", p + new Vector3(0.95f, 0f, -0.5f), world, 0.78f, 35f, maxFootprint: 1.4f);
                    break;
                case "W":AddItem("fonte",p,t.area,0,"dungeon/fountain",Ink("6DC5CE"));break;
                case "O":AddItem("portal",p,t.area,0,theme.arch??"bits/arch",Ink("BA8BE4"));break;
                case "T":case "t":AddItem("carrinho",p,t.area,t.c=="T"?1:0,"hex/wheelbarrow",Ink("886B49"));break;
            }
        }

        Vector3 ZoneCenter(int i)
        {
            if (HasMacroTerrain) return board.Center(book.areas[i].anchor);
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
                if(parent.name=="Geometria modular" || parent.name=="Biblioteca 3D" || parent.name=="SegParede")r.gameObject.isStatic=true;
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
        // Real size of the original asset, already in metres. (Imported bounds of skinned files are 100x too big, so they are ignored.)
        GameObject NativeModel(string key,Vector3 position,Transform parent,float scale,float yaw)
        {
            if(string.IsNullOrWhiteSpace(key))return null;
            key=key.Replace("res://assets/","").Replace(".gltf","").Replace(".glb","");
            if(!models.TryGetValue(key,out var asset))models[key]=asset=Resources.Load<GameObject>("Pocket/Models/"+key);
            if(!asset)return null;
            var turn=Quaternion.Euler(0,yaw,0);
            var result=Instantiate(asset,position+turn*asset.transform.localPosition*scale,turn*asset.transform.localRotation,parent);
            result.name=asset.name;
            result.transform.localScale=asset.transform.localScale*scale;
            foreach(var part in result.GetComponentsInChildren<Renderer>(true))
                if(part.name.IndexOf("Icosphere",StringComparison.OrdinalIgnoreCase)>=0)part.gameObject.SetActive(false);
            ApplyModelSurfaces(key,result.GetComponentsInChildren<Renderer>());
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
        Light Glow(Vector3 p,Color color,float range,float intensity,bool castShadows=false)
        {
            var light=new GameObject("Lume",typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(world);light.transform.position=p;
            light.type=LightType.Point;light.color=color;light.range=range;light.intensity=intensity*(mode==0?1:selectedBook==0?.36f:.75f);
            if (castShadows)
            {
                light.shadows = LightShadows.Soft;
                light.shadowStrength = 0.72f;
                shadowLightsPlaced++;
            }
            return light;
        }
    }
}
