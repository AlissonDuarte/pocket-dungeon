using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PocketDungeon
{
    // Tela Inicial (Biblioteca 3D): layout assimétrico com estante à esquerda, biblioteca 3D aberta no centro
    // (herói + pedestal + livro voador com partículas e luz do bioma), card de inspeção à direita,
    // HUD superior limpo com engrenagem de Configurações e opção de nomear o herói.
    public sealed partial class PocketGame
    {
        int hubSelectedBook;
        Transform hubPedestal;
        Light hubPedestalLight;
        Color hubLightCurrent = new(0.85f, 0.55f, 1f);
        Color hubLightTarget = new(0.85f, 0.55f, 1f);
        ParticleSystem hubBookParticles;
        Transform[] hubBooks;
        Vector3[] hubBookHomePos;
        Quaternion[] hubBookHomeRot;
        float hubBookFlyT = 1f;
        Vector3 hubCamBasePos, hubCamBaseLook;
        bool hubEnteringBook;
        float hubEnterTimer;
        int hubEnterTargetBook = -1;
        Image hubFadeOverlay;
        float hubAmbientClock;

        static readonly Dictionary<string, Sprite> hubIconCache = new();
        static Sprite hubVignetteSprite;

        string HeroDisplayName =>
            !string.IsNullOrWhiteSpace(journal?.heroName)
                ? journal.heroName.Trim()
                : (journal != null && journal.heroine ? "Guardiã" : "Guardião");

        static readonly string[] BookLoreBlurbs =
        {
            "Os ossos antigos despertaram sob a cripta. O selo do Rei Esqueleto cedeu.",
            "Névoa tóxica vaza das páginas. O Sapo Rei domina o pântano inundado.",
            "Trilhos quebrados ecoam nas profundezas. O Golem Capataz selou as galerias.",
            "Tempestades de areia engolem o templo. O Faraó Serpente ergueu seus pilares.",
            "Geada eterna rasga a encadernação. A Rainha Glacial congelou a fortaleza.",
            "Raízes sombrias invadem o salão. O Ent Ancião corrompeu a mata.",
            "Brasas saltam da lombada. O Ferreiro Infernal acendeu a forja proibida.",
            "Linhas arcanas distorcem o espaço. O Cartógrafo reescreve o próprio mapa."
        };

        static Color HubBiomeColor(int idx) => idx switch
        {
            0 => new Color(0.58f, 0.34f, 0.96f), // Cripta: roxo necromântico
            1 => new Color(0.32f, 0.86f, 0.44f), // Pântano: verde musgo
            2 => new Color(0.95f, 0.68f, 0.24f), // Minas: âmbar dourado
            3 => new Color(1.00f, 0.78f, 0.28f), // Areias: sol dourado
            4 => new Color(0.38f, 0.82f, 1.00f), // Gelo: azul glacial
            5 => new Color(0.28f, 0.90f, 0.68f), // Floresta: esmeralda feérico
            6 => new Color(1.00f, 0.42f, 0.16f), // Vulcão: laranja brasa
            _ => new Color(0.74f, 0.42f, 1.00f)  // Torre: violeta arcano
        };

        void BuildHub3DScene()
        {
            hubEnteringBook = false;
            hubEnterTimer = 0f;
            hubEnterTargetBook = -1;
            hubAmbientClock = 0f;
            hubSelectedBook = Mathf.Clamp(selectedBook, 0, atlas.books.Length - 1);

            // Clima fechado e dramático: azul/marrom escuro + fog quente das velas
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.11f, 0.095f, 0.15f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.085f, 0.06f, 0.10f);
            RenderSettings.fogDensity = 0.032f;
            if (view) view.backgroundColor = new Color(0.06f, 0.045f, 0.08f);

            var libRoot = new GameObject("Biblioteca 3D").transform;
            libRoot.SetParent(world);

            var woodMat = Resources.Load<Material>("Pocket/Surfaces/M_L08_torre_madeira_mogno");
            var floorSlab = Box("Piso da Biblioteca", new Vector3(0, -0.35f, 1.5f), new Vector3(30f, 0.7f, 22f), Ink("2E1E1D"), libRoot);
            if (woodMat) floorSlab.GetComponent<Renderer>().sharedMaterial = woodMat;
            for (int gx = -3; gx <= 3; gx++)
                for (int gz = -2; gz <= 2; gz++)
                    Model("dungeon/floor_wood_large_dark", new Vector3(gx * 4f, -0.02f, gz * 4f + 1.5f), libRoot, 0.14f, ((gx + gz) & 1) * 90, fitFootprint: true, maxFootprint: 4.05f);

            // Teto fechado + vigas escuras para esconder totalmente o vazio acima das paredes
            var ceiling = Box("Teto Biblioteca", new Vector3(0f, 4.35f, 1.8f), new Vector3(26f, 0.35f, 20f), Ink("1A131C"), libRoot);
            if (woodMat) ceiling.GetComponent<Renderer>().sharedMaterial = woodMat;
            for (int bx = -2; bx <= 2; bx++)
                Box("Viga", new Vector3(bx * 4.4f, 4.02f, 1.8f), new Vector3(0.45f, 0.48f, 18f), Ink("241818"), libRoot);

            PlaceDecal("decal_torre_astrolabio", new Vector3(0.35f, 0.03f, -0.35f), 5.6f, 0f, new Color(1f, 0.88f, 0.62f, 0.78f), libRoot);

            // Parede de fundo alta com estantes + segundo andar visual para encher o quadro
            for (int wx = -3; wx <= 3; wx++)
            {
                float xPos = wx * 3.8f;
                string wallPiece = (wx == 0) ? "dungeon/wall_arched" : (Mathf.Abs(wx) % 2 == 1 ? "dungeon/wall_shelves" : "dungeon/wall");
                Model(wallPiece, new Vector3(xPos, 0f, 6.2f), libRoot, 4.4f, 180f, maxFootprint: 4.2f);
                if (wx != 0)
                    Model("dungeon/shelf_large", new Vector3(xPos, 0f, 5.25f), libRoot, 3.6f, 180f, maxFootprint: 2.9f);
            }
            for (int sz = -1; sz <= 2; sz++)
            {
                float zPos = sz * 3.4f + 0.2f;
                Model("dungeon/wall_shelves", new Vector3(-9.8f, 0f, zPos), libRoot, 4.2f, 90f, maxFootprint: 4.0f);
                Model("dungeon/shelf_large", new Vector3(-8.8f, 0f, zPos), libRoot, 3.4f, 90f, maxFootprint: 2.7f);
                Model("dungeon/wall_shelves", new Vector3(9.8f, 0f, zPos), libRoot, 4.2f, -90f, maxFootprint: 4.0f);
                Model("dungeon/shelf_large", new Vector3(8.8f, 0f, zPos), libRoot, 3.4f, -90f, maxFootprint: 2.7f);
            }
            foreach (float px in new[] { -7.6f, -3.9f, 3.9f, 7.6f })
                Model("dungeon/pillar_decorated", new Vector3(px, 0f, 5.1f), libRoot, 4.3f, 0f, maxFootprint: 1.5f);

            // Mesas e velas laterais
            Model("dungeon/table_medium_decorated_A", new Vector3(-5.8f, 0f, 2.2f), libRoot, 1.3f, 22f, maxFootprint: 2.4f);
            Model("dungeon/candle_triple", new Vector3(-5.6f, 1.28f, 2.2f), libRoot, 0.65f, 0f, maxFootprint: 0.7f);
            Model("dungeon/table_medium_decorated_A", new Vector3(5.8f, 0f, 2.2f), libRoot, 1.3f, -22f, maxFootprint: 2.4f);
            Model("dungeon/candle_triple", new Vector3(5.6f, 1.28f, 2.2f), libRoot, 0.65f, 20f, maxFootprint: 0.7f);
            Model("dungeon/table_long_tablecloth_decorated_A", new Vector3(0.2f, 0f, 3.3f), libRoot, 1.25f, 0f, maxFootprint: 3.8f);

            // Herói no centro-esquerda da sala 3D diante do pedestal
            hubHero = new GameObject("Viajante da biblioteca").transform;
            hubHero.SetParent(libRoot, false);
            hubHero.SetPositionAndRotation(new Vector3(-0.92f, 0f, -1.05f), Quaternion.Euler(0f, 26f, 0f));
            var hubModel = Model(HeroModel, hubHero.position, hubHero, 1.85f, 154f);
            if (hubModel) { SetupCharacterAnim(hubModel); ApplyModularArmor(hubHero); PlayChar(hubHero, "Idle_A"); }
            Glow(new Vector3(-1.6f, 2.3f, -3.2f), Ink("FFE3BD"), 6.5f, 2.2f);
            RefreshHubOutfit();
            RefreshHeroWeapons();

            // Pedestal central para o livro selecionado voar e flutuar
            hubPedestal = new GameObject("Pedestal Central").transform;
            hubPedestal.SetParent(libRoot, false);
            hubPedestal.position = new Vector3(0.55f, 0f, -0.45f);
            var pedBase = Model("dungeon/stool", hubPedestal.position, hubPedestal, 1.18f, 0f, maxFootprint: 1.25f);
            if (!pedBase) Box("BasePedestal", hubPedestal.position + Vector3.up * 0.55f, new Vector3(0.95f, 1.1f, 0.95f), Ink("4A352E"), hubPedestal);
            // Anel dourado luminoso no topo do pedestal
            var ring = Primitive(PrimitiveType.Cylinder, "AnelPedestal", hubPedestal.position + Vector3.up * 1.16f, new Vector3(1.18f, 0.04f, 1.18f), Ink("D6A549"), hubPedestal);
            Tint(ring, Ink("D6A549"), true);

            // Point Light do pedestal que muda suavemente de cor ao selecionar um livro
            var lightGo = new GameObject("LuzPedestalBioma");
            lightGo.transform.SetParent(hubPedestal, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.85f, -0.2f);
            hubPedestalLight = lightGo.AddComponent<Light>();
            hubPedestalLight.type = LightType.Point;
            hubPedestalLight.range = 8.5f;
            hubPedestalLight.intensity = 4.2f;
            hubLightCurrent = hubLightTarget = HubBiomeColor(hubSelectedBook);
            hubPedestalLight.color = hubLightCurrent;

            // ParticleSystem procedural ao redor do livro flutuando
            BuildHubBookParticles(hubPedestal);

            // Os 8 Tomos Mágicos em atriles ao redor (o selecionado voa até o pedestal!)
            hubBooks = new Transform[atlas.books.Length];
            hubBookHomePos = new Vector3[atlas.books.Length];
            hubBookHomeRot = new Quaternion[atlas.books.Length];
            for (int i = 0; i < atlas.books.Length; i++)
            {
                float side = i < 4 ? -1f : 1f;
                int idx = i % 4;
                float x = side * (3.6f + (idx % 2) * 1.75f);
                float z = -0.8f + (idx / 2) * 2.25f;
                var stand = Model("dungeon/stool", new Vector3(x, 0f, z), libRoot, 0.88f, i * 25f, maxFootprint: 0.95f);
                if (!stand) Box("Nicho", new Vector3(x, .42f, z), new Vector3(0.95f, .84f, 0.95f), Ink("523A32"), libRoot);
                var bookHolder = new GameObject($"Tomo_{i}").transform;
                bookHolder.SetParent(libRoot, false);
                hubBookHomePos[i] = new Vector3(x, 0.98f, z);
                hubBookHomeRot[i] = Quaternion.Euler(0f, i * 22f + 160f, 0f);
                bookHolder.SetPositionAndRotation(hubBookHomePos[i], hubBookHomeRot[i]);
                var bm = Model("models/book", bookHolder.position, bookHolder, 0.78f, 0f, maxFootprint: 1.15f);
                if (!bm) Box("Capa", bookHolder.position, new Vector3(0.55f, 0.14f, 0.75f), HubBiomeColor(i), bookHolder);
                hubBooks[i] = bookHolder;
            }
            // Posiciona imediatamente o livro selecionado já sobre o pedestal
            hubBookFlyT = 1f;
            if (hubBooks[hubSelectedBook])
                hubBooks[hubSelectedBook].position = hubPedestal.position + new Vector3(0f, 1.62f, 0f);

            // Luzes quentes de velas nas laterais com contraste fechado
            Color warmCandle = Ink("FFAE52");
            Glow(new Vector3(-5.6f, 2.75f, 1.9f), warmCandle, 12f, 4.4f, castShadows: true);
            Glow(new Vector3(5.6f, 2.75f, 1.9f), warmCandle, 12f, 4.4f, castShadows: true);
            Glow(new Vector3(0.2f, 3.2f, 3.6f), Ink("E8B878"), 10f, 2.2f, castShadows: false);

            // Câmera mais baixa e cinematográfica, escondendo o topo vazio
            cameraVelocity = Vector3.zero;
            view.fieldOfView = 46f;
            hubCamBasePos = new Vector3(0.15f, 2.68f, -6.55f);
            hubCamBaseLook = new Vector3(0.18f, 1.48f, 1.6f);
            view.transform.position = hubCamBasePos;
            hubLookNow = hubCamBaseLook; shopOpen = false; shopYawNow = 26f;
            view.transform.LookAt(hubCamBaseLook);
            AttachMissionCosmetics(hubHero, true);
        }

        void BuildHubBookParticles(Transform parent)
        {
            var go = new GameObject("ParticulasLivroHub");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.72f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startColor = hubLightTarget;

            var em = ps.emission;
            em.rateOverTime = 18f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.48f;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.25f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            // Brasas redondas: textura macia em vez do quadrado cheio.
            rend.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { mainTexture = HubGlowSprite().texture };
            hubBookParticles = ps;
        }

        void SelectHubBook(int index)
        {
            if (index < 0 || index >= atlas.books.Length) return;
            bool changed = hubSelectedBook != index;
            hubSelectedBook = index;
            selectedBook = index;
            hubLightTarget = HubBiomeColor(index);
            if (hubBookParticles)
            {
                var main = hubBookParticles.main;
                bool sealedBook = journal.best[index] > 0;
                main.startColor = sealedBook ? new Color(1f, 0.85f, 0.45f) : hubLightTarget;
                hubBookParticles.Emit(14);
            }
            if (changed)
            {
                hubBookFlyT = 0f;
                Sfx("ui_page", 0.85f, 0.96f, 1.05f);
            }
            DrawHub();
        }

        void BeginEnterBookTransition(int index)
        {
            if (hubEnteringBook) return;
            hubSelectedBook = index;
            selectedBook = index;
            hubEnteringBook = true;
            hubEnterTimer = 0f;
            hubEnterTargetBook = index;
            Sfx("ui_upgrade_choice", 0.85f, 0.95f, 1.05f);
            if (hubBookParticles) hubBookParticles.Emit(24);
        }

        void UpdateHubScene(float dt)
        {
            if (mode != 0 || !hubPedestal || hubBooks == null) return;
            hubAmbientClock += dt;

            // Interpolação suave da cor da Point Light do pedestal
            bool isSealed = hubSelectedBook >= 0 && hubSelectedBook < journal.best.Length && journal.best[hubSelectedBook] > 0;
            Color desiredLight = isSealed ? Color.Lerp(hubLightTarget, new Color(1f, 0.84f, 0.46f), 0.55f) : hubLightTarget;
            hubLightCurrent = Color.Lerp(hubLightCurrent, desiredLight, Mathf.Clamp01(dt * 4.5f));
            if (hubPedestalLight)
            {
                hubPedestalLight.color = hubLightCurrent;
                hubPedestalLight.intensity = (isSealed ? 3.8f : 4.6f) + Mathf.Sin(hubAmbientClock * (isSealed ? 2.2f : 4.4f)) * 0.45f;
            }

            // Movimento suave dos 8 tomos: o selecionado voa e flutua no pedestal; os outros repousam nos atriles
            hubBookFlyT = Mathf.MoveTowards(hubBookFlyT, 1f, dt * 2.2f);
            float ease = 1f - Mathf.Pow(1f - hubBookFlyT, 3f);
            Vector3 pedestalHover = hubPedestal.position + new Vector3(0f, 1.62f + Mathf.Sin(hubAmbientClock * 2.4f) * 0.10f, 0f);

            for (int i = 0; i < hubBooks.Length; i++)
            {
                var tr = hubBooks[i];
                if (!tr) continue;
                if (i == hubSelectedBook)
                {
                    Vector3 arc = Vector3.Lerp(hubBookHomePos[i], pedestalHover, ease);
                    arc.y += Mathf.Sin(ease * Mathf.PI) * 0.85f;
                    tr.position = Vector3.Lerp(tr.position, arc, Mathf.Clamp01(dt * 9f));
                    tr.rotation = Quaternion.Euler(14f, hubAmbientClock * 32f, Mathf.Sin(hubAmbientClock * 1.9f) * 5f);
                    tr.localScale = Vector3.Lerp(tr.localScale, Vector3.one * 1.24f, Mathf.Clamp01(dt * 7f));
                }
                else
                {
                    Vector3 home = hubBookHomePos[i] + new Vector3(0f, Mathf.Sin(hubAmbientClock * 1.7f + i) * 0.03f, 0f);
                    tr.position = Vector3.Lerp(tr.position, home, Mathf.Clamp01(dt * 6f));
                    tr.rotation = Quaternion.Slerp(tr.rotation, hubBookHomeRot[i], Mathf.Clamp01(dt * 6f));
                    tr.localScale = Vector3.Lerp(tr.localScale, Vector3.one, Mathf.Clamp01(dt * 6f));
                }
            }

            // Câmera sutilmente viva + zoom rápido ao entrar no livro
            if (view)
            {
                if (hubEnteringBook)
                {
                    hubEnterTimer += dt;
                    float u = Mathf.Clamp01(hubEnterTimer / 0.46f);
                    float zu = u * u * (3f - 2f * u);
                    Vector3 zoomPos = hubPedestal.position + new Vector3(0f, 1.72f, -1.35f);
                    view.transform.position = Vector3.Lerp(hubCamBasePos, zoomPos, zu);
                    view.transform.LookAt(Vector3.Lerp(hubCamBaseLook, pedestalHover, zu));
                    view.fieldOfView = Mathf.Lerp(46f, 34f, zu);
                    if (hubFadeOverlay) hubFadeOverlay.color = new Color(0.03f, 0.02f, 0.05f, Mathf.Clamp01((u - 0.35f) / 0.65f));
                    if (u >= 1f)
                    {
                        int target = hubEnterTargetBook;
                        hubEnteringBook = false;
                        hubEnterTargetBook = -1;
                        ChooseBook(target);
                    }
                }
                else
                {
                    PoseHubCamera(dt);
                }
            }
        }

        // ---------- Ícones minimalistas procedurais (emblemas dos livros, lacres, HUD e engrenagem) ----------
        static Sprite HubVignetteSprite()
        {
            if (hubVignetteSprite) return hubVignetteSprite;
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float nx = (x / (S - 1f)) * 2f - 1f;
                    float ny = (y / (S - 1f)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx * 0.72f + ny * ny * 1.05f);
                    float a = Mathf.Clamp01((r - 0.52f) / 0.72f);
                    tex.SetPixel(x, y, new Color(0.03f, 0.02f, 0.06f, a * a * 0.78f));
                }
            tex.Apply();
            hubVignetteSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f));
            return hubVignetteSprite;
        }

        static Sprite HubIcon(string key)
        {
            if (hubIconCache.TryGetValue(key, out var sp) && sp) return sp;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var clear = new Color(0, 0, 0, 0);
            var px = new Color[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = clear;

            void Dot(float cx, float cy, float r, Color c)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1)), x1 = Mathf.Min(S - 1, Mathf.CeilToInt(cx + r + 1));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1)), y1 = Mathf.Min(S - 1, Mathf.CeilToInt(cy + r + 1));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                        float a = Mathf.Clamp01(r + 0.6f - d);
                        if (a > 0f) { int k = y * S + x; px[k] = Color.Lerp(px[k], c, a * c.a); px[k].a = Mathf.Max(px[k].a, a * c.a); }
                    }
            }
            void Line(float x0, float y0, float x1, float y1, float w, Color c)
            {
                float len = Mathf.Max(1f, Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)));
                int steps = Mathf.CeilToInt(len * 2f);
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    Dot(Mathf.Lerp(x0, x1, t), Mathf.Lerp(y0, y1, t), w, c);
                }
            }
            void Ring(float cx, float cy, float r, float w, Color c)
            {
                for (int a = 0; a < 48; a++)
                {
                    float rad = a * Mathf.PI * 2f / 48f;
                    Dot(cx + Mathf.Cos(rad) * r, cy + Mathf.Sin(rad) * r, w, c);
                }
            }

            Color wht = Color.white;
            Color hole = new Color(0.10f, 0.08f, 0.14f, 1f);
            switch (key)
            {
                case "book_0": // Crânio (Cripta)
                    Dot(32, 37, 16, wht); Dot(32, 22, 10, wht);
                    Dot(25, 36, 4.2f, hole); Dot(39, 36, 4.2f, hole); Dot(32, 29, 2.4f, hole);
                    Line(27, 18, 27, 23, 1.4f, hole); Line(32, 18, 32, 23, 1.4f, hole); Line(37, 18, 37, 23, 1.4f, hole);
                    break;
                case "book_1": // Sapo (Pântano)
                    Dot(32, 26, 15, wht); Dot(22, 41, 6.5f, wht); Dot(42, 41, 6.5f, wht);
                    Dot(22, 42, 2.8f, hole); Dot(42, 42, 2.8f, hole);
                    Line(21, 24, 43, 24, 1.8f, hole);
                    break;
                case "book_2": // Picareta (Minas)
                    Line(16, 16, 46, 46, 3.2f, wht);
                    Line(26, 52, 48, 44, 3.6f, wht); Line(48, 44, 52, 26, 3.6f, wht);
                    break;
                case "book_3": // Escaravelho / Sol (Areias)
                    Dot(32, 32, 11, wht);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        Line(32 + Mathf.Cos(a) * 15, 32 + Mathf.Sin(a) * 15, 32 + Mathf.Cos(a) * 24, 32 + Mathf.Sin(a) * 24, 2.4f, wht);
                    }
                    break;
                case "book_4": // Floco de Neve (Gelo)
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f;
                        float ex = 32 + Mathf.Cos(a) * 22, ey = 32 + Mathf.Sin(a) * 22;
                        Line(32, 32, ex, ey, 2.2f, wht);
                        float mx = 32 + Mathf.Cos(a) * 14, my = 32 + Mathf.Sin(a) * 14;
                        Line(mx, my, mx + Mathf.Cos(a + 0.7f) * 6, my + Mathf.Sin(a + 0.7f) * 6, 1.6f, wht);
                        Line(mx, my, mx + Mathf.Cos(a - 0.7f) * 6, my + Mathf.Sin(a - 0.7f) * 6, 1.6f, wht);
                    }
                    break;
                case "book_5": // Árvore (Floresta)
                    Line(32, 12, 32, 32, 3.8f, wht);
                    Dot(32, 41, 13, wht); Dot(22, 33, 9, wht); Dot(42, 33, 9, wht);
                    break;
                case "book_6": // Bigorna (Vulcão)
                    Line(14, 42, 50, 42, 5.2f, wht); Line(10, 42, 22, 36, 3.2f, wht);
                    Line(24, 36, 40, 36, 4.5f, wht); Line(28, 28, 36, 28, 5f, wht);
                    Line(18, 18, 46, 18, 4.2f, wht);
                    break;
                case "book_7": // Compasso (Torre)
                    Ring(32, 32, 20, 2.2f, wht);
                    Line(32, 54, 32, 10, 2.2f, wht); Line(10, 32, 54, 32, 2.2f, wht);
                    Dot(32, 32, 5.5f, wht);
                    break;
                case "gear": // Engrenagem (Configurações)
                    Ring(32, 32, 14, 4.2f, wht);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        Line(32 + Mathf.Cos(a) * 16, 32 + Mathf.Sin(a) * 16, 32 + Mathf.Cos(a) * 23, 32 + Mathf.Sin(a) * 23, 3.4f, wht);
                    }
                    break;
                case "seal_broken": // Cadeado/Selo Rompido
                    Ring(32, 32, 18, 3.2f, wht);
                    Line(18, 46, 31, 33, 2.8f, hole); Line(31, 33, 36, 28, 2.8f, hole); Line(36, 28, 46, 18, 2.8f, hole);
                    break;
                case "seal_intact": // Lacre de Cera Intacto
                    Dot(32, 32, 19, wht);
                    Ring(32, 32, 12, 2.2f, hole);
                    Dot(32, 32, 5.5f, wht);
                    break;
                case "ink_bottle": // Frasco de Tinta
                    Dot(32, 24, 13, wht);
                    Line(26, 38, 38, 38, 4f, wht);
                    Line(24, 46, 40, 46, 3f, wht);
                    break;
                case "crest": // Brasão de Nível
                    Line(18, 48, 46, 48, 3.5f, wht);
                    Line(18, 48, 20, 26, 3.5f, wht); Line(46, 48, 44, 26, 3.5f, wht);
                    Line(20, 26, 32, 14, 3.5f, wht); Line(44, 26, 32, 14, 3.5f, wht);
                    Dot(32, 34, 7f, wht);
                    break;
                case "hero_badge": // Capacete / Herói
                    Dot(32, 41, 10, wht);
                    Dot(32, 20, 14, wht);
                    break;
                case "cinematic": // Ícone de Cinematic (Play dentro de aro)
                    Ring(32, 32, 22, 2.4f, wht);
                    for (int y = 20; y <= 44; y++)
                    {
                        float half = 12f - Mathf.Abs(y - 32f);
                        float xEnd = 25f + half * 1.45f;
                        Line(25f, y, xEnd, y, 1.1f, wht);
                    }
                    break;
            }

            tex.SetPixels(px);
            tex.Apply();
            sp = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f));
            hubIconCache[key] = sp;
            return sp;
        }

        // ---------- Modal de Configurações (Engrenagem) ----------
        void DrawSettingsModal()
        {
            ClearUI();
            var body = Panel(520, 396);
            Label("Configurações", body, 25, 20, 470, 50, 32, parchment, true, true);
            Secondary(RunSaveLabel, body, 70, 92, 380, 62, () => { ToggleRunSave(); DrawSettingsModal(); }, 20);
            Secondary(BossCamLabel, body, 70, 166, 380, 62, () => { ToggleBossCam(); DrawSettingsModal(); }, 20);
            // Apagar fica longe das opções do dia a dia.
            Secondary("Zerar progresso", body, 70, 296, 184, 62, ConfirmReset, 17, line: DangerLine);
            BackTo(DrawHub);
            Secondary("Sair do jogo", body, 266, 296, 184, 62, () => Application.Quit(), 17);
        }

        // ---------- Modal de Identidade do Herói (Nomear Guerreiro/Guardiã + Trocar Gênero) ----------
        void DrawHeroIdentityModal()
        {
            ClearUI();
            var body = Panel(580, 404);
            Label("Identidade do Herói", body, 25, 20, 530, 48, 30, parchment, true, true);

            Label("Nome do guerreiro ou guardiã:", body, 50, 84, 480, 28, 17, golden);

            // Campo de texto nativo Unity InputField (compatível com PC e teclado iOS)
            var inputBg = Fill(body, 50, 118, 480, 54, new Color(0.08f, 0.06f, 0.12f, 0.98f), 0, 1, Card);
            inputBg.raycastTarget = true;
            var inputField = inputBg.gameObject.AddComponent<InputField>();
            var textComp = Label(journal.heroName ?? "", inputBg.transform, 16, 4, 448, 46, 22, parchment, true);
            textComp.supportRichText = false;
            var phComp = Label(journal.heroine ? "Ex.: Lyra, a Guardiã" : "Ex.: Kael, o Guardião", inputBg.transform, 16, 4, 448, 46, 20, new Color(0.62f, 0.58f, 0.68f, 0.72f));
            inputField.textComponent = textComp;
            inputField.placeholder = phComp;
            inputField.characterLimit = 18;
            inputField.text = journal.heroName ?? "";
            inputField.caretColor = golden;
            inputField.selectionColor = new Color(0.84f, 0.66f, 0.34f, 0.35f);

            void Choice(string title, float x, bool picked, Action use)
            {
                var face = CardBox(body, x, 228, 232, 62, picked);
                Caption(face, title, 20, picked ? golden : parchment, picked ? CheckIcon : null);
                Tap(face, use);
            }
            Label("Aparência e voz:", body, 50, 194, 480, 28, 17, golden);
            Choice("Guardião", 50, !journal.heroine, () =>
            {
                journal.heroName = inputField.text.Trim();
                journal.heroine = false;
                if (SavingAllowed) journal.Write();
                OpenHub();
                DrawHeroIdentityModal();
            });

            Choice("Guardiã", 298, journal.heroine, () =>
            {
                journal.heroName = inputField.text.Trim();
                journal.heroine = true;
                if (SavingAllowed) journal.Write();
                OpenHub();
                DrawHeroIdentityModal();
            });

            Primary("Salvar", body, 50, 314, 480, 64, () =>
            {
                journal.heroName = inputField.text.Trim();
                if (SavingAllowed) journal.Write();
                DrawHub();
            }, size: 22);

            BackTo(DrawHub);
        }
    }
}
