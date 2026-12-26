using System;
using System.Collections.Generic;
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
        Text status, waveText, hint, interact, actionSkill, actionDodge;
        RectTransform life, chargeBar, bossBar, minimap;
        Image mapHero;
        RawImage mapImage;
        Texture2D mapTexture;
        int mapVisited=-1;
        readonly Color parchment=new(.95f,.87f,.72f);
        readonly Color golden=new(.93f,.73f,.41f);
        readonly Color plate=new(.10f,.085f,.13f,.96f);
        readonly Color buttonInk=new(.205f,.164f,.24f,.96f);
        static readonly string[] Attributes={"Força","Agilidade","Velocidade","Vigor","Foco"};
        static readonly string[] Schools={"Elemental","Arcana","Natural","Luz","Sombra"};
        static readonly string[,] Talents={
            {"Gume Elemental","Orbe Bifásico","Rastro Volátil","Cataclismo"},
            {"Pena Arcana","Seta Perfurante","Eco Rúnico","Fenda Gravitacional"},
            {"Lâmina de Espinhos","Prisão de Raízes","Casca Viva","Fúria do Bosque"},
            {"Lâmina Consagrada","Martelo da Aurora","Égide Solar","Avatar Radiante"},
            {"Gume Traiçoeiro","Passo Sombrio","Manto & Sede","Chuva de Lâminas"}
        };
        int selectedSchool;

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
        Image Fill(Transform parent,float x,float y,float w,float h,Color c,float ax=0,float ay=1)
        {
            var image=R("Painel",parent,x,y,w,h,ax,ay).gameObject.AddComponent<Image>();
            image.color=c;image.raycastTarget=false;return image;
        }
        Text Label(string title,Transform parent,float x,float y,float w,float h,int size,Color color,bool bold=false,bool centered=false)
        {
            var text=R(title,parent,x,y,w,h).gameObject.AddComponent<Text>();
            text.font=font;text.fontSize=size;text.text=title;text.color=color;
            text.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
            text.alignment=centered?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            text.raycastTarget=false;return text;
        }
        Button UI(string title,Transform parent,float x,float y,float w,float h,Action use,Color? color=null,int size=20)
        {
            var image=Fill(parent,x,y,w,h,color??buttonInk);
            image.raycastTarget=true;
            var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;
            if(use!=null)button.onClick.AddListener(()=>use());
            Label(title,image.transform,8,2,w-16,h-4,size,parchment,true,true);
            return button;
        }
        void ClearUI()
        {
            foreach(Transform child in ui){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            if(mapTexture)Destroy(mapTexture);
            mapTexture=null;
        }
        RectTransform Panel(float w,float h)
        {
            var shade=Fill(ui,0,0,0,0,new Color(.04f,.03f,.07f,.56f)).rectTransform;
            shade.anchorMin=Vector2.zero;shade.anchorMax=Vector2.one;shade.offsetMin=shade.offsetMax=Vector2.zero;
            return Fill(ui,-w/2,-h/2,w,h,plate,.5f,.5f).rectTransform;
        }

        void DrawHub()
        {
            ClearUI();
            var body=Panel(1170,730);
            Label("A Biblioteca de Bolso",body,34,22,810,64,43,parchment,true);
            Label($"Ouro  {journal.gold}     Tinta  {journal.ink}     Nível  {journal.level}",body,36,89,720,36,22,golden);
            Label("Estante",body,36,146,700,36,28,parchment,true);
            for(int i=0;i<8;i++)
            {
                int id=i;
                float x=36+(i%2)*552,y=194+(i/2)*100;
                bool ready=previewUnlocked||i<journal.unlocked;
                var card=Fill(body,x,y,534,84,ready?buttonInk:new Color(.12f,.11f,.14f,.94f));
                Fill(card.transform,0,0,6,84,Ink(atlas.themes[i].flame));
                Label(atlas.books[i].title,card.transform,20,8,494,32,24,ready?parchment:new Color(.55f,.5f,.59f),true);
                string meta=ready?(journal.best[i]>0?$"Melhor tempo  {System.TimeSpan.FromSeconds(journal.best[i]):mm\\:ss}":"Livro disponível"):"Sele o livro anterior";
                Label(meta,card.transform,20,43,494,28,17,ready?golden:new Color(.55f,.5f,.59f));
                if(ready){card.raycastTarget=true;var button=card.gameObject.AddComponent<Button>();button.targetGraphic=card;button.onClick.AddListener(()=>OpenBook(id));}
            }
            UI("Dificuldade · "+new[]{"Normal","Difícil","Pesadelo"}[difficulty],body,36,618,258,65,()=>{difficulty=(difficulty+1)%3;DrawHub();});
            UI("Build",body,307,618,180,65,DrawBuild);
            UI("Forja",body,500,618,180,65,DrawForge);
            UI("Edições especiais",body,693,618,231,65,DrawExtras);
            UI("Sair",body,938,618,194,65,()=>Application.Quit());
        }
        void DrawForge()
        {
            ClearUI();var body=Panel(900,496);
            Label("Forja",body,32,20,600,54,36,parchment,true);
            Label($"{journal.gold} ouro",body,32,78,600,35,22,golden);
            for(int i=0;i<3;i++)
            {
                int id=i,cost=20+journal.forge[i]*20;
                string label=new[]{"Temperar arma","Reforçar proteção","Polir amuleto"}[i];
                string gear="Equipamento inicial";
                int carried=journal.equippedBook[i];
                if(carried>=0&&atlas.gear!=null)
                {
                    var names=atlas.gear[carried];
                    gear=(i==0?names.arma:i==1?names.armadura:names.amuleto)[journal.equippedTier[i]];
                }
                Label($"{label} · nível {journal.forge[i]}/5",body,34,132+i*74,580,32,22,parchment,true);
                UI(gear,body,34,166+i*74,520,28,()=>{journal.CycleGear(id);DrawForge();},size:15);
                var b=UI($"{cost} ouro",body,650,138+i*74,207,52,()=>{
                    if(journal.gold<cost||journal.forge[id]>=5)return;
                    journal.gold-=cost;journal.forge[id]++;journal.Write();DrawForge();
                });
                b.interactable=journal.gold>=cost&&journal.forge[id]<5;
            }
            UI("Voltar",body,34,410,190,54,DrawHub);
        }
        public void DrawBuild()
        {
            ClearUI(); var body=Panel(1260,760);
            Label("Build do Viajante",body,32,20,800,60,40,parchment,true);
            Label($"{journal.attributesFree} PA    {journal.talentsFree} PT    {journal.ink} Tinta",body,34,90,840,35,23,golden);
            Label("Atributos físicos",body,34,142,440,42,27,parchment,true);
            for(int i=0;i<5;i++)
            {
                int id=i;float y=195+i*68;
                Label($"{Attributes[i]}  {journal.attributes[i]}/10",body,34,y,300,51,23,parchment,true);
                var add=UI("+",body,350,y,72,51,()=>{
                    if(journal.attributesFree<=0||journal.attributes[id]>=10)return;
                    journal.attributesFree--;journal.attributes[id]++;journal.Write();DrawBuild();
                },size:29);
                add.interactable=journal.attributesFree>0&&journal.attributes[i]<10;
            }
            Label($"Vida {journal.MaxHealth:0}    Dano {journal.Damage:0.0}    Crítico {journal.Crit:P0}",body,34,546,550,50,19,golden);
            Label("Escolas de magia",body,464,137,750,43,27,parchment,true);
            for(int i=0;i<5;i++)
            {
                int id=i;
                UI(Schools[i],body,464+i*153,188,144,45,()=>{selectedSchool=id;DrawBuild();},selectedSchool==i?new Color(.36f,.26f,.34f):null,18);
            }
            for(int row=0;row<4;row++)
            {
                int slot=row;
                int level=journal.nodes[selectedSchool*4+row];
                float y=252+row*56;
                Label($"{Talents[selectedSchool,row]}   {level}/{(row==0?2:1)}",body,465,y,518,48,22,parchment);
                UI(row==3?"2 PT":"1 PT",body,1091,y,122,43,()=>{journal.BuyNode(selectedSchool,slot);DrawBuild();},size:17)
                    .interactable=journal.talentsFree>=(row==3?2:1)&&level<(row==0?2:1)&&journal.School(selectedSchool)>=(row==3?3:row==0?0:1);
            }
            if(journal.purchased<Journal.Prices.Length)
            {
                int cost=Journal.Prices[journal.purchased];
                UI($"Comprar PT · {cost} Tinta",body,464,480,750,42,()=>{
                    if(journal.ink<cost)return;
                    journal.ink-=cost;journal.purchased++;journal.talentsFree++;journal.Write();DrawBuild();
                },size:18).interactable=journal.ink>=cost;
            }
            UI("Arma · "+SlotName(0,journal.weapon),body,34,612,382,50,()=>CycleSlot(0),size:16);
            UI("Skill · "+SlotName(1,journal.skill),body,434,612,382,50,()=>CycleSlot(1),size:16);
            UI("Especial · "+SlotName(3,journal.special),body,834,612,382,50,()=>CycleSlot(3),size:16);
            UI("Voltar",body,34,689,174,42,DrawHub);
            UI("Lavar página",body,223,689,240,42,()=>{journal.Respec();DrawBuild();},size:18);
            UI("Selo ativo · "+Seals[journal.synergy],body,480,689,420,42,CycleSeal,size:18);
        }
        static string SlotName(int row,int id)
        {
            if(id==0)return row==0?"Espada comum":row==1?"Guarda de Escudo":"Investida";
            if(id<=5)return Talents[id-1,row];
            return row==1?(id==6?"Quebra-Escudo":"Leque de Adagas"):(id==6?"Terremoto":"Rajada Letal");
        }
        void CycleSlot(int row)
        {
            var values=new List<int>{0};
            for(int i=0;i<5;i++)if(journal.nodes[i*4+row]>0)values.Add(i+1);
            if(row!=0)
            {
                if(journal.attributes[0]>=(row==1?4:7))values.Add(6);
                if(journal.attributes[1]>=(row==1?4:7))values.Add(7);
            }
            int existing=row==0?journal.weapon:row==1?journal.skill:journal.special;
            int next=values[(values.IndexOf(existing)+1)%values.Count];
            if(row==0)journal.weapon=next;else if(row==1)journal.skill=next;else journal.special=next;
            journal.Write();DrawBuild();
        }

        void BuildPlayUI()
        {
            ClearUI();
            var left=Fill(ui,25,24,405,113,plate).rectTransform;
            status=Label(book.title,left,17,7,375,36,23,parchment,true);
            Fill(left,17,52,372,17,new Color(.23f,.12f,.15f));
            life=Fill(left,17,52,372,17,new Color(.77f,.27f,.25f)).rectTransform;
            Fill(left,17,79,372,11,new Color(.23f,.18f,.15f));
            chargeBar=Fill(left,17,79,0,11,golden).rectTransform;
            var top=Fill(ui,-245,22,490,82,plate,.5f).rectTransform;
            waveText=Label("",top,8,3,474,40,23,parchment,true,true);
            Fill(top,20,50,450,12,new Color(.25f,.15f,.20f));
            bossBar=Fill(top,20,50,0,12,new Color(.74f,.31f,.46f)).rectTransform;
            hint=Label("",ui,-360,112,720,42,21,golden,true,true);hint.rectTransform.anchorMin=hint.rectTransform.anchorMax=new Vector2(.5f,1);
            BuildMinimap();
            var stick=Fill(ui,30,-186,145,145,new Color(.17f,.14f,.20f,.68f),0,0);
            stick.raycastTarget=true;
            BindPointer(stick.gameObject, e=>Stick(e,stick.rectTransform),e=>touchMove=Vector2.zero,e=>Stick(e,stick.rectTransform));
            var actions=R("Comandos",ui,-446,-194,420,160,1,0);
            var attack=UI("Ataque  J",actions,288,63,124,90,null,size:16);
            BindPointer(attack.gameObject,e=>touchAttack=true,e=>touchAttack=false);
            var skill=UI("Skill  K",actions,157,63,117,90,()=>touchSkill=true,size:16);
            actionSkill=skill.GetComponentInChildren<Text>();
            var dodge=UI("Esquiva  ␣",actions,226,5,117,49,()=>touchDodge=true,size:15);
            actionDodge=dodge.GetComponentInChildren<Text>();
            UI("Especial  I",actions,91,5,123,49,()=>touchSpecial=true,size:15);
            var use=UI("Interagir  E",actions,5,63,137,57,()=>touchUse=true,size:15);
            interact=use.GetComponentInChildren<Text>();
            DrawPlayStatus();
        }
        void Stick(PointerEventData e,RectTransform stick)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(stick,e.position,e.pressEventCamera,out var p);
            touchMove=Vector2.ClampMagnitude((p-stick.rect.center)/55,1);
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
        void DrawPlayStatus()
        {
            if(mode!=1||!status)return;
            status.text=$"{book.title}   {Mathf.CeilToInt(Mathf.Max(0,health))}/{Mathf.CeilToInt(MaxNow)}";
            life.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,372*Mathf.Clamp01(health/MaxNow));
            chargeBar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,372*Mathf.Clamp01(special/100));
            var boss=foes.Find(e=>e.boss&&e.hp>0);
            bossBar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,boss==null?0:450*boss.hp/boss.max);
            waveText.text=boss!=null?boss.data.title:book.areas[currentArea].name+(fighting>=0&&wave>0?$"  ·  Onda {wave}":"");
            hint.text=statusClock>0?notice:"";
            interact.text=NextInteractable() is Interactive next?$"{next.kind}  E":"Interagir  E";
            actionSkill.text=cooldown>0?$"Skill  {cooldown:0.0}":"Skill  K";
            actionDodge.text=dodgeDelay>0?$"Esquiva  {dodgeDelay:0.0}":"Esquiva  ␣";
            RefreshMinimap();
        }
        void BuildMinimap()
        {
            minimap=Fill(ui,-220,26,190,190,plate,1).rectTransform;
            mapImage=R("Minimapa",minimap,8,8,174,174).gameObject.AddComponent<RawImage>();
            mapImage.raycastTarget=false;
            mapTexture=new Texture2D(96,96,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
            mapImage.texture=mapTexture;
            mapHero=Fill(minimap,0,0,7,7,golden);
            mapVisited=-1;
        }
        Vector2 MapUv(Vector3 p)
        {
            float span=Mathf.Max(mapBounds[1].x-mapBounds[0].x,mapBounds[1].z-mapBounds[0].z)+10;
            return new Vector2((p.x-(mapBounds[0].x+mapBounds[1].x)/2)/span+.5f,(p.z-(mapBounds[0].z+mapBounds[1].z)/2)/span+.5f);
        }
        void RefreshMinimap()
        {
            if(mapVisited!=visited.Count)
            {
                mapVisited=visited.Count;
                var pixels=new Color32[96*96];
                foreach(var tile in book.cells)
                {
                    var uv=MapUv(board.Center(tile))*95;
                    Color32 tint=tile.area<0?Ink("614D63"):visited.Contains(tile.area)?Ink("B9A58D"):Ink("443647");
                    int u=Mathf.RoundToInt(uv.x),v=95-Mathf.RoundToInt(uv.y);
                    for(int y=Mathf.Max(0,v-1);y<=Mathf.Min(95,v+1);y++)
                    for(int x=Mathf.Max(0,u-1);x<=Mathf.Min(95,u+1);x++)pixels[y*96+x]=tint;
                }
                mapTexture.SetPixels32(pixels);mapTexture.Apply();
            }
            Vector2 point=MapUv(hero.position);
            mapHero.rectTransform.anchoredPosition=new Vector2(8+point.x*174-3,-(8+point.y*174-3));
        }
        void DrawBlessings(int[] choices)
        {
            var body=Panel(1010,272);Label("Escolha uma bênção",body,25,17,960,56,32,parchment,true,true);
            for(int i=0;i<choices.Length;i++){int id=choices[i];UI(Boons[id],body,27+i*326,111,305,100,()=>Bless(id));}
        }
        void DrawResult()
        {
            ClearUI();var body=Panel(730,309);
            Label(won?"Livro selado":"O Viajante caiu",body,30,24,670,70,38,parchment,true,true);
            Label($"{book.title}  ·  {Mathf.CeilToInt(time)} s",body,30,108,670,45,22,golden,false,true);
            UI("Voltar à Biblioteca",body,180,195,370,65,OpenHub);
        }
        void DrawPause()
        {
            var body=Panel(460,254);Label("Pausa",body,25,20,410,55,32,parchment,true,true);
            UI("Voltar ao livro",body,90,91,280,56,()=>{mode=1;BuildPlayUI();});
            UI("Biblioteca",body,90,160,280,56,OpenHub);
        }
    }
}
