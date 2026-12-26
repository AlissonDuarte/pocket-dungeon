using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PocketDungeon
{
    public sealed partial class PocketGame
    {
        PocketDungeon.Art.BookArtProfile artProfile;
        Material primarySurface, secondarySurface;
        void Lighting(Theme look)
        {
            view.clearFlags=CameraClearFlags.SolidColor;
            view.backgroundColor=Ink(look?.sky??"1D172D");
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=Ink(look?.ambient??"AD94BD")*.7f;
            RenderSettings.fog=look!=null;
            RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogColor=Color.Lerp(view.backgroundColor,Ink(look?.ambient??"AD94BD"),.35f);
            fogDistance=look?.id=="floresta" ? .040f:.020f;
            RenderSettings.fogDensity=fogDistance;
            var sun=new GameObject("Luz principal",typeof(Light)).GetComponent<Light>();
            sun.transform.SetParent(world);sun.transform.rotation=Quaternion.Euler(48,-37,0);
            sun.type=LightType.Directional;sun.color=Ink(look?.sun??"FFE1AF");
            sun.intensity=look==null?1.05f:Mathf.Max(.55f,look.sun_energy)*1.17f;
            sun.shadows=LightShadows.Soft;
            var volume=new GameObject("Pós-processamento",typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetParent(world);volume.isGlobal=true;
            var bloom=volume.profile.Add<Bloom>(true);bloom.threshold.Override(1.18f);bloom.intensity.Override(.20f);
            var color=volume.profile.Add<ColorAdjustments>(true);color.contrast.Override(9);color.saturation.Override(6);
            view.GetUniversalAdditionalCameraData().renderPostProcessing=true;
            artProfile=look==null?null:Resources.Load<PocketDungeon.Art.BookArtProfile>(
                $"Pocket/Profiles/Book{selectedBook+1:00}_{look.id}_ArtProfile");
            primarySurface=secondarySurface=null;
            if(!artProfile)return;
            PocketDungeon.Art.BookArtApplier.Apply(artProfile,sun,view,volume);
            primarySurface=Resources.Load<Material>("Pocket/Surfaces/M_"+artProfile.primaryTexturePrefix);
            secondarySurface=Resources.Load<Material>("Pocket/Surfaces/M_"+artProfile.secondaryTexturePrefix);
            fogDistance=artProfile.fogDensity;
            if(selectedBook==0)
            {
                sun.intensity*=.68f;
                color.postExposure.Override(-.48f);
            }
        }

        void BuildMap()
        {
            Lighting(theme);
            var staticRoot=new GameObject("Geometria modular").transform;staticRoot.SetParent(world);
            var rng=new System.Random(778+selectedBook*211);
            foreach(var t in book.cells)
            {
                var center=board.Center(t);
                bool incline=!string.IsNullOrEmpty(t.up);
                Color floor=Ink(t.c switch {"x"=>"4A633B","m"=>"584433","i"=>"6C9CB4","q"=>"B98A4D","a"=>"B04224","b"=>"893322",_=>theme.cliff});
                if(incline)
                {
                    Vector2Int rise=Board.Rise(t);
                    var platform=Box("Rampa",center+Vector3.down*.24f,new Vector3(4.04f,.40f,4.04f),floor,staticRoot);
                    platform.transform.rotation=Quaternion.FromToRotation(Vector3.up,new Vector3(-rise.x*.5f,1,-rise.y*.5f).normalized);
                }
                else if(t.bridge)
                {
                    for(int i=0;i<5;i++)Box("Tábua",center+new Vector3(0,-.17f,(i-2)*.8f),new Vector3(3.98f,.34f,.77f),Ink("816348"),staticRoot);
                }
                else
                {
                    var slab=Box("Base",center+Vector3.down*.62f,new Vector3(4.03f,1.13f,4.03f),floor,staticRoot);
                    var surface=t.c is "m" or "x" or "i" or "q" or "a" or "b"?secondarySurface:primarySurface;
                    if(surface)slab.GetComponent<Renderer>().sharedMaterial=surface;
                    if(t.c=="R")
                    {
                        var sigil=Primitive(PrimitiveType.Cylinder,"Runa",center+Vector3.up*.006f,
                            new Vector3(2.4f,.04f,2.4f),Ink(theme.flame)*.72f,staticRoot);
                        sigil.GetComponent<Renderer>().receiveShadows=false;
                    }
                }
                bool edge=false;
                foreach(var d in Board.Directions)
                {
                    var neighbor=t.Key+d;
                    if(board.Connected(t.Key,neighbor))continue;
                    edge=true;
                    var outward=new Vector3(d.x,0,d.y);
                    var side=center+outward*2;
                    bool wall=theme.style!="aberto" && (!board.Tiles.ContainsKey(neighbor)||selectedBook==0);
                    if(wall)
                    {
                        float height=selectedBook==0?1.4f:1.06f;
                        var ledge=Box("Muralha",side+Vector3.up*(height*.5f-.06f),
                            new Vector3(d.x!=0 ? .43f:4,height,d.y!=0 ? .43f:4),Ink(theme.cliff)*.65f,staticRoot);
                        if(primarySurface)ledge.GetComponent<Renderer>().sharedMaterial=selectedBook==2?secondarySurface??primarySurface:primarySurface;
                        Box("Beiral",side+Vector3.up*(height-.035f),new Vector3(d.x!=0 ? .60f:4.08f,.15f,d.y!=0 ? .60f:4.08f),
                            Ink(theme.cliff)*.59f,staticRoot);
                        if(rng.NextDouble()<.12)
                            Model("dungeon/pillar_decorated",side+outward*.19f,staticRoot,2.25f,rng.Next(4)*90,maxFootprint:1.15f);
                    }
                    else if(rng.NextDouble()<.27)
                        Box("Estrato",side+outward*.38f+Vector3.down*.75f,new Vector3(d.x!=0 ? .82f:3.8f,1.6f,d.y!=0 ? .82f:3.8f),floor*.73f,staticRoot);
                }
                if(t.c=="o"&&!Model(book.areas[t.area].pillar??theme.pillar,center,staticRoot,2.45f,0,maxFootprint:1.42f))
                    Box("Pilar",center+Vector3.up*1.4f,new Vector3(1.25f,2.8f,1.25f),floor,staticRoot);
                if(edge && t.c=="." && rng.NextDouble()<.26)
                {
                    var list=theme.edge_props?.Length>0?theme.edge_props:theme.props;
                    if(list?.Length>0)
                    {
                        var prop=list[rng.Next(list.Length)];
                        var border=Board.Directions.First(d=>!board.Connected(t.Key,t.Key+d));
                        Vector3 edgePos=center+new Vector3(border.x,0,border.y)*1.68f;
                        Model(prop.model,edgePos,staticRoot,Mathf.Clamp(prop.scale,.55f,1.85f),rng.Next(360),maxFootprint:1.5f);
                    }
                }
                BuildFeature(t,center);
                if(selectedBook==0&&edge&&t.c=="."&&rng.NextDouble()<.055)
                {
                    Model("dungeon/torch_lit",center+new Vector3(1.35f,0,1.35f),staticRoot,1.7f,0,maxFootprint:.72f);
                    Glow(center+new Vector3(1.35f,1.8f,1.35f),Ink("FF9D52"),7,3.4f);
                }
            }
            foreach(var link in book.joins.Where(l=>l.gate>=0))
            {
                var a=board.Center(link.a);var b=board.Center(link.b);
                var p=(a+b)*.5f;var side=Flat(b-a).normalized;
                Model(theme.arch??"bits/arch",p,staticRoot,3.1f,Vector3.SignedAngle(Vector3.forward,side,Vector3.up),maxFootprint:4.4f);
                var gate=Box("Portão",p+Vector3.up*1.35f,new Vector3(side.x!=0 ? .22f:3.7f,2.7f,side.z!=0 ? .22f:3.7f),Ink("483332"),world);
                gates[link.gate]=gate;gate.SetActive(!GateOpen(link.gate));
            }
            for(int i=0;i<book.quests.Length;i++)
            {
                var q=book.quests[i];
                var t=book.cells.Where(p=>p.area==q.pedestal&&p.c==".").OrderBy(p=>(p.Key-book.areas[q.pedestal].entry.Key).sqrMagnitude)
                    .Skip(3+i).FirstOrDefault();
                if(t!=null)AddItem("pedestal",board.Center(t),q.pedestal,i,"worlds/pedestal",Ink("A9834F"));
            }
            foreach(var jump in book.jumps)
                AddItem("salto",ZoneCenter(jump.source)+new Vector3(1.45f,0,-1.45f),jump.source,jump.destination,null,Ink("9E7FE3"));
            AddLandforms(rng,staticRoot);
            PopulateRoomLandmarks(staticRoot);
            StaticBatchingUtility.Combine(staticRoot.gameObject);
        }

        void PopulateRoomLandmarks(Transform scenery)
        {
            for(int index=0;index<book.areas.Length;index++)
            {
                var zone=book.areas[index];
                var center=ZoneCenter(index);
                var candidates=book.cells.Where(t=>t.area==index&&t.c=="."&&string.IsNullOrEmpty(t.up))
                    .OrderByDescending(t=>Distance(board.Center(t),center)).ToArray();
                if(candidates.Length<2)continue;
                var set=theme.zoneProps?.FirstOrDefault(p=>p.zone==zone.key)?.props;
                if(set==null||set.Length==0)set=theme.hub_pillars?.Length>0&&zone.key=="hub"?theme.hub_pillars:theme.props;
                if(set==null||set.Length==0)continue;
                var used=new List<Vector3>();
                int limit=zone.key=="hub"?6:3;
                for(int i=0;i<candidates.Length&&used.Count<limit;i++)
                {
                    var tile=candidates[i];
                    var p=board.Center(tile);
                    if(used.Any(x=>Distance(x,p)<5)||items.Any(x=>Distance(x.position,p)<2.1f)
                        ||book.joins.Any(x=>x.a.Key==tile.Key||x.b.Key==tile.Key))continue;
                    var prop=set[(index+used.Count)%set.Length];
                    if(Model(prop.model,p,scenery,Mathf.Clamp(prop.scale,1.05f,2.65f),i*45,maxFootprint:2.4f))used.Add(p);
                }
                if(used.Count>0 && (index%2==0||zone.key=="hub"))
                {
                    Vector3 anchor=used[0]+new Vector3(.85f,0,.55f);
                    string beacon=theme.beacon_item??"dungeon/torch_lit";
                    Model(beacon,anchor,scenery,1.45f,0,maxFootprint:1.05f);
                    Glow(anchor+Vector3.up*1.8f,Ink(theme.beacon_color??theme.flame),7.4f,2.7f);
                }
            }
        }

        void AddLandforms(System.Random rng,Transform parent)
        {
            mapBounds[0]=new Vector3(book.cells.Min(t=>t.x)*4,0,book.cells.Min(t=>t.z)*4);
            mapBounds[1]=new Vector3(book.cells.Max(t=>t.x)*4,0,book.cells.Max(t=>t.z)*4);
            Vector3 mid=(mapBounds[0]+mapBounds[1])*.5f;
            if(selectedBook!=0)
            {
                Color tint=Ink(selectedBook switch {1=>"263B2B",2=>"383139",3=>"7E5B39",4=>"577E93",5=>"293331",6=>"692619",_=>"2F254B"});
                Box("Horizonte",mid+Vector3.down*4.5f,new Vector3(200,.85f,200),tint,parent);
                var types=theme.vista_far?.Length>0?theme.vista_far:theme.trees?.Length>0?theme.trees:theme.props;
                if(types?.Length>0)
                    for(int i=0;i<64;i++)
                    {
                        var p=new Vector3(Mathf.Lerp(mapBounds[0].x-13,mapBounds[1].x+13,(float)rng.NextDouble()),-3.8f,
                            Mathf.Lerp(mapBounds[0].z-13,mapBounds[1].z+13,(float)rng.NextDouble()));
                        if(book.cells.Any(t=>(t.Key-Board.Key(p)).sqrMagnitude<9))continue;
                        var prop=types[rng.Next(types.Length)];
                        Model(prop.model,p,parent,2.5f+(float)rng.NextDouble()*2,rng.Next(360),maxFootprint:5.8f);
                    }
            }
        }

        void BuildFeature(Tile t,Vector3 p)
        {
            if(t.area<0)return;
            switch(t.c)
            {
                case "C":AddItem("baú",p,t.area,0,"dungeon/chest",Ink("D8A66D"));break;
                case "L":AddItem("placa",p,t.area,0,null,Ink("9485B6"));break;
                case "A":if(book.areas[t.area].type=="jaulas")AddItem("alavanca",p,t.area,0,null,Ink("AF977B"));break;
                case "G":AddItem("jaula",p,t.area,0,"worlds/bars",Ink("6F6676"));break;
                case "B":AddItem("fogueira",p,t.area,0,"dungeon/torch_lit",Ink(theme.flame)); Glow(p+Vector3.up*1.3f,Ink(theme.flame),5,2.3f);break;
                case "W":AddItem("fonte",p,t.area,0,"dungeon/fountain",Ink("6DC5CE"));break;
                case "O":AddItem("portal",p,t.area,0,theme.arch??"bits/arch",Ink("BA8BE4"));break;
                case "T":case "t":AddItem("carrinho",p,t.area,t.c=="T"?1:0,null,Ink("886B49"));break;
            }
        }

        Vector3 ZoneCenter(int i)
        {
            var cells=book.cells.Where(t=>t.area==i&&t.c!="o").ToArray();
            var preferred=cells.FirstOrDefault(t=>t.c=="X");
            if(preferred!=null)return board.Center(preferred);
            Vector3 mid=Vector3.zero;
            foreach(var t in cells)mid+=board.Center(t);
            mid/=cells.Length;
            return board.Center(cells.OrderBy(t=>Distance(board.Center(t),mid)).First());
        }

        GameObject Model(string key,Vector3 position,Transform parent,float size,float yaw,bool fitFootprint=false,float maxFootprint=float.PositiveInfinity)
        {
            if(string.IsNullOrWhiteSpace(key))return null;
            key=key.Replace("res://assets/","").Replace(".gltf","").Replace(".glb","");
            if(!models.TryGetValue(key,out var asset))models[key]=asset=Resources.Load<GameObject>("Pocket/Models/"+key);
            if(!asset)return null;
            var result=Instantiate(asset,position,Quaternion.Euler(0,yaw,0)*asset.transform.localRotation,parent);
            result.name=asset.name;
            foreach(var hidden in result.GetComponentsInChildren<Renderer>(true))
                if(hidden.name.IndexOf("Icosphere",StringComparison.OrdinalIgnoreCase)>=0)
                    hidden.gameObject.SetActive(false);
            var rs=result.GetComponentsInChildren<Renderer>();
            if(rs.Length==0)return result;
            ApplyModelSurfaces(key,rs);
            Bounds bounds=rs[0].bounds;
            foreach(var r in rs)
            {
                bounds.Encapsulate(r.bounds);
                if(parent.name=="Geometria modular")r.gameObject.isStatic=true;
            }
            float denom=fitFootprint?Mathf.Max(bounds.size.x,bounds.size.z):bounds.size.y;
            if(denom>.001f)
            {
                float horizontal=Mathf.Max(bounds.size.x,bounds.size.z);
                float scale=Mathf.Min(size/denom,maxFootprint/Mathf.Max(horizontal,.01f));
                result.transform.localScale*=scale;
                var adjust=position-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                result.transform.position+=adjust*scale;
            }
            return result;
        }
        GameObject Box(string name,Vector3 p,Vector3 size,Color color,Transform parent)
            =>Primitive(PrimitiveType.Cube,name,p,size,color,parent);
        GameObject Primitive(PrimitiveType type,string name,Vector3 p,Vector3 size,Color color,Transform parent)
        {
            var result=GameObject.CreatePrimitive(type);result.name=name;
            result.transform.SetParent(parent);result.transform.position=p;result.transform.localScale=size;
            Destroy(result.GetComponent<Collider>());
            result.GetComponent<Renderer>().sharedMaterial=MaterialFor(color);
            if(parent.name=="Geometria modular")result.isStatic=true;
            return result;
        }
        Material MaterialFor(Color color)
        {
            string key=ColorUtility.ToHtmlStringRGBA(color);
            if(!materials.TryGetValue(key,out var mat))
            {
                mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=color};
                mat.SetFloat("_Smoothness",.22f);
                materials[key]=mat;
            }
            return mat;
        }
        void Glow(Vector3 p,Color color,float range,float intensity)
        {
            var light=new GameObject("Lume",typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(world);light.transform.position=p;
            light.type=LightType.Point;light.color=color;light.range=range;light.intensity=intensity;
        }
    }
}
