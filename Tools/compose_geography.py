"""Deterministic site plans for books 2–8. The exported Cripta is untouched."""
from collections import deque
from math import cos, hypot, sin

DIRECTIONS = ((1, 0), (0, 1), (-1, 0), (0, -1))
UP = dict(zip(DIRECTIONS, "eswn"))
RISERS = {name: direction for direction, name in UP.items()}
MARKERS = frozenset("PCBKRAXGLOWTt")

# In quest-index order. These points identify encounters, not separate rooms.
SITES = {
    "pantano": [(-18, 6), (-10, 2), (-6, 12), (3, 13), (1, 4), (11, 10),
                (-7, -7), (1, -12), (-15, -7), (9, -4), (17, 0), (18, -7)],
    "minas": [(-23, 0), (-14, 0), (-17, 11), (-4, 0), (4, 0), (15, 10),
              (22, 5), (-4, -13), (6, -12), (15, -12), (23, -11)],
    "areias": [(0, 23), (0, 14), (-10, 15), (0, 5), (10, 14), (9, 3),
               (0, -6), (-13, -8), (10, -11), (2, -18), (12, -20)],
    "gelo": [(-22, 4), (-16, 0), (-15, 10), (-5, 0), (5, 0), (11, 10),
             (17, 9), (-6, -10), (4, -12), (14, -9), (21, -4)],
    "floresta": [(-19, -8), (-11, -4), (-11, 8), (-16, 14), (-1, -9), (6, -13),
                 (0, 1), (7, 10), (-4, 13), (10, -2), (16, 5), (18, 10)],
    "vulcao": [(-16, 16), (-10, 13), (-1, 18), (6, 11), (15, 14), (6, 1),
               (14, -3), (2, -3), (-10, -3), (-10, -15), (4, -16)],
    "torre": [(0, 22), (12, 20), (21, 11), (17, -14), (7, -22), (-7, -22),
              (-20, -12), (-23, 0), (-13, 19), (0, 13), (-10, 5), (0, 0)],
}


def add(a, b):
    return a[0] + b[0], a[1] + b[1]


def point(p):
    return dict(x=p[0], z=p[1])


def noise(x, z):
    return sin(x * .46 + z * .19) + .7 * cos(z * .64 - x * .27) + .35 * sin(z * 1.7 + x * 1.3)


def river(x):
    return (7 + 2.3 * sin(x * .115), -8 + 2.6 * sin(x * .109 + .8))


def terrain(theme, x, z):
    r = hypot(x, z)
    n = noise(x, z)
    if theme == "pantano":
        if hypot(x / 24, z / 16) > 1 + n * .06:
            return
        deck = (abs(z - round(3 * sin(x * .15) + 2)) == 0 and -19 <= x <= 17
                or abs(x - round(-7 + 2 * sin(z * .31))) == 0 and -12 <= z <= 12
                or abs(z - round(-6 + 2 * sin(x * .21))) == 0 and -13 <= x <= 15)
        return ("m", 0, "", deck)
    if theme == "minas":
        # Main rail and galleries form a mesh. The northernmost and southernmost spurs end in rock.
        if abs(x) > 26 or abs(z) > 17:
            return
        lateral = abs(z) <= 1 or abs(z - 10) <= 1 and -21 <= x <= 23 or abs(z + 12) <= 1 and -12 <= x <= 25
        shafts = any(abs(x - branch) <= 1 and bottom <= z <= top for branch, bottom, top in
                     [(-20, -5, 14), (-11, -12, 10), (-3, -16, 10), (5, -12, 14), (14, -15, 10), (22, -12, 13)])
        near_chamber = any(abs(x-a) + abs(z-b) * 1.1 < 3.5 + n * .25 for a,b in SITES[theme])
        if not (lateral or shafts or near_chamber):
            return
        level, rise = (0, "") if z < -8 else (0, "s") if z == -8 else (1, "s") if z == -7 else (2, "") if z < 6 else (2, "s") if z == 6 else (3, "")
        return ("r" if z == 0 else ".", level, rise, False)
    if theme == "areias":
        if z >= 0:
            if z > 26:
                return
            width = 13 if 0 <= z <= 18 else 5 if 19 <= z <= 20 else 8
            if abs(x) > width:
                return
            pillars = abs(x) in (4, 9) and z in (4, 8, 12, 16) or abs(x) == 5 and z in (22, 25)
            return ("o" if pillars else ".", 0, "", False)
        if hypot((x-1) / 21, (z+9) / 15) > 1 + n * .045:
            return
        return ("q" if (sin(x*.37 + z*.4) + cos(z*.73 - x*.28) > .56) else ".", 0, "", False)
    if theme == "gelo":
        if hypot((x+1) / 27, z / 15.8) > 1 + n * .042:
            return
        lake = hypot(x / 21, (z + 1) / 9) < 1 + n * .055
        return ("i" if lake else ".", 0, "", False)
    if theme == "floresta":
        if hypot((x+1) / 25, (z-1) / 18) > 1 + n * .067:
            return
        trail = min(abs(z - 7*sin(x*.17)), abs(x - 8*sin(z*.22+1))) < 1.6
        clearing = any(hypot(x-a, z-b) < 3.8 for a,b in SITES[theme])
        grove = not trail and not clearing and (n > .28 or (x*19+z*11)%13 < 3)
        return ("o" if grove else ".", 0, "", False)
    if theme == "vulcao":
        if abs(x) > 21 + 2*n or not -21 - n < z < 21 + n:
            return
        dist1, dist2 = (abs(z-h) for h in river(x))
        if min(dist1, dist2) < 1.95:
            bridge_x = (6, -16) if dist1 < dist2 else (-10, 12)
            return (".", 0, "", True) if x in bridge_x else None
        hot = min(dist1, dist2) < 3.1 and n > -.5
        return (("a" if dist1 < dist2 else "b") if hot else ".", 0, "", False)
    if theme == "torre":
        # The outer gallery leads east up onto the middle ring. Turn west across it
        # to ascend the second flight into the central observatory.
        if 12 <= x <= 18 and abs(z) <= 1:
            return (".", 0 if x >= 17 else 1 if x == 16 else 2, "w" if x in (16,17) else "", False)
        if -9 <= x <= -5 and abs(z) <= 1:
            return (".", 2 if x <= -8 else 3 if x == -7 else 4, "e" if x in (-8,-7) else "", False)
        if 18 <= r <= 25 + .8*n:
            return (".", 0, "", False)
        if 9 <= r <= 15 + .45*n:
            return (".", 2, "", False)
        if r <= 6.4:
            return ("o" if (x in (-3,3) and abs(z) < 3 and z != 0) else ".", 4, "", False)


def traversable(a, b, d):
    def edge(tile, direction):
        rise = RISERS.get(tile["up"])
        return tile["low"] + (0 if rise is None or rise == (-direction[0], -direction[1])
                              else 1 if rise == direction else .5)
    return abs(edge(a, d) - edge(b, (-d[0], -d[1]))) <= .51


def inside_routes(cells, roots):
    owners = {p:i for i,p in enumerate(roots)}
    queue = deque(roots)
    while queue:
        p = queue.popleft()
        for d in DIRECTIONS:
            q = add(p,d)
            if q in cells and q not in owners and cells[q]["c"] != "o" and traversable(cells[p], cells[q], d):
                owners[q] = owners[p]
                queue.append(q)
    return owners


def accessible(cells, start, closed, locks):
    found = {start}
    queue = deque(found)
    while queue:
        p = queue.popleft()
        for d in DIRECTIONS:
            q = add(p,d)
            if (q in cells and q not in found and cells[q]["c"] != "o" and traversable(cells[p], cells[q], d)
                    and not (locks[cells[p]["area"]] ^ locks[cells[q]["area"]]) & closed):
                found.add(q)
                queue.append(q)
    return found


def regenerate(book):
    theme = book["theme"]
    if theme not in SITES:
        return
    sites = SITES[theme]
    cells = {}
    for x in range(-29, 30):
        for z in range(-29, 30):
            tile = terrain(theme,x,z)
            if tile:
                c, low, up, bridge = tile
                cells[x,z] = dict(c=c, low=low, up=up, bridge=bridge)
    if theme == "torre":
        sites = list(sites)
        sites[10] = (-10,5)
    for p in sites:
        if p not in cells or cells[p]["up"]:
            raise ValueError(f"{theme}: missing level site {p}")
        cells[p]["c"] = "."
    # Keep drops and interactions in reachable ground, even at islands and lake sites.
    owners = inside_routes(cells, sites)
    for p in tuple(cells):
        if p not in owners and cells[p]["c"] != "o":
            del cells[p]
    for p, tile in cells.items():
        tile["area"] = owners[p] if p in owners else min(range(len(sites)), key=lambda i: hypot(p[0]-sites[i][0],p[1]-sites[i][1]))
    for i, (zone, p) in enumerate(zip(book["areas"], sites, strict=True)):
        zone["entry"] = point(p)
        zone["anchor"] = point(p)
        spots = sorted((q for q,t in cells.items() if t["area"] == i and q != p and t["c"] != "o"
                        and not t["up"] and not t["bridge"] and t["low"] == cells[p]["low"]),
                       key=lambda q:(abs(hypot(q[0]-p[0],q[1]-p[1])-2.55),q))
        markers = [t["c"] for t in book["cells"] if t["area"] == i and t["c"] in MARKERS
                   and not (theme == "minas" and t["c"] in "Tt")]
        for c in markers:
            q = p if c in "PXR" and cells[p]["c"] == "." else spots.pop(0)
            cells[q]["c"] = c
        if theme == "pantano":
            for q in spots:
                dx, dz = q[0]-p[0], q[1]-p[1]
                if hypot(dx,dz) < 2.5 + noise(*q)*.22 and not cells[q]["bridge"]:
                    cells[q]["c"] = "."
        if theme == "minas" and zone["key"] == "fosso":
            for token, q in zip("Tt", ((1,0),(8,0))):
                if cells[q]["c"] not in MARKERS:
                    cells[q]["c"] = token
                    cells[q]["area"] = i
                else:
                    raise ValueError(f"{theme}: rail terminal occupied at {q}")
    links = []
    representatives = {}
    locked = {q["opens"] for q in book["quests"]}
    locked |= {i for i,z in enumerate(book["areas"]) if z["type"] == "tesouro"}
    locks = []
    for i, z in enumerate(book["areas"]):
        inherited = locks[z["parent"]] if z["parent"] >= 0 else set()
        locks.append(inherited | ({i} if i in locked else set()))

    for p, tile in cells.items():
        for d in DIRECTIONS[:2]:
            q = add(p,d)
            if q not in cells or not traversable(tile,cells[q],d):
                continue
            a,b = tile["area"],cells[q]["area"]
            if a == b or "o" in (tile["c"],cells[q]["c"]):
                continue
            required = locks[a] ^ locks[b]
            link = dict(a=point(p), b=point(q), gate=-1)
            if required:
                link["locks"] = sorted(required)
            links.append(link)
            for gate in required:
                if gate not in (a,b):
                    continue
                distance = hypot(p[0]-sites[gate][0],p[1]-sites[gate][1])
                if gate not in representatives or distance < representatives[gate][0]:
                    representatives[gate] = distance, link
    represented = set()
    for gate, (_,link) in representatives.items():
        if link["gate"] == -1:
            link["gate"] = gate
            represented.add(gate)
    if represented != locked:
        raise ValueError(f"{theme}: no visual gate {locked - represented}")

    spawn = next(p for p,t in cells.items() if t["c"] == "P")
    passable = {p for p,t in cells.items() if t["c"] != "o"}
    if accessible(cells, spawn, set(), locks) != passable:
        raise ValueError(f"{theme}: disconnected geography")
    remaining = set(locked)
    for quest in book["quests"]:
        reached = accessible(cells, spawn, remaining, locks)
        if sites[quest["opens"]] in reached or any(sites[quest[key]] not in reached for key in ("source","pedestal")):
            # Several relics can open the same gate. They must all be reachable until the last delivery.
            if quest["opens"] in remaining:
                raise ValueError(f"{theme}: quest route broken {quest}, reached {[i for i,p in enumerate(sites) if p in reached]}")
        if quest == [q for q in book["quests"] if q["opens"] == quest["opens"]][-1]:
            remaining.discard(quest["opens"])
    book["cells"] = [{**point(p), **t} for p,t in sorted(cells.items())]
    book["joins"] = links
    book["macro"] = True


if __name__ == "__main__":
    import json
    import sys
    from pathlib import Path

    atlas = Path(sys.argv[1])
    data = json.loads(atlas.read_text(encoding="utf-8-sig"))
    for book in data["books"]:
        regenerate(book)
    atlas.write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
