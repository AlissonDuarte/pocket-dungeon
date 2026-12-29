"""Deterministic site plans for books 2–8. The exported Cripta is untouched."""
from collections import deque
from math import atan2, cos, hypot, pi, sin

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
    "areias": [(0, 32), (0, 21), (-16, 22), (0, 9), (16, 21), (15, 5),
               (0, -8), (-21, -13), (17, -17), (2, -28), (19, -30)],
    "gelo": [(-34, 6), (-24, 0), (-22, 16), (-8, 1), (7, 1), (17, 16),
             (28, 14), (-9, -16), (7, -19), (22, -14), (33, -5)],
    "floresta": [(-19, -8), (-11, -4), (-11, 8), (-16, 14), (-1, -9), (6, -13),
                 (0, 1), (7, 10), (-4, 13), (10, -2), (16, 5), (18, 10)],
    "vulcao": [(-16, 16), (-10, 13), (-1, 18), (6, 11), (15, 14), (6, 1),
               (14, -3), (2, -3), (-10, -3), (-10, -15), (4, -16)],
    "torre": [(0, 23), (15, 15), (20, 5), (14, -14), (0, -18), (-13, -11),
              (-15, 4), (-10, 11), (0, 14), (10, 7), (7, -7), (0, 0)],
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
        # Organic mine galleries: main rail along z=0 plus curved/staggered drifts,
        # irregular caverns and dead-end spurs (no rectangular city-block grid).
        if abs(x) > 26 or abs(z) > 17:
            return
        rail_drift = abs(z) <= 1 and -25 <= x <= 25
        # Winding northern and southern drifts that curve organically
        north_drift = abs(z - (10.5 + 2.4 * sin(x * .16 + .5))) <= 1.45 and -21 <= x <= 23
        south_drift = abs(z - (-11.8 + 2.2 * cos(x * .14 - .4))) <= 1.45 and -13 <= x <= 25
        # Staggered, slanted cross-tunnels (never aligned vertically on both sides of the rail)
        cross_tunnels = (
            (abs(x - (-19 + .35 * z + 1.2 * sin(z * .3))) <= 1.45 and -6 <= z <= 14) or
            (abs(x - (-10 - .45 * z)) <= 1.4 and -12 <= z <= 3) or
            (abs(x - (-3 + .4 * z + 1.1 * cos(z * .25))) <= 1.45 and -15 <= z <= 12) or
            (abs(x - (6 - .3 * z)) <= 1.4 and -13 <= z <= 4) or
            (abs(x - (13 + .38 * z)) <= 1.45 and -2 <= z <= 13) or
            (abs(x - (16 - .35 * (z + 8))) <= 1.4 and -15 <= z <= 1) or
            (abs(x - (22 + .22 * z)) <= 1.45 and -13 <= z <= 11)
        )
        # Dead-end prospecting spurs for loot/chests
        spurs = (
            (abs(z - (-6 + .3 * (x + 20))) <= 1.1 and -24 <= x <= -17) or
            (abs(z - (14 - .2 * (x - 5))) <= 1.1 and 2 <= x <= 10) or
            (abs(z - (-15 + .25 * (x - 10))) <= 1.1 and 7 <= x <= 14)
        )
        near_chamber = any(hypot((x - a) * .92, (z - b) * 1.08) < 3.4 + n * .45 for a, b in SITES[theme])
        if not (rail_drift or north_drift or south_drift or cross_tunnels or spurs or near_chamber):
            return
        level, rise = (0, "") if z < -8 else (0, "s") if z == -8 else (1, "s") if z == -7 else (2, "") if z < 6 else (2, "s") if z == 6 else (3, "")
        return ("r" if z == 0 else ".", level, rise, False)
    if theme == "areias":
        # Vast open desert of rolling sand dunes with a sunken sandstone temple precinct in the north (entry side)
        # opening seamlessly into a huge Sahara/Uldum dune sea with quicksand basins in the inter-dune troughs.
        if z >= 12:
            if z > 36:
                return
            width = 23 if 12 <= z <= 27 else 9 if 28 <= z <= 29 else 13
            if abs(x) > width + round(1.8 * sin(z * .28)):
                return
            pillars = (abs(x) in (6, 14) and z in (16, 21, 26)) or (abs(x) == 7 and z in (31, 34))
            return ("o" if pillars else ".", 0, "", False)
        if hypot((x - 1) / 36, (z + 12) / 26) > 1 + n * .055:
            return
        # Quicksand pools naturally in lower desert basins, keeping main routes navigable
        quicksand = (sin(x * .24 + z * .27) + cos(z * .44 - x * .19) > .78) and z < 6
        return ("q" if quicksand else ".", 0, "", False)
    if theme == "gelo":
        # Vast arctic snowfield & undulating glacier dunes surrounding a sunken frozen lake basin.
        if hypot((x + 1) / 40, z / 26) > 1 + n * .055:
            return
        lake = hypot((x - 4) / 16.5, (z - 1) / 10.5) < 1 + n * .07
        return ("i" if lake else ".", 0, "", False)
    if theme == "floresta":
        if hypot((x+1) / 25, (z-1) / 18) > 1 + n * .067:
            return
        trail = min(abs(z - 7*sin(x*.17)), abs(x - 8*sin(z*.22+1))) < 1.75
        clearing = any(hypot(x-a, z-b) < 3.9 + n * .35 for a,b in SITES[theme])
        # Smooth organic tree groves without any periodic modulo lattice
        organic = sin(x * .31 + z * .27) + .65 * cos(x * .53 - z * .41) + .45 * sin(x * .89 + z * .73)
        grove = not trail and not clearing and (organic > .42)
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
        # True Archimedean spiral winding clockwise from the northern entrance (0, 23)
        # into the central summit observatory (0, 0), climbing 4 vertical tiers.
        # Central observatory at level 4 with library shelves
        if r <= 6.0:
            return ("o" if (x in (-3, 3) and abs(z) < 3 and z != 0) else ".", 4, "", False)
        # Flight 4 (south inner, going +z into summit): z == -7, -2 <= x <= 2 -> rises +z ("s") from 3 to 4
        if z == -7 and -2 <= x <= 2:
            return (".", 3, "s", False)
        if z == -6 and -2 <= x <= 2:
            return (".", 4, "", False)
        # Angle starting at north (0, +r) and increasing clockwise: [0, 2*pi)
        theta = atan2(x, z)
        if theta < 0:
            theta += 2 * pi
        # Two continuous turns: turn 0 (r ~ 23.0 -> 13.8), turn 1 (r ~ 13.8 -> 4.6)
        best = None
        for turn in (0, 1):
            ang = theta + turn * 2 * pi
            if ang > 3.25 * pi:
                continue
            r_center = 23.0 - 9.2 * (ang / (2 * pi))
            half_w = 2.65 if turn == 0 else 2.35
            if abs(r - r_center) <= half_w:
                # Clear outer spiral start just west of north so it reads as a true spiral
                if turn == 0 and theta > 1.84 * pi and r > 17.0:
                    continue
                best = (ang, r_center)
                break
        if best is None:
            return
        ang, _ = best
        # Four clean 1-step staircase flights along the spiral: 0 -> 1 -> 2 -> 3 -> 4
        # Note: in compose_geography, UP maps (0,+1)->"s" and (0,-1)->"n"
        # Flight 1 (east, going -z): z == 0, x > 14 -> rises -z ("n") from 0 to 1
        if ang < pi and x > 14 and z == 0:
            return (".", 0, "n", False)
        # Flight 2 (west, going +z): z == 0, x < -12 -> rises +z ("s") from 1 to 2
        if pi <= ang < 2 * pi and x < -12 and z == 0:
            return (".", 1, "s", False)
        # Flight 3 (east inner, going -z): z == 0, x > 7 -> rises -z ("n") from 2 to 3
        if 2 * pi <= ang < 3 * pi and x > 7 and z == 0:
            return (".", 2, "n", False)
        if ang < .5 * pi:
            lvl = 0
        elif ang < 1.5 * pi:
            lvl = 1
        elif ang < 2.5 * pi:
            lvl = 2
        else:
            lvl = 3
        return (".", lvl, "", False)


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
    span = 45 if theme in ("areias", "gelo") else 29
    for x in range(-span, span + 1):
        for z in range(-span, span + 1):
            tile = terrain(theme,x,z)
            if tile:
                c, low, up, bridge = tile
                cells[x,z] = dict(c=c, low=low, up=up, bridge=bridge)
    if theme == "torre":
        sites = list(sites)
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
