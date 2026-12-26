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
            public Foe data;
            public float hp, max, windup, rest, stun, burn, slow, mark;
            public Vector3 aim, detour;
            public float nextDetour;
            public int phase;
            public string previous;
            public Vector3 jumpFrom,jumpTo;
            public float jumpTime,jumpDuration,jumpArc;
            public bool boss, elite;
        }
        sealed class Strike
        {
            public GameObject mark;
            public Vector3 center, axis;
            public float width,length,delay,damage,inner;
            public bool player, line;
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
            }
            if(pad!=null)
            {
                input+=pad.leftStick.ReadValue();
                if(pad.startButton.wasPressedThisFrame){mode=5;DrawPause();return;}
            }
            input=Vector2.ClampMagnitude(input,1);
            if(kb!=null&&kb.leftShiftKey.isPressed)input*=.45f;
            moveInput=input.magnitude;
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
                    action=3;actionTime=.24f;invincible=.32f;
                    dodgeDelay=1.2f*(1-journal.attributes[2]*.035f)*(blessings.Contains("vento")?doubledBlessing=="vento"?.5f:.75f:1);
                    dash=move.sqrMagnitude>.02f?move.normalized:forward;
                    if(blessings.Contains("gelo")||journal.nodes[2]>0||journal.nodes[10]>0)
                        Schedule(hero.position,Vector3.forward,doubledBlessing=="gelo"?3:2,2,.32f,doubledBlessing=="gelo"?6:3,true,false);
                    BuildDodge();PlayHero("Dash");Sfx("dash");
                }
                else if(charge&&special>=100)
                {
                    special=0;
                    if(journal.special>0)Cast(journal.special,true);
                    else
                    {
                        action=4;actionTime=.68f;invincible=.75f;dash=Aim(move,9);landed=false;PlayHero("Charge");Sfx("slam");
                    }
                }
                else if(skill&&cooldown<=0)
                {
                    if(SkillSlot>0)Cast(SkillSlot,false);
                    else{action=2;actionTime=1.5f;cooldown=3.5f*(1-journal.attributes[4]*.03f);PlayHero("Block");}
                    if(journal.attributes[4]>=5)special=Mathf.Min(100,special+10);
                }
                else if(attackHeld&&(action==0||action==2))
                {
                    if(comboTime<=0)combo=0;
                    forward=Aim(move,4);action=1;landed=false;
                    float rate=journal.Rate*(radiant>0?1.30f:1);
                    attackTime=(combo==2 ? .34f:.18f)/rate;
                    actionTime=(combo==2 ? .62f:.40f)/rate;
                    PlayHero(combo==0?"Attack_A":combo==1?"Attack_B":"Attack_C");Sfx("swing");
                }
            }
            if(action==0&&move.sqrMagnitude>.02f)forward=move.normalized;
            if(action is 3 or 4)forward=dash;
            hero.rotation=Quaternion.LookRotation(forward);
            float factor=action switch {1=>.29f,2=>.47f,3=>1,4=>1,_=>1};
            Vector3 velocity=action==3?dash*14:action==4?dash*13:move*journal.Move*factor*(chill>0 ? .64f:1);
            if(pullTime>0){pullTime-=dt;velocity+=Flat(pullCenter-hero.position).normalized*3.4f;}
            var tile=board.Tiles[Board.Key(hero.position)];
            if (selectedBook == 0 && tile.c is "m" or "q") velocity *= tile.c == "q" ? .47f : .67f;
            if (selectedBook == 1 && tile.c == "m" && !tile.bridge && action != 3) velocity *= .55f;
            if (selectedBook == 3 && tile.c == "q" && action != 3)
                velocity *= Mathf.Lerp(.65f,.29f,Mathf.Clamp01(sinkTime += dt));
            else sinkTime = 0;
            if (selectedBook == 6 && tile.c is "a" or "b" && action != 3) velocity *= .87f;
            if (tile.c == "i" && action is not (3 or 4))
                velocity = Vector3.Lerp(heroMomentum,velocity,dt * (selectedBook == 4 ? 1.22f : 3f));
            heroMomentum=velocity;
            var before=hero.position;
            hero.position=Move(before,velocity*dt);
            if(hero.position==before&&velocity.sqrMagnitude>.03f)
                hero.position=Move(Move(before,new Vector3(velocity.x*dt,0,0)),new Vector3(0,0,velocity.z*dt));
            if(action==0)PlayHero(velocity.sqrMagnitude>.1f?"Running_A":"Idle_A");

            if(action==1&&!landed)
            {
                attackTime-=dt;
                if(attackTime<=0){landed=true;HeroHit();}
            }
            if(action==4)
                foreach(var foe in foes.ToArray())if(foe.hp>0&&Distance(foe.body.position,hero.position)<2&&!charged.Contains(foe))
                {
                    charged.Add(foe);Damage(foe,journal.Damage*3.8f);foe.stun=1.2f;
                }
            actionTime-=dt;
            if(action!=0&&actionTime<=0)
            {
                if(action==1){combo=(combo+1)%3;comboTime=.8f;}
                charged.Clear();action=0;
            }
            if(use)UseNearest();
            if(health<=0)Finish(false);
        }

        Vector3 heroMomentum;
        readonly HashSet<Opponent> charged=new();
        Vector3 Aim(Vector3 move,float reach)
        {
            Vector3 axis=move.sqrMagnitude>.04f?move.normalized:forward;
            var foe=foes.Where(x=>x.hp>0&&Distance(x.body.position,hero.position)<reach &&
                Vector3.Dot(Flat(x.body.position-hero.position).normalized,axis)>-.25f)
                .OrderBy(x=>Distance(x.body.position,hero.position)).FirstOrDefault();
            if(foe!=null)return Flat(foe.body.position-hero.position).normalized;
            var target=NearestTarget(2.7f,-.25f);
            return target!=null&&target.owner.found&&Distance(target.position,hero.position)>.2f?Flat(target.position-hero.position).normalized:axis;
        }
        void PlayHero(string name)
        {
            if(!costume)return;
            var animation=costume.GetComponentInChildren<Animation>();
            if(!animation)return;
            foreach(AnimationState clip in animation)
                if(clip.name.Contains(name,StringComparison.OrdinalIgnoreCase))
                {
                    if(!animation.IsPlaying(clip.name))animation.CrossFade(clip.name,.09f);
                    return;
                }
        }
        void HeroHit()
        {
            HitMissionProp();
            int weapon=journal.weapon;
            float reach=weapon==2?7.5f:combo==2?3:2.5f;
            float strength=journal.Damage*(combo==2?1.8f:1)*(blessings.Contains("furia")?FuryPool:1);
            strength*=1+steelStacks*.10f;
            if(weapon==2)
            {
                float boost=journal.nodes[4]>=2?1.2f:1;
                Schedule(hero.position,forward,combo==2 ? .55f:.35f,reach*boost,.12f,
                    strength*(combo==2?1.15f:.70f)*boost,true,true);
                return;
            }
            foreach(var foe in foes.ToArray())
            {
                Vector3 delta=Flat(foe.body.position-hero.position);
                if(foe.hp<=0||delta.magnitude>reach||ConstructionBlocks(hero.position, foe.body.position)||Vector3.Dot(delta.normalized,forward)<(combo==2?-.10f:.15f))continue;
                bool crit=UnityEngine.Random.value<Mathf.Min(.6f,journal.Crit+MissionCrit(foe))+(weapon==5&&Vector3.Dot(foe.body.forward,delta.normalized)>.6f ? .25f:0);
                crit|=shadowCrit>0;
                float damage=strength*(crit?1.5f+journal.attributes[1]*.06f:1);
                Damage(foe,damage);
                if(radiant>0 || (crit&&journal.nodes[18]>0))health=Mathf.Min(MaxNow,health+(radiant>0?2:2.5f));
                if(blessings.Contains("brasa")||anvilBurn||weapon==3||journal.SetBook==1)foe.burn=3;
                if(weapon==1&&combo==2)
                {
                    if(glacial)foe.slow=2;else foe.burn=3;
                }
                SealHit(combo==2,crit,foe,damage);
                if(combo==2){foe.stun=.26f;if(weapon==4)health=Mathf.Min(MaxNow,health+3);}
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
            if(ultimate)invincible=.5f;
            Sfx("slam");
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
                    foe.stun=.9f;
                    if(blessings.Contains("espinhos"))Damage(foe,amount*(doubledBlessing=="espinhos"?1.4f:.7f));
                }
                if(journal.attributes[3]>=4||journal.nodes[14]>0)barrier=journal.attributes[3]>=4?18:15;
                Sfx("block");return;
            }
            amount*=1-journal.Armor;
            if(lanternGuard)amount*=.7f;
            NoteMissionDamage();
            float absorbed=Mathf.Min(barrier,amount);barrier-=absorbed;
            health-=amount-absorbed;invincible=.28f;
            Sfx("hurt");
        }
        void Spawn(string kind,Vector3 p,bool boss=false)
        {
            bool elite=kind.StartsWith("*");kind=kind.TrimStart('*');
            var data=Array.Find(boss?atlas.bosses:atlas.enemies,x=>x.id==kind);
            if(data==null)return;
            var body=new GameObject(data.title??kind).transform;body.SetParent(world);body.position=p;
            float scale=(data.scale>0?data.scale:1)*(elite?1.35f:1);
            if(!Model(data.model,p,body,(boss?1.8f:1.55f)*scale,180))
                Primitive(PrimitiveType.Sphere,"Corpo",p+Vector3.up*scale,new Vector3(scale,scale*1.7f,scale),Ink(data.color??"AA7368"),body);
            float hp=data.hp*book.hp*HealthScale*(elite?3.2f:1);
            foes.Add(new Opponent{body=body,data=data,hp=hp,max=hp,boss=boss,elite=elite,rest=.65f,phase=1});
        }
        void Damage(Opponent foe,float amount)
        {
            if(foe.hp<=0)return;
            amount*=MissionDamage(foe);
            foe.hp-=amount*(foe.mark>0?1.15f:1);special=Mathf.Min(100,special+amount*.27f*(1+journal.attributes[4]*.05f)*(blessings.Contains("tinta")?doubledBlessing=="tinta"?1.8f:1.4f:1));
            if(foe.hp>0)return;
            Vector3 p=foe.body.position;
            DropEnemyLoot(foe, p);
            journal.GainExperience(foe.boss?180:Mathf.Max(5,foe.data.gold*3));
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
                if(e.jumpTime>0)
                {
                    e.jumpTime-=dt;
                    float t=1-Mathf.Clamp01(e.jumpTime/e.jumpDuration);
                    e.body.position=Vector3.Lerp(e.jumpFrom,e.jumpTo,t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*e.jumpArc);
                    continue;
                }
                if(e.burn>0){e.burn-=dt;Damage(e,dt*journal.Damage*(doubledBlessing=="brasa"?.60f:.30f));if(e.hp<=0)continue;}
                e.stun-=dt;e.slow-=dt;e.mark-=dt;
                if(e.stun>0)continue;
                var p=e.body.position;
                Vector3 delta=Flat(hero.position-p);
                float range=delta.magnitude;
                if(e.boss&&e.phase<3&&e.hp/e.max<(e.phase==1 ? .66f:.33f))
                {
                    e.phase++;
                    foreach(var kind in e.data.helpers[e.phase-2].kinds)Spawn(kind,SpawnSpot(fighting));
                    Say($"{e.data.title} · fase {e.phase}");
                }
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
                    if(direction.sqrMagnitude>.01f)e.body.rotation=Quaternion.LookRotation(direction);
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
                if(e.data.attack is "shoot" or "lob")Schedule(e.data.attack=="lob"?e.aim:p,axis,1.1f,e.data.reach,.50f,dmg,false,e.data.attack=="shoot");
                else if(e.data.attack is "leap" or "jump")
                {
                    e.body.position=Move(p,axis*Mathf.Min(2,Distance(p,e.aim)*.7f));
                    Schedule(e.body.position,axis,e.data.attack=="jump"?2.2f:1.45f,2,.33f,dmg,false,false);
                }
                else Schedule(p+axis*.85f,axis,e.data.attack=="slam"?2.65f:1.4f,2,.27f,dmg,false,false);
                return;
            }
            BossAttack(e,p,axis,dmg);
        }

        void Schedule(Vector3 p,Vector3 axis,float width,float length,float delay,float damage,bool friendly,bool line)
        {
            float ground=board.Height(p.x,p.z);
            if(ground<-90)return;
            p.y=ground+.05f;
            var color=friendly?Ink("81C9DE"):Ink("DE6140");
            var size=line?new Vector3(width*2,.045f,length):new Vector3(width*2,.035f,width*2);
            var mark=Primitive(line?PrimitiveType.Cube:PrimitiveType.Cylinder,"Área de impacto",p+(line?axis*length*.5f:Vector3.zero),size,color,world);
            if(line&&axis.sqrMagnitude>.01f)mark.transform.rotation=Quaternion.LookRotation(axis);
            strikes.Add(new Strike{mark=mark,center=p,axis=axis,width=width,length=length,delay=delay,damage=damage,player=friendly,line=line});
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
                var s=strikes[i];s.delay-=dt;if(s.delay>0)continue;
                strikes.RemoveAt(i);Destroy(s.mark);
                if(!s.player)BlastMissionProps(s);
                if(!s.player&&Hits(s,hero.position) && (!s.line || !ConstructionBlocks(s.center, hero.position)))
                {
                    Receive(s.damage,s.center);
                    if(book.theme=="gelo")chill=Mathf.Max(chill,1.4f);
                    if(book.theme=="pantano"&&fighting>=0&&book.areas[fighting].type=="chefe")poison=Mathf.Max(poison,2);
                }
                if(s.player)foreach(var f in foes.ToArray())if(f.hp>0&&Hits(s,f.body.position) && (!s.line || !ConstructionBlocks(s.center, f.body.position))){Damage(f,s.damage);f.mark=4;}
            }
            var tile=board.Tiles[Board.Key(hero.position)];
            Zone zone=book.areas[currentArea];
            hazardClock-=dt;
            if(hazardClock>0)return;
            hazardClock=zone.spikes?3.6f:zone.rocks||zone.darts?2.9f:1.4f;
            if(zone.spikes||zone.rocks||zone.darts)
            {
                for(int i=0;i<3;i++)Schedule(i==0?hero.position:SpawnSpot(currentArea),forward,zone.spikes?1.2f:1.6f,8,
                    zone.spikes?1.1f:.75f,zone.rocks?11:zone.spikes?10:9,false,zone.darts);
            }
            if(tile.c=="x"&&poisonProof<=0){poison=3;Receive(4,hero.position);}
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
            if(zone.cold&&areaClock>32&&freezeProof<=0&& !items.Any(x=>x.kind=="fogueira"&&Distance(x.position,hero.position)<3.7f)){chill=3;Receive(5,hero.position);}
        }
    }
}

