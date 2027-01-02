using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace PocketDungeon
{
    /// <summary>Peca de um cluster meso ou do scatter micro (chaves alternativas, altura, pegada e parte do KitCamaleao).</summary>
    public sealed class KitPiece
    {
        public string[] keys;
        public float hMin, hMax, fp = 1.2f, jitter;
        public KitPart part = KitPart.Vegetacao;
        public bool shadows;
        public KitPiece(float hMin, float hMax, float fp, KitPart part, float jitter, bool shadows, params string[] keys)
        { this.hMin = hMin; this.hMax = hMax; this.fp = fp; this.part = part; this.jitter = jitter; this.shadows = shadows; this.keys = keys; }
    }

    /// <summary>Stamp de portao do bioma: arco + 2 alas + entulho + vegetacao de base; sem socket vira selo natural.</summary>
    public sealed class GateKit
    {
        public string arch, archGate9, barrier, wall, seal;
        public Vector3 archSize = new(5.4f, 4.0f, 1.4f), archGate9Size = new(5.8f, 4.3f, 1.8f);
        public Vector3 barrierSize = new(3.8f, 2.5f, .28f), sealSize = new(4.2f, 2.6f, 1.6f);
        public Vector3 wardWallSize = new(3.95f, 1.15f, .66f), brokenWallSize = new(3.95f, .85f, .62f);
        public string rubbleA, rubbleB, rubbleVeg, footRoot, footBush;
    }

    /// <summary>
    /// Contrato de layout por bioma (skill terreno-de-bioma-por-contratos): proporcao do chao, ruinas reais,
    /// kit de densidade em 3 camadas e stamp de portao. A floresta usa o caminho original (legacyForest).
    /// </summary>
    public sealed class BiomeContract
    {
        public string name;
        public GroundRatio ground;
        public bool floorBlend;          // so a floresta mistura pedra/terra no shader do piso continuo
        public bool legacyForest;        // densidade feita por BuildForestDensityLayers (nao mexer)
        public string[] ruinAreas = new string[0];                       // area inteira e construcao
        public (string key, int sqr)[] ruinAnchors = new (string, int)[0]; // raio em volta da ancora
        public string[] hazardCells = new string[0];                     // agua/lava: sem scatter seco, trilha evita
        public string[] edgeShrubs, cameraShrubs, backTrees, edgeRocks;
        public float shrubMin = 1.1f, shrubMax = 1.6f, camMin = .6f, camMax = .9f, treeMin = 5.2f, treeMax = 7.4f;
        public float backTreeChance = .55f, rockChance = .35f;
        public KitPiece[][] meso;
        public KitPiece[] micro;
        public int microPerCell = 3;
        public int pathMicroPerCell = 1;
        public KitPiece[] hazardMicro;
        public float hazardChance = .5f;
        public bool hazardWalkable;
        public int hazardPerCell = -1;      // pecas por celula de perigo andavel (-1 = microPerCell)
        public KitPiece[][] hazardMeso;     // clusters sobre o perigo andavel (gelo, lama); null = meso
        public KitPiece[] pathDressing;
        public KitPiece[] ruinDressing;     // entulho/detalhe de construcao nas celulas Ruin (fora do miolo de interacao)
        public float ruinChance;
        public float pathChance;
        public GateKit gate;

        static readonly Dictionary<int, BiomeContract> cache = new();
        public static BiomeContract For(int book)
        {
            if (!cache.TryGetValue(book, out var c)) cache[book] = c = Create(book);
            return c;
        }

        static string[] Rocks => new[] { "hex/rock_single_A", "hex/rock_single_B", "hex/rock_single_C", "hex/rock_single_D", "hex/rock_single_E" };

        static BiomeContract Create(int book) => book switch
        {
            5 => new BiomeContract
            {
                name = "Floresta Assombrada", legacyForest = true, floorBlend = true,
                ground = FloorPreset.For(5).ground,
                ruinAreas = new[] { "enigma" }, ruinAnchors = new[] { ("sala2", 2) },
                gate = new GateKit
                {
                    arch = "forest/arco_pedra", archGate9 = "forest/portao_selos", barrier = "forest/grade_funeraria",
                    wall = "forest/mureta", seal = "forest/raiz_anciao",
                    rubbleA = "bits/Stone_Chunks_Small", rubbleB = "polytope/PT_River_Rock_Pile_02", rubbleVeg = "forest/samambaia",
                    footRoot = "forest/raiz_rasteira", footBush = "forest/moita_seca"
                }
            },
            1 => Swamp(),
            4 => Ice(),
            3 => Sands(),
            6 => Volcano(),
            7 => Tower(),
            2 => Mines(),
            _ => null
        };

        // Minas (Deadmines/Blackrock Depths/minas de Dun Morogh): caverna escavada, proporcao meio invertida.
        // "Mata" = chao de galeria com veios de minerio, desabamentos e restos de trabalho; trilhos ficam limpos.
        static BiomeContract Mines() => new BiomeContract
        {
            name = "Minas",
            ground = new GroundRatio { wildernessMin = .45f, pathMin = .14f, pathMax = .28f, pathTarget = .19f, ruinMin = .06f, ruinMax = .35f },
            ruinAnchors = new[] { ("chefe", 8), ("tesouro", 4), ("jaulas", 4), ("preparo", 2), ("inicio", 2) },
            hazardCells = new[] { "r", "T" }, hazardChance = 0f,
            edgeShrubs = new[] { "bits/Stone_Chunks_Large", "polytope/PT_Ore_Rock_01_split", "bits/Wood_Log_Stack" },
            cameraShrubs = new[] { "bits/Stone_Chunks_Small", "bits/Copper_Nuggets" },
            backTrees = new[] { "polytope/PT_Generic_Rock_01", "polytope/PT_Ore_Rock_01", "polytope/PT_Menhir_Rock_02", "hex/rock_single_C" },
            edgeRocks = new[] { "hex/rock_single_A", "hex/rock_single_D", "bits/Parts_Pile_Medium" },
            shrubMin = .7f, shrubMax = 1.1f, camMin = .3f, camMax = .5f, treeMin = 2.6f, treeMax = 4.2f, backTreeChance = .75f, rockChance = .45f,
            meso = new[]
            {
                new[] { // veio de minerio com pepitas
                    new KitPiece(.9f, 1.4f, 2f, KitPart.Rocha, 0f, true, "polytope/PT_Ore_Rock_01", "polytope/PT_Ore_Rock_01_split"),
                    new KitPiece(.18f, .28f, .7f, KitPart.Resto, 1f, false, "bits/Iron_Nuggets", "bits/Copper_Nuggets", "bits/Gold_Nuggets") },
                new[] { // pilha de suprimentos
                    new KitPiece(1f, 1.4f, 1.6f, KitPart.Resto, 0f, true, "dungeon/crates_stacked", "bits/Pallet_Wood_Covered_A", "bits/Pallet_Wood_Covered_B"),
                    new KitPiece(.7f, 1f, 1f, KitPart.Resto, 1.2f, false, "dungeon/barrel_small", "bits/Fuel_A_Barrels"),
                    new KitPiece(.3f, .5f, 1.4f, KitPart.Resto, 1.2f, false, "bits/Wood_Planks_Stack_Small") },
                new[] { // sucata de vagonete
                    new KitPiece(.5f, .8f, 1.8f, KitPart.Resto, 0f, true, "bits/Parts_Pile_Large", "bits/Parts_Pile_Medium"),
                    new KitPiece(.15f, .25f, .7f, KitPart.Resto, 1f, false, "bits/Parts_Cog"),
                    new KitPiece(.08f, .12f, 1.6f, KitPart.Resto, 1.1f, false, "bits/Wood_Plank_A", "bits/Wood_Plank_B") },
                new[] { // desabamento
                    new KitPiece(.6f, 1f, 2f, KitPart.Rocha, 0f, true, "bits/Stone_Chunks_Large", "polytope/PT_Generic_Rock_01"),
                    new KitPiece(.35f, .6f, 1.1f, KitPart.Rocha, 1.2f, false, Rocks),
                    new KitPiece(.4f, .6f, 1.4f, KitPart.Resto, 1.2f, false, "bits/Wood_Log_A", "bits/Wood_Log_B") },
                new[] { // posto de lampiao com lingotes
                    new KitPiece(1.4f, 1.9f, .8f, KitPart.Resto, 0f, true, "bits/lantern_standing", "bits/post_lantern"),
                    new KitPiece(.3f, .5f, 1.2f, KitPart.Resto, 1f, false, "bits/Iron_Bars_Stack_Medium", "bits/Copper_Bars_Stack_Medium") },
            },
            micro = new[]
            {
                new KitPiece(.3f, .45f, 1.3f, KitPart.Rocha, 0f, false, "bits/Stone_Chunks_Small"),
                new KitPiece(.4f, .7f, 1.3f, KitPart.Rocha, 0f, false, Rocks),
                new KitPiece(.15f, .25f, .7f, KitPart.Resto, 0f, false, "bits/Iron_Nuggets", "bits/Copper_Nuggets", "bits/Silver_Nuggets"),
                new KitPiece(.07f, .1f, 1.5f, KitPart.Resto, 0f, false, "bits/Wood_Plank_A", "bits/Wood_Plank_C"),
                new KitPiece(.45f, .7f, 1.2f, KitPart.Rocha, 0f, false, "polytope/PT_Ore_Rock_01_split"),
            },
            microPerCell = 3,
            ruinDressing = new[] {
                new KitPiece(1.3f, 1.8f, .8f, KitPart.Resto, 0f, true, "bits/lantern_standing"),
                new KitPiece(.35f, .55f, 1.4f, KitPart.Resto, 0f, false, "bits/Wood_Planks_Stack_Small", "bits/Iron_Bars_Stack_Medium"),
                new KitPiece(.4f, .65f, 1.4f, KitPart.Rocha, 0f, false, "bits/Stone_Chunks_Large") },
            ruinChance = .3f,
            gate = new GateKit
            {
                arch = "dungeon/wall_doorway_scaffold", barrier = "dungeon/barrier", wall = "dungeon/wall_half", seal = "polytope/PT_Ore_Rock_01",
                barrierSize = new(3.8f, 2.4f, .5f),
                rubbleA = "bits/Stone_Chunks_Large", rubbleB = "bits/Parts_Pile_Medium", rubbleVeg = "bits/Stone_Chunks_Small",
                footRoot = "bits/Wood_Plank_A", footBush = "bits/Stone_Chunks_Small"
            }
        };

        // Torre (Karazhan/Dalaran/Violet Hold): bioma construido, proporcao invertida. "Mata" aqui e o chao
        // de biblioteca entulhado (pilhas de livros, paginas, velas, estantes); trilha = corredor de lajes.
        static BiomeContract Tower() => new BiomeContract
        {
            name = "Torre",
            ground = new GroundRatio { wildernessMin = .42f, pathMin = .14f, pathMax = .30f, pathTarget = .2f, ruinMin = .10f, ruinMax = .38f },
            ruinAreas = new[] { "hub" },
            ruinAnchors = new[] { ("enigma", 6), ("chefe", 10), ("tesouro", 6), ("jaulas", 4), ("inicio", 2) },
            edgeShrubs = new[] { "worlds/tower_books", "dungeon/shelf_small_candles", "dungeon/box_stacked" },
            cameraShrubs = new[] { "worlds/tower_books", "bits/candle_melted" },
            backTrees = new[] { "dungeon/shelf_large", "dungeon/shelf_large", "dungeon/pillar_decorated", "worlds/tower_globe" },
            edgeRocks = new[] { "bits/Stone_Bricks_Stack_Small", "dungeon/barrel_small", "dungeon/crates_stacked" },
            shrubMin = .8f, shrubMax = 1.3f, camMin = .45f, camMax = .7f, treeMin = 3.4f, treeMax = 4.8f, backTreeChance = .7f, rockChance = .4f,
            meso = new[]
            {
                new[] { // estante tombada com livros espalhados
                    new KitPiece(1.8f, 2.4f, 2.2f, KitPart.Resto, 0f, true, "dungeon/shelf_large", "dungeon/shelf_small_candles"),
                    new KitPiece(.4f, .6f, 1f, KitPart.Resto, 1.1f, false, "worlds/tower_books"),
                    new KitPiece(.08f, .14f, .5f, KitPart.Resto, 1.2f, false, "worlds/tower_page") },
                new[] { // mesa de estudo com vela e banco
                    new KitPiece(.8f, 1f, 1.8f, KitPart.Resto, 0f, true, "dungeon/table_small_decorated_B", "dungeon/table_medium_decorated_A"),
                    new KitPiece(.5f, .7f, .8f, KitPart.Resto, 1.1f, false, "dungeon/stool", "dungeon/chair"),
                    new KitPiece(.3f, .45f, .6f, KitPart.Resto, .9f, false, "bits/candle_melted", "dungeon/candle_triple") },
                new[] { // globo arcano com pilhas de tomos
                    new KitPiece(1.2f, 1.6f, 1.3f, KitPart.Resto, 0f, true, "worlds/tower_globe"),
                    new KitPiece(.4f, .6f, 1f, KitPart.Resto, 1.1f, false, "worlds/tower_books") },
                new[] { // caixotes de mudanca da biblioteca
                    new KitPiece(1f, 1.4f, 1.6f, KitPart.Resto, 0f, true, "dungeon/crates_stacked", "dungeon/box_stacked"),
                    new KitPiece(.5f, .7f, .9f, KitPart.Resto, 1.1f, false, "dungeon/barrel_small"),
                    new KitPiece(.08f, .14f, .5f, KitPart.Resto, 1.2f, false, "worlds/tower_page") },
                new[] { // pilar desabado
                    new KitPiece(.5f, .8f, 1.8f, KitPart.Rocha, 0f, true, "bits/Stone_Bricks_Stack_Medium", "bits/Stone_Bricks_Stack_Small"),
                    new KitPiece(.3f, .5f, 1f, KitPart.Rocha, 1.2f, false, "bits/Stone_Chunks_Small") },
                new[] { // bau de pergaminhos e garrafas
                    new KitPiece(.6f, .8f, 1.3f, KitPart.Resto, 0f, true, "dungeon/trunk_medium_B"),
                    new KitPiece(.3f, .4f, .5f, KitPart.Resto, 1f, false, "dungeon/bottle_A_green", "dungeon/bottle_A_labeled_brown"),
                    new KitPiece(.08f, .14f, .5f, KitPart.Resto, 1.1f, false, "worlds/tower_page") },
            },
            micro = new[]
            {
                new KitPiece(.35f, .55f, 1f, KitPart.Resto, 0f, false, "worlds/tower_books"),
                new KitPiece(.08f, .14f, .5f, KitPart.Resto, 0f, false, "worlds/tower_page"),
                new KitPiece(.25f, .4f, .5f, KitPart.Resto, 0f, false, "bits/candle_melted"),
                new KitPiece(.25f, .35f, .45f, KitPart.Resto, 0f, false, "dungeon/bottle_A_green", "dungeon/bottle_A_labeled_brown"),
                new KitPiece(.25f, .4f, 1.1f, KitPart.Rocha, 0f, false, "bits/Stone_Chunks_Small"),
            },
            microPerCell = 3, pathMicroPerCell = 1,
            pathDressing = new[] { new KitPiece(.05f, .08f, 1.9f, KitPart.Rocha, 0f, false, "dungeon/floor_tile_small_decorated", "dungeon/floor_tile_large") },
            pathChance = .35f,
            ruinDressing = new[] {
                new KitPiece(.4f, .6f, .6f, KitPart.Resto, 0f, false, "dungeon/candle_triple", "bits/candle_melted"),
                new KitPiece(.35f, .55f, 1f, KitPart.Resto, 0f, false, "worlds/tower_books"),
                new KitPiece(.4f, .65f, 1.4f, KitPart.Rocha, 0f, false, "bits/Stone_Bricks_Stack_Small", "bits/Stone_Chunks_Small") },
            ruinChance = .35f,
            gate = new GateKit
            {
                arch = "worlds/ruin_arch", barrier = "dungeon/barrier", wall = "dungeon/wall_half", seal = "worlds/seal",
                barrierSize = new(3.8f, 2.4f, .5f),
                rubbleA = "bits/Stone_Bricks_Stack_Small", rubbleB = "bits/Stone_Chunks_Small", rubbleVeg = "worlds/tower_books",
                footRoot = "worlds/tower_page", footBush = "bits/candle_melted"
            }
        };

        // Vulcao (Searing Gorge/Burning Steppes/Blackrock): basalto e cinza com agulhas de lava, arvores
        // carbonizadas, afloramentos de minerio e restos de forja; a lava queima, entao fica sem cenario seco.
        static BiomeContract Volcano() => new BiomeContract
        {
            name = "Vulcao",
            ground = new GroundRatio { wildernessMin = .55f, pathMin = .14f, pathMax = .26f, pathTarget = .18f, ruinMin = .05f, ruinMax = .25f },
            ruinAnchors = new[] { ("chefe", 8), ("tesouro", 4), ("jaulas", 4), ("preparo", 2), ("enigma", 4) },
            hazardCells = new[] { "a", "b" }, hazardChance = .35f,
            edgeShrubs = new[] { "polytope/PT_Generic_Shrub_01_dead", "polytope/PT_Ore_Rock_01_split", "worlds/stones" },
            cameraShrubs = new[] { "polytope/PT_Generic_Shrub_01_dead", "worlds/stones" },
            backTrees = new[] { "worlds/lava_spire", "worlds/lava_spire", "bits/tree_dead_large", "polytope/PT_Menhir_Rock_02" },
            edgeRocks = new[] { "hex/rock_single_D", "hex/rock_single_E", "polytope/PT_Ore_Rock_01" },
            shrubMin = .9f, shrubMax = 1.4f, treeMin = 4.4f, treeMax = 6.6f, backTreeChance = .65f, rockChance = .5f,
            meso = new[]
            {
                new[] { // agulha de lava solidificada
                    new KitPiece(2.2f, 3.4f, 1.8f, KitPart.Rocha, 0f, true, "worlds/lava_spire"),
                    new KitPiece(.4f, .7f, 1.1f, KitPart.Rocha, 1.2f, false, Rocks) },
                new[] { // arvore carbonizada
                    new KitPiece(2.4f, 3.4f, 2f, KitPart.Resto, 0f, true, "bits/tree_dead_medium", "bits/tree_dead_large"),
                    new KitPiece(.6f, .9f, 1.2f, KitPart.Vegetacao, 1.1f, false, "polytope/PT_Generic_Shrub_01_dead"),
                    new KitPiece(.3f, .5f, 1f, KitPart.Rocha, 1.2f, false, "bits/Stone_Chunks_Small") },
                new[] { // afloramento de minerio
                    new KitPiece(.9f, 1.4f, 2f, KitPart.Rocha, 0f, true, "polytope/PT_Ore_Rock_01", "polytope/PT_Ore_Rock_01_split"),
                    new KitPiece(.2f, .3f, .7f, KitPart.Resto, 1f, false, "bits/Iron_Nuggets", "bits/Copper_Nuggets") },
                new[] { // forja abandonada
                    new KitPiece(.8f, 1.1f, 1.4f, KitPart.Resto, 0f, true, "worlds/lava_anvil"),
                    new KitPiece(.7f, 1f, 1.2f, KitPart.Resto, 1.3f, false, "bits/Fuel_A_Barrels", "dungeon/barrel_small"),
                    new KitPiece(.3f, .5f, 1f, KitPart.Rocha, 1.2f, false, "bits/Stone_Chunks_Small") },
                new[] { // menir de obsidiana
                    new KitPiece(1.5f, 2.3f, 1.6f, KitPart.Rocha, 0f, true, "polytope/PT_Menhir_Rock_02"),
                    new KitPiece(.35f, .6f, 1f, KitPart.Rocha, 1.2f, false, Rocks) },
                new[] { // ossada de aventureiro
                    new KitPiece(.5f, .8f, 1.6f, KitPart.Resto, 0f, true, "bits/ribcage"),
                    new KitPiece(.25f, .4f, .9f, KitPart.Resto, 1f, false, "bits/bone_A", "bits/bone_B", "bits/bone_C"),
                    new KitPiece(.4f, .6f, 1f, KitPart.Rocha, 1.1f, false, Rocks) },
            },
            micro = new[]
            {
                new KitPiece(.8f, 1.2f, 1.6f, KitPart.Vegetacao, 0f, false, "polytope/PT_Generic_Shrub_01_dead"),
                new KitPiece(.35f, .5f, 1.4f, KitPart.Rocha, 0f, false, "bits/Stone_Chunks_Small", "worlds/stones"),
                new KitPiece(.55f, .9f, 1.4f, KitPart.Rocha, 0f, false, Rocks),
                new KitPiece(.9f, 1.4f, 1.2f, KitPart.Rocha, 0f, false, "worlds/lava_spire"),
                new KitPiece(.5f, .8f, 1.3f, KitPart.Rocha, 0f, false, "polytope/PT_Ore_Rock_01_split"),
                new KitPiece(.3f, .45f, 1f, KitPart.Resto, 0f, false, "bits/bone_A", "bits/bone_B", "bits/bone_C"),
            },
            microPerCell = 4,
            hazardMicro = new[]
            {
                new KitPiece(.4f, .7f, 1f, KitPart.Rocha, 0f, false, "worlds/lava_spire"),
                new KitPiece(.25f, .4f, 1f, KitPart.Rocha, 0f, false, Rocks),
            },
            pathDressing = new[] { new KitPiece(.08f, .12f, 1.8f, KitPart.Rocha, 0f, false, "bits/path_A", "bits/path_B") },
            pathChance = .5f, pathMicroPerCell = 2,
            ruinDressing = new[] {
                new KitPiece(.5f, .8f, 1.5f, KitPart.Rocha, 0f, false, "bits/Stone_Bricks_Stack_Small", "bits/Stone_Chunks_Large"),
                new KitPiece(1f, 1.4f, 1f, KitPart.Resto, 0f, true, "worlds/brazier"),
                new KitPiece(.5f, .8f, 1.2f, KitPart.Rocha, 0f, false, "polytope/PT_Ore_Rock_01_split", "worlds/stones") },
            ruinChance = .4f,
            gate = new GateKit
            {
                arch = "worlds/lava_gate", barrier = "dungeon/barrier", wall = "dungeon/wall_half", seal = "worlds/lava_spire",
                barrierSize = new(3.8f, 2.4f, .5f),
                rubbleA = "bits/Stone_Chunks_Large", rubbleB = "polytope/PT_Ore_Rock_01_split", rubbleVeg = "polytope/PT_Generic_Shrub_01_dead",
                footRoot = "worlds/stones", footBush = "polytope/PT_Generic_Shrub_01_dead"
            }
        };

        // Areias (Uldum/Tanaris/Silithus): dunas com palmeiras de oasis, colunas tombadas, urnas e carcacas;
        // areia movedica fica legivel, so com ossos, colunas engolidas e urnas meio enterradas.
        static BiomeContract Sands() => new BiomeContract
        {
            name = "Areias",
            ground = new GroundRatio { wildernessMin = .62f, pathMin = .07f, pathMax = .24f, pathTarget = .12f, ruinMin = .03f, ruinMax = .28f },
            ruinAreas = new[] { "enigma" },
            ruinAnchors = new[] { ("chefe", 10), ("tesouro", 6), ("jaulas", 5), ("mini", 4), ("inicio", 5) },
            hazardCells = new[] { "q" }, hazardWalkable = true, hazardPerCell = 1,
            edgeShrubs = new[] { "polytope/PT_Generic_Shrub_01_dead", "polytope/PT_Generic_Shrub_01_dead", "worlds/sand_urn", "polytope/PT_Generic_Rock_01" },
            cameraShrubs = new[] { "polytope/PT_Generic_Shrub_01_dead", "worlds/stones" },
            backTrees = new[] { "worlds/sand_palm", "worlds/sand_palm", "worlds/sand_obelisk", "worlds/ruin_column" },
            edgeRocks = new[] { "hex/rock_single_B", "hex/rock_single_E", "polytope/PT_Generic_Rock_01", "worlds/sand_urn" },
            shrubMin = .9f, shrubMax = 1.4f, treeMin = 4.6f, treeMax = 6.8f, backTreeChance = .6f, rockChance = .45f,
            meso = new[]
            {
                new[] { // oasis: palmeiras com capim
                    new KitPiece(3.6f, 4.8f, 2.4f, KitPart.Vegetacao, 0f, true, "worlds/sand_palm"),
                    new KitPiece(2.6f, 3.4f, 2f, KitPart.Vegetacao, 1.3f, true, "worlds/sand_palm"),
                    new KitPiece(.6f, .9f, 1.4f, KitPart.Vegetacao, 1.2f, false, "polytope/PT_Grass_02", "polytope/PT_Generic_Shrub_01_green") },
                new[] { // coluna quebrada com blocos caidos
                    new KitPiece(1.6f, 2.6f, 1.4f, KitPart.Resto, 0f, true, "worlds/ruin_column"),
                    new KitPiece(.4f, .7f, 1.6f, KitPart.Rocha, 1.2f, false, "bits/Stone_Bricks_Stack_Small", "bits/Stone_Chunks_Large"),
                    new KitPiece(.6f, .9f, 1.2f, KitPart.Vegetacao, 1.1f, false, "polytope/PT_Generic_Shrub_01_dead") },
                new[] { // urnas antigas
                    new KitPiece(.8f, 1.1f, 1f, KitPart.Resto, 0f, true, "worlds/sand_urn"),
                    new KitPiece(.5f, .75f, .8f, KitPart.Resto, .9f, false, "worlds/sand_urn"),
                    new KitPiece(.25f, .4f, 1f, KitPart.Rocha, 1.1f, false, "bits/Stone_Chunks_Small") },
                new[] { // carcaca de besta do deserto
                    new KitPiece(.6f, .9f, 1.8f, KitPart.Resto, 0f, true, "bits/ribcage"),
                    new KitPiece(.25f, .4f, .9f, KitPart.Resto, 1f, false, "bits/bone_A", "bits/bone_B", "bits/bone_C"),
                    new KitPiece(.6f, .9f, 1.2f, KitPart.Vegetacao, 1.2f, false, "polytope/PT_Generic_Shrub_01_dead") },
                new[] { // rocha de arenito esculpida pelo vento
                    new KitPiece(1.4f, 2.2f, 1.8f, KitPart.Rocha, 0f, true, "polytope/PT_Menhir_Rock_02", "polytope/PT_Generic_Rock_01"),
                    new KitPiece(.35f, .6f, 1f, KitPart.Rocha, 1.2f, false, Rocks) },
                new[] { // arvore seca com ossos
                    new KitPiece(2.2f, 3.2f, 2f, KitPart.Resto, 0f, true, "bits/tree_dead_small", "bits/tree_dead_medium"),
                    new KitPiece(.25f, .4f, .9f, KitPart.Resto, 1f, false, "bits/bone_A", "bits/bone_B") },
            },
            hazardMeso = new[]
            {
                new[] { // coluna sendo engolida pela areia
                    new KitPiece(.9f, 1.5f, 1.4f, KitPart.Resto, 0f, true, "worlds/ruin_column"),
                    new KitPiece(.3f, .5f, 1f, KitPart.Rocha, 1.1f, false, "bits/Stone_Chunks_Small") },
                new[] { // ossada afundando
                    new KitPiece(.5f, .8f, 1.6f, KitPart.Resto, 0f, true, "bits/ribcage"),
                    new KitPiece(.25f, .4f, .9f, KitPart.Resto, 1f, false, "bits/bone_A", "bits/bone_C") },
                new[] { // obelisco tombando
                    new KitPiece(1.6f, 2.4f, 1.2f, KitPart.Resto, 0f, true, "worlds/sand_obelisk"),
                    new KitPiece(.4f, .6f, .9f, KitPart.Resto, 1f, false, "worlds/sand_urn") },
            },
            micro = new[]
            {
                new KitPiece(.7f, 1.1f, 1.5f, KitPart.Vegetacao, 0f, false, "polytope/PT_Generic_Shrub_01_dead"),
                new KitPiece(.55f, .85f, 1.5f, KitPart.Vegetacao, 0f, false, "polytope/PT_Grass_02"),
                new KitPiece(.28f, .42f, 1.3f, KitPart.Rocha, 0f, false, "bits/Stone_Chunks_Small", "worlds/stones"),
                new KitPiece(.4f, .65f, 1.3f, KitPart.Rocha, 0f, false, Rocks),
                new KitPiece(.25f, .4f, 1f, KitPart.Resto, 0f, false, "bits/bone_A", "bits/bone_B", "bits/bone_C"),
            },
            microPerCell = 2,
            hazardMicro = new[]
            {
                new KitPiece(.25f, .4f, 1f, KitPart.Resto, 0f, false, "bits/bone_A", "bits/bone_B", "bits/bone_C"),
                new KitPiece(.22f, .34f, 1.2f, KitPart.Rocha, 0f, false, "bits/Stone_Chunks_Small", "worlds/stones"),
                new KitPiece(.4f, .6f, 1.1f, KitPart.Vegetacao, 0f, false, "polytope/PT_Generic_Shrub_01_dead"),
            },
            pathDressing = new[] { new KitPiece(.08f, .12f, 1.8f, KitPart.Rocha, 0f, false, "bits/path_A", "bits/path_B") },
            pathChance = .3f,
            ruinDressing = new[] {
                new KitPiece(.9f, 1.5f, 1.2f, KitPart.Resto, 0f, true, "worlds/ruin_column"),
                new KitPiece(.6f, .9f, .9f, KitPart.Resto, 0f, false, "worlds/sand_urn"),
                new KitPiece(.45f, .7f, 1.5f, KitPart.Rocha, 0f, false, "bits/Stone_Bricks_Stack_Small", "bits/Stone_Chunks_Large") },
            ruinChance = .35f,
            gate = new GateKit
            {
                arch = "worlds/ruin_arch", barrier = "dungeon/barrier", wall = "dungeon/wall_half", seal = "worlds/sand_obelisk",
                barrierSize = new(3.8f, 2.4f, .5f),
                rubbleA = "bits/Stone_Bricks_Stack_Small", rubbleB = "bits/Stone_Chunks_Large", rubbleVeg = "polytope/PT_Generic_Shrub_01_dead",
                footRoot = "bits/bone_A", footBush = "polytope/PT_Generic_Shrub_01_dead"
            }
        };

        // Gelo (Icecrown/Storm Peaks/Howling Fjord): fortaleza glacial nordica em terraços escalonados,
        // muralhas quebradas, braseiros de vigia, pinheiros escuros nevados e lago congelado espelhado.
        static BiomeContract Ice() => new BiomeContract
        {
            name = "Gelo",
            ground = new GroundRatio { wildernessMin = .52f, pathMin = .12f, pathMax = .26f, pathTarget = .18f, ruinMin = .12f, ruinMax = .30f },
            ruinAreas = new[] { "inicio", "enigma", "chefe" },
            ruinAnchors = new[] { ("chefe", 10), ("enigma", 6), ("jaulas", 6), ("tesouro", 6), ("preparo", 4), ("inicio", 5) },
            hazardCells = new[] { "i" }, hazardWalkable = true, hazardPerCell = 2,
            edgeShrubs = new[] { "polytope/PT_Generic_Shrub_01_dead", "polytope/PT_Generic_Rock_01", "worlds/stones" },
            cameraShrubs = new[] { "polytope/PT_Generic_Shrub_01_dead", "worlds/stones" },
            backTrees = new[] { "worlds/ice_pine", "worlds/ice_pine", "polytope/PT_Pine_Tree_03_green", "polytope/PT_Pine_Tree_03_dead" },
            edgeRocks = new[] { "hex/rock_single_A", "hex/rock_single_D", "polytope/PT_Generic_Rock_01" },
            shrubMin = 1f, shrubMax = 1.5f, treeMin = 5.4f, treeMax = 7.8f, backTreeChance = .7f, rockChance = .45f,
            meso = new[]
            {
                new[] { // bosque de pinheiros nevados
                    new KitPiece(3.4f, 4.6f, 2.4f, KitPart.Vegetacao, 0f, true, "worlds/ice_pine", "polytope/PT_Pine_Tree_03_green"),
                    new KitPiece(.4f, .6f, 1f, KitPart.Resto, 1.1f, false, "polytope/PT_Pine_Tree_03_stump"),
                    new KitPiece(.5f, .8f, 1.2f, KitPart.Rocha, 1.2f, false, Rocks) },
                new[] { // pinheiro caido com galhos secos
                    new KitPiece(.5f, .7f, 3f, KitPart.Resto, 0f, true, "polytope/PT_Pine_Tree_03_logs", "bits/Wood_Log_A"),
                    new KitPiece(.6f, .9f, 1.2f, KitPart.Vegetacao, 1f, false, "polytope/PT_Generic_Shrub_01_dead") },
                new[] { // pedra-menir nordica com seixos
                    new KitPiece(1.4f, 2.2f, 1.6f, KitPart.Rocha, 0f, true, "polytope/PT_Menhir_Rock_02"),
                    new KitPiece(.3f, .5f, 1f, KitPart.Rocha, 1.1f, false, "worlds/stones", "bits/Stone_Chunks_Small") },
                new[] { // pinheiro morto quebrado
                    new KitPiece(2.6f, 3.6f, 2f, KitPart.Resto, 0f, true, "polytope/PT_Pine_Tree_03_dead", "polytope/PT_Pine_Tree_03_dead_cut"),
                    new KitPiece(.6f, .9f, 1.2f, KitPart.Vegetacao, 1f, false, "polytope/PT_Generic_Shrub_01_dead") },
                new[] { // matacoes cobertos de neve
                    new KitPiece(.7f, 1.1f, 2f, KitPart.Rocha, 0f, true, "polytope/PT_Generic_Rock_01", "hex/rock_single_C"),
                    new KitPiece(.35f, .55f, 1f, KitPart.Rocha, 1.2f, false, Rocks) },
            },
            hazardMeso = new[]
            {
                new[] { // espinhos de gelo saindo do lago
                    new KitPiece(2.4f, 3.6f, 1.8f, KitPart.Rocha, 0f, true, "worlds/ice_spire"),
                    new KitPiece(1.2f, 1.8f, 1.2f, KitPart.Rocha, 1.2f, true, "worlds/ice_spire"),
                    new KitPiece(.5f, .8f, .9f, KitPart.Rocha, 1.1f, false, "worlds/crystal") },
                new[] { // matacao preso no gelo com cristais
                    new KitPiece(.9f, 1.4f, 2.2f, KitPart.Rocha, 0f, true, "polytope/PT_Generic_Rock_01", "hex/rock_single_C"),
                    new KitPiece(.5f, .8f, .9f, KitPart.Rocha, 1.2f, false, "worlds/crystal"),
                    new KitPiece(.3f, .5f, 1f, KitPart.Rocha, 1.3f, false, Rocks) },
                new[] { // arvore morta congelada no lago
                    new KitPiece(2.2f, 3.2f, 2f, KitPart.Resto, 0f, true, "bits/tree_dead_small", "bits/tree_dead_medium"),
                    new KitPiece(.4f, .7f, .9f, KitPart.Rocha, 1f, false, "worlds/crystal") },
                new[] { // aglomerado de cristais
                    new KitPiece(1f, 1.5f, 1.2f, KitPart.Rocha, 0f, true, "worlds/crystal"),
                    new KitPiece(.6f, .9f, .9f, KitPart.Rocha, 1f, false, "worlds/crystal"),
                    new KitPiece(.4f, .6f, .8f, KitPart.Rocha, 1.2f, false, "worlds/crystal") },
            },
            micro = new[]
            {
                new KitPiece(.8f, 1.2f, 1.6f, KitPart.Vegetacao, 0f, false, "polytope/PT_Generic_Shrub_01_dead"),
                new KitPiece(.7f, 1f, 1.6f, KitPart.Vegetacao, 0f, false, "polytope/PT_Grass_02"),
                new KitPiece(1.3f, 1.9f, 1.3f, KitPart.Vegetacao, 0f, false, "polytope/PT_Pine_Tree_03_green", "worlds/ice_pine"),
                new KitPiece(.28f, .42f, 1.3f, KitPart.Rocha, 0f, false, "bits/Stone_Chunks_Small", "worlds/stones"),
                new KitPiece(.4f, .65f, 1.3f, KitPart.Rocha, 0f, false, Rocks),
            },
            microPerCell = 2,
            hazardMicro = new[]
            {
                new KitPiece(.35f, .6f, .8f, KitPart.Rocha, 0f, false, "worlds/crystal"),
                new KitPiece(.22f, .34f, 1.2f, KitPart.Rocha, 0f, false, "bits/Stone_Chunks_Small", "worlds/stones"),
                new KitPiece(.45f, .7f, 1.1f, KitPart.Vegetacao, 0f, false, "polytope/PT_Generic_Shrub_01_dead"),
                new KitPiece(.3f, .5f, 1.1f, KitPart.Rocha, 0f, false, Rocks),
            },
            pathDressing = new[] { new KitPiece(.06f, .10f, 1.8f, KitPart.Rocha, 0f, false, "dungeon/floor_tile_large", "bits/Stone_Bricks_Stack_Small") },
            pathChance = .38f, pathMicroPerCell = 1,
            ruinDressing = new[] {
                new KitPiece(1.1f, 1.6f, 1.2f, KitPart.Resto, 0f, true, "worlds/brazier"),
                new KitPiece(1.5f, 2.3f, 1.4f, KitPart.Rocha, 0f, true, "worlds/ice_spire"),
                new KitPiece(.5f, .8f, 1.5f, KitPart.Rocha, 0f, false, "bits/Stone_Bricks_Stack_Medium", "bits/Stone_Chunks_Large") },
            ruinChance = .45f,
            gate = new GateKit
            {
                arch = "worlds/ruin_arch", barrier = "dungeon/barrier", wall = "dungeon/wall_half", seal = "worlds/ice_spire",
                barrierSize = new(3.8f, 2.4f, .5f),
                rubbleA = "bits/Stone_Chunks_Large", rubbleB = "polytope/PT_River_Rock_Pile_02", rubbleVeg = "polytope/PT_Generic_Shrub_01_dead",
                footRoot = "worlds/stones", footBush = "polytope/PT_Generic_Shrub_01_dead"
            }
        };

        // Pantano (Sorrowmoor/Dustwallow): lama, juncos, arvores de mangue, troncos podres; agua com nenufares.
        static BiomeContract Swamp() => new BiomeContract
        {
            name = "Pantano",
            ground = new GroundRatio { wildernessMin = .62f, pathMin = .14f, pathMax = .24f, pathTarget = .18f, ruinMin = .03f, ruinMax = .14f },
            ruinAnchors = new[] { ("hub", 4), ("enigma", 4), ("jaulas", 4), ("tesouro", 2) },
            hazardCells = new[] { "m" },
            edgeShrubs = new[] { "swamp/swamp_reeds", "swamp/swamp_reeds", "polytope/PT_Generic_Shrub_01_green" },
            cameraShrubs = new[] { "swamp/swamp_reeds" },
            backTrees = new[] { "swamp/swamp_tree_a", "swamp/swamp_tree_b", "bits/tree_dead_medium" },
            edgeRocks = new[] { "swamp/swamp_stump", "hex/rock_single_A", "hex/rock_single_C" },
            shrubMin = 1.2f, shrubMax = 1.8f, treeMin = 4.6f, treeMax = 6.6f, backTreeChance = .6f, rockChance = .3f,
            meso = new[]
            {
                new[] { // toco podre com cogumelos e juncos
                    new KitPiece(.7f, 1f, 1.6f, KitPart.Resto, 0f, true, "swamp/swamp_stump"),
                    new KitPiece(.3f, .45f, .8f, KitPart.Vegetacao, .9f, false, "swamp/swamp_shrooms"),
                    new KitPiece(.8f, 1.1f, 1.2f, KitPart.Vegetacao, 1f, false, "swamp/swamp_reeds") },
                new[] { // tronco caido no lodo
                    new KitPiece(.45f, .65f, 2.8f, KitPart.Resto, 0f, true, "bits/Wood_Log_A", "bits/Wood_Log_B"),
                    new KitPiece(.8f, 1.1f, 1.2f, KitPart.Vegetacao, 1f, false, "swamp/swamp_reeds"),
                    new KitPiece(.4f, .6f, 1f, KitPart.Vegetacao, .9f, false, "hex/waterplant_A", "hex/waterplant_B", "hex/waterplant_C") },
                new[] { // arvore de mangue baixa
                    new KitPiece(2.6f, 3.6f, 2.4f, KitPart.Vegetacao, 0f, true, "swamp/swamp_tree_a", "swamp/swamp_tree_b"),
                    new KitPiece(.3f, .45f, .8f, KitPart.Vegetacao, 1f, false, "swamp/swamp_shrooms"),
                    new KitPiece(.7f, 1f, 1.1f, KitPart.Vegetacao, 1.1f, false, "swamp/swamp_reeds") },
                new[] { // pedras cobertas de limo
                    new KitPiece(.5f, .8f, 1.6f, KitPart.Rocha, 0f, true, Rocks),
                    new KitPiece(.3f, .5f, .9f, KitPart.Rocha, 1.1f, false, Rocks),
                    new KitPiece(.4f, .6f, 1f, KitPart.Vegetacao, 1f, false, "hex/waterplant_A", "hex/waterplant_C") },
                new[] { // arvore morta afogada
                    new KitPiece(2.4f, 3.4f, 2.2f, KitPart.Resto, 0f, true, "bits/tree_dead_small", "bits/tree_dead_medium"),
                    new KitPiece(.3f, .42f, .7f, KitPart.Vegetacao, .9f, false, "swamp/swamp_shrooms"),
                    new KitPiece(.8f, 1.1f, 1.2f, KitPart.Vegetacao, 1f, false, "swamp/swamp_reeds") },
            },
            micro = new[]
            {
                new KitPiece(.7f, 1.05f, 1.7f, KitPart.Vegetacao, 0f, false, "polytope/PT_Grass_02"),
                new KitPiece(.7f, 1.05f, 1.7f, KitPart.Vegetacao, 0f, false, "polytope/PT_Grass_02"),
                new KitPiece(.85f, 1.25f, 1.4f, KitPart.Vegetacao, 0f, false, "swamp/swamp_reeds"),
                new KitPiece(.5f, .75f, 1.4f, KitPart.Vegetacao, 0f, false, "hex/waterplant_A", "hex/waterplant_B", "hex/waterplant_C"),
                new KitPiece(.3f, .45f, .9f, KitPart.Vegetacao, 0f, false, "swamp/swamp_shrooms"),
                new KitPiece(.22f, .34f, 1.3f, KitPart.Rocha, 0f, false, "bits/Stone_Chunks_Small"),
            },
            microPerCell = 4,
            hazardMicro = new[]
            {
                // Lama rasa andavel: juncos e plantas de brejo dominam, nenufar so nas pocas.
                new KitPiece(.9f, 1.35f, 1.4f, KitPart.Vegetacao, 0f, false, "swamp/swamp_reeds"),
                new KitPiece(.9f, 1.35f, 1.4f, KitPart.Vegetacao, 0f, false, "swamp/swamp_reeds"),
                new KitPiece(.55f, .8f, 1.5f, KitPart.Vegetacao, 0f, false, "hex/waterplant_A", "hex/waterplant_B", "hex/waterplant_C"),
                new KitPiece(.65f, .95f, 1.6f, KitPart.Vegetacao, 0f, false, "polytope/PT_Grass_02"),
                new KitPiece(.1f, .16f, 1.4f, KitPart.Vegetacao, 0f, false, "hex/waterlily_A", "hex/waterlily_B", "swamp/swamp_lily"),
                new KitPiece(.3f, .45f, .9f, KitPart.Vegetacao, 0f, false, "swamp/swamp_shrooms"),
            },
            hazardChance = .55f, hazardWalkable = true,
            pathDressing = new[] { new KitPiece(.07f, .1f, 1.7f, KitPart.Resto, 0f, false, "bits/Wood_Plank_A", "bits/Wood_Plank_B", "bits/Wood_Plank_C") },
            pathChance = .3f,
            gate = new GateKit
            {
                arch = "swamp/swamp_gate", barrier = "dungeon/barrier", wall = "bits/Wood_Log_Stack", seal = "forest/raiz_anciao",
                barrierSize = new(3.8f, 2.4f, .5f), wardWallSize = new(3.95f, 1.3f, 1.0f), brokenWallSize = new(3.95f, .95f, .9f),
                rubbleA = "swamp/swamp_stump", rubbleB = "hex/rock_single_B", rubbleVeg = "swamp/swamp_reeds",
                footRoot = "swamp/swamp_shrooms", footBush = "swamp/swamp_reeds"
            }
        };
    }

    public sealed partial class PocketGame
    {
        BiomeContract Contract => BiomeContract.For(selectedBook);

        bool IsHazardCell(Tile t) =>
            t != null && Contract != null && Contract.hazardCells.Contains(t.c) && !t.bridge && !swampDeckFill.Contains(t.Key);

        /// <summary>Densidade em 3 camadas dirigida pelo kit do contrato (todos os biomas menos a floresta original).</summary>
        void BuildBiomeDensityLayers(Transform parent)
        {
            var kit = Contract;
            if (kit == null || kit.legacyForest) return;
            var rng = new System.Random(8811 + selectedBook * 101);
            var keepClear = new List<(Vector3 at, float radius)>();
            for (int i = 0; i < book.areas.Length; i++)
            {
                keepClear.Add((ZoneCenter(i), 3.2f));
                keepClear.Add((board.Center(book.areas[i].entry), 2.6f));
            }
            foreach (var link in book.joins.Where(l => l.gate >= 0))
                keepClear.Add(((board.Center(link.a) + board.Center(link.b)) * .5f, 3.6f));
            foreach (var j in book.jumps) keepClear.Add((ZoneCenter(j.source) + new Vector3(1.45f, 0, -1.45f), 2f));
            foreach (var it in items) keepClear.Add((it.position, 1.9f));
            bool Clear(Vector3 at, float extra = 0f) => keepClear.All(k => Distance(k.at, at) > k.radius + extra);

            Transform Group(string name) { var g = new GameObject(name).transform; g.SetParent(parent, false); return g; }
            var macro = Group("Densidade_Macro_Moldura");
            var meso = Group("Densidade_Meso_Clusters");
            var micro = Group("Densidade_Micro_Scatter");
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            Vector3 Jitter(float s) => new(R(-s, s), 0f, R(-s, s));
            string Pick(string[] keys) => keys[rng.Next(keys.Length)];

            GameObject Put(KitPiece piece, Vector3 at, Transform p, bool onGround = true)
            {
                if (onGround)
                {
                    at.y = board.Height(at.x, at.z);
                    if (at.y < -50f || !groundClasses.ContainsKey(Board.Key(at))) return null;
                }
                string key = Pick(piece.keys);
                var go = Model(key, at, p, R(piece.hMin, piece.hMax), rng.Next(360), maxFootprint: piece.fp);
                if (!go) return null;
                ApplyKitCamaleao(go, piece.part);
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) Destroy(col);
                if (!piece.shadows) foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }

            // Macro: toda aresta de borda ganha base (arbusto/juncos) + copa atras + pedra/toco.
            foreach (var t in book.cells.Where(c => !c.bridge))
            {
                var center = board.Center(t);
                foreach (var d in Board.Directions)
                {
                    if (board.Tiles.ContainsKey(t.Key + d)) continue;
                    var outward = new Vector3(d.x, 0, d.y);
                    var edge = center + outward * 2f;
                    framedBorderEdges.Add(EdgeKey(t.Key, t.Key + d));
                    bool cameraSide = d == South;
                    var at = edge + outward * .55f + Side(outward) * R(-1.3f, 1.3f);
                    at.y = board.HasDunes ? board.HeightContinuous(at.x, at.z) : center.y;
                    var shrub = Model(Pick(cameraSide ? kit.cameraShrubs : kit.edgeShrubs), at, macro,
                        cameraSide ? R(kit.camMin, kit.camMax) : R(kit.shrubMin, kit.shrubMax), rng.Next(360), maxFootprint: 1.9f);
                    if (shrub) ApplyKitCamaleao(shrub, KitPart.Vegetacao);
                    if (!cameraSide && rng.NextDouble() < kit.backTreeChance)
                    {
                        var back = edge + outward * R(2.4f, 3.4f) + Side(outward) * R(-1.6f, 1.6f);
                        back.y = (board.HasDunes ? board.HeightContinuous(back.x, back.z) : center.y) - .3f;
                        var tree = Model(Pick(kit.backTrees), back, macro, R(kit.treeMin, kit.treeMax), rng.Next(360), maxFootprint: 4.2f);
                        if (tree) ApplyKitCamaleao(tree, KitPart.Vegetacao);
                    }
                    if (rng.NextDouble() < kit.rockChance)
                    {
                        var rockAt = edge + outward * .25f + Side(outward) * R(-1.6f, 1.6f);
                        rockAt.y = board.HasDunes ? board.HeightContinuous(rockAt.x, rockAt.z) : center.y;
                        var rock = Model(Pick(kit.edgeRocks), rockAt, macro, R(.4f, .75f), rng.Next(360), maxFootprint: 1.2f);
                        if (rock) ApplyKitCamaleao(rock, KitPart.Rocha);
                    }
                }
            }

            // Meso: 1 cluster por bloco 8x8 m de mata seca, fora da arena do chefe e da trilha.
            int bossArea = System.Array.FindIndex(book.areas, a => a.type == "chefe");
            foreach (var block in book.cells.Where(GroundWalkable).GroupBy(t => new Vector2Int(Mathf.FloorToInt(t.x / 2f), Mathf.FloorToInt(t.z / 2f))))
            {
                var wild = block.Where(t => MesoEligible(t, bossArea)).ToList();
                if (wild.Count < 2) continue;
                Vector3? spot = null;
                foreach (var cell in wild.OrderBy(_ => rng.Next()))
                {
                    for (int tries = 0; tries < 4 && spot == null; tries++)
                    {
                        var at = board.Center(cell) + Jitter(1.25f);
                        var k = Board.Key(at);
                        if (!groundClasses.TryGetValue(k, out var gc) || gc != GroundClass.Wilderness || constructionColliders.ContainsKey(k)) continue;
                        if (board.Tiles.TryGetValue(k, out var under) && BlocksDressing(under)) continue;
                        if (!Clear(at, .4f) || mesoClusterSpots.Any(m => Distance(m, at) < 4.2f)) continue;
                        spot = at;
                    }
                    if (spot != null) break;
                }
                if (spot == null) { mesoBlocks[block.Key] = "isento: area de interacao"; continue; }
                var s = spot.Value;
                mesoClusterSpots.Add(s);
                mesoBlocks[block.Key] = "cluster";
                var g = new GameObject("Cluster").transform; g.SetParent(meso, false);
                bool wetSpot = board.Tiles.TryGetValue(Board.Key(s), out var spotTile) && IsHazardCell(spotTile);
                var recipes = wetSpot && kit.hazardMeso != null ? kit.hazardMeso : kit.meso;
                foreach (var piece in recipes[rng.Next(recipes.Length)])
                    Put(piece, s + (piece.jitter > 0 ? Jitter(piece.jitter) : Vector3.zero), g);
            }

            // Micro: scatter rasteiro sem colisor na mata seca; na agua/lava, o kit proprio do perigo.
            foreach (var t in book.cells.Where(GroundWalkable))
            {
                var cls = GroundOf(t.Key);
                if (cls == GroundClass.Path && !BlocksDressing(t))
                {
                    // Trilha de terra: so a borda recebe tufo, o miolo fica livre para andar.
                    for (int i = 0; i < kit.pathMicroPerCell; i++)
                    {
                        var at = board.Center(t) + Jitter(1.85f);
                        if (Distance(at, board.Center(t)) < 1.2f || !Clear(at, -1.4f)) continue;
                        if (Put(kit.micro[rng.Next(kit.micro.Length)], at, micro)) microScatterCount++;
                    }
                    continue;
                }
                if (cls != GroundClass.Wilderness) continue;
                bool hazard = BlocksDressing(t);
                if (hazard)
                {
                    if (kit.hazardMicro == null || rng.NextDouble() > kit.hazardChance) continue;
                    var at = board.Center(t) + Jitter(1.6f);
                    if (!Clear(at, -1.4f)) continue;
                    if (Put(kit.hazardMicro[rng.Next(kit.hazardMicro.Length)], at, micro)) microScatterCount++;
                    continue;
                }
                int perCell = IsHazardCell(t) && kit.hazardPerCell >= 0 ? kit.hazardPerCell : kit.microPerCell;
                for (int i = 0; i < perCell; i++)
                {
                    var at = board.Center(t) + Jitter(1.75f);
                    if (GroundOf(Board.Key(at)) != GroundClass.Wilderness || !Clear(at, -1.4f)) continue;
                    if (!board.Tiles.TryGetValue(Board.Key(at), out var under) || BlocksDressing(under)) continue;
                    var pool = IsHazardCell(under) && kit.hazardMicro != null ? kit.hazardMicro : kit.micro;
                    if (Put(pool[rng.Next(pool.Length)], at, micro)) microScatterCount++;
                }
            }

            // Trilha legivel: pecas rasas (tabuas, lajes) em parte das celulas de Path seco.
            if (kit.pathDressing != null)
            {
                var path = Group("Densidade_Trilha");
                foreach (var t in book.cells.Where(GroundWalkable))
                {
                    if (GroundOf(t.Key) != GroundClass.Path || BlocksDressing(t) || rng.NextDouble() > kit.pathChance) continue;
                    var at = board.Center(t) + Jitter(1.1f);
                    if (!Clear(at, -2f)) continue;
                    Put(kit.pathDressing[rng.Next(kit.pathDressing.Length)], at, path);
                }
            }
            // Ruina viva: entulho e detalhe de construcao na borda das celulas Ruin, miolo de interacao livre.
            if (kit.ruinDressing != null)
            {
                var ruinGroup = Group("Densidade_Ruina");
                foreach (var t in book.cells.Where(GroundWalkable))
                {
                    if (GroundOf(t.Key) != GroundClass.Ruin || BlocksDressing(t) || rng.NextDouble() > kit.ruinChance) continue;
                    var at = board.Center(t) + Jitter(1.7f);
                    if (Distance(at, board.Center(t)) < 1f || !Clear(at, -1f) || constructionColliders.ContainsKey(Board.Key(at))) continue;
                    if (Put(kit.ruinDressing[rng.Next(kit.ruinDressing.Length)], at, ruinGroup)) microScatterCount++;
                }
            }
            Debug.Log($"POCKET DENSITY celulas perigo={book.cells.Count(IsHazardCell)} secas_mata={book.cells.Count(t => GroundWalkable(t) && !IsHazardCell(t) && GroundOf(t.Key) == GroundClass.Wilderness)} trilha={book.cells.Count(t => GroundOf(t.Key) == GroundClass.Path)}");
            Debug.Log($"POCKET DENSITY {kit.name} macro={framedBorderEdges.Count} meso={mesoClusterSpots.Count}/{mesoBlocks.Count} micro={microScatterCount}");
        }

        bool MesoEligible(Tile t, int bossArea) =>
            GroundOf(t.Key) == GroundClass.Wilderness && t.area != bossArea && !BlocksDressing(t);

        /// <summary>Celula de perigo que nao recebe cenario seco (lava, agua funda). Lama andavel do pantano nao bloqueia.</summary>
        bool BlocksDressing(Tile t) => IsHazardCell(t) && !Contract.hazardWalkable;
    }
}
