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
        Text waveText, hint;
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
        static readonly string[] Attributes={"Força","Destreza","Velocidade","Vigor","Inteligência"};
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
            if(use!=null)button.onClick.AddListener(()=>{Sfx("ui_button",.55f,.98f,1.03f);use();});
            Label(title,image.transform,10,2,w-20,h-4,size,parchment,true,true);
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
            DrawContinue(body);
            UI("Zerar progresso",body,560,82,200,40,ConfirmReset,size:16);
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
                if(ready){card.raycastTarget=true;var button=card.gameObject.AddComponent<Button>();button.targetGraphic=card;button.onClick.AddListener(()=>{Sfx("ui_page");ChooseBook(id);});}
            }
            UI("Dificuldade · "+new[]{"Normal","Difícil","Pesadelo"}[difficulty],body,40,592,200,62,()=>{difficulty=(difficulty+1)%3;DrawHub();},size:16);
            UI("Arsenal",body,250,592,125,62,DrawArsenal,size:18);
            UI("Magias (4)",body,385,592,140,62,()=>DrawSpellLoadout("Escolha as 4 magias do arco de combate.","Salvar e voltar",DrawHub,DrawHub),new Color(1f,.90f,.62f,1f),18);
            UI("Build",body,535,592,105,62,DrawBuild,size:18);
            UI("Forja",body,650,592,105,62,DrawForge,size:18);
            UI("Extras",body,765,592,155,62,DrawExtras,size:17);
            UI("Sair",body,930,592,110,62,()=>Application.Quit(),size:18);
        }
        void ConfirmReset()
        {
            ClearUI();
            var body=Panel(600,320);
            Label("Começar do zero?",body,25,22,550,50,32,parchment,true,true);
            Label("Apaga nível, talentos, livros, forja, equipamentos, ouro, missões e a partida salva. Não dá para desfazer.",body,45,88,510,90,20,golden,false,true);
            UI("Apagar tudo",body,45,214,240,58,ResetProgress,new Color(1f,.55f,.5f,1f));
            UI("Cancelar",body,315,214,240,58,DrawHub);
        }

        // Mantém só a preferência de salvar partida; compras de edições especiais ficam em outro arquivo.
        void ResetProgress()
        {
            journal=new Journal{saveRunOff=journal.saveRunOff};
            journal.Write();
            difficulty=0; selectedSchool=0;
            DrawHub();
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
                UI(gear,body,34,166+i*74,520,28,()=>{journal.CycleGear(id);RefreshHeroWeapons();DrawForge();},size:15);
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
            Label("Atributos do herói",body,38,132,390,38,25,parchment,true);
            for(int i=0;i<5;i++)
            {
                int id=i;float y=182+i*56;
                int bonus=EquipAttr(i, hub:true);
                string statText=bonus>0?$"{Attributes[i]}  {journal.attributes[i]}/10  (+{bonus})":$"{Attributes[i]}  {journal.attributes[i]}/10";
                Label(statText,body,38,y,280,44,20,bonus>0?golden:parchment,true);
                var add=UI("+",body,324,y,68,44,()=>{
                    if(journal.attributesFree<=0||journal.attributes[id]>=10)return;
                    journal.attributesFree--;journal.attributes[id]++;journal.Write();DrawBuild();
                },size:24);
                add.interactable=journal.attributesFree>0&&journal.attributes[i]<10;
            }
            Label($"Vida {EffMaxHealth(true):0}   Dano {EffDamage(true):0.0}   Crít {EffCrit(true):P0}   Magia {EffMagic(true):0.00}x",body,38,468,390,34,16,golden);
            // 4 espaços de magia ativos: resumo e atalho direto para a tela de escolha.
            EnsureSpellLoadout(journal);
            string slotSummary = string.Join(" · ", journal.spellSlots.Select(s => FindSpellEntry(s)?.shortName ?? "?"));
            UI("Escolher 4 Magias", body, 38, 506, 354, 42,
                () => DrawSpellLoadout("Monte os 4 espaços de magia para a próxima dungeon.", "Confirmar", DrawBuild, DrawBuild),
                new Color(1f, .90f, .62f, 1f), 17);
            Label("Arco atual: " + slotSummary, body, 38, 548, 380, 32, 13, new Color(.84f, .80f, .92f));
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
                Label($"{Talents[selectedSchool,row]}   {level}/{(row==0?2:1)}",body,434,y-2,560,28,20,parchment);
                Label(TalentTexts[selectedSchool,row],body,434,y+24,560,24,15,new Color(.78f,.74f,.88f));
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
            return row==1?(id==6?"Quebra-Escudo":"Leque de Adagas"):(id==6?"Explosão Arcana":"Rajada Letal");
        }
        void CycleGrimoire()
        {
            var grims = Wares.Where(w => w.kind == GrimoireTab && (FreeArsenalTest || OwnsWare(w))).ToList();
            if (grims.Count == 0) return;
            string current = MigrateGrimoireId(journal.grimoire);
            int idx = grims.FindIndex(g => g.id == current);
            int next = idx + 1;
            if (next >= grims.Count) journal.grimoire = "";
            else
            {
                var chosen = grims[next];
                if (!OwnsWare(chosen) && FreeArsenalTest) BuyWare(chosen);
                else journal.grimoire = chosen.id;
            }
            journal.Write();
            DrawBuild();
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

        Text lifeText, coinText, gemText, bossName;
        RectTransform bossPanel;
        static readonly Color NightInk=new(.169f,.133f,.20f,.86f), DeepInk=new(.09f,.065f,.12f,.88f);

        void BuildPlayUI()
        {
            ClearUI();
            // Life: the wide rounded red bar of the original, with the numbers inside.
            var heart=Fill(ui,24,20,58,58,DeepInk,0,1,Disc).rectTransform;
            Piece("Vida",heart,new Vector2(0,-1),34,Ink("F05A5F"),HeartIcon);
            var lifeRoom=Fill(ui,90,22,430,40,DeepInk,0,1,Pill).rectTransform;
            life=Fill(lifeRoom,5,5,LifeWidth,30,Ink("E5484D"),0,1,Pill).rectTransform;
            var shine=Fill(life,9,4,LifeWidth-18,8,new Color(1,1,1,.20f),0,1,Pill).rectTransform;
            shine.anchorMin=new Vector2(0,1);shine.anchorMax=Vector2.one;shine.offsetMin=new Vector2(9,-12);shine.offsetMax=new Vector2(-9,-4);
            BuildSustainUI(lifeRoom);
            lifeText=Label("",lifeRoom,0,0,430,39,21,Color.white,true,true);
            var chargeRoom=Fill(ui,90,67,300,17,DeepInk,0,1,Pill).rectTransform;
            chargeBar=Fill(chargeRoom,3,3,ChargeWidth,11,Ink("F2B632"),0,1,Pill).rectTransform;
            var purse=Fill(ui,24,94,212,38,NightInk,0,1,Pill).rectTransform;
            Piece("Moedas",purse,new Vector2(-84,0),24,Ink("FFCB4D"),CoinIcon);
            coinText=Label("",purse,40,0,68,38,19,parchment,true);
            Piece("Cristais",purse,new Vector2(14,0),24,Ink("7FD8F5"),GemIcon);
            gemText=Label("",purse,138,0,66,38,19,parchment,true);
            lootStatus=null;

            var place=Fill(ui,-190,18,380,42,NightInk,.5f,1,Pill).rectTransform;
            waveText=Label("",place,14,0,352,41,20,parchment,true,true);
            bossPanel=Fill(ui,-270,68,540,30,DeepInk,.5f,1,Pill).rectTransform;
            bossBar=Fill(bossPanel,4,4,BossWidth,22,Ink("9B59D0"),0,1,Pill).rectTransform;
            bossPanel.gameObject.SetActive(false);

            hint=Label("",ui,-360,106,720,42,21,golden,true,true);hint.rectTransform.anchorMin=hint.rectTransform.anchorMax=new Vector2(.5f,1);
            BuildMinimap();
            var pause=Fill(ui,-262,22,44,44,NightInk,1,1,Disc);
            pause.raycastTarget=true;
            Fill(pause.transform,14,13,5,18,parchment,0,1,Card);Fill(pause.transform,25,13,5,18,parchment,0,1,Card);
            var stop=pause.gameObject.AddComponent<Button>();stop.targetGraphic=pause;
            stop.onClick.AddListener(()=>{if(mode==1){mode=5;DrawPause();}});
            BuildMissionHelper();
            BuildTouchControls();
            BuildBossIntroBanner();
            BuildQuestMarks(); // on top, so a mark is never hidden by the HUD
            DrawPlayStatus();
        }
        const float LifeWidth=420, ChargeWidth=294, BossWidth=532;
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
            if(mode!=1||!lifeText)return;
            float left=Mathf.Clamp01(health/MaxNow);
            lifeText.text=$"{Mathf.CeilToInt(Mathf.Max(0,health))} / {Mathf.CeilToInt(MaxNow)}"+(orbShield>.5f?$"  +{Mathf.CeilToInt(orbShield)}":"");
            Stretch(life,LifeWidth*left);
            DrawSustainUI();
            Stretch(chargeBar,ChargeWidth*Mathf.Clamp01(special/100));
            coinText.text=journal.gold.ToString();gemText.text=journal.earnedCrystals.ToString();
            var boss=foes.Find(e=>e.boss&&e.hp>0) ?? foes.Find(e=>IsMiniBoss(e)&&e.hp>0);
            if(bossPanel.gameObject.activeSelf!=(boss!=null))bossPanel.gameObject.SetActive(boss!=null);
            if(boss!=null)
            {
                Stretch(bossBar,BossWidth*Mathf.Clamp01(boss.hp/boss.max));
                var bImg=bossBar.GetComponent<Image>();
                if(bImg)bImg.color=boss.boss?Ink("9B59D0"):Ink("D96B27");
            }
            waveText.text=boss!=null?boss.data.title:book.areas[currentArea].name+(fighting>=0&&wave>0?$"  ·  Onda {wave}":"");
            hint.text=statusClock>0?notice:missionPrompt!=""?"Interagir: "+missionPrompt:"";
            DrawMissionHelper();
            DrawQuestMarks();
            DrawTouchControls();
            RefreshMinimap();
        }
        // A rounded bar narrower than its own caps would fold, so it hides instead.
        static void Stretch(RectTransform bar,float width)
        {
            bar.gameObject.SetActive(width>2);
            bar.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,Mathf.Max(width,12));
        }        const int MapSize=340;
        void BuildMinimap()
        {
            minimap=Fill(ui,-210,20,190,190,NightInk,1,1,Card).rectTransform;
            mapImage=R("Minimapa",minimap,10,10,170,170).gameObject.AddComponent<RawImage>();
            mapImage.raycastTarget=false;
            mapTexture=new Texture2D(MapSize,MapSize,TextureFormat.RGBA32,false){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            mapImage.texture=mapTexture;
            mapHero=Piece("Viajante",mapImage.transform,Vector2.zero,13,Ink("FFD84A"),Disc);
            mapHero.rectTransform.anchorMin=mapHero.rectTransform.anchorMax=Vector2.zero;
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
                var pixels=new Color32[MapSize*MapSize];
                float across=Mathf.Max(mapBounds[1].x-mapBounds[0].x,mapBounds[1].z-mapBounds[0].z)+10;
                int half=Mathf.Max(2,Mathf.CeilToInt(2f/across*MapSize));
                Color32 wallInk = Ink("17111C");
                Color32 gateInk = Ink("E88C38");
                Color32 obstacleInk = Ink("221A28");
                foreach(var tile in book.cells)
                {
                    var uv=MapUv(board.Center(tile))*(MapSize-1);
                    bool seen = mapRevealed || revealedAreas.Contains(tile.area) || visited.Contains(tile.area);
                    bool blockedTile = tile.c == "o" || terrainObstacles.ContainsKey(tile.Key);
                    Color32 tint;
                    if (blockedTile) tint = obstacleInk;
                    else if (!seen && tile.area >= 0) tint = Ink("3D3142");
                    else if (tile.bridge) tint = Ink("A87E52");
                    else if (tile.c == "m") tint = Ink("4E7366");
                    else if (tile.c == "i") tint = Ink("7CB3CE");
                    else if (tile.c == "q") tint = Ink("BC8E55");
                    else if (tile.c is "a" or "b") tint = Ink("A84528");
                    else tint = tile.area < 0 ? Ink("614D63") : Ink("D2BC9A");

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
            Vector2 point=MapUv(hero.position);
            mapHero.rectTransform.anchoredPosition=point*170;
        }
        void DrawBlessings(int[] choices) => DrawBlessingsV20(choices);
        void DrawResult()
        {
            ClearUI();var body=Panel(730,309);
            Label(won?"Livro selado":"O Viajante caiu",body,30,24,670,70,38,parchment,true,true);
            Label($"{book.title}  ·  {Mathf.CeilToInt(time)} s",body,30,108,670,45,22,golden,false,true);
            UI("Voltar à Biblioteca",body,180,195,370,65,OpenHub);
        }
        void DrawPause()
        {
            var body=Panel(460,356);Label("Pausa",body,25,20,410,55,32,parchment,true,true);
            UI("Voltar ao livro",body,90,91,280,56,()=>{mode=1;BuildPlayUI();});
            UI("Biblioteca",body,90,160,280,56,()=>{SaveRun();OpenHub();});
            UI(RunSaveLabel,body,90,229,280,50,()=>{ToggleRunSave();DrawPause();},size:18);
            if(!Application.isMobilePlatform)
                Label("Teclado: WASD mover · J atacar · K habilidade\nEspaço esquiva · I especial · E interagir",body,20,292,420,52,15,parchment,false,true);
        }
    }
}
