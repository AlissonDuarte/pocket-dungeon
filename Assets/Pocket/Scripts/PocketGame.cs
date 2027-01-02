using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PocketDungeon
{
    public sealed partial class PocketGame : MonoBehaviour
    {
        AtlasData atlas;
        Journal journal;
        Book book;
        Theme theme;
        Board board;
        Camera view;
        Transform world, hero, costume;
        AudioSource sounds;
        readonly Dictionary<string,Material> materials = new();
        readonly Dictionary<string,GameObject> models = new();
        readonly Dictionary<string,Material> decalMaterials = new();
        readonly List<Opponent> foes = new();
        readonly List<Strike> strikes = new();
        readonly List<Interactive> items = new();
        readonly HashSet<int> cleared = new();
        readonly HashSet<int> visited = new();
        readonly HashSet<string> blessings = new();
        readonly Dictionary<int,GameObject> gates = new();
        readonly HashSet<int> carried = new();
        readonly HashSet<int> delivered = new();
        readonly Vector3[] mapBounds = new Vector3[2];
        int selectedBook, difficulty, currentArea, fighting = -1, wave, combo, mode;
        float time, health, maxHealth, special, cooldown, dodgeDelay, actionTime, attackTime, attackRest, comboTime, invincible;
        float hazardClock, areaClock, statusClock, fogDistance, poison, chill, barrier;
        Vector3 forward = Vector3.forward, dash, cameraVelocity;
        Vector2 touchMove;
        bool attackHeld, touchAttack, touchSkill, touchDodge, touchSpecial, touchUse, landed, won;
#if POCKET_RELEASE
        const bool AllBooksOpen = false;
#else
        const bool AllBooksOpen = true;
#endif
        bool captureMode, previewUnlocked = AllBooksOpen;
        int action;
        string notice = "";

        void Start()
        {
            var arguments=Environment.GetCommandLineArgs();
#if POCKET_DIRECTOR
            if(TryStartDirector(arguments))return;
#endif
            Initialize();
            int pdtest=Array.FindIndex(arguments,a=>a=="-pdtest"||a=="--pdtest");
            if(pdtest>=0)
            {
                string scenario=pdtest+1<arguments.Length&&!arguments[pdtest+1].StartsWith("-")?arguments[pdtest+1]:"all";
                int pdout=Array.FindIndex(arguments,a=>a=="-pdout"||a=="--pdout");
                string outDir=pdout>=0&&pdout+1<arguments.Length?arguments[pdout+1]:null;
                StartCoroutine(RunPdTests(scenario,outDir));
                return;
            }
            if(TryStartAutoBotFromArgs(arguments))return;
            int pdsave=Array.FindIndex(arguments,a=>a=="-pdsave"||a=="-pdresume");
            if(pdsave>=0&&pdsave+1<arguments.Length){StartCoroutine(RunSaveProcess(arguments[pdsave+1],arguments[pdsave]=="-pdresume"));return;}
            if(Array.IndexOf(arguments,"--verify")>=0){StartCoroutine(VerifyPlayer());return;}
            int weapons=Array.IndexOf(arguments,"--capture-weapons");
            if(weapons>=0&&weapons+1<arguments.Length){StartCoroutine(CaptureWeapons(arguments[weapons+1]));return;}
            int swampCapture=Array.IndexOf(arguments,"--capture-swamp");
            if(swampCapture>=0&&swampCapture+1<arguments.Length){StartCoroutine(CaptureSwamp(arguments[swampCapture+1]));return;}
            int forestCapture=Array.IndexOf(arguments,"--capture-forest");
            if(forestCapture>=0&&forestCapture+1<arguments.Length){StartCoroutine(CaptureForestKit(arguments[forestCapture+1]));return;}
            int bookAudit=Array.IndexOf(arguments,"--capture-book");
            if(bookAudit>=0&&bookAudit+2<arguments.Length&&int.TryParse(arguments[bookAudit+1],out int auditIndex)){StartCoroutine(CaptureBookAudit(auditIndex,arguments[bookAudit+2]));return;}
            int showcase=Array.IndexOf(arguments,"--capture-showcase");
            if(showcase>=0&&showcase+1<arguments.Length){StartCoroutine(CaptureShowcase(arguments[showcase+1]));return;}
            int fidelity=Array.IndexOf(arguments,"--capture-fidelity");
            if(fidelity>=0&&fidelity+1<arguments.Length){StartCoroutine(CaptureFidelity(arguments[fidelity+1]));return;}
            int capture=Array.IndexOf(arguments,"--capture");
            if(capture>=0&&capture+1<arguments.Length){StartCoroutine(CaptureSet(arguments[capture+1]));return;}
            int mobile=Array.IndexOf(arguments,"--capture-mobile");
            if(mobile>=0&&mobile+1<arguments.Length){StartCoroutine(CaptureMobile(arguments[mobile+1]));return;}
            int hudShots=Array.IndexOf(arguments,"--capture-hud");
            if(hudShots>=0&&hudShots+1<arguments.Length){StartCoroutine(CaptureHud(arguments[hudShots+1]));return;}
            int armorCapture=Array.IndexOf(arguments,"--capture-armor");
            if(armorCapture>=0&&armorCapture+1<arguments.Length){StartCoroutine(CaptureArmorShowcase(arguments[armorCapture+1]));return;}
            // Provisório, a pedido do dono: todos os livros liberados. Volte para Array.Exists(arguments,a=>a=="--tudo") para reativar a progressão.
            previewUnlocked=AllBooksOpen||Array.Exists(arguments,a=>a=="--tudo");
            OpenHub();
        }

        void Initialize()
        {
            if (atlas != null) return;
            atlas=JsonUtility.FromJson<AtlasData>(Resources.Load<TextAsset>("Pocket/Atlas").text);
            foreach(var b in atlas.books)MirrorToGodotView(b);
            journal=Journal.Read(); Journal.BeforeWrite=RefreshRun;
            sounds=gameObject.AddComponent<AudioSource>();
            view=new GameObject("Câmera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
            view.fieldOfView=49;
            view.farClipPlane=200;
            BuildUI();
            CreateHud();
        }

        // Godot looks at the map from +Z (north is the far side); this camera looks from -Z.
        // Turning the rows around once here makes north the far side too, so stairs climb away
        // from the camera and every room sits where it does in Godot. The map itself is unchanged.
        static void MirrorToGodotView(Book b)
        {
            static void Flip(Point p){if(p!=null)p.z=-p.z;}
            foreach(var t in b.cells){Flip(t);t.up=t.up=="n"?"s":t.up=="s"?"n":t.up;}
            foreach(var l in b.joins){Flip(l.a);Flip(l.b);}
            foreach(var a in b.areas){Flip(a.entry);Flip(a.anchor);}
        }

        void ClearWorld()
        {
            if(world){world.gameObject.SetActive(false);Destroy(world.gameObject);}
            if(swampMudMesh){Destroy(swampMudMesh);swampMudMesh=null;}
            if (continuousFloorMesh) Destroy(continuousFloorMesh);
            if (continuousFloorMaterial) Destroy(continuousFloorMaterial);
            ClearSwampReflection();
            ClearMacroTerrain();
            ClearBridgeSpans();
            ClearAmbientFauna();
            ResetV16Vfx();
            ResetV23World();
            ResetV24Juice();
            ResetDungeonMechanicsAndBossEvents();
            constructionColliders.Clear();
            forestWalls.Clear();
            loot.Clear(); ResetSustain(true); ResetPresentation();
            world=new GameObject("Cenário").transform;
            foes.Clear(); strikes.Clear(); items.Clear(); gates.Clear(); cleared.Clear(); visited.Clear();
            carried.Clear(); delivered.Clear(); blessings.Clear(); runNodes.Clear();
            runBoonOffers = 0; combatRoomsCleared = 0;
            ResetMissions();
            ResetAutoBotRun();
            ResetBossCameraOcclusion();
        }

        public void OpenHub()
        {
            mode=0; ClearWorld();
            board=null; book=null;
            Lighting(null);
            BuildHub3DScene();
            DrawHub();
            ResetRunSfxState();
            SyncMusicTarget();
        }

        string HeroModel => journal != null && journal.heroine ? "models/guardiana" : "hi3d/guardiao_real";

        public void OpenBook(int index) => OpenBook(index, UnityEngine.Random.Range(1, int.MaxValue));
        void OpenBook(int index, int seed)
        {
            runSeed=seed; pendingChoices=null; rewardPending=false; restoreHooks.Clear(); UnityEngine.Random.InitState(seed);
            selectedBook=index; book=atlas.books[index]; theme=Array.Find(atlas.themes,t=>t.id==book.theme);
            ClearWorld(); board=new Board(book);
            mode=1; time=0; fighting=-1; currentArea=0; action=0; skillTimerReset();
            runArm=journal.arm; runShield=journal.shield; runGrimoire="";
            maxHealth=EffMaxHealth(); health=maxHealth; special=0; won=false; forward=Vector3.forward;
            ResetV18Effects();
            BuildMap();
            BuildTileSpikes();
            var spawn=book.cells.FirstOrDefault(t=>t.c=="P"&&t.area==0) ?? book.cells.First(t=>t.area==0);
            hero=new GameObject("Viajante").transform; hero.SetParent(world); hero.position=board.Center(spawn);
            costume=NativeModel(HeroModel,hero.position,hero,1f,0)?.transform;
            if(!costume)costume=Box("Viajante",hero.position+Vector3.up*.86f,new Vector3(.65f,1.72f,.55f),Ink("DFBA76"),hero).transform;
            else { SetupCharacterAnim(costume.gameObject,true); ApplyModularArmor(costume); PlayHero("Idle_A", 1f, true); }
            runArm=journal.arm; runShield=journal.shield; runGrimoire="";
            RefreshHeroWeapons();
            if(journal.skin>0 && new MockPocketStore(false).Unlocked("dlc.skin.capas_biblioteca"))
            {
                var cloak=Box("Capa cosmética",hero.position+new Vector3(0,.96f,-.29f),new Vector3(.63f,1.08f,.06f),Ink("65519B"),hero);
                cloak.transform.localRotation=Quaternion.Euler(-9,0,0);
            }
            // Clothes and trinkets were sewn for a 1.75 m traveller; the native model is 2.31 m tall.
            var worn=AttachOutfit(hero, EquippedOutfit());
            if(worn)worn.localScale=Vector3.one*1.32f;
            AttachMissionCosmetics(hero, false);
            var trinkets=hero.Find("Enfeites");
            if(trinkets)trinkets.localScale=Vector3.one*1.32f;
            HeroLantern(hero);
            cameraVelocity=Vector3.zero;
            visited.Add(0); cleared.Add(0);
            SetupMissions(); WakeResidents();
            PostSetupWorldAndLightPolish();
            RecordBaseline();
            BuildPlayUI(); CameraFollow(true);
            ResetRunSfxState();
            SyncMusicTarget();
        }
        void skillTimerReset()
        {
            cooldown=dodgeDelay=actionTime=attackTime=attackRest=comboTime=invincible=hazardClock=areaClock=poison=chill=barrier=0;
            puzzleArea=-1;plateOrder=null;rideDuration=0;rideVehicle=null;pullTime=0;
            radiant=steelWindow=shadowCrit=healClock=0;skillsCast=steelStacks=0;glacial=false;
            sinkTime = 0; heroMomentum = Vector3.zero;
            combo=0; touchMove=Vector2.zero; touchAttack=touchSkill=touchDodge=touchSpecial=touchUse=false;
            notice="";
            ResetSpells();
            ResetArsenal();
            ResetConsumables();
        }

        void Update()
        {
            TickRunSave();
            TickAutoBotHotkeys();
            TickAutoBotScreens();
            if(!captureMode){float udt=Mathf.Min(Time.unscaledDeltaTime,.05f);UpdateMusic(udt);UpdateSfxAndAmbience(udt);if(mode==0)UpdateHubScene(udt);if(mode==8){UpdateCutscene(udt);return;}}
            if(!captureMode && mode==7){UpdateQuestPanelInput();return;}
            if(!captureMode && mode==6){UpdateMissionPanel(Mathf.Min(Time.unscaledDeltaTime,.045f));return;}
            if(captureMode || !hero || mode!=1)return;
            float dt=Mathf.Min(Time.deltaTime,.045f);
            CheckFirstLeaf();
            TickQuestDialogSystem();
            if(questDialogOpen){TickAutoBotDialog(dt);UpdateAcidPools(dt);UpdateLightPlateRigs(dt);CameraFollow(false);return;}
            if(dying>0)
            {
                dying-=dt;AnimatePresentation(dt);CameraFollow(false);
                if(dying<=0)Finish(false);
                return;
            }
            AnimatePresentation(dt);
            if(hitStop>0){hitStop-=dt;dt*=.05f;}
            time+=dt; statusClock-=dt;
            if(UpdateRide(dt)){CameraFollow(false);return;}
            TickAutoBot(dt);
#if POCKET_DIRECTOR
            if(directorBoss != null) ReadDirectorInput(dt);
            else
#endif
            ReadInput(dt);
            UpdateProgress(dt);
            UpdateFoes(dt);UpdateBossAndMiniBossEvents(dt);AnimateFoes(dt);TurnResidents(dt);
            UpdateHazards(dt);
            UpdateV18Traps(dt);
            UpdateLoot(dt);
            UpdateSwampWater(dt);
            UpdateSustain(dt);
            UpdateV16Vfx(dt);
            UpdateStatusVfx(dt);
            UpdateAcidPools(dt);
            UpdateLightPlateRigs(dt);
            UpdateSpells(dt);
            UpdateArsenal(dt);
            UpdateV24Juice(dt);
            UpdateV17AmbientFauna(dt);
            UpdateMissions(dt);
            TickReward(dt);
            CameraFollow(false);
            DrawPlayStatus();
            UpdateAutoBotHud();
        }

        Vector3 Move(Vector3 position, Vector3 delta, bool allowPit=false)
        {
            Vector3 candidate=position+delta;
            var current=Board.Key(position);
            var next=Board.Key(candidate);
            if(!allowPit && (!board.Tiles.TryGetValue(next,out var tile) || tile.c=="o" ||
                (current!=next && !CanCross(current,next))))return position;
            if(!allowPit)candidate=KeepOffCryptWalls(candidate);
            candidate.y=BridgeHeightAt(candidate);
            return ConstructionBlocks(position,candidate) ? position : candidate;
        }

        bool CanCross(Vector2Int from, Vector2Int to)
        {
            if (!board.Connected(from, to, GateOpen)) return false;
            // Regions have broad boundaries in the open books. Only the active
            // encounter is fenced during combat, so other routes remain usable.
            return !HasMacroTerrain || fighting < 0 || board.Tiles[from].area != fighting ||
                board.Tiles[to].area == fighting;
        }

        bool GateOpen(int index)
        {
            if(fighting>=0 && index!=fighting && !cleared.Contains(fighting)) return false;
            for(int i=0;i<book.quests.Length;i++)
                if(book.quests[i].opens==index&&!delivered.Contains(i))return false;
            int boss=Array.FindIndex(book.areas,a=>a.type=="chefe");
            if(index==boss&&!MandatoryDone)return false;
            if(index>=0&&book.areas[index].type=="tesouro"&&!cleared.Contains(boss))return false;
            return true;
        }

        float camZoom = 19.5f, camPitch = 54f, camChase, camYaw;
        Vector3 camFocus, camAhead;

        void CameraFollow(bool snap)
        {
            if(!hero)return;
#if POCKET_DIRECTOR
            if(directorBoss != null){FrameDirector(snap);return;}
#endif
            float dt = snap ? 1f : Mathf.Min(Time.deltaTime, .045f);
            bool hasTile = board.Tiles.TryGetValue(Board.Key(hero.position), out var tile);
            bool inArea = hasTile && tile.area >= 0;
            bool big = inArea && book.areas[tile.area].type == "chefe";
            float targetZoom = !inArea ? 15.0f : (big ? 23.5f : 19.5f);
            float targetPitch = !inArea ? 47.0f : (big ? 56.0f : 54.0f);
            float lead = inArea ? 1.0f : 2.4f;

            float k = snap ? 1f : 1f - Mathf.Exp(-2.6f * dt);
            camZoom = Mathf.Lerp(camZoom, targetZoom, k);
            camPitch = Mathf.Lerp(camPitch, targetPitch, k);
            Vector3 flatVel = Flat(heroMomentum);
            Vector3 clampedVel = Vector3.ClampMagnitude(flatVel, 1f);
            camAhead = Vector3.Lerp(camAhead, clampedVel * lead, k);
            camFocus = Vector3.Lerp(camFocus, hero.position, snap ? 1f : 1f - Mathf.Exp(-11.0f * dt));

            float a = camPitch * Mathf.Deg2Rad;
            Vector3 abovePos = camFocus + camAhead + new Vector3(0f, 0.9f + Mathf.Sin(a) * camZoom, -Mathf.Cos(a) * camZoom);
            Quaternion aboveRot = Quaternion.Euler(camPitch, 0f, 0f);

            var opponent = foes.Find(e => e.boss && e.hp > 0);
            bool duel = fighting >= 0 && book.areas[fighting].type == "chefe" && opponent != null && !BossTopCamera;
            camChase = snap ? (duel ? 1f : 0f) : Mathf.MoveTowards(camChase, duel ? 1f : 0f, dt / 1.2f);
            if (duel)
            {
                Vector3 toBoss = Flat(opponent.body.position - hero.position);
                if (toBoss.magnitude >= 1.6f)
                {
                    float wantYaw = Mathf.Atan2(toBoss.x, toBoss.z) * Mathf.Rad2Deg;
                    float gap = Mathf.DeltaAngle(camYaw, wantYaw);
                    camYaw += Mathf.Clamp(gap * (1f - Mathf.Exp(-4f * dt)), -149f * dt, 149f * dt);
                }
            }
            else if (camChase <= 0f) camYaw = 0f;
            else camYaw = Mathf.LerpAngle(camYaw, 0f, k);

            float t = Mathf.SmoothStep(0f, 1f, camChase);
            view.fieldOfView = Mathf.Lerp(36.0f, 58.0f, t);
            if (t > 0.001f)
            {
                Vector3 forwardBoss = new Vector3(Mathf.Sin(camYaw * Mathf.Deg2Rad), 0f, Mathf.Cos(camYaw * Mathf.Deg2Rad));
                var (behindPos, behindRot) = ComputeBossCameraPose(forwardBoss, dt, snap);
                view.transform.SetPositionAndRotation(Vector3.Lerp(abovePos, behindPos, t), Quaternion.Slerp(aboveRot, behindRot, t));
            }
            else
            {
                camArmDist = BossCamMaxDist;
                view.transform.SetPositionAndRotation(abovePos, aboveRot);
            }
            if (shake > .004f)
            {
                shake = Mathf.Lerp(shake, 0, 1 - Mathf.Exp(-12 * dt));
                float beat = Time.time * 60;
                view.transform.position += view.transform.right * (Mathf.Sin(beat * 1.3f) * shake) + view.transform.up * (Mathf.Sin(beat * 1.7f + 2) * shake);
            }
            UpdateBossCameraOcclusion(t, snap);
            RefreshPopups();
        }
        static Color Ink(string hex)
        {
            return ColorUtility.TryParseHtmlString("#"+hex,out var value)?value:Color.white;
        }
        static Vector3 Flat(Vector3 v)=>new(v.x,0,v.z);
        static float Distance(Vector3 a,Vector3 b) => Flat(a-b).magnitude;
        void Sfx(string name, float relativeVolume = 1f, float pitchMin = 1f, float pitchMax = 1f) =>
            PlaySfx(name, relativeVolume, pitchMin, pitchMax);
    }
}
