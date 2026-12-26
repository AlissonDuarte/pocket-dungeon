"""Compose the Unity books with independent geographies. Reuses the exported quest indices."""
from collections import deque
from heapq import heappop, heappush
from math import hypot, sin

DIRECTIONS = ((1, 0), (0, 1), (-1, 0), (0, -1))
UP = dict(zip(DIRECTIONS, "eswn"))
MARKERS = frozenset("PCBKRAXGLOWTt")

# Coordinates are authored independently of the shared progression tree.
# Room order is the export order, defined by the original quests and encounters.
PLANS = {
    "pantano": [(-12,9),(0,0),(12,6),(22,10),(-12,-5),(-23,-12),(9,-12),(17,-20),(-1,13),(0,-16),(-7,-28),(-16,-31)],
    "minas": [(0,10),(0,0),(-11,4),(12,0),(23,5),(34,8),(43,4),(14,-11),(16,-22),(28,-28),(39,-27)],
    "areias": [(0,13),(0,0),(-13,0),(0,-15),(14,-15),(0,-28),(0,-40),(-15,-40),(0,-53),(0,-66),(0,-77)],
    "gelo": [(0,15),(0,0),(-15,3),(11,-10),(27,-5),(40,-8),(46,-19),(12,-24),(2,-35),(-12,-43),(-27,-44)],
    "floresta": [(-13,4),(0,0),(-7,-12),(-15,-23),(12,1),(23,10),(13,-13),(20,-23),(-3,13),(8,14),(21,22),(32,18)],
    "vulcao": [(0,11),(0,0),(-13,-1),(12,-1),(23,3),(14,-13),(2,-21),(-13,-24),(4,-34),(17,-42),(29,-43)],
    "torre": [(0,13),(0,0),(-13,0),(-23,-5),(0,-13),(-7,-23),(13,0),(24,-8),(20,12),(8,12),(12,25),(35,24)],
}


def add(a, b):
    return a[0] + b[0], a[1] + b[1]


def grid_point(point):
    return dict(x=point[0], z=point[1])


def point_data(point):
    return point["x"], point["z"]


def room_shape(theme, key, index):
    major = key in ("hub", "sala1", "sala2", "fosso", "chefe")
    rx, rz = (5, 4) if major else (3, 3)
    if theme == "gelo" and major:
        rx, rz = 6, 5
    if theme == "minas":
        rx, rz = ((7, 2) if key == "fosso" else (4, 3)) if major else (3, 2)
    if theme == "areias":
        rx, rz = (5, 4) if major else (3, 2)
    if theme == "torre" and major:
        rx, rz = 4, 4
    result = {}
    for x in range(-rx, rx + 1):
        for z in range(-rz, rz + 1):
            ring = (x / rx) ** 2 + (z / rz) ** 2
            if theme == "minas":
                inside = abs(z) <= 1 or abs(x) <= rx - 2 and abs(z) <= rz or (abs(x) <= 1 and abs(z) == rz)
            elif theme == "areias" and key not in ("fosso", "sala2"):
                inside = abs(x) < rx or abs(z) < rz
            elif theme == "vulcao":
                inside = abs(x) + abs(z) <= rx + rz - 2
            elif theme in ("pantano", "floresta"):
                inside = ring <= 1.20 + .23 * sin(x * 1.45 + z * .76 + index)
            else:
                inside = ring <= 1.16
            if not inside:
                continue
            c = "."
            bridge = False
            if major and theme == "pantano" and abs(z - round(sin(x * .7) * 2)) <= 1 and x != 0:
                c = "m"
                bridge = x in (-3, 2) and abs(z - round(sin(x * .7) * 2)) == 0
            elif major and theme == "gelo" and ring < .67 and (x or z):
                c = "i"
            elif major and theme == "areias" and key in ("fosso", "sala2") and abs(x) >= 2 and ring < .82:
                c = "q"
            elif major and theme == "vulcao" and z in (-2, 2) and abs(x) > 1:
                c = "a" if z > 0 else "b"
            elif theme == "minas" and key == "fosso" and z == 0:
                c = "r"
            result[x, z] = (c, bridge)
    return result


def find_passage(cells, source, dest, centers, theme, rise):
    start_center, target_center = centers[source], centers[dest]
    candidates = []
    for p, tile in tuple(cells.items()):
        if tile["area"] != source or tile["c"] != ".":
            continue
        for d in DIRECTIONS:
            n = add(p, d)
            if n not in cells:
                candidates.append((p, n, d))

    frontier, cost, previous = [], {}, {}
    for p, n, d in candidates:
        key = (n, d)
        score = 4 + .16 * hypot(p[0] - target_center[0], p[1] - target_center[1])
        cost[key], previous[key] = score, p
        heappush(frontier, (score + .58 * hypot(n[0] - target_center[0], n[1] - target_center[1]), score, key))
    margin = 10
    xmin, xmax = min(p[0] for p in centers) - margin, max(p[0] for p in centers) + margin
    zmin, zmax = min(p[1] for p in centers) - margin, max(p[1] for p in centers) + margin
    while frontier:
        _, score, state = heappop(frontier)
        if score != cost[state]:
            continue
        p, heading = state
        for d in DIRECTIONS:
            n = add(p, d)
            tile = cells.get(n)
            if tile and tile["area"] == dest and tile["c"] == ".":
                path = [n]
                node = state
                while node in previous:
                    path.append(node[0])
                    node = previous[node]
                path.append(node)
                path.reverse()
                straights = [i for i in range(1, len(path)-1)
                             if (path[i][0]-path[i-1][0], path[i][1]-path[i-1][1]) ==
                                (path[i+1][0]-path[i][0], path[i+1][1]-path[i][1])]
                if len(straights) >= abs(rise):
                    return path, straights
            if tile or not xmin <= n[0] <= xmax or not zmin <= n[1] <= zmax:
                continue
            turn = (0.68 if theme in ("minas", "areias", "torre") else .04) if d != heading else 0
            # Orthogonal galleries favor straight runs; marsh and forest prefer winding banks.
            drift = (.34 * (1 + sin(n[0] * .61 + n[1] * 1.12))
                     if theme in ("pantano", "floresta") else 0)
            next_score = score + 1 + turn + drift
            key = (n, d)
            if next_score >= cost.get(key, float("inf")):
                continue
            cost[key], previous[key] = next_score, state
            heappush(frontier, (next_score + .58 * hypot(n[0] - target_center[0], n[1] - target_center[1]), next_score, key))
    raise ValueError(f"{theme}: no passage {source} -> {dest}")


def regenerate(book):
    theme = book["theme"]
    if theme not in PLANS:
        return
    centers = PLANS[theme]
    old = book["cells"]
    cells = {}
    levels = []
    for index, (area, center) in enumerate(zip(book["areas"], centers, strict=True)):
        parent = area["parent"]
        delta = (1 if theme == "torre" else
                 (-1 if index in (3, 4, 5, 7) else 1 if index in (8, 9) else 0) if theme == "minas" else
                 1 if theme == "vulcao" and index in (3, 6, 9) else 0)
        level = levels[parent] + delta if parent >= 0 else 0
        levels.append(level)
        shape = room_shape(theme, area["key"], index)
        if theme == "pantano":
            for (x, z), (char, deck) in tuple(shape.items()):
                if deck:
                    for dz in (-1, 1):
                        if (x, z + dz) in shape and shape[x, z + dz][0] == "m":
                            shape[x, z + dz] = ("m", True)
        markers = [t["c"] for t in old if t["area"] == index and t["c"] in MARKERS]
        if theme == "minas" and area["key"] == "fosso":
            markers = [c for c in markers if c not in "Tt"]
            shape[-6, 0] = ("T", False)
            shape[6, 0] = ("t", False)
        slots = sorted((p for p, value in shape.items() if value == (".", False) and p != (0, 0)),
                       key=lambda p: (hypot(*p) < 1.8, abs(hypot(*p) - 2.55), p[1], p[0]))
        occupied = set()
        for c in markers:
            if c in "PXR":
                p = (0, 0)
                if p in occupied:
                    p = slots.pop(0)
            else:
                p = slots.pop(0)
            shape[p] = (c, False)
            occupied.add(p)
        if theme == "minas" and area["key"] == "bau":
            tip = (4, 0)
            shape[tip] = ("r", False)
        for p, (c, bridge) in shape.items():
            k = add(center, p)
            if k in cells:
                raise ValueError(f"{theme}: overlap at {k}")
            cells[k] = dict(c=c, low=level, up="", area=index, bridge=bridge)
        area["entry"] = grid_point(center)

    joins = []
    for index, area in enumerate(book["areas"]):
        parent = area["parent"]
        if parent < 0:
            continue
        rise = levels[index] - levels[parent]
        path, straight = find_passage(cells, parent, index, centers, theme, rise)
        stairs = set(sorted(straight, key=lambda i: abs(i - (len(path) - 1) / 2))[:abs(rise)])
        level = levels[parent]
        for i, p in enumerate(path[1:-1], 1):
            step = i in stairs
            up = ""
            if step:
                other = path[i+1] if rise > 0 else path[i-1]
                up = UP[(other[0]-p[0], other[1]-p[1])]
                if rise < 0:
                    level -= 1
            bridge = theme in ("pantano", "vulcao") and not step
            cells[p] = dict(c=".", low=level, up=up, area=-1, bridge=bridge)
            if step and rise > 0:
                level += 1
        book["areas"][index]["entry"] = grid_point(path[-1])
        for i, (p, n) in enumerate(zip(path, path[1:])):
            joins.append(dict(a=grid_point(p), b=grid_point(n), gate=index if i == 0 else -1))

    book["cells"] = [{**grid_point(p), **tile} for p, tile in sorted(cells.items())]
    book["joins"] = joins
    validate(book)


def validate(book):
    cells = {point_data(t): t for t in book["cells"]}
    links = {frozenset((point_data(j["a"]), point_data(j["b"]))) for j in book["joins"]}
    start = next(p for p, t in cells.items() if t["c"] == "P")
    visited = {start}
    queue = deque([start])
    while queue:
        p = queue.popleft()
        for d in DIRECTIONS:
            n = add(p, d)
            if n not in cells or n in visited:
                continue
            a, b = cells[p], cells[n]
            if frozenset((p, n)) in links or a["area"] == b["area"] >= 0 and a["low"] == b["low"]:
                queue.append(n)
                visited.add(n)
    if visited != cells.keys():
        raise ValueError(f"{book['theme']}: unreachable tiles {cells.keys() - visited}")
    for i, area in enumerate(book["areas"]):
        if cells[point_data(area["entry"])]["area"] != i:
            raise ValueError(f"{book['theme']}: invalid entrance {i}")


if __name__ == "__main__":
    import json
    import sys
    from pathlib import Path

    atlas = Path(sys.argv[1])
    data = json.loads(atlas.read_text(encoding="utf-8-sig"))
    for book in data["books"]:
        regenerate(book)
    atlas.write_text(json.dumps(data, ensure_ascii=False, indent=1), encoding="utf-8")
