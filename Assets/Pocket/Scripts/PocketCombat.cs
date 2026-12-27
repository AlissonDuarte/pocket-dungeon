using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        sealed class Opponent
        {
            public Transform body;
            public Foe data; public string skin; public float skinSize;
            public float hp, max, windup, rest, stun, burn, slow, mark;
            public Vector3 aim, detour;
            public float nextDetour;
            public int phase;
            public string previous;
            public Vector3 jumpFrom,jumpTo;
            public float jumpTime,jumpDuration,jumpArc;
            public bool boss, elite;
            public Vector3 push;
            // Swamp water: called by the water, gives no loot, backs off when the hero leaves it
            public bool summoned, fleeing;
            public float retreat, hurtAt = -99f;
            // Presentation only
            public Transform model;
            public bool rigged;
            public float flinch, swing, emerge, clock, pace;
            public Vector3 lastPos, restPos, restSize;
            public Quaternion restTurn;
            public Dictionary<string, (Transform, Quaternion)> limbs;
        }
        sealed class Strike
        {
            public GameObject mark;
            public Vector3 center, axis;
            public float width,length,delay,damage,inner,lead;public Transform fill, prop;
            public bool player, line, blade;
            public StrikeStyle style;
        }
        float DamageScale => difficulty switch {1=>1.3f,2=>1.9f,_=>.68f};
        float HealthScale => difficulty switch {1=>1.6f,2=>2.4f,_=>1};
        float MaxNow => maxHealth;

        void ReadInput(float dt)
        {
            var kb=Keyboard.current;
            var pad=Gamepad.current;
            Vector2 input=touchMove;
            if(kb!=null)
            {
                input+=new Vector2((kb.dKey.isPressed||kb.rightArrowKey.isPressed?1:0)-(kb.aKey.isPressed||kb.leftArrowKey.isPressed?1:0),
                    (kb.wKey.isPressed||kb.upArrowKey.isPressed?1:0)-(kb.sKey.isPressed||kb.downArrowKey.isPressed?1:0));
                if(kb.escapeKey.wasPressedThisFrame){mode=5;DrawPause();return;}
                if(kb.qKey.wasPressedThisFrame){OpenQuestPanel();return;}
            }
            if(pad!=null)
            {
                input+=pad.leftStick.ReadValue();
                if(pad.startButton.wasPressedThisFrame){mode=5;DrawPause();return;}
            }
            input=Vector2.ClampMagnitude(input,1);
            if(kb!=null&&kb.leftShiftKey.isPressed)input*=.45f;
            moveInput=input.magnitude;lastSteer=input;
            bool boss=fighting>=0&&book.areas[fighting].type=="chefe";
            Vector3 axis=boss?Flat(view.transform.forward).normalized:Vector3.forward;
            Vector3 move=axis*input.y+Vector3.Cross(Vector3.up,axis)*input.x;
            attackHeld=touchAttack||(kb!=null&&kb.jKey.isPressed)||(pad!=null&&pad.buttonWest.isPressed);
            bool skill=touchSkill||(kb!=null&&kb.kKey.wasPressedThisFrame)||(pad!=null&&pad.buttonEast.wasPressedThisFrame);
            bool dodge=touchDodge||(kb!=null&&(kb.spaceKey.wasPressedThisFrame||kb.lKey.wasPressedThisFrame))||(pad!=null&&pad.buttonSouth.wasPressedThisFrame);
            bool charge=touchSpecial||(kb!=null&&kb.iKey.wasPressedThisFrame)||(pad!=null&&pad.buttonNorth.wasPressedThisFrame);
            bool use=touchUse||(kb!=null&&kb.eKey.wasPressedThisFrame)||(pad!=null&&pad.rightShoulder.wasPressedThisFrame);
            touchSkill=touchDodge=touchSpecial=touchUse=false;
            // The toad cannot fight, but keeps the dodge and its invincibility.
            if(toadTime>0)attackHeld=skill=charge=false;
            cooldown-=dt; dodgeDelay-=dt;invincible-=dt;comboTime-=dt;poison-=dt;chill-=dt;
            if(poisonProof>0)poison=0;
            if(freezeProof>0)chill=0;
            if(poison>0)health-=dt*1.8f;
            BuildEffects(dt);

            if(action!=3&&action!=4)
            {
                if(dodge&&dodgeDelay<=0)
                {
                    action=3;actionTime=.24f;invincible=.34f;
                    dodgeDelay=1.1f*(1-journal.attributes[2]*.035f)*(blessings.Contains("vento")?doubledBlessing=="vento"?.5f:.75f:1);
                    dash=move.sqrMagnitude>.02f?move.normalized:forward;
                    forward=dash;
                    if(blessings.Contains("gelo")||journal.nodes[2]>0||journal.nodes[10]>0)
                        Schedule(hero.position,Vector3.forward,doubledBlessing=="gelo"?3:2,2,.32f,doubledBlessing=="gelo"?6:3,true,false);
                    BuildDodge();
                    if(HeroInSwampWater())VfxWaterSplash(hero.position,big:true);
                    else VfxDodgeDust(hero.position,dash);
                    PlayHero("Dash",1.5f,true);Sfx("hero_dodge",1f,.97f,1.03f);
                }
                else if(charge&&special>=100)
                {
                    special=0;
                    if(journal.special>0)Cast(journal.special,true);
                    else
                    {
                        action=4;actionTime=.55f;invincible=.75f;dash=Aim(move,9);forward=dash;
                        landed=false;PlayHero("Charge",1.6f,true);Sfx("hero_charge",1f,.97f,1.03f);
                        VfxSpecialBurst(hero.position,new Color(1f,.85f,.30f),new Color(1f,.45f,.12f),2.3f);
                    }
                }
                else if(skill&&cooldown<=0)
                {
                    if(SkillSlot>0)Cast(SkillSlot,false);
                    else
                    {
                        action=2;actionTime=1.6f;cooldown=(3.5f+1.6f)*(1-journal.attributes[4]*.03f);
                        forward=Aim(move,8);
                        PlayHero("Block",1f,false);
                    }
                    if(journal.attributes[4]>=5)special=Mathf.Min(100,special+10);
                }
                else if(attackHeld&&(action==0||action==2))
                {
                    if(comboTime<=0)combo=0;
                    forward=Aim(move,4);
                    action=1;landed=false;
                    float rate=journal.Rate*(radiant>0?1.30f:1);
                    attackTime=(combo==2 ? .34f:.18f)/rate;
                    actionTime=(combo==2 ? .62f:.40f)/rate;
                    float animSpeed=(combo==2?1.55f:1.35f)*rate;
                    PlayHero(combo==0?"Attack_A":combo==1?"Attack_B":"Attack_C",animSpeed,true);SfxSwordSwing();
                }
            }
            if(action==0&&move.sqrMagnitude>.02f)forward=move.normalized;
            if(action==2&&move.sqrMagnitude>.02f)forward=move.normalized;
            if(action is 3 or 4)forward=dash;
            float targetYaw=Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg;
            float smoothYaw=Mathf.LerpAngle(hero.eulerAngles.y,targetYaw,1f-Mathf.Exp(-18f*dt));
            hero.rotation=Quaternion.Euler(0f,smoothYaw,0f);

            var tile=board.Tiles[Board.Key(hero.position)];
            bool inMud=(selectedBook==1 && IsSwampWater(tile)) || (selectedBook==0 && tile.c=="m");
            bool inSand=(selectedBook==3 && tile.c=="q") || (selectedBook==0 && tile.c=="q");
            bool onIce=tile.c=="i";
            float mudMult=inMud ? .55f : 1f;
            float chillMult=chill>0 ? .65f : 1f;
            float sandMult=1f;
            if(inSand && action!=3)
                sandMult=selectedBook==3 ? Mathf.Lerp(.65f,.29f,Mathf.Clamp01(sinkTime+=dt)) : .47f;
            else sinkTime=0;
            float heatMult=(selectedBook==6 && tile.c is "a" or "b" && action!=3) ? .87f : 1f;

            Vector3 velocity;
            if(action==3) velocity=dash*14f;
            else if(action==4) velocity=dash*17f;
            else if(action==1) velocity=(!landed ? forward*2.6f : Vector3.zero)+move*(journal.Move*.20f);
            else if(action==2) velocity=move*(journal.Move*.45f*mudMult*chillMult*sandMult);
            else
            {
                Vector3 want=move*(journal.Move*mudMult*chillMult*sandMult*heatMult);
                float glideK=onIce ? (selectedBook==4 ? 1.7f : 3.5f) : 30f;
                heroMomentum=Vector3.Lerp(heroMomentum,want,1f-Mathf.Exp(-glideK*dt));
                velocity=heroMomentum;
            }
            if(action is 1 or 2 or 3 or 4) heroMomentum=velocity;
            if(pullTime>0){pullTime-=dt;velocity+=Flat(pullCenter-hero.position).normalized*3.4f;}
            var before=hero.position;
            hero.position=Move(before,velocity*dt);
            if(hero.position==before&&velocity.sqrMagnitude>.03f)
                hero.position=Move(Move(before,new Vector3(velocity.x*dt,0,0)),new Vector3(0,0,velocity.z*dt));
            float stepped=Flat(hero.position - before).magnitude;
            bool running=move.sqrMagnitude>.01f && stepped>.002f;
            if(action==0)PlayHero(running?RunClip:"Idle_A",running?RunAnimSpeed(stepped,dt):1f,false);
            UpdateFootstepSfx(stepped, inMud);

            if(action==1&&!landed)
            {
                attackTime-=dt;
                if(attackTime<=0){landed=true;HeroHit();}
            }
            if(action==4)
                foreach(var foe in foes.ToArray())if(foe.hp>0&&Distance(foe.body.position,hero.position)<2&&!charged.Contains(foe))
                {
                    charged.Add(foe);Damage(foe,journal.Damage*3.8f);if(foe.hp>0)ApplyFoeStun(foe,1.2f);hitStop=.08f;shake=.2f;
                    VfxSpecialBurst(foe.body.position,new Color(1f,.86f,.32f),new Color(1f,.42f,.12f),2.6f);
                }
            actionTime-=dt;
            if(action!=0&&actionTime<=0)
            {
                if(action==1){combo=(combo+1)%3;comboTime=.8f;}
                charged.Clear();action=0;
            }
            if(use)UseNearest();
            if(health<=0)
            {
                if(!heroDeathSfxPlayed){heroDeathSfxPlayed=true;Sfx("hero_death");}
                PlayHero("Death_A",1f,true);
                if(captureMode)Finish(false);else dying=1.15f;
            }
        }

        Vector3 heroMomentum;
        readonly HashSet<Opponent> charged=new();
        Vector3 Aim(Vector3 move,float reach)
        {
            Vector3 axis=move.sqrMagnitude>.04f?move.normalized:forward;
            // Same assist as the original: closest foe, with a bonus for the one the stick points at.
            Opponent foe=null;float best=float.MaxValue;
            foreach(var x in foes)
            {
                if(x.hp<=0)continue;
                Vector3 to=Flat(x.body.position-hero.position);
                float gap=to.magnitude-x.data.radius;
                if(gap>reach)continue;
                float score=gap+3*Mathf.Abs(x.body.position.y-hero.position.y);
                if(move.sqrMagnitude>.01f)score-=Vector3.Dot(to.normalized,move.normalized)*2;
                if(score<best){best=score;foe=x;}
            }
            if(foe!=null&&Distance(foe.body.position,hero.position)>.05f)return Flat(foe.body.position-hero.position).normalized;
            var target=NearestTarget(2.7f,-.25f);
            return target!=null&&target.owner.found&&Distance(target.position,hero.position)>.2f?Flat(target.position-hero.position).normalized:axis;
        }
        void HeroHit()
        {
            HitMissionProp();
            int weapon=journal.weapon;
            float reach=weapon==2?7.5f:combo==2?3:2.5f;
            if(weapon!=2)
            {
                if(spell==SpellBlade) BladeSwing(reach, combo==2 ? 190f : 130f);
                else SpawnSwoosh(hero.position, forward, reach, combo==2 ? 190f : 130f, new Color(.95f,.97f,1f,.70f));
            }
            float strength=journal.Damage*(combo==2?1.8f:1)*(blessings.Contains("furia")?FuryPool:1);
            strength*=1+steelStacks*.10f;
            if(weapon==2)
            {
                float boost=journal.nodes[4]>=2?1.2f:1;
                Schedule(hero.position,forward,combo==2 ? .55f:.35f,reach*boost,.12f,
                    strength*(combo==2?1.15f:.70f)*boost,true,true);
                if(spell==SpellBlade&&strikes.Count>0)strikes[strikes.Count-1].blade=true;
                return;
            }
            foreach(var foe in foes.ToArray())
            {
                Vector3 delta=Flat(foe.body.position-hero.position);
                if(foe.hp<=0||delta.magnitude>reach||ConstructionBlocks(hero.position, foe.body.position)||Vector3.Dot(delta.normalized,forward)<(combo==2?-.10f:.15f))continue;
                bool crit=UnityEngine.Random.value<Mathf.Min(.6f,journal.Crit+MissionCrit(foe))+(weapon==5&&Vector3.Dot(foe.body.forward,delta.normalized)>.6f ? .25f:0);
                crit|=shadowCrit>0;
                float damage=strength*(crit?1.5f+journal.attributes[1]*.06f:1);
                Damage(foe,damage,false,crit);
                hitStop=Mathf.Max(hitStop,crit?.11f:combo==2?.08f:.045f);shake=Mathf.Max(shake,crit?.3f:combo==2?.2f:.08f);
                if(foe.hp>0)foe.push=(delta.sqrMagnitude>.01f?delta.normalized:forward)*(combo==2||crit?9f:5f)*(foe.boss?.12f:foe.elite?.5f:1f);
                if(radiant>0 || (crit&&journal.nodes[18]>0))health=Mathf.Min(MaxNow,health+(radiant>0?2:2.5f));
                if(foe.hp>0&&(spell==SpellBlade||blessings.Contains("brasa")||anvilBurn||weapon==3||journal.SetBook==1))ApplyFoeBurn(foe,3);
                if(foe.hp>0&&weapon==1&&combo==2)
                {
                    if(glacial)ApplyFoeSlow(foe,2);else ApplyFoeBurn(foe,3);
                }
                SealHit(combo==2,crit,foe,damage);
                if(combo==2){if(foe.hp>0)ApplyFoeStun(foe,.26f);if(weapon==4)health=Mathf.Min(MaxNow,health+3);}
            }
            if(combo==2&&weapon==1)glacial=!glacial;
            shadowCrit=0;
            if(combo==2&&blessings.Contains("eco"))Schedule(hero.position,forward,3.2f,3.2f,.08f,strength*(doubledBlessing=="eco"?.8f:.4f),true,false);
        }
        void Cast(int slot,bool ultimate)
        {
            var target=hero.position+Aim(Vector3.zero,7)*2.2f;
            float[] cds={0,4,3.2f,4.5f,4.5f,3.8f,4,3.2f};
            float[] scales={1,1.9f,1.8f,1.4f,2,1.8f,2.2f,1.55f};
            if(!ultimate)cooldown=cds[slot]*(1-journal.attributes[4]*.03f);
            float damage=journal.Damage*journal.Magic*(ultimate?3.6f:scales[slot]);
            if(!ultimate&&grimoireTime>0){damage*=2;cooldown*=.6f;}
            ApplySpell(slot,ultimate,target,damage);
            VfxSpecialBurst(target,ultimate?new Color(1f,.84f,.32f):new Color(.48f,.85f,1f),new Color(.88f,.45f,1f),ultimate?3.2f:2.1f);
            if(ultimate)invincible=.5f;
        }
        void Receive(float amount,Vector3 from,Opponent foe=null)
        {
            if(invincible>0||AbsorbMissionHit())return;
            if(journal.synergy==4&&foes.Any(f=>f.stun>0||f.burn>0))amount*=.85f;
            if(journal.synergy==5){steelWindow=4;steelStacks=Mathf.Min(3,steelStacks+1);}
            if(action==2&&Vector3.Dot(Flat(from-hero.position).normalized,forward)>.04f)
            {
                special=Mathf.Min(100,special+8);
                if(foe!=null)
                {
                    ApplyFoeStun(foe,.9f);
                    if(blessings.Contains("espinhos"))Damage(foe,amount*(doubledBlessing=="espinhos"?1.4f:.7f));
                }
                if(journal.attributes[3]>=4||journal.nodes[14]>0)barrier=journal.attributes[3]>=4?18:15;
                VfxShieldAbsorb(hero.position,perfectBlock:true);
                Sfx("hero_block",1f,.97f,1.03f);return;
            }
            amount*=1-journal.Armor;
            if(lanternGuard)amount*=.7f;
            NoteMissionDamage();
            float absorbed=Mathf.Min(barrier,amount);barrier-=absorbed;
            absorbed+=AbsorbOrbShield(amount-absorbed);
            if(absorbed>.01f)VfxShieldAbsorb(hero.position,perfectBlock:false);
            health-=amount-absorbed;invincible=.35f;
            FlashModel(costume,new Color(2.4f,.55f,.45f),.2f);
            PopNumber(hero.position+Vector3.up*2.5f,amount-absorbed,Ink("FF6B5E"),.17f);
            shake=Mathf.Max(shake,.2f);
            if(health>0)Sfx("hero_hurt",1f,.97f,1.03f);
            else if(!heroDeathSfxPlayed){heroDeathSfxPlayed=true;Sfx("hero_death");}
        }
        void Spawn(string kind,Vector3 p,bool boss=false)
        {
            bool elite=kind.StartsWith("*");kind=kind.TrimStart('*');
            var data=Array.Find(boss?atlas.bosses:atlas.enemies,x=>x.id==kind);
            if(data==null)return;
            var body=new GameObject(data.title??kind).transform;body.SetParent(world);body.position=p;
            float scale=(data.scale>0?data.scale:1)*(elite?1.35f:1);
            string hi3d = ResolveHi3DEnemyId(data, elite, boss); // v17: Hi3D swap (mutuca in Swamp, bruxa_lodo for elite witch, etc.)
            var spawnedModel = hi3d != null ? SpawnHi3DEnemy(hi3d, data, elite, boss, p, body) : NativeModel(data.model,p,body,scale,0);
            var foe=new Opponent{body=body,data=data,boss=boss,elite=elite,rest=.65f,phase=1,lastPos=p,clock=foes.Count*.7f};
            if(!spawnedModel)
                Primitive(PrimitiveType.Sphere,"Corpo",p+Vector3.up*scale,new Vector3(scale,scale*1.7f,scale),Ink(data.color??"AA7368"),body);
            else
            {
                foe.model=spawnedModel.transform;
                foe.rigged=SetupCharacterAnim(spawnedModel);
                if(foe.rigged)
                {
                    if(ClipLength(foe.model,"Spawn_Ground")>0){foe.emerge=.5f;PlayChar(foe.model,"Spawn_Ground",2.2f,true);}
                    else PlayChar(foe.model,"Idle_A",1f,true);
                }
            }
            float hp=data.hp*book.hp*HealthScale*(elite?3.2f:1);
            foe.hp=foe.max=hp;
            foes.Add(foe);
            if(boss)Sfx("monster_boss_roar");
            else if(data.id=="bruxa")Sfx("monster_witch_cackle",.86f,.97f,1.03f);
            else if(hi3d=="mutuca")Sfx("monster_horsefly",.76f,.96f,1.04f);
            else if(data.id=="fantasma")Sfx("monster_ghost",.82f,.97f,1.03f);
            else if(data.id is "lodo" or "lodao")Sfx("monster_slime",.76f,.96f,1.04f);
        }
        void Damage(Opponent foe,float amount,bool tick=false,bool crit=false)
        {
            if(foe.hp<=0)return;
            foe.hurtAt=time;
            amount*=MissionDamage(foe);
            foe.hp-=amount*(foe.mark>0?1.15f:1);special=Mathf.Min(100,special+amount*.27f*(1+journal.attributes[4]*.05f)*(blessings.Contains("tinta")?doubledBlessing=="tinta"?1.8f:1.4f:1));
            if(!tick)SfxMonsterHit();
            if(!tick&&foe.model)
            {
                FlashModel(foe.model,new Color(3.2f,3.2f,3.2f),.09f);
                PopNumber(foe.body.position+Vector3.up*(1.8f*Mathf.Max(1,foe.data.scale)),amount,crit?Ink("FFD84A"):Color.white,crit?.27f:.18f,crit?"!":"");
                if(crit)shake=Mathf.Max(shake,.26f);
                VfxHitImpact(foe.body.position+Vector3.up*.95f,crit,foe.data.model.Contains("skeletons/"));
                if(foe.rigged&&!foe.boss&&foe.windup<=0&&foe.hp>0){foe.flinch=.35f;foe.swing=0;PlayChar(foe.model,"Hit_B",2.4f,true);}
            }
            if(foe.hp>0)return;
            Sfx(foe.boss?"monster_boss_fall":"monster_death",foe.boss?1f:.94f,foe.boss?1f:.96f,foe.boss?1f:1.04f);
            Fell(foe);
            VfxDeathBurst(foe.body.position,foe.boss||foe.elite);
            Vector3 p=foe.body.position;
            if(!foe.summoned)
            {
                // Creatures called by the swamp water give nothing, so the water can't be farmed.
                DropEnemyLoot(foe, p);
                journal.GainExperience(foe.boss?180:Mathf.Max(5,foe.data.gold*3));
                SustainDrop(foe, p);
            }
            if(blessings.Contains("sede"))health=Mathf.Min(MaxNow,health+(doubledBlessing=="sede"?6:3));
            MissionKill(foe,p);
            if(journal.SetBook==0)health=Mathf.Min(MaxNow,health+1.5f);
            if(foe.data.id=="lodo"){Spawn("lodinho",Move(p,Vector3.right));Spawn("lodinho",Move(p,Vector3.left));}
            if(foe.data.id=="lodao"){Spawn("lodo",Move(p,Vector3.right));Spawn("lodo",Move(p,Vector3.left));}
            Destroy(foe.body.gameObject);
        }
        void UpdateFoes(float dt)
        {
            foes.RemoveAll(e=>e.hp<=0);
            foreach(var e in foes.ToArray())
            {
                if(e.hp<=0)continue;
                if(e.boss&&e.phase<3&&e.hp/e.max<(e.phase==1 ? .66f:.33f))
                {
                    e.phase++;
                    foreach(var kind in e.data.helpers[e.phase-2].kinds)Spawn(kind,SpawnSpot(fighting));
                    Say($"{e.data.title} · fase {e.phase}");
                }
                if(e.emerge>0){e.emerge-=dt;e.rest-=dt;continue;}
                if(e.jumpTime>0)
                {
                    e.jumpTime-=dt;
                    float t=1-Mathf.Clamp01(e.jumpTime/e.jumpDuration);
                    e.body.position=Vector3.Lerp(e.jumpFrom,e.jumpTo,t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*e.jumpArc);
                    continue;
                }
                if(e.push.sqrMagnitude>.04f)
                {
                    if(e.jumpTime<=0)e.body.position=Move(e.body.position,e.push*dt);
                    e.push*=Mathf.Exp(-12*dt);
                }
                if(e.burn>0){e.burn-=dt;DotDamage(e,dt*journal.Damage*(doubledBlessing=="brasa"?.60f:spell==SpellBlade?.50f:.30f));if(e.hp<=0)continue;}
                e.stun-=dt;e.slow-=dt;e.mark-=dt;
                if(e.stun>0)continue;
                var p=e.body.position;
                Vector3 delta=Flat(hero.position-p);
                float range=delta.magnitude;
                if(e.windup<=0&&FleeFromHero(e,dt))continue;
                if(e.windup>0)
                {
                    e.windup-=dt;
                    if(e.windup<=0){Attack(e);e.rest=e.boss?1.05f-(e.phase-1)*.14f:Mathf.Max(.6f,e.data.rest);}
                    continue;
                }
                e.rest-=dt;
                float reach=e.boss?8:Mathf.Max(1.6f,e.data.reach);
                if(range<reach&&e.rest<=0 && !ConstructionBlocks(p, Vector3.Lerp(p, hero.position, .94f)))
                {
                    e.aim=hero.position; e.windup=e.boss ? .48f:Mathf.Max(.34f,e.data.windup);
                    StartWindup(e);
                    continue;
                }
                bool blocked = ConstructionBlocks(p, p + delta.normalized * Mathf.Min(range, 5f));
                if (range > Mathf.Min(reach * .72f, 3f) || blocked)
                {
                    Vector3 direction=delta.normalized;
                    if (blocked || e.nextDetour > Time.time)
                    {
                        if (Time.time >= e.nextDetour || (Distance(p, e.detour) < .21f && blocked))
                        {
                            e.detour = SteerAroundConstruction(p, hero.position);
                            e.nextDetour = Time.time + .22f;
                        }
                        if (Distance(p, e.detour) > .15f) direction = Flat(e.detour - p).normalized;
                    }
                    Vector3 next=Move(p,direction*e.data.speed*dt*(e.slow>0 ? .6f:1));
                    if(next==p)
                    {
                        foreach(var d in Board.Directions)
                        {
                            var n=Board.Key(p)+d;
                            if(!board.Connected(Board.Key(p),n,GateOpen))continue;
                            var alt=Move(p,new Vector3(d.x,0,d.y)*e.data.speed*dt);
                            if(alt!=p&&Distance(alt,hero.position)<range+.04f){next=alt;break;}
                        }
                    }
                    e.body.position=next;
                    if(direction.sqrMagnitude>.01f)
                    {
                        float foeYaw=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
                        e.body.rotation=Quaternion.Euler(0f,Mathf.LerpAngle(e.body.eulerAngles.y,foeYaw,1f-Mathf.Exp(-14f*dt)),0f);
                    }
                }
            }
        }

        void Attack(Opponent e)
        {
            var p=e.body.position;
            var axis=Flat(e.aim-p).normalized;
            if(axis.sqrMagnitude<.01f)axis=Vector3.forward;
            float dmg=e.data.dmg*book.dmg*DamageScale;
            if(!e.boss)
            {
                Sfx("monster_attack_warning",.72f,.97f,1.03f);
                if(e.data.id=="bruxa"&&e.data.attack=="lob")Sfx("monster_witch_potion",.92f,.97f,1.03f);
                else if(e.data.id=="sapo")Sfx("monster_toad_croak",.84f,.96f,1.04f);
                else if(selectedBook==1&&e.data.id=="morcego")Sfx("monster_horsefly",.74f,.96f,1.04f);
                else if(e.data.id is "lodo" or "lodinho" or "lodao")Sfx("monster_slime",.78f,.96f,1.04f);
                else if(e.data.id=="fantasma")Sfx("monster_ghost",.80f,.97f,1.03f);

                if(e.data.attack is "shoot" or "lob")Schedule(e.data.attack=="lob"?e.aim:p,axis,1.1f,e.data.reach,.50f,dmg,false,e.data.attack=="shoot");
                else if(e.data.attack is "leap" or "jump")
                {
                    // Same landing spot as before, now reached through the air.
                    e.jumpFrom=p;e.jumpTo=Move(p,axis*Mathf.Min(2,Distance(p,e.aim)*.7f));
                    e.jumpTime=e.jumpDuration=.33f;e.jumpArc=e.data.attack=="jump"?1.8f:.9f;
                    Schedule(e.jumpTo,axis,e.data.attack=="jump"?2.2f:1.45f,2,.33f,dmg,false,false);
                }
                else Schedule(p+axis*.85f,axis,e.data.attack=="slam"?2.65f:1.4f,2,.27f,dmg,false,false);
                return;
            }
            BossAttack(e,p,axis,dmg);
        }

        void Schedule(Vector3 p,Vector3 axis,float width,float length,float delay,float damage,bool friendly,bool line,StrikeStyle style=StrikeStyle.Default)
        {
            float ground=board.Height(p.x,p.z);
            if(ground<-90)return;
            p.y=ground+.05f;
            var s=new Strike{lead=Mathf.Max(delay,.01f),center=p,axis=axis,width=width,length=length,delay=delay,damage=damage,player=friendly,line=line,style=style==StrikeStyle.Default?InferStrikeStyle(friendly,line):style};
            BuildStyledStrike(s);
            strikes.Add(s);
        }
        static bool Hits(Strike s,Vector3 point)
        {
            if(Mathf.Abs(s.center.y-point.y)>3)return false;
            Vector3 delta=Flat(point-s.center);
            if(!s.line)return delta.sqrMagnitude<s.width*s.width&&delta.sqrMagnitude>=s.inner*s.inner;
            float length=Vector3.Dot(delta,s.axis);
            return length>=-.3f&&length<=s.length&&Mathf.Abs(Vector3.Dot(delta,Vector3.Cross(Vector3.up,s.axis)))<s.width;
        }
        void UpdateHazards(float dt)
        {
            for(int i=strikes.Count-1;i>=0;i--)
            {
                var s=strikes[i];s.delay-=dt;if(s.delay>0){UpdateStyledStrike(s);continue;}
                strikes.RemoveAt(i);if(s.mark)Destroy(s.mark);
                DetonateStyledStrike(s);
                if(!s.player)BlastMissionProps(s);
                if(!s.player&&Hits(s,hero.position) && (!s.line || !ConstructionBlocks(s.center, hero.position)))
                {
                    Receive(s.damage,s.center);
                    if(book.theme=="gelo")ApplyHeroChill(1.4f);
                    if(book.theme=="pantano"&&fighting>=0&&book.areas[fighting].type=="chefe")ApplyHeroPoison(2f);
                }
                if(s.player)foreach(var f in foes.ToArray())if(f.hp>0&&Hits(s,f.body.position) && (!s.line || !ConstructionBlocks(s.center, f.body.position))){Damage(f,s.damage);f.mark=4;if(s.blade&&f.hp>0)ApplyFoeBurn(f,3);}
            }
            var tile=board.Tiles[Board.Key(hero.position)];
            Zone zone=book.areas[currentArea];
            hazardClock-=dt;
            if(hazardClock>0)return;
            hazardClock=zone.spikes?3.6f:zone.rocks||zone.darts?2.9f:1.4f;
            if(zone.spikes||zone.rocks||zone.darts)
            {
                var trapStyle=zone.spikes?StrikeStyle.Spike:zone.rocks?StrikeStyle.Rock:StrikeStyle.Dart;
                for(int i=0;i<3;i++)Schedule(i==0?hero.position:SpawnSpot(currentArea),forward,zone.spikes?1.2f:1.6f,8,
                    zone.spikes?1.1f:.75f,zone.rocks?11:zone.spikes?10:9,false,zone.darts,trapStyle);
            }
            if(tile.c=="x"&&poisonProof<=0){ApplyHeroPoison(3f);Receive(4,hero.position);}
            if (tile.c is "a" or "b")
            {
                if (selectedBook == 6)
                {
                    float heat = Mathf.Repeat(time + (tile.c == "a" ? 0 : 3f), 6f);
                    if (heat > 3.55f) Receive(9, hero.position);
                }
                else if (areaClock > (tile.c == "a" ? 8 : 15)) Receive(9, hero.position);
            }
            if(tile.c=="s"&&areaClock%5>2.9f)Receive(8,hero.position);
            if(zone.cold&&areaClock>32&&freezeProof<=0&& !items.Any(x=>x.kind=="fogueira"&&Distance(x.position,hero.position)<3.7f)){ApplyHeroChill(3f);Receive(5,hero.position);}
        }
    }
}

