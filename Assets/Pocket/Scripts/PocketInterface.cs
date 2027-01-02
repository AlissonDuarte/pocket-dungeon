using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        Canvas canvas;
        RectTransform ui;
        Font font;
        Text hint;
        RectTransform minimap;
        Texture2D mapTexture;
        int mapVisited=-1;
        readonly Dictionary<string,Sprite> uiSprites = new();
        readonly Color parchment=new(.96f,.89f,.75f);
        readonly Color golden=new(.94f,.75f,.42f);
        readonly Color plate=new(1f,1f,1f,.90f);
        readonly Color buttonInk=new(1f,1f,1f,.95f);
        static string[] Attributes => PocketTree.AttrNames;
        static readonly string[] Schools={"Elemental","Arcana","Natural","Luz","Sombra"};
        static readonly string[,] Talents={
            {"Gume Elemental","Orbe Bifásico","Rastro Volátil","Cataclismo"},
            {"Pena Arcana","Seta Perfurante","Eco Rúnico","Fenda Gravitacional"},
            {"Lâmina de Espinhos","Prisão de Raízes","Casca Viva","Fúria do Bosque"},
            {"Lâmina Consagrada","Martelo da Aurora","Égide Solar","Avatar Radiante"},
            {"Gume Traiçoeiro","Passo Sombrio","Manto & Sede","Chuva de Lâminas"}
        };
        int selectedSchool;

        Sprite UiSprite(string key, float border = 0f)
        {
            string cacheKey = key + "_" + border;
            if (uiSprites.TryGetValue(cacheKey, out var sp) && sp) return sp;
            var tex = Resources.Load<Texture2D>("Pocket/UI/" + key);
            if (!tex) return null;
            sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f,
                0, SpriteMeshType.FullRect, border > 0f ? new Vector4(border, border, border, border) : Vector4.zero);
            uiSprites[cacheKey] = sp;
            return sp;
        }

        void BuildUI()
        {
            font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var root=new GameObject("Interface",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            root.transform.SetParent(transform);
            canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1600,900);scaler.matchWidthOrHeight=.65f;
            ui=(RectTransform)root.transform;
            new GameObject("Eventos",typeof(EventSystem),typeof(InputSystemUIInputModule)).transform.SetParent(transform);
        }
        RectTransform R(string name,Transform parent,float x,float y,float w,float h,float ax=0,float ay=1)
        {
            var result=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            result.SetParent(parent,false);
            result.anchorMin=result.anchorMax=new Vector2(ax,ay);result.pivot=Vector2.up;
            result.anchoredPosition=new Vector2(x,-y);result.sizeDelta=new Vector2(w,h);
            return result;
        }
        Image Fill(Transform parent,float x,float y,float w,float h,Color c,float ax=0,float ay=1,Sprite sprite=null)
        {
            var image=R("Painel",parent,x,y,w,h,ax,ay).gameObject.AddComponent<Image>();
            image.color=c;
            if (sprite)
            {
                image.sprite = sprite;
                image.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            }
            image.raycastTarget=false;return image;
        }
        Image SlicedPanel(Transform parent, float x, float y, float w, float h, Color tint, float ax = 0, float ay = 1)
        {
            var sp = UiSprite("ui_panel_9slice", 32f);
            return Fill(parent, x, y, w, h, sp ? tint : new Color(.10f, .085f, .13f, .92f), ax, ay, sp);
        }
        Text Label(string title,Transform parent,float x,float y,float w,float h,int size,Color color,bool bold=false,bool centered=false)
        {
            var text=R(title,parent,x,y,w,h).gameObject.AddComponent<Text>();
            text.font=font;text.fontSize=size;text.text=title;text.color=color;
            text.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            if(bold&&size>=30)Titled(text); // só títulos grandes
            text.alignment=centered?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);
            text.raycastTarget=false;return text;
        }
        Button UI(string title,Transform parent,float x,float y,float w,float h,Action use,Color? color=null,int size=20)
        {
            var sp = UiSprite("ui_button_9slice", 26f);
            Color tint = color ?? (sp ? buttonInk : new Color(.205f, .164f, .24f, .96f));
            var image=Fill(parent,x,y,w,h,tint,0,1,sp);
            image.raycastTarget=true;
            if(mode==0){float reach=-Mathf.Clamp((Touch-h)*.5f,0,12);image.raycastPadding=new Vector4(0,reach,0,reach);} // dedo alcança além do desenho
            var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;
            if(use!=null)button.onClick.AddListener(()=>{Sfx("ui_button",.55f,.98f,1.03f);use();});
            Label(title,image.transform,10,2,w-20,h-4,size,parchment,true,true);
            return button;
        }
        void ClearUI()
        {
            ReleaseFrost(); shopOpen=false; HideHud();
            foreach(Transform child in ui){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            if(mapTexture)Destroy(mapTexture);
            mapTexture=null;
        }
        // Painel central dos menus: vidro fosco atrás e tamanho ajustado à tela, para o toque caber no dedo.
        RectTransform Panel(float w,float h,[System.Runtime.CompilerServices.CallerMemberName] string key="")
        {
            bool menu=mode==0||key is "DrawPause" or "DrawResult" or "DrawBag" or "ConfirmRecall";
            if(menu)Frost(.50f);
            else Stretched(Fill(ui,0,0,0,0,new Color(.04f,.03f,.07f,.18f)).rectTransform);
            float scale=1;
            if(menu)
            {
                Canvas.ForceUpdateCanvases();
                GetHudSafeInsets(out float left,out float right,out float bottom,out float top);
                float roomW=ui.rect.width-2*Mathf.Max(22,left,right),roomH=ui.rect.height-2*Mathf.Max(12,top,bottom);
                // Com o "Voltar" no canto: ou sobra espaço dos lados, ou em cima.
                float beside=Mathf.Min((roomW-2*170)/w,roomH/h),below=Mathf.Min(roomW/w,(roomH-2*98)/h);
                scale=Mathf.Min(1.45f,Mathf.Max(beside,below));
            }
            // Nos menus o painel é liso: a moldura dourada fica só para o que está selecionado.
            bool plain=key is "DrawSettingsModal" or "DrawHeroIdentityModal" or "ConfirmReset" or "DrawPause" or "DrawResult" or "ChooseBook" or "DrawBag" or "ConfirmRecall";
            var panel=plain?Fill(ui,-w/2*scale,-h/2*scale,w,h,new Color(.085f,.07f,.13f,.94f),.5f,.5f,Card)
                :SlicedPanel(ui,-w/2*scale,-h/2*scale,w,h,new Color(1f,1f,1f,.92f),.5f,.5f);
            panel.rectTransform.localScale=Vector3.one*scale;
            if(!plain)Ornaments(panel.transform,34f);
            if(menu&&screenKey!=key)PocketTween.Enter(panel.rectTransform);
            screenKey=key;
            return panel.rectTransform;
        }

        void DrawHub() => DrawHubScreen();
        static readonly Color DangerLine=new(.86f,.36f,.36f,.95f);
        void ConfirmReset()
        {
            ClearUI();
            var body=Panel(600,320);
            Label("Começar do zero?",body,25,22,550,50,32,parchment,true,true);
            Label("Apaga nível, talentos, livros, forja, equipamentos, ouro, missões e a partida salva. Não dá para desfazer.",body,45,88,510,90,20,golden,false,true);
            Secondary("Apagar tudo",body,45,220,240,62,ResetProgress,20,line:DangerLine);
            Primary("Cancelar",body,315,220,240,62,DrawHub,size:20);
        }

        // Mantém só a preferência de salvar partida; compras de edições especiais ficam em outro arquivo.
        void ResetProgress()
        {
            journal=new Journal{saveRunOff=journal.saveRunOff,heroine=journal.heroine,heroName=journal.heroName};
            journal.UpgradeTree();journal.ApplyTestLevel();
            journal.Write();
            difficulty=0; selectedSchool=0;
            DrawHub();
        }

        void DrawForge()
        {
            ClearUI();
            Frost();
            var root=Stage("forja",out float w,out float h);
            BackButton(root,DrawHub);
            Label("FORJA",root,176,20,400,50,34,parchment,true);
            Purse(root,w-200,14);
            const float top=110,gap=16;
            float rowH=Mathf.Min(200,(h-top-gap*2)/3);
            for(int i=0;i<3;i++)
            {
                int id=i,cost=20+journal.forge[i]*20;
                string gear="Equipamento inicial";
                int carried=journal.equippedBook[i];
                if(carried>=0&&atlas.gear!=null)
                {
                    var names=atlas.gear[carried];
                    gear=(i==0?names.arma:i==1?names.armadura:names.amuleto)[journal.equippedTier[i]];
                }
                var body=CardBox(root,0,top+i*(rowH+gap),w,rowH).transform;
                float mid=rowH*.5f;
                Medal(body,18,mid-44,88,golden,i==0?SwordIcon:i==1?HubIcon("crest"):SparkIcon);
                float infoW=w-124-620;
                Fit(Label(new[]{"Temperar arma","Reforçar proteção","Polir amuleto"}[i],body,124,mid-54,infoW,40,26,parchment,true),16);
                for(int k=0;k<5;k++)Fill(body,126+k*34,mid-6,26,12,k<journal.forge[i]?golden:new Color(.30f,.27f,.38f),0,1,Pill);
                bool full=journal.forge[i]>=5;
                string gain=full?"Nível máximo":ForgeGain(i);
                Fit(Label($"Nível {journal.forge[i]}/5"+(gain.Length>0?$" · <color=#78ED80>{gain}</color>":""),body,124,mid+14,infoW,34,20,SoftInk,true),13);
                // Tocar no nome troca a peça usada; melhorar fica separado, à direita.
                Secondary(gear,body,w-610,mid-Touch*.5f,330,Touch,()=>{journal.CycleGear(id);RefreshHeroWeapons();DrawForge();},20,TurnIcon);
                bool rich=journal.gold>=cost;
                var up=Primary(full?"Completo":$"Melhorar · {cost}",body,w-260,mid-Touch*.5f,242,Touch,()=>{
                    if(journal.gold<cost||journal.forge[id]>=5)return;
                    journal.gold-=cost;journal.forge[id]++;journal.Write();DrawForge();
                },size:22,icon:full?CheckIcon:CoinIcon,on:rich&&!full);
                if(!rich&&!full)up.GetComponentInChildren<Text>().color=Warn;
            }
        }
        // O que o próximo nível dá, calculado pelas próprias fórmulas do herói.
        string ForgeGain(int id)
        {
            var now=SheetStats(false);
            journal.forge[id]++;
            var next=SheetStats(false);
            journal.forge[id]--;
            if(next[0]>now[0]+.01f)return $"+{next[0]-now[0]:0.#} Vida";
            if(next[1]>now[1]+.001f)return $"+{next[1]-now[1]:0.0#} Dano";
            if(next[2]>now[2]+.0001f)return $"+{(next[2]-now[2])*100:0.#}% Crít.";
            return next[3]>now[3]+.0001f?$"+{next[3]-now[3]:0.00}x Magia":"";
        }
        static string SlotName(int row,int id)
        {
            if(id==0)return row==0?"Espada comum":row==1?"Guarda de Escudo":"Investida";
            if(id<=5)return Talents[id-1,row];
            return row==1?(id==6?"Quebra-Escudo":"Leque de Adagas"):(id==6?"Explosão Arcana":"Rajada Letal");
        }
        void CycleSlot(int row)
        {
            var values=new List<int>{0};
            for(int i=0;i<5;i++)if(journal.nodes[i*4+row]>0)values.Add(i+1);
            if(row!=0)
            {
                if(journal.attributes[0]>=(row==1?8:14))values.Add(6);
                if(journal.attributes[2]>=(row==1?8:14))values.Add(7);
            }
            int existing=row==0?journal.weapon:row==1?journal.skill:journal.special;
            int next=values[(values.IndexOf(existing)+1)%values.Count];
            if(row==0)journal.weapon=next;else if(row==1)journal.skill=next;else journal.special=next;
            journal.Write();DrawBuild();
        }

        static readonly Color NightInk=new(.169f,.133f,.20f,.86f), DeepInk=new(.09f,.065f,.12f,.88f);

        // O HUD da partida é um prefab (Assets/UI); aqui só nasce o que depende da cena: avisos, mapa e marcadores.
        void BuildPlayUI()
        {
            ClearUI();
            hud.Show(true); FollowHud();
            lootStatus=null; objectiveClock=0;
            BuildSustainUI();
            BuildHudExtras();
            hint=Label("",ui,-360,171,720,42,21,golden,true,true);hint.rectTransform.anchorMin=hint.rectTransform.anchorMax=new Vector2(.5f,1);
            BuildMinimap();
            BuildAutoBotHudToggle();
            BuildTouchControls();
            BuildBossIntroBanner();
            BuildQuestMarks(); // on top, so a mark is never hidden by the HUD
            DrawPlayStatus();
        }
        static void BindPointer(GameObject target,Action<PointerEventData> down,Action<PointerEventData> up,Action<PointerEventData> drag=null)
        {
            var trigger=target.AddComponent<EventTrigger>();
            void Add(EventTriggerType kind,Action<PointerEventData> cb)
            {
                var entry=new EventTrigger.Entry{eventID=kind};
                entry.callback.AddListener(e=>cb((PointerEventData)e));trigger.triggers.Add(entry);
            }
            Add(EventTriggerType.PointerDown,down);Add(EventTriggerType.PointerUp,up);
            if(drag!=null)Add(EventTriggerType.Drag,drag);else Add(EventTriggerType.PointerExit,up);
        }
        // A rounded bar narrower than its own caps would fold, so it hides instead.
        static void Stretch(RectTransform bar,float width)
        {
            bar.gameObject.SetActive(width>2);
            bar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,Mathf.Max(width,12));
        }
        const int MapSize=340;
        void BuildMinimap()
        {
            mapTexture=new Texture2D(MapSize,MapSize,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            hud.map.SetMap(mapTexture);
            mapVisited=-1;
        }
        Vector2 MapUv(Vector3 p)
        {
            float span=Mathf.Max(mapBounds[1].x-mapBounds[0].x,mapBounds[1].z-mapBounds[0].z)+10;
            return new Vector2((p.x-(mapBounds[0].x+mapBounds[1].x)/2)/span+.5f,(p.z-(mapBounds[0].z+mapBounds[1].z)/2)/span+.5f);
        }
        int mapGateSignature = -1;
        int ComputeMapGateSignature()
        {
            int sig = 17;
            if (book?.areas != null)
                for (int i = 0; i < book.areas.Length; i++)
                    if (GateOpen(i)) sig = sig * 31 + i + 1;
            return sig;
        }
        void RefreshMinimap()
        {
            int gateSig = ComputeMapGateSignature();
            if(mapVisited!=visited.Count || mapGateSignature!=gateSig)
            {
                mapVisited=visited.Count;
                mapGateSignature=gateSig;
                FindMapBoss();
                var pixels=new Color32[MapSize*MapSize];
                float across=Mathf.Max(mapBounds[1].x-mapBounds[0].x,mapBounds[1].z-mapBounds[0].z)+10;
                int half=Mathf.Max(2,Mathf.CeilToInt(2f/across*MapSize));
                Color32 wallInk = Ink("2E1F14");
                Color32 gateInk = Ink("E88C38");
                Color32 obstacleInk = Ink("5A4330");
                foreach(var tile in book.cells)
                {
                    var uv=MapUv(board.Center(tile))*(MapSize-1);
                    bool seen = mapRevealed || revealedAreas.Contains(tile.area) || visited.Contains(tile.area);
                    bool blockedTile = tile.c == "o" || terrainObstacles.ContainsKey(tile.Key);
                    Color32 tint;
                    if (blockedTile) tint = obstacleInk;
                    else if (!seen && tile.area >= 0) tint = Ink("A58B62");
                    else if (tile.bridge) tint = Ink("8A5E34");
                    else if (tile.c == "m") tint = Ink("4E7366");
                    else if (tile.c == "i") tint = Ink("7CB3CE");
                    else if (tile.c == "q") tint = Ink("BC8E55");
                    else if (tile.c is "a" or "b") tint = Ink("A84528");
                    else tint = tile.area < 0 ? Ink("B99C6E") : Ink("EAD9AE");

                    int u=Mathf.RoundToInt(uv.x),v=Mathf.RoundToInt(uv.y);
                    int x0=Mathf.Max(0,u-half), x1=Mathf.Min(MapSize-1,u+half);
                    int y0=Mathf.Max(0,v-half), y1=Mathf.Min(MapSize-1,v+half);
                    for(int y=y0;y<=y1;y++)
                    for(int x=x0;x<=x1;x++) pixels[y*MapSize+x]=tint;
                }
                // Bordas exatas de tudo que não é caminhável (paredes, barricadas e portões trancados)
                int edgeThick = Mathf.Max(1, half / 3);
                foreach(var tile in book.cells)
                {
                    var uv=MapUv(board.Center(tile))*(MapSize-1);
                    int u=Mathf.RoundToInt(uv.x),v=Mathf.RoundToInt(uv.y);
                    int x0=Mathf.Max(0,u-half), x1=Mathf.Min(MapSize-1,u+half);
                    int y0=Mathf.Max(0,v-half), y1=Mathf.Min(MapSize-1,v+half);
                    foreach(var d in Board.Directions)
                    {
                        if (board.Connected(tile.Key, tile.Key + d, GateOpen)) continue;
                        bool isLockedGate = board.Connected(tile.Key, tile.Key + d, null);
                        Color32 edgeCol = isLockedGate ? gateInk : wallInk;
                        if (d.x < 0)
                            for (int y=y0;y<=y1;y++) for (int x=x0;x<=Mathf.Min(x1,x0+edgeThick-1);x++) pixels[y*MapSize+x]=edgeCol;
                        else if (d.x > 0)
                            for (int y=y0;y<=y1;y++) for (int x=Mathf.Max(x0,x1-edgeThick+1);x<=x1;x++) pixels[y*MapSize+x]=edgeCol;
                        else if (d.y < 0)
                            for (int y=y0;y<=Mathf.Min(y1,y0+edgeThick-1);y++) for (int x=x0;x<=x1;x++) pixels[y*MapSize+x]=edgeCol;
                        else if (d.y > 0)
                            for (int y=Mathf.Max(y0,y1-edgeThick+1);y<=y1;y++) for (int x=x0;x<=x1;x++) pixels[y*MapSize+x]=edgeCol;
                    }
                }
                mapTexture.SetPixels32(pixels);mapTexture.Apply();
            }
            DrawMapPins();
        }
        void DrawBlessings(int[] choices) => DrawBlessingsV20(choices);
        void DrawResult()
        {
            ClearUI();var body=Panel(730,309);
            Label(won?"Livro selado":$"{HeroDisplayName} caiu",body,30,24,670,70,38,parchment,true,true);
            Label($"{book.title}  ·  {Mathf.CeilToInt(time)} s",body,30,108,670,45,22,golden,false,true);
            Primary("Voltar à Biblioteca",body,180,195,370,68,OpenHub,size:22);
        }
        void DrawPause()
        {
#if !POCKET_RELEASE
            var body=Panel(460,510);Label("Pausa",body,25,20,410,55,32,parchment,true,true);
#else
            var body=Panel(460,438);Label("Pausa",body,25,20,410,55,32,parchment,true,true);
#endif
            Primary("Voltar ao livro",body,70,84,320,62,()=>{mode=1;BuildPlayUI();},size:22);
            Secondary("Biblioteca",body,70,156,320,62,()=>{SaveRun();OpenHub();},20);
            Secondary(RunSaveLabel,body,70,228,320,62,()=>{ToggleRunSave();DrawPause();},18);
            Secondary(BossCamLabel,body,70,300,320,62,()=>{ToggleBossCam();DrawPause();},18);
#if !POCKET_RELEASE
            DrawPauseAdminBot(body,372);
            if(!Application.isMobilePlatform)
                Label("Teclado: WASD mover · J atacar · K habilidade\nEspaço esquiva · I especial · E interagir · F9 bot",body,20,446,420,52,15,parchment,false,true);
#else
            if(!Application.isMobilePlatform)
                Label("Teclado: WASD mover · J atacar · K habilidade\nEspaço esquiva · I especial · E interagir",body,20,374,420,52,15,parchment,false,true);
#endif
        }
    }
}
