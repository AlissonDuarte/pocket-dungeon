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
        readonly Dictionary<string,Sprite> uiSprites = new();
        readonly Color parchment=new(.96f,.89f,.75f);
        readonly Color golden=new(.94f,.75f,.42f);
        readonly Color plate=new(1f,1f,1f,.90f);
        readonly Color buttonInk=new(1f,1f,1f,.95f);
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
            var button=image.gameObject.AddComponent<Button>();button.targetGraphic=image;
            if(use!=null)button.onClick.AddListener(()=>use());
            Label(title,image.transform,10,2,w-20,h-4,size,parchment,true,true);
            return button;
        }
        Button CircleSlot(string iconKey, string keyLabel, Transform parent, float x, float y, float diameter, Action use, out Text badge)
        {
            var ring = UiSprite("ui_slot_circle");
            var bg = Fill(parent, x, y, diameter, diameter, ring ? Color.white : new Color(.20f, .16f, .24f, .95f), 0, 1, ring);
            bg.raycastTarget = true;
            var btn = bg.gameObject.AddComponent<Button>();
            btn.targetGraphic = bg;
            if (use != null) btn.onClick.AddListener(() => use());

            var iconSp = UiSprite(iconKey);
            if (iconSp)
            {
                float pad = diameter * 0.24f;
                var ic = Fill(bg.transform, pad, pad, diameter - pad * 2f, diameter - pad * 2f, Color.white, 0, 1, iconSp);
                ic.preserveAspect = true;
            }

            // Badge ui_keycap_badge encaixado fora da borda inferior do anel (sem texto sobreposto ao círculo!)
            var capSp = UiSprite("ui_keycap_badge", 10f);
            float capW = keyLabel.Length > 2 ? 46f : 38f, capH = 23f;
            var cap = Fill(bg.transform, (diameter - capW) * 0.5f, diameter - 5f, capW, capH, Color.white, 0, 1, capSp);
            badge = Label(keyLabel, cap.transform, 2f, 1f, capW - 4f, capH - 2f, 14, parchment, true, true);
            return btn;
        }
        void ClearUI()
        {
            foreach(Transform child in ui){child.gameObject.SetActive(false);Destroy(child.gameObject);}
            if(mapTexture)Destroy(mapTexture);
            mapTexture=null;
        }
        RectTransform Panel(float w,float h)
        {
            var shade=Fill(ui,0,0,0,0,new Color(.04f,.03f,.07f,.18f)).rectTransform;
            shade.anchorMin=Vector2.zero;shade.anchorMax=Vector2.one;shade.offsetMin=shade.offsetMax=Vector2.zero;
            return SlicedPanel(ui,-w/2,-h/2,w,h,new Color(1f,1f,1f,.88f),.5f,.5f).rectTransform;
        }

        void DrawHub()
        {
            ClearUI();
            var body=Panel(1080,696);
            Label("A Biblioteca de Bolso",body,38,22,780,58,41,parchment,true);
            Label($"Ouro  {journal.gold}     Tinta  {journal.ink}     Nível  {journal.level}",body,40,84,720,34,21,golden);
            Label("Estante",body,40,132,680,34,26,parchment,true);
            var btnSp = UiSprite("ui_button_9slice", 26f);
            for(int i=0;i<8;i++)
            {
                int id=i;
                float x=40+(i%2)*508,y=176+(i/2)*96;
                bool ready=previewUnlocked||i<journal.unlocked;
                Color cardTint = ready ? Color.white : new Color(.62f, .58f, .68f, .86f);
                var card=Fill(body,x,y,492,82,btnSp ? cardTint : (ready?new Color(.20f,.16f,.24f,.95f):new Color(.12f,.11f,.14f,.94f)),0,1,btnSp);
                Fill(card.transform,12,14,6,54,Ink(atlas.themes[i].flame));
                Label(atlas.books[i].title,card.transform,28,10,446,30,23,ready?parchment:new Color(.72f,.68f,.77f),true);
                string meta=ready?(journal.best[i]>0?$"Melhor tempo  {System.TimeSpan.FromSeconds(journal.best[i]):mm\\:ss}":"Livro disponível"):"Sele o livro anterior";
                Label(meta,card.transform,28,43,446,26,16,ready?golden:new Color(.64f,.60f,.70f));
                if(ready){card.raycastTarget=true;var button=card.gameObject.AddComponent<Button>();button.targetGraphic=card;button.onClick.AddListener(()=>OpenBook(id));}
            }
            UI("Dificuldade · "+new[]{"Normal","Difícil","Pesadelo"}[difficulty],body,40,592,248,62,()=>{difficulty=(difficulty+1)%3;DrawHub();},size:18);
            UI("Build",body,300,592,166,62,DrawBuild);
            UI("Forja",body,478,592,166,62,DrawForge);
            UI("Edições especiais",body,656,592,216,62,DrawExtras,size:18);
            UI("Sair",body,884,592,156,62,()=>Application.Quit());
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
            ClearUI(); var body=Panel(1160,726);
            Label("Build do Viajante",body,36,20,760,56,38,parchment,true);
            Label($"{journal.attributesFree} PA    {journal.talentsFree} PT    {journal.ink} Tinta",body,38,82,820,34,22,golden);
            Label("Atributos físicos",body,38,132,390,38,25,parchment,true);
            for(int i=0;i<5;i++)
            {
                int id=i;float y=182+i*64;
                Label($"{Attributes[i]}  {journal.attributes[i]}/10",body,38,y,270,48,22,parchment,true);
                var add=UI("+",body,324,y,68,48,()=>{
                    if(journal.attributesFree<=0||journal.attributes[id]>=10)return;
                    journal.attributesFree--;journal.attributes[id]++;journal.Write();DrawBuild();
                },size:26);
                add.interactable=journal.attributesFree>0&&journal.attributes[i]<10;
            }
            Label($"Vida {journal.MaxHealth:0}    Dano {journal.Damage:0.0}    Crítico {journal.Crit:P0}",body,38,516,520,42,18,golden);
            Label("Escolas de magia",body,432,130,688,38,25,parchment,true);
            for(int i=0;i<5;i++)
            {
                int id=i;
                Color? tabCol = selectedSchool==i ? new Color(1.22f, 1.05f, 1.18f, 1f) : new Color(.78f, .74f, .84f, .92f);
                UI(Schools[i],body,432+i*139,178,132,44,()=>{selectedSchool=id;DrawBuild();},tabCol,17);
            }
            for(int row=0;row<4;row++)
            {
                int slot=row;
                int level=journal.nodes[selectedSchool*4+row];
                float y=240+row*54;
                Label($"{Talents[selectedSchool,row]}   {level}/{(row==0?2:1)}",body,434,y,500,44,21,parchment);
                UI(row==3?"2 PT":"1 PT",body,1002,y,118,42,()=>{journal.BuyNode(selectedSchool,slot);DrawBuild();},size:16)
                    .interactable=journal.talentsFree>=(row==3?2:1)&&level<(row==0?2:1)&&journal.School(selectedSchool)>=(row==3?3:row==0?0:1);
            }
            if(journal.purchased<Journal.Prices.Length)
            {
                int cost=Journal.Prices[journal.purchased];
                UI($"Comprar PT · {cost} Tinta",body,432,462,688,42,()=>{
                    if(journal.ink<cost)return;
                    journal.ink-=cost;journal.purchased++;journal.talentsFree++;journal.Write();DrawBuild();
                },size:17).interactable=journal.ink>=cost;
            }
            UI("Arma · "+SlotName(0,journal.weapon),body,38,582,350,48,()=>CycleSlot(0),size:15);
            UI("Skill · "+SlotName(1,journal.skill),body,404,582,350,48,()=>CycleSlot(1),size:15);
            UI("Especial · "+SlotName(3,journal.special),body,770,582,350,48,()=>CycleSlot(3),size:15);
            UI("Voltar",body,38,652,168,44,DrawHub,size:18);
            UI("Lavar página",body,220,652,226,44,()=>{journal.Respec();DrawBuild();},size:17);
            UI("Selo ativo · "+Seals[journal.synergy],body,460,652,410,44,CycleSeal,size:17);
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
            var barFrame = UiSprite("ui_bar_frame_9slice", 16f);
            var barFill = UiSprite("ui_bar_fill", 6f);

            var left=SlicedPanel(ui,22,20,412,144,plate).rectTransform;
            status=Label(book.title,left,20,10,372,34,22,parchment,true);
            Fill(left,20,50,372,22,Color.white,0,1,barFrame);
            life=Fill(left,24,54,364,14,new Color(.82f,.28f,.26f),0,1,barFill).rectTransform;
            Fill(left,20,80,372,16,Color.white,0,1,barFrame);
            chargeBar=Fill(left,24,83,0,10,golden,0,1,barFill).rectTransform;

            lootStatus=Label("",left,24,100,366,28,18,golden,true);

            var top=SlicedPanel(ui,-250,18,500,86,plate,.5f).rectTransform;
            waveText=Label("",top,12,6,476,38,22,parchment,true,true);
            Fill(top,22,50,456,18,Color.white,0,1,barFrame);
            bossBar=Fill(top,26,53,0,12,new Color(.78f,.32f,.48f),0,1,barFill).rectTransform;

            hint=Label("",ui,-360,112,720,42,21,golden,true,true);hint.rectTransform.anchorMin=hint.rectTransform.anchorMax=new Vector2(.5f,1);
            BuildMinimap();
            BuildMissionHelper();

            var stickRing = UiSprite("ui_slot_circle");
            var stick=Fill(ui,28,-182,150,150,new Color(1f,1f,1f,.62f),0,0,stickRing);
            stick.raycastTarget=true;
            BindPointer(stick.gameObject, e=>Stick(e,stick.rectTransform),e=>touchMove=Vector2.zero,e=>Stick(e,stick.rectTransform));

            var actions=R("Comandos",ui,-402,-246,378,224,1,0);
            var attack=CircleSlot("icon_ataque", "J", actions, 252, 92, 106, null, out _);
            BindPointer(attack.gameObject,e=>touchAttack=true,e=>touchAttack=false);
            CircleSlot("icon_skill", "K", actions, 142, 110, 90, () => touchSkill = true, out actionSkill);
            CircleSlot("icon_esquiva", "SPC", actions, 250, -4, 84, () => touchDodge = true, out actionDodge);
            CircleSlot("icon_especial", "I", actions, 146, 4, 84, () => touchSpecial = true, out _);
            CircleSlot("icon_interagir", "E", actions, 34, 114, 84, () => touchUse = true, out interact);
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
            lootStatus.text=$"Moedas  {journal.gold}      Cristais  {journal.earnedCrystals}";
            status.text=$"{book.title}   {Mathf.CeilToInt(Mathf.Max(0,health))}/{Mathf.CeilToInt(MaxNow)}";
            life.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,364*Mathf.Clamp01(health/MaxNow));
            chargeBar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,364*Mathf.Clamp01(special/100));
            var boss=foes.Find(e=>e.boss&&e.hp>0);
            bossBar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,boss==null?0:448*boss.hp/boss.max);
            waveText.text=boss!=null?boss.data.title:book.areas[currentArea].name+(fighting>=0&&wave>0?$"  ·  Onda {wave}":"");
            hint.text=statusClock>0?notice:missionPrompt!=""?"Interagir: "+missionPrompt:"";
            DrawMissionHelper();
            interact.text = "E";
            actionSkill.text = cooldown > 0 ? $"{cooldown:0.0}" : "K";
            actionDodge.text = dodgeDelay > 0 ? $"{dodgeDelay:0.0}" : "SPC";
            RefreshMinimap();
        }
        void BuildMinimap()
        {
            minimap=SlicedPanel(ui,-216,20,194,194,plate,1).rectTransform;
            mapImage=R("Minimapa",minimap,12,12,170,170).gameObject.AddComponent<RawImage>();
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
                    Color32 tint=tile.area<0?Ink("614D63"):(mapRevealed||revealedAreas.Contains(tile.area)||visited.Contains(tile.area))?Ink("C9B396"):Ink("443647");
                    int u=Mathf.RoundToInt(uv.x),v=95-Mathf.RoundToInt(uv.y);
                    for(int y=Mathf.Max(0,v-1);y<=Mathf.Min(95,v+1);y++)
                    for(int x=Mathf.Max(0,u-1);x<=Mathf.Min(95,u+1);x++)pixels[y*96+x]=tint;
                }
                mapTexture.SetPixels32(pixels);mapTexture.Apply();
            }
            Vector2 point=MapUv(hero.position);
            mapHero.rectTransform.anchoredPosition=new Vector2(12+point.x*170-3,-(12+point.y*170-3));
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
