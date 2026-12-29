using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        IEnumerator VerifyPlayer()
        {
            captureMode=true;
            journal=new Journal();
            int count=atlas.books.Length;
            for(int i=0;i<count;i++)
            {
                string fault=VerifyBook(i);
                if(fault!=null)
                {
                    Debug.LogError("POCKET SMOKE FAIL "+fault);
                    Application.Quit(1);
                    yield break;
                }
                yield return null;
            }
            Debug.Log("POCKET SMOKE OK "+count);
            Application.Quit();
        }

        string VerifyBook(int index)
        {
            OpenBook(index);
            if(hero==null||board==null||!board.Tiles.ContainsKey(Board.Key(hero.position)))return book.theme+": spawn inválido";
            if (index is 1 or 6)
            {
                if (bridgeRailColliders.Count == 0) return book.theme + ": cordas da ponte sem colisor";
                bool checkedBlock = false;
                foreach (var t in book.cells.Where(c => c.bridge || swampDeckFill.Contains(c.Key)))
                    foreach (var d in Board.Directions)
                    {
                        var nb = t.Key + d;
                        if (!board.Tiles.ContainsKey(nb) || !board.IsEdgeBlocked(t.Key, nb)) continue;
                        Vector3 from = board.Center(t);
                        Vector3 dir = new Vector3(d.x, 0f, d.y);
                        Vector3 stepped = Move(from, dir * 2.4f);
                        if (Board.Key(stepped) == nb)
                            return book.theme + $": atravessou corda lateral ({t.x},{t.z})->({nb.x},{nb.y})";
                        checkedBlock = true;
                        break;
                    }
                if (!checkedBlock) return book.theme + ": nenhuma aresta com corda verificada";
                if (index == 1 && spanOpenSideEdges.Count == 0) return book.theme + ": nenhuma abertura lateral com pilares encontrada";
            }
            if (index is 3 or 4)
            {
                if (book.cells.Length < 3000) return book.theme + $": mapa pequeno demais ({book.cells.Length} células)";
                float minY = book.cells.Min(c => board.Center(c).y);
                float maxY = book.cells.Max(c => board.Center(c).y);
                if (maxY - minY < 3.0f) return book.theme + $": relevo de dunas fraco ({maxY - minY:0.0}m)";
            }
            Vector2Int spawn = Board.Key(hero.position);
            for(int q=0;q<book.quests.Length;q++)
            {
                var definition=book.quests[q];
                if(GateOpen(definition.opens))return book.theme+": portão sem requisitos";
            }

            for(int q=0;q<book.quests.Length;q++)
            {
                var definition=book.quests[q];
                Complete(definition.source);
                var relic=items.Find(x=>x.kind=="relíquia"&&x.id==q);
                var altar=items.Find(x=>x.kind=="pedestal"&&x.id==q);
                if(relic==null||altar==null)return book.theme+": relíquia ou pedestal ausente";
                if (HasMacroTerrain)
                {
                    var reached = MacroWalkable(spawn, GateOpen);
                    if (!reached.Contains(Board.Key(relic.position)) || !reached.Contains(Board.Key(altar.position)) ||
                        GateOpen(definition.opens) || reached.Contains(book.areas[definition.opens].anchor.Key))
                        return book.theme + ": rota da relíquia " + q + " inacessível ou selo contornável";
                }
                hero.position=relic.position;
                var selected=NextInteractable();
                if(selected!=relic)
                    return book.theme+": relíquia interceptada por "+(selected?.kind??"nenhum objeto");
                UseNearest();
                hero.position=altar.position;
                selected=NextInteractable();
                if(selected!=altar)
                    return book.theme+": pedestal interceptado por "+(selected?.kind??"nenhum objeto");
                UseNearest();
            }
            int sealedBoss=Array.FindIndex(book.areas,z=>z.type=="chefe");
            if(mandatory==null||GateOpen(sealedBoss)||HasMacroTerrain&&MacroWalkable(spawn,GateOpen).Contains(book.areas[sealedBoss].anchor.Key))
                return book.theme+": missão obrigatória não segura o chefe";
            CompleteMission(mandatory);
            if(book.quests.Any(q=>!GateOpen(q.opens)))return book.theme+": portão ficou fechado";
            int bossZone=Array.FindIndex(book.areas,z=>z.type=="chefe");
            if (HasMacroTerrain && !MacroWalkable(spawn, GateOpen).Contains(book.areas[bossZone].anchor.Key))
                return book.theme + ": chefe inalcançável depois dos selos";
            hero.position=ZoneCenter(bossZone);currentArea=bossZone;
            UpdateProgress(.05f);
            var boss=foes.Find(f=>f.boss);
            if(boss==null||boss.data.id!=book.boss)return book.theme+": chefe não entrou";
            Damage(boss,boss.hp*.40f);
            UpdateFoes(.05f);
            if(boss.phase!=2)return book.theme+": fase do chefe não avançou";
            for(int generation=0;generation<3&&foes.Any(f=>f.hp>0);generation++)
                foreach(var foe in foes.ToArray())Damage(foe,foe.hp+1);
            foes.RemoveAll(f=>f.hp<=0);
            UpdateProgress(.05f);
            if(!cleared.Contains(bossZone))return book.theme+": vitória do chefe não registrada";
            var portal=items.Find(item=>item.kind=="portal");
            if(portal==null)return book.theme+": portal ausente";
            if (HasMacroTerrain && !MacroWalkable(spawn, GateOpen).Contains(Board.Key(portal.position)))
                return book.theme + ": portal inalcançável depois do chefe";
            hero.position=portal.position;UseNearest();
            if(!won)return book.theme+": portal não selou o livro";
            Debug.Log("POCKET SMOKE BOOK "+book.theme);
            return null;
        }
    }
}
