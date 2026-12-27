using System;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        static readonly string[] Seals={"Sem selo","Veredito Solar","Raízes Sagradas","Execução Umbria","Casca Ancestral",
            "Fúria de Aço","Sobrecarga","Chuva Rúnica","Lâmina Gravitacional","Esporos em Brasa","Eclipse"};
        bool SealUnlocked(int index)
        {
            var a=journal.attributes;
            return index switch
            {
                0=>true,1=>a[0]>=5&&journal.School(3)>=3,2=>journal.School(3)>=3&&journal.School(2)>=3,
                3=>a[1]>=5&&journal.School(4)>=3,4=>a[3]>=5&&journal.School(2)>=3,5=>a[0]>=6&&a[3]>=4,
                6=>a[4]>=5&&journal.School(0)>=4,7=>a[1]>=4&&journal.School(1)>=3,8=>a[0]>=4&&journal.School(1)>=3,
                9=>journal.School(2)>=3&&journal.School(0)>=3,10=>journal.School(3)>=3&&journal.School(4)>=3,_=>false
            };
        }
        void CycleSeal()
        {
            for(int i=1;i<=Seals.Length;i++)
            {
                int next=(journal.synergy+i)%Seals.Length;
                if(!SealUnlocked(next))continue;
                journal.synergy=next;journal.Write();DrawBuild();return;
            }
        }
        int skillsCast, steelStacks;
        float radiant, steelWindow, shadowCrit, healClock;
        bool glacial;
        void BuildEffects(float dt)
        {
            radiant-=dt;shadowCrit-=dt;steelWindow-=dt;healClock-=dt;
            if(steelWindow<=0)steelStacks=0;
            if(healClock<=0 && journal.weapon==3 && journal.nodes[8]>=2)
            {
                health=Mathf.Min(MaxNow,health+.5f);healClock=1;
            }
        }
        void BuildDodge()
        {
            if(Wearing("esporos_azuis"))for(int i=0;i<4;i++)Mote(hero.position+new Vector3((i-1.5f)*.3f,.35f+i%2*.4f,0),Ink("5AA8FF"),.8f,.2f);
            if(journal.nodes[18]>0)shadowCrit=1.5f;
            if(journal.attributes[2]>=5&&foes.Any(f=>f.windup>0&&Distance(f.body.position,hero.position)<3.5f))
                cooldown-=.5f;
        }
        void SealHit(bool third,bool critical,Opponent foe,float damage)
        {
            switch(journal.synergy)
            {
                case 1 when third:
                    barrier=Mathf.Max(barrier,10);if(foe.hp>0)ApplyFoeStun(foe,.8f);
                    SpellBurst(foe.body.position,new Color(1f,.8f,.25f),3f);
                    foreach(var other in foes.ToArray())if(other!=foe&&other.hp>0&&Distance(other.body.position,foe.body.position)<3f)Damage(other,damage*.4f);
                    break;
                case 2 when third: if(foe.hp>0){ApplyFoeStun(foe,1.4f);Roots(foe,1.4f,new Color(.95f,.75f,.25f));}health=Mathf.Min(MaxNow,health+2);break;
                case 3 when critical&&foe.hp<foe.max*.35f: Damage(foe,damage*.35f);cooldown-=1.2f;break;
                case 6 when foe.slow>0&&foe.burn>0: Damage(foe,damage*1.7f);foe.slow=0;break;
                case 7 when third: foe.mark=4;break;
                case 8 when third: foe.body.position=Move(foe.body.position,Flat(hero.position-foe.body.position).normalized*.9f);break;
                case 9 when foe.stun>0&&foe.burn>0: Schedule(foe.body.position,forward,2.8f,2,.18f,damage*1.5f,true,false);break;
                case 10 when (third||critical): Damage(foe,damage*1.4f);health=Mathf.Min(MaxNow,health+4);break;
            }
        }
        void ApplySpell(int slot,bool ultimate,Vector3 target,float damage)
        {
            Vector3 position=hero.position;
            Vector3 aim=Flat(target-position).normalized;
            switch(slot)
            {
                case 1:
                    glacial=!glacial;
                    Schedule(target,aim,ultimate?3.5f:2.4f,3,.45f,damage,true,false,glacial?StrikeStyle.Ice:StrikeStyle.Fire);
                    if(ultimate)Vortex(target,1.3f);
                    if(ultimate)Schedule(target,aim,3,3,1.3f,damage*.45f,true,false,glacial?StrikeStyle.Ice:StrikeStyle.Fire);
                    foreach(var f in foes.Where(f=>Distance(f.body.position,target)<3))
                    {
                        if(glacial){if(f.burn>0)Damage(f,journal.Damage*journal.Magic*1.2f);if(f.hp>0)ApplyFoeSlow(f,2);}
                        else if(f.hp>0)ApplyFoeBurn(f,3);
                    }
                    break;
                case 2:
                    if(ultimate)
                    {
                        foreach(var f in foes.Where(f=>Distance(f.body.position,target)<4))
                        {
                            f.body.position=Move(f.body.position,Flat(target-f.body.position).normalized*1.2f);
                            if(f.hp>0)ApplyFoeStun(f,1.1f);
                        }
                        Schedule(target,aim,4,4,1.1f,damage,true,false);
                    }
                    else Schedule(position,aim,1.1f,11,.17f,damage,true,true);
                    break;
                case 3:
                    foreach(var f in foes.Where(f=>Distance(f.body.position,target)<3))
                    {if(f.hp>0){ApplyFoeStun(f,1.8f);ApplyFoeBurn(f,3);Roots(f,1.8f,new Color(.36f,.5f,.2f));}}
                    if(ultimate)
                    {
                        for(int i=0;i<6;i++)Schedule(position,Quaternion.Euler(0,i*60,0)*aim,.7f,9,.35f,damage*.72f,true,true,StrikeStyle.Poison);
                        health=Mathf.Min(MaxNow,health+12);VfxHealBurst(hero.position);Sfx("hero_heal",.85f);
                    }
                    else Schedule(target,aim,3,3,.23f,damage,true,false,StrikeStyle.Poison);
                    break;
                case 4:
                    if(ultimate){radiant=6;PlayHero("Charge");}
                    else{Schedule(target,aim,2.4f,2,.30f,damage,true,false,StrikeStyle.Arcane);health=Mathf.Min(MaxNow,health+8*journal.Magic);VfxHealBurst(hero.position);Sfx("hero_heal",.85f);}
                    break;
                case 5:
                    if(ultimate)
                    {
                        invincible=.8f;
                        for(int i=0;i<12;i++)
                        {
                            Schedule(position,aim,4.5f,4,.12f+i*.07f,damage*.155f,true,false);
                            SpawnSwoosh(position+Vector3.up*(i%3*.3f),Quaternion.Euler(0,i*97,0)*aim,2.4f+i%3*.8f,110f,new Color(.75f,.55f,1f,.8f));
                        }
                    }
                    else
                    {
                        var f=foes.Where(e=>Distance(e.body.position,position)<6.5f).OrderBy(e=>Distance(e.body.position,position)).FirstOrDefault();
                        if(f!=null)
                        {
                            for(int i=0;i<8;i++)
                            {
                                var next=Move(hero.position,Flat(f.body.position-hero.position).normalized*.52f);
                                if(next==hero.position||Distance(next,f.body.position)<.9f)break;
                                hero.position=next;
                            }
                            Damage(f,damage);
                        }
                    }
                    break;
                case 6:
                    Schedule(target,aim,ultimate?4.7f:3.2f,3,.30f,damage,true,false);
                    foreach(var f in foes.Where(f=>Distance(f.body.position,target)<3.2f))if(f.hp>0)
                    {
                        ApplyFoeStun(f,1.2f);
                        if(!ultimate){f.broken=5;SpellBurst(f.body.position,new Color(1f,.45f,.3f),1.2f);}
                    }
                    break;
                case 7:
                    for(int i=-2;i<=2;i++)Schedule(position,Quaternion.Euler(0,i*13,0)*aim,.46f,7,.13f,damage*(ultimate?.62f:.46f),true,true);
                    if(ultimate)
                        foreach(var f in foes.Where(f=>Distance(f.body.position,position)<7&&Vector3.Dot(Flat(f.body.position-position).normalized,aim)>.75f))
                            f.push=aim*(f.boss?2f:14f);
                    break;
            }
            if(!ultimate&&journal.nodes[6]>0&&++skillsCast%3==0)
                Schedule(target,aim,2,3,.35f,damage*.5f,true,false);
        }
    }
}
