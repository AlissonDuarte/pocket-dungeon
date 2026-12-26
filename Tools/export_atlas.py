import ast
import json
import pathlib
import re
import shutil
import sys
import tokenize
import io

origin = pathlib.Path(sys.argv[1]).resolve()
project = pathlib.Path(__file__).resolve().parents[1]
output = project / "Assets/Resources/Pocket"
output.mkdir(parents=True, exist_ok=True)

def gd_value(path, key, prefixes=None):
    text = (origin / "scripts" / path).read_text(encoding="utf-8")
    tail = text.split(f"const {key} := ", 1)[1]
    tokens = tokenize.generate_tokens(io.StringIO(tail).readline)
    depth = 0
    result = []
    for token in tokens:
        if token.type == tokenize.COMMENT:
            continue
        value = token.string
        if value in ("[", "{"):
            depth += 1
        if value in ("]", "}"):
            depth -= 1
        if token.type == tokenize.NAME:
            value = {"true": "True", "false": "False", "null": "None",
                     **{k:repr(v) for k,v in (prefixes or {}).items()}}.get(value,value)
        result.append(value)
        if depth == 0 and value in ("]", "}"):
            break
    expression = " ".join(result)
    expression = re.sub(r'''("[^"]*"|'[^']*')\s*\+\s*("[^"]*"|'[^']*')''',
                        lambda m: repr(ast.literal_eval(m[1]) + ast.literal_eval(m[2])), expression)
    return ast.literal_eval(expression)

dirs = dict(n=(0,-1),s=(0,1),w=(-1,0),e=(1,0))
opposite = dict(n="s",s="n",e="w",w="e")
uphill = dict(zip("^v<>","nswe"))
mirror = str.maketrans("ewEW<>", "weWE><")
add = lambda a,b: (a[0]+b[0],a[1]+b[1])
sub = lambda a,b: (a[0]-b[0],a[1]-b[1])

def port(rows, side):
    w,h=max(map(len,rows)),len(rows)
    def rank(p):
        x,y=p
        return 100*dict(w=x,e=w-1-x,n=y,s=h-1-y)[side] + abs(y-(h-1)/2 if side in "ew" else x-(w-1)/2)
    return min(((x,y) for y,row in enumerate(rows) for x,c in enumerate(row) if c not in " oGCs"),key=rank)

def layout(book, graph, common):
    areas, cells, joins = [], {}, {}
    flip=book["flip"]
    indices={}
    def join(a,b,gate=-1):
        joins[tuple(sorted((a,b)))]=dict(a=a,b=b,gate=gate)
    def put(p,cell):
        if p in cells:
            raise ValueError(f"{book['theme']} overlap at {p}")
        cells[p]=cell
    def stamp(key, at, level, side, parent):
        d={**common.get(key,{}), **book["areas"].get(key,{})}
        rows=d["map"]
        if flip:
            rows=[row[::-1].translate(str.maketrans("<>","><")) for row in rows]
        entry=port(rows,side) if side else (0,0)
        cell=rows[entry[1]][entry[0]]
        base=level-(int(cell) if cell.isdigit() else 0)
        idx=len(areas)
        indices[key]=idx
        area=dict(key=key, name=d.get("name",key), type=d.get("type","combate"), parent=parent,
                  entry=at, origin=sub(at,entry), rows=rows, **{k:v for k,v in d.items() if k not in ("name","type","map","waves")})
        area["waves"]=[{"kinds": wave} for wave in d.get("waves",[])]
        areas.append(area)
        stairs=[]
        for y,row in enumerate(rows):
            for x,c in enumerate(row):
                if c==" ": continue
                p=add(area["origin"],(x,y))
                up=uphill.get(c,"")
                put(p,dict(c=c,low=base+(int(c) if c.isdigit() else 0),up=up,area=idx,bridge=False))
                if up: stairs.append(p)
        for p in stairs:
            cells[p]["low"]=cells[add(p,dirs[opposite[cells[p]["up"]]])]["low"]
    stamp("inicio",(0,0),0,"",-1)
    for source,key,path,*override in graph["links"]:
        idx=indices[source]
        a=areas[idx]
        if flip: path=path.translate(mirror)
        bridge=path.startswith("=")
        path=path.removeprefix("=")
        start=port(a["rows"],path.lstrip("-")[0].lower())
        if override:
            x,y=override[0]
            start=(len(a["rows"][y])-1-x if flip else x,y)
        at=add(a["origin"],start)
        first=at
        edge=None
        down=False
        level=cells[at]["low"]
        for ch in path:
            if ch=="-":
                down=True
                continue
            d=ch.lower()
            stair=down or ch!=d
            dest=add(at,dirs[d])
            if down: level-=1
            put(dest,dict(c=".",low=level,up=(opposite[d] if down else d) if stair else "",area=-1,bridge=bridge))
            join(at,dest)
            if edge is None: edge=(first,dest)
            if stair and not down: level+=1
            down=False
            at=dest
        end=add(at,dirs[d])
        stamp(key,end,level,opposite[d],idx)
        join(at,end)
        join(*edge,gate=indices[key])
    low=(min(p[0] for p in cells),min(p[1] for p in cells))
    def normal(p): return tuple(v-l+1 for v,l in zip(p,low))
    def point(p): return dict(zip(("x","z"),normal(p)))
    quests=[dict(source=indices[a],pedestal=indices[b],opens=indices[c],item=item)
            for (a,b,c),item in zip(graph["quests"], book["items"],strict=True)]
    for a in areas:
        i=indices[a["key"]]
        a["entry"]=point(a["entry"])
        a.pop("rows")
        a.pop("origin")
        a["optional"]=a["type"] in ("bau","jaulas") and all(q["source"]!=i for q in quests)
    return dict(**{k:v for k,v in book.items() if k not in ("areas","flip","graph","items")},
                areas=areas,cells=[{**point(p),**value} for p,value in sorted(cells.items())],
                joins=[dict(a=point(j["a"]),b=point(j["b"]),gate=j["gate"]) for j in joins.values()],
                quests=quests,jumps=[dict(source=indices[a],destination=indices[b]) for a,b in graph.get("jumps",[])])

prefixes=dict(KIT="res://assets/dungeon/",SWAMP="res://assets/swamp/",W="res://assets/worlds/",
              BITS="res://assets/bits/",HEX="res://assets/hex/",SKEL="res://assets/skeletons/Skeleton_",
              WEAPON="res://assets/weapons/Skeleton_")
books=[layout(b,gd_value("books.gd","GRAPHS")[b["graph"]],gd_value("books.gd","COMMON"))
       for b in gd_value("books.gd","LIST")]
names=gd_value("game.gd","BOOKS")
for b,n in zip(books,names,strict=True):
    b["title"]=n[0] if isinstance(n,list) else n.get("name",n.get("title",b["theme"])) if isinstance(n,dict) else n
enemies=gd_value("enemy.gd","KINDS",prefixes)
bosses=gd_value("book_boss.gd","TABLE",prefixes)
bosses["rei"]=dict(title="Rei Esqueleto",model=prefixes["SKEL"]+"Warrior.glb",hp=2200,dmg=17,
                  speed=2.6,scale=1.9,radius=.85,near=["sweep","slam","quake"],far=["rush","bones","rain"],
                  p2=["bones"],p3=["quake","nova"],helpers=[["minion","minion"],["minion","minion","mago"]])
for boss in bosses.values():
    boss["helpers"]=[{"kinds": items} for items in boss["helpers"]]
themes=gd_value("themes.gd","ALL",prefixes)
def props(values):
    return [dict(model=x[0],scale=x[1] if len(x)>1 and isinstance(x[1],(int,float)) else 1)
            if isinstance(x,list) else dict(model=x,scale=1)
            for x in values if isinstance(x,str) or (isinstance(x,list) and x and isinstance(x[0],str))]
for theme in themes.values():
    for key in ("props","edge_props","rim_deco","ground_deco","hub_pillars","trees","vista_far","landmark_props","vista_props","corner_props"):
        if isinstance(theme.get(key),list):
            theme[key]=props(theme[key])
    if isinstance(theme.get("area_props"),dict):
        theme["zoneProps"]=[dict(zone=key,props=props(value)) for key,value in theme["area_props"].items() if isinstance(value,list)]
content=dict(books=books,enemies=[dict(id=k,**v) for k,v in enemies.items()],
             bosses=[dict(id=k,**v) for k,v in bosses.items()],themes=[dict(id=k,**v) for k,v in themes.items()],
             gear=gd_value("game.gd","GEAR"))
from compose_geography import regenerate
for book in books:
    regenerate(book)
(output / "Atlas.json").write_text(json.dumps(content,ensure_ascii=False,indent=1),encoding="utf-8")
for path in (origin/"assets/sfx").glob("*.wav"):
    target=output/"Audio"/path.name
    target.parent.mkdir(exist_ok=True)
    shutil.copy2(path,target)
print("Mapas:",[(x["theme"],len(x["cells"])) for x in books])
