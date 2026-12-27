using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        Interactive[] plateOrder;
        Interactive lastPlate;
        int puzzleArea=-1, plateIndex;
        float plateTime;
        Vector3 rideFrom,rideTo;
        float rideTime,rideDuration,rideArc;
        GameObject rideVehicle;

        void LearnPlates(int area)
        {
            if(puzzleArea==area)return;
            puzzleArea=area;plateIndex=0;lastPlate=null;plateTime=0;
            plateOrder=items.Where(x=>x.area==area&&x.kind=="placa")
                .OrderBy(_=>UnityEngine.Random.value).Take(4).ToArray();
            Say("Observe a ordem das luzes. Pare sobre cada placa.",4);
        }
        void UpdatePlates(float dt)
        {
            if(plateOrder==null||plateIndex>=plateOrder.Length)return;
            int flash=Mathf.FloorToInt(areaClock/.65f)%(plateOrder.Length+2);
            for(int i=0;i<plateOrder.Length;i++)
                plateOrder[i].model.GetComponentInChildren<Renderer>().sharedMaterial=
                    MaterialFor(Ink(i<plateIndex?"F2B632":i==flash?"7FE4FF":"A79F9A"));
            var standing=plateOrder.FirstOrDefault(p=>Distance(hero.position,p.position)<1.0f&&
                Mathf.Abs(hero.position.y-p.position.y)<.9f);
            if(standing==null){lastPlate=null;plateTime=0;return;}
            if(standing==lastPlate)return;
            plateTime+=dt;
            if(plateTime<.4f)return;
            PressPlate(standing);
        }
        void PressPlate(Interactive standing)
        {
            if(plateOrder==null||plateIndex>=plateOrder.Length||standing==lastPlate)return;
            int index=System.Array.IndexOf(plateOrder,standing);
            if(index<plateIndex)return;
            lastPlate=standing;plateTime=0;
            if(index==plateIndex)
            {
                plateIndex++;Sfx("ui_coin");
                if(plateIndex==plateOrder.Length)
                {
                    foreach(var plate in items.Where(x=>x.area==puzzleArea&&x.kind=="placa"))plate.used=true;
                    Say("Sequência correta");
                }
                return;
            }
            plateIndex=0;
            Schedule(hero.position,forward,2.2f,2,.7f,9*DamageScale*book.dmg,false,false);
            Say("Ordem errada. Observe e tente de novo.");
        }

        void Travel(Vector3 destination,bool cart)
        {
            rideFrom=hero.position;rideTo=destination;
            rideTime=0;rideDuration=cart?1.20f:.65f;rideArc=cart ? .72f:3.7f;
            invincible=rideDuration+.4f;
            if(cart)
                rideVehicle=Box("Carrinho",hero.position+Vector3.down*.3f,new Vector3(1,.6f,1.5f),Ink("8A6A53"),world);
            Sfx(cart?"scene_door":"hero_charge");
        }

        bool UpdateRide(float dt)
        {
            if(rideDuration<=0)return false;
            rideTime+=dt;
            float t=Mathf.Clamp01(rideTime/rideDuration);
            hero.position=Vector3.Lerp(rideFrom,rideTo,t)+Vector3.up*(Mathf.Sin(Mathf.PI*t)*rideArc);
            if(rideVehicle)rideVehicle.transform.position=hero.position+Vector3.down*.32f;
            if(t>=1){rideDuration=0;if(rideVehicle)Destroy(rideVehicle);rideVehicle=null;}
            return true;
        }
    }
}
