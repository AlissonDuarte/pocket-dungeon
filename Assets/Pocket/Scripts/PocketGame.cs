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
        Transform world, hero, costume, goalArrow;
        AudioSource sounds;
        readonly Dictionary<string,Material> materials = new();
        readonly Dictionary<string,GameObject> models = new();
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
        float time, health, maxHealth, special, cooldown, dodgeDelay, actionTime, attackTime, comboTime, invincible;
        float hazardClock, areaClock, statusClock, fogDistance, poison, chill, barrier;
        Vector3 forward = Vector3.forward, dash, cameraVelocity;
        Vector2 touchMove;
        bool attackHeld, touchAttack, touchSkill, touchDodge, touchSpecial, touchUse, landed, won;
        bool captureMode, previewUnlocked;
        int action;
        string notice = "";

        void Start()
        {
            Initialize();
            var arguments=Environment.GetCommandLineArgs();
            if(Array.IndexOf(arguments,"--verify")>=0){StartCoroutine(VerifyPlayer());return;}
            int capture=Array.IndexOf(arguments,"--capture");
            if(capture>=0&&capture+1<arguments.Length){StartCoroutine(CaptureSet(arguments[capture+1]));return;}
            previewUnlocked=Array.Exists(arguments,a=>a=="--tudo");
            OpenHub();
        }

        void Initialize()
        {
            if (atlas != null) return;
            atlas=JsonUtility.FromJson<AtlasData>(Resources.Load<TextAsset>("Pocket/Atlas").text);
            journal=Journal.Read();
            sounds=gameObject.AddComponent<AudioSource>();
            view=new GameObject("Câmera",typeof(Camera),typeof(AudioListener)).GetComponent<Camera>();
            view.fieldOfView=49;
            view.farClipPlane=200;
            BuildUI();
        }

        void ClearWorld()
        {
            if(world){world.gameObject.SetActive(false);Destroy(world.gameObject);}
            world=new GameObject("Cenário").transform;
            foes.Clear(); strikes.Clear(); items.Clear(); gates.Clear(); cleared.Clear(); visited.Clear();
            carried.Clear(); delivered.Clear(); blessings.Clear(); goalArrow=null;
        }

        public void OpenHub()
        {
            mode=0; ClearWorld();
            board=null; book=null;
            Lighting(null);
            Box("Piso da Biblioteca",new Vector3(0,-.35f,0),new Vector3(24,.7f,16),Ink("342742"),world);
            Box("Parede da Biblioteca",new Vector3(0,2,4.6f),new Vector3(24,5,.5f),Ink("4F3B55"),world);
            for(int i=0;i<8;i++)
            {
                float x=(i%4-1.5f)*3.35f, z=i<4?1.8f:-1.55f;
                Box("Nichos",new Vector3(x,.45f,z),new Vector3(2.8f,.92f,2.15f),Ink("694B41"),world);
                var model=Model("models/book",new Vector3(x,1.25f,z),world,1.55f,i*19);
                if(!model)Box("Livro",new Vector3(x,1.35f,z),new Vector3(.9f,.27f,1.2f),Ink("CAAE6F"),world);
                Glow(new Vector3(x,1.9f,z),Ink(atlas.themes[i].flame),2.8f,2.8f);
            }
            cameraVelocity=Vector3.zero;
            view.transform.SetPositionAndRotation(new Vector3(0,8.6f,-13),Quaternion.Euler(27,0,0));
            DrawHub();
        }

        public void OpenBook(int index)
        {
            selectedBook=index; book=atlas.books[index]; theme=Array.Find(atlas.themes,t=>t.id==book.theme);
            ClearWorld(); board=new Board(book);
            mode=1; time=0; fighting=-1; currentArea=0; action=0; skillTimerReset();
            maxHealth=journal.MaxHealth; health=maxHealth; special=0; won=false; forward=Vector3.forward;
            BuildMap();
            var spawn=book.cells.FirstOrDefault(t=>t.c=="P"&&t.area==0) ?? book.cells.First(t=>t.area==0);
            hero=new GameObject("Viajante").transform; hero.SetParent(world); hero.position=board.Center(spawn);
            costume=Model("models/guardian",hero.position,hero,1.75f,180)?.transform;
            if(!costume)costume=Box("Viajante",hero.position+Vector3.up*.86f,new Vector3(.65f,1.72f,.55f),Ink("DFBA76"),hero).transform;
            if(journal.skin>0 && new MockPocketStore(false).Unlocked("dlc.skin.capas_biblioteca"))
            {
                var cloak=Box("Capa cosmética",hero.position+new Vector3(0,.96f,-.29f),new Vector3(.63f,1.08f,.06f),Ink("65519B"),hero);
                cloak.transform.localRotation=Quaternion.Euler(-9,0,0);
            }
            goalArrow=Primitive(PrimitiveType.Cylinder,"Objetivo",hero.position,Vector3.one*.18f,Ink("EFBD52"),world).transform;
            var arrow=new GameObject("Seta dourada",typeof(TextMesh)).GetComponent<TextMesh>();
            arrow.transform.SetParent(goalArrow,false); arrow.transform.localRotation=Quaternion.Euler(90,0,0);
            arrow.characterSize=1.5f; arrow.fontSize=52; arrow.text="↑"; arrow.color=Ink("FFD468"); arrow.anchor=TextAnchor.MiddleCenter;
            cameraVelocity=Vector3.zero;
            visited.Add(0); cleared.Add(0);
            BuildPlayUI(); CameraFollow(true);
        }
        void skillTimerReset()
        {
            cooldown=dodgeDelay=actionTime=attackTime=comboTime=invincible=hazardClock=areaClock=poison=chill=barrier=0;
            puzzleArea=-1;plateOrder=null;rideDuration=0;rideVehicle=null;pullTime=0;
            radiant=steelWindow=shadowCrit=healClock=0;skillsCast=steelStacks=0;glacial=false;
            combo=0; touchMove=Vector2.zero; touchAttack=touchSkill=touchDodge=touchSpecial=touchUse=false;
            notice="";
        }

        void Update()
        {
            if(captureMode || !hero || mode!=1)return;
            float dt=Mathf.Min(Time.deltaTime,.045f);
            time+=dt; statusClock-=dt;
            if(UpdateRide(dt)){CameraFollow(false);return;}
            ReadInput(dt);
            UpdateProgress(dt);
            UpdateFoes(dt);
            UpdateHazards(dt);
            CameraFollow(false);
            DrawPlayStatus();
        }

        Vector3 Move(Vector3 position, Vector3 delta, bool allowPit=false)
        {
            Vector3 candidate=position+delta;
            var current=Board.Key(position);
            var next=Board.Key(candidate);
            if(!allowPit && (!board.Tiles.TryGetValue(next,out var tile) || tile.c=="o" ||
                (current!=next && !board.Connected(current,next,GateOpen))))return position;
            candidate.y=board.Height(candidate.x,candidate.z);
            return candidate;
        }

        bool GateOpen(int index)
        {
            if(fighting>=0 && index!=fighting && !cleared.Contains(fighting)) return false;
            for(int i=0;i<book.quests.Length;i++)
                if(book.quests[i].opens==index&&!delivered.Contains(i))return false;
            int boss=Array.FindIndex(book.areas,a=>a.type=="chefe");
            if(index>=0&&book.areas[index].type=="tesouro"&&!cleared.Contains(boss))return false;
            return true;
        }

        void CameraFollow(bool snap)
        {
            if(!hero)return;
            bool boss=fighting>=0&&book.areas[fighting].type=="chefe";
            Vector3 focus=hero.position+Vector3.up*.85f;
            var opponent=foes.Find(e=>e.boss&&e.hp>0);
            Vector3 look=boss&&opponent!=null?Flat(opponent.body.position-hero.position).normalized:forward;
            bool passage=board.Tiles.TryGetValue(Board.Key(hero.position),out var tile)&&tile.area<0;
            Vector3 offset=boss?-look*6.7f+Vector3.up*3.1f:passage?new Vector3(0,11.0f,-10.5f):new Vector3(0,14.6f,-12.8f);
            float fov=boss?58:passage?44:49;
            view.fieldOfView=snap?fov:Mathf.Lerp(view.fieldOfView,fov,Time.deltaTime*3.3f);
            var p=focus+offset;
            view.transform.position=snap?p:Vector3.SmoothDamp(view.transform.position,p,ref cameraVelocity,boss ? .25f:.20f);
            var target=Quaternion.LookRotation(focus+(boss?look*3.6f:passage?forward*1.35f:Vector3.zero)-view.transform.position);
            view.transform.rotation=snap?target:Quaternion.Slerp(view.transform.rotation,target,Time.deltaTime*9);
        }
        static Color Ink(string hex)
        {
            return ColorUtility.TryParseHtmlString("#"+hex,out var value)?value:Color.white;
        }
        static Vector3 Flat(Vector3 v)=>new(v.x,0,v.z);
        static float Distance(Vector3 a,Vector3 b) => Flat(a-b).magnitude;
        void Sfx(string name)
        {
            var clip=Resources.Load<AudioClip>("Pocket/Audio/"+name);
            if(clip)sounds.PlayOneShot(clip,.36f);
        }
    }
}
