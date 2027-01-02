using System;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        Vector3 pullCenter;
        float pullTime;
        void BossAttack(Opponent enemy,Vector3 p,Vector3 axis,float damage)
        {
            if (TryCustomBossAttack(enemy, p, axis, damage)) return;
            string move = ConsumePendingBossMove(enemy, p);
            enemy.previous=move;
            float haste=1+(enemy.phase-1)*.13f;
            Vector3 aimed=enemy.aim;
            var room=book.cells.Where(x=>x.area==fighting&&x.c!="o").ToArray();
            var bStyle=StrikeStyleForBossMove(enemy, move);
            int beforeStrikes=strikes.Count;
            switch(move)
            {
                case "tongue":
                    Schedule(p,axis,.9f,8.5f,.75f/haste,damage,false,true,bStyle);break;
                case "nova":
                    Schedule(p,axis,4.2f,4.2f,.95f/haste,damage,false,false,bStyle);break;
                case "quake":
                    for(int i=0;i<3;i++)
                    {
                        Schedule(p,axis,3.2f*(i+1),0,.9f/haste+.5f*i,damage*.9f,false,false,bStyle);
                        strikes[^1].inner=3.2f*i;
                    }
                    break;
                case "rocks":case "rain":
                    for(int i=0;i<5+enemy.phase*2;i++)
                        Schedule(i==0?aimed:SpawnSpot(fighting),axis,1.7f,0,1.05f+.15f*i,damage*.9f,false,false,bStyle);
                    break;
                case "line":
                    for(int i=0;i<6;i++)
                    {
                        int number=enemy.phase==3?2:1;
                        for(int k=0;k<number;k++)
                        {
                            var dir=Quaternion.Euler(0,number==1?0:k==0?-26:26,0)*axis;
                            Schedule(p+dir*(2+2.1f*i),axis,1.35f,0,.6f+.13f*i,damage,false,false,bStyle);
                        }
                    }
                    break;
                case "roots":
                    for(int i=0;i<4+enemy.phase;i++)
                        Schedule(p,Quaternion.Euler(0,i*360f/(4+enemy.phase),0)*axis,.85f,12,1.1f,damage,false,true,bStyle);
                    break;
                case "pull":
                    if (enemy.data.id == "farao")
                    {
                        StartPharaohSandstorm(enemy);
                        Schedule(p,axis,3.4f,0,2.8f,damage*1.15f,false,false,bStyle);
                    }
                    else
                    {
                        pullCenter=p;pullTime=1.35f;Say("As areias puxam você!",1.3f);
                        Schedule(p,axis,3.4f,0,1.5f,damage*1.2f,false,false,bStyle);
                    }
                    break;
                case "grid":
                    foreach(var t in room)
                    {
                        var q=board.Center(t)-Vector3.forward*1.95f;
                        Schedule(q,Vector3.forward,1.95f,3.9f,(t.x+t.z)%2==0?2.6f:1.3f,damage*.9f,false,true,bStyle);
                    }
                    break;
                case "half":
                    int middle=room.Min(t=>t.x)+room.Max(t=>t.x);
                    bool first=aimed.x*2>middle*Board.Cell;
                    foreach(var t in room)
                    {
                        var q=board.Center(t)-Vector3.forward*1.92f;
                        Schedule(q,Vector3.forward,1.92f,3.84f,(t.x*2>middle)==first?1.5f:2.8f,damage,false,true,bStyle);
                    }
                    Say("A página está dobrando!");
                    break;
                case "flood":
                    foreach(var tile in room.OrderBy(_=>UnityEngine.Random.value).Take(Mathf.CeilToInt(room.Length*.42f)))
                        Schedule(board.Center(tile),axis,1.9f,0,1.4f,damage*.5f,false,false,bStyle);
                    Say("O chão ferve!");break;
                case "hop":case "dive":
                    if(!board.Tiles.TryGetValue(Board.Key(aimed),out var land)||land.area!=fighting)aimed=SpawnSpot(fighting);
                    Schedule(aimed,axis,3,0,1.15f/haste,damage,false,false,bStyle);
                    enemy.jumpFrom=p;enemy.jumpTo=aimed;enemy.jumpTime=1.12f/haste;enemy.jumpDuration=enemy.jumpTime;enemy.jumpArc=move=="hop"?4.8f:-2.2f;
                    break;
                case "volley":case "bones":
                    for(int i=-1;i<=1;i++)
                        Schedule(p,Quaternion.Euler(0,i*20,0)*axis,.52f,13,.74f/haste,damage,false,true,bStyle);
                    break;
                case "rush":
                    Schedule(p,axis,1.35f,10,.69f/haste,damage,false,true,bStyle);
                    var target=Move(Move(Move(p,axis*1.8f),axis*1.8f),axis*1.8f);
                    enemy.jumpFrom=p;enemy.jumpTo=target;enemy.jumpTime=.66f/haste;enemy.jumpDuration=enemy.jumpTime;enemy.jumpArc=.25f;
                    break;
                case "sweep":
                    var offset=axis*1.25f;
                    Schedule(p+offset,axis,2.65f,0,.64f/haste,damage,false,false,bStyle);break;
                default:
                    Schedule(p+axis*.55f,axis,3.1f,0,.65f/haste,damage,false,false,bStyle);break;
            }
            bool heavyMove=move is "nova" or "quake" or "slam" or "sweep" or "hop" or "dive" or "pull" or "rush";
            float primaryLead = beforeStrikes < strikes.Count ? strikes[beforeStrikes].delay : EstimateMoveImpactDelay(enemy, move);
            NotifyBossMoveExecuted(enemy, move, primaryLead);
            for(int si=beforeStrikes;si<strikes.Count;si++)
                OnEnemyStrikeScheduled(strikes[si], enemy, move, heavyMove);
            OnBossHeavyMoveMiningRocks(enemy, move);
            TryPlayEnemyAudioHook(enemy, EnemyAudioEvent.Power, move);
        }
    }
}
