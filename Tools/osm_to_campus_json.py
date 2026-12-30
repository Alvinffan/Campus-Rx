#!/usr/bin/env python3
"""Convert Reference/cpu_campus.osm into Assets/_Project/Data/Campus/CampusOsm.json.

Map data (c) OpenStreetMap contributors, ODbL 1.0 (https://www.openstreetmap.org/copyright).
Output is in local metres (x = east, y = north) around the campus centre, NOT compressed;
the Unity builder applies the gameplay scale. Only features inside the campus boundary are kept.
Usage: python3 Tools/osm_to_campus_json.py [in.osm] [out.json]
"""
import json, math, sys, xml.etree.ElementTree as ET

CAMPUS_WAY = '92626954'  # 中国药科大学(江宁校区), amenity=university
SRC = sys.argv[1] if len(sys.argv) > 1 else 'Reference/cpu_campus.osm'
DST = sys.argv[2] if len(sys.argv) > 2 else 'Assets/_Project/Data/Campus/CampusOsm.json'

root = ET.parse(SRC).getroot()
nodes = {n.get('id'): (float(n.get('lat')), float(n.get('lon'))) for n in root.iter('node')}
node_tags = {n.get('id'): {t.get('k'): t.get('v') for t in n.iter('tag')} for n in root.iter('node')}
ways = {w.get('id'): w for w in root.iter('way')}
def tags(e): return {t.get('k'): t.get('v') for t in e.iter('tag')}
def refs(w): return [n.get('ref') for n in w.iter('nd') if n.get('ref') in nodes]

camp = [nodes[r] for r in refs(ways[CAMPUS_WAY])]
lat0 = (min(p[0] for p in camp) + max(p[0] for p in camp)) / 2
lon0 = (min(p[1] for p in camp) + max(p[1] for p in camp)) / 2
KX = 111320 * math.cos(math.radians(lat0)); KY = 110540
def xy(p): return ((p[1] - lon0) * KX, (p[0] - lat0) * KY)
boundary = [xy(p) for p in camp]

def inside(x, y, poly=boundary):
    c = False; j = len(poly) - 1
    for i in range(len(poly)):
        xi, yi = poly[i]; xj, yj = poly[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi: c = not c
        j = i
    return c

def flat(pts): return [round(v, 2) for p in pts for v in p]
def ring(pts):
    if len(pts) > 2 and pts[0] == pts[-1]: pts = pts[:-1]
    return pts
def centroid(pts): return (sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts))

out = {'attribution': 'Map data (c) OpenStreetMap contributors, ODbL 1.0',
       'originLat': lat0, 'originLon': lon0, 'boundary': flat(ring(boundary)),
       'buildings': [], 'roads': [], 'water': [], 'areas': [], 'gates': []}

AREA_KINDS = {('leisure', 'pitch'): 'pitch', ('leisure', 'stadium'): 'stadium', ('leisure', 'track'): 'track',
              ('leisure', 'swimming_pool'): 'pool', ('landuse', 'grass'): 'grass', ('landuse', 'meadow'): 'grass',
              ('natural', 'wood'): 'wood', ('natural', 'scrub'): 'scrub', ('amenity', 'parking'): 'parking'}

for wid, w in ways.items():
    if wid == CAMPUS_WAY: continue
    t = tags(w); pts = [xy(nodes[r]) for r in refs(w)]
    if len(pts) < 2: continue
    if 'building' in t:
        pts = ring(pts)
        if len(pts) < 3 or not inside(*centroid(pts)): continue
        lv = t.get('building:levels', '')
        out['buildings'].append({'osmId': wid, 'name': t.get('name', ''), 'type': t['building'],
                                 'levels': int(lv) if lv.isdigit() else 0, 'pts': flat(pts)})
    elif 'highway' in t:
        # keep runs of segments whose midpoints are inside the campus
        run = []
        for a, b in zip(pts, pts[1:]):
            if inside((a[0] + b[0]) / 2, (a[1] + b[1]) / 2):
                if not run: run = [a]
                run.append(b)
            else:
                if len(run) > 1: out['roads'].append({'type': t['highway'], 'name': t.get('name', ''), 'bridge': t.get('bridge', '') not in ('', 'no'), 'pts': flat(run)})
                run = []
        if len(run) > 1: out['roads'].append({'type': t['highway'], 'name': t.get('name', ''), 'bridge': t.get('bridge', '') not in ('', 'no'), 'pts': flat(run)})
    elif t.get('natural') == 'water':
        pts = ring(pts)
        if len(pts) >= 3 and inside(*centroid(pts)):
            out['water'].append({'name': t.get('name', ''), 'pts': flat(pts)})
    else:
        kind = next((v for (k, val), v in AREA_KINDS.items() if t.get(k) == val), None)
        pts = ring(pts)
        if kind and len(pts) >= 3 and inside(*centroid(pts)):
            out['areas'].append({'kind': kind, 'pts': flat(pts)})

def assemble(member_ways):
    """Join open ways into closed rings."""
    segs = [refs(ways[m]) for m in member_ways if m in ways]
    rings = []
    while segs:
        cur = segs.pop(0)
        changed = True
        while cur[0] != cur[-1] and changed:
            changed = False
            for i, s in enumerate(segs):
                if s[0] == cur[-1]: cur += s[1:]
                elif s[-1] == cur[-1]: cur += s[::-1][1:]
                elif s[-1] == cur[0]: cur = s + cur[1:]
                elif s[0] == cur[0]: cur = s[::-1] + cur[1:]
                else: continue
                segs.pop(i); changed = True; break
        rings.append(cur)
    return rings

for rel in root.iter('relation'):
    t = tags(rel)
    if t.get('type') != 'multipolygon': continue
    outer = [m.get('ref') for m in rel.iter('member') if m.get('type') == 'way' and m.get('role') in ('outer', '')]
    if t.get('natural') == 'water': target, kind = 'water', None
    elif t.get('leisure') == 'track': target, kind = 'areas', 'track'
    else: continue
    for r in assemble(outer):
        pts = ring([xy(nodes[n]) for n in r])
        if len(pts) < 3 or not inside(*centroid(pts)): continue
        if target == 'water': out['water'].append({'name': t.get('name', ''), 'pts': flat(pts)})
        else: out['areas'].append({'kind': kind, 'pts': flat(pts)})

# Drop untagged water duplicates: a nameless water polygon whose centroid lies in a named lake.
named = [w for w in out['water'] if w['name']]
def unflat(f): return list(zip(f[0::2], f[1::2]))
out['water'] = [w for w in out['water'] if w['name'] or not any(inside(*centroid(unflat(w['pts'])), unflat(n['pts'])) for n in named)]

# Rivers outside the wall (waterway lines, e.g. 解溪河 / 前进河 along the west wall): centre lines joined end to end,
# kept while within RIVER_REACH metres of the campus bounding box. The builder turns them into water strips.
RIVER_REACH = 260
bx0, bx1 = min(p[0] for p in boundary) - RIVER_REACH, max(p[0] for p in boundary) + RIVER_REACH
by0, by1 = min(p[1] for p in boundary) - RIVER_REACH, max(p[1] for p in boundary) + RIVER_REACH
for rname in ['解溪河']:
    parts = [refs(w) for wid, w in sorted(ways.items()) if tags(w).get('name') == rname and 'waterway' in tags(w)]
    chain = parts.pop(0) if parts else []
    while parts:  # join pieces that share an end node
        for i, q in enumerate(parts):
            if q[0] == chain[-1]: chain += q[1:]
            elif q[-1] == chain[0]: chain = q[:-1] + chain
            elif q[-1] == chain[-1]: chain += q[::-1][1:]
            elif q[0] == chain[0]: chain = q[::-1][:-1] + chain
            else: continue
            parts.pop(i); break
        else: break
    run = []
    for r in chain:
        x, y = xy(nodes[r])
        if bx0 <= x <= bx1 and by0 <= y <= by1: run.append((x, y))
        elif run: break
    if len(run) > 1: out.setdefault('rivers', []).append({'name': rname, 'width': 20, 'pts': flat(run)})

# The city outside the wall (seen over the fence, no gameplay): streets, the elevated metro / rail lines and the
# metro station, kept while within OUTER_REACH metres of the campus bounding box and outside the campus.
OUTER_REACH = 1000
OUTER_ROADS = {'motorway', 'trunk', 'primary', 'secondary', 'tertiary', 'residential', 'unclassified', 'living_street'}
ox0, ox1 = min(p[0] for p in boundary) - OUTER_REACH, max(p[0] for p in boundary) + OUTER_REACH
oy0, oy1 = min(p[1] for p in boundary) - OUTER_REACH, max(p[1] for p in boundary) + OUTER_REACH
def outer_runs(pts):
    run = []
    for a, b in zip(pts, pts[1:]):
        m = ((a[0] + b[0]) / 2, (a[1] + b[1]) / 2)
        if ox0 <= m[0] <= ox1 and oy0 <= m[1] <= oy1 and not inside(*m):
            if not run: run = [a]
            run.append(b)
        else:
            if len(run) > 1: yield run
            run = []
    if len(run) > 1: yield run
out['outerRoads'], out['rails'], out['stations'] = [], [], []
for wid, w in sorted(ways.items()):
    t = tags(w); pts = [xy(nodes[r]) for r in refs(w)]
    if len(pts) < 2: continue
    elevated = t.get('bridge', '') not in ('', 'no') or t.get('layer', '0') not in ('', '0') and t.get('tunnel', '') in ('', 'no')
    if t.get('highway') in OUTER_ROADS:
        for run in outer_runs(pts):
            out['outerRoads'].append({'type': t['highway'], 'name': t.get('name', ''), 'bridge': t.get('bridge', '') not in ('', 'no'),
                                      'oneway': t.get('oneway', '') in ('yes', '1', '-1'), 'pts': flat(run)})
    elif t.get('railway') in ('subway', 'rail') and elevated:
        for run in outer_runs(pts):
            out['rails'].append({'kind': t['railway'], 'name': t.get('name', ''), 'layer': int(t.get('layer', '1')) if t.get('layer', '1').lstrip('-').isdigit() else 1, 'pts': flat(run)})
out['outerBuildings'] = []
for wid, w in sorted(ways.items()):
    t = tags(w)
    if 'building' not in t: continue
    pts = ring([xy(nodes[r]) for r in refs(w)])
    if len(pts) < 3: continue
    cx, cy = centroid(pts)
    if not (ox0 <= cx <= ox1 and oy0 <= cy <= oy1) or inside(cx, cy): continue
    lv = t.get('building:levels', '')
    out['outerBuildings'].append({'type': t['building'], 'levels': int(lv) if lv.isdigit() else 0, 'pts': flat(pts)})  # no names: neighbours stay anonymous
# Housing estates that OSM outlines (landuse=residential) but whose blocks are not drawn: fill them with rows of
# south-facing 6-storey slabs and a few 18-storey towers (Reference/完整地图.jpg shows 文鼎雅苑 etc. as such rows), kept
# clear of streets, water and the mapped buildings. Deterministic per estate.
import random
def seg_dist(px, py, a, b):
    ax, ay = a; bx, by = b; dx, dy = bx - ax, by - ay
    L = dx * dx + dy * dy
    t = 0 if L == 0 else max(0, min(1, ((px - ax) * dx + (py - ay) * dy) / L))
    return math.hypot(px - (ax + t * dx), py - (ay + t * dy))
def edge_dist(x, y, poly):
    return min(seg_dist(x, y, poly[i], poly[(i + 1) % len(poly)]) for i in range(len(poly)))
outer_road_lines = [unflat(r['pts']) for r in out['outerRoads']]
water_polys = [unflat(w['pts']) for w in out['water']] + [unflat(r['pts']) for r in out.get('rivers', [])]
mapped = [unflat(b['pts']) for b in out['outerBuildings']]
added = 0
for wid, w in sorted(ways.items()):
    t = tags(w)
    if t.get('landuse') != 'residential': continue
    poly = ring([xy(nodes[r]) for r in refs(w)])
    if len(poly) < 3: continue
    cx, cy = centroid(poly)
    if not (ox0 <= cx <= ox1 and oy0 <= cy <= oy1) or inside(cx, cy): continue
    if sum(1 for b in mapped if inside(*centroid(b), poly=poly)) >= 3: continue  # OSM already has its blocks
    rnd = random.Random(wid)
    xs = [q[0] for q in poly]; ys = [q[1] for q in poly]
    for gy in range(int(min(ys)) + 20, int(max(ys)) - 10, 46):
        for gx in range(int(min(xs)) + 20, int(max(xs)) - 20, 74):
            tower = rnd.random() < 0.22
            w_, h_ = (30, 24) if tower else (58, 13)
            x, y = gx + w_ / 2, gy + h_ / 2
            corners = [(x - w_ / 2, y - h_ / 2), (x + w_ / 2, y - h_ / 2), (x + w_ / 2, y + h_ / 2), (x - w_ / 2, y + h_ / 2)]
            if not all(inside(qx, qy, poly) for qx, qy in corners) or edge_dist(x, y, poly) < 10: continue
            if any(inside(qx, qy) for qx, qy in corners): continue  # never inside the campus
            if any(min(seg_dist(qx, qy, a, b) for a, b in zip(line, line[1:])) < 14 for line in outer_road_lines for qx, qy in corners + [(x, y)]): continue
            if any(inside(qx, qy, wp) for wp in water_polys if len(wp) > 2 for qx, qy in corners + [(x, y)]): continue
            if any(inside(x, y, b) or abs(centroid(b)[0] - x) < 45 and abs(centroid(b)[1] - y) < 30 for b in mapped): continue
            out['outerBuildings'].append({'type': 'apartments', 'levels': 18 if tower else 6, 'pts': flat(corners)})
            added += 1
print(f"  housing estates: {added} synthetic blocks")
for nid, t in node_tags.items():
    if t.get('railway') == 'station' and t.get('station', 'subway') in ('subway', '') or t.get('railway') == 'station' and 'subway' in t.get('network', '') + t.get('station', ''):
        x, y = xy(nodes[nid])
        if ox0 <= x <= ox1 and oy0 <= y <= oy1: out['stations'].append({'name': t.get('name', ''), 'x': round(x, 2), 'y': round(y, 2)})

# Buildings missing from OSM, placed from Reference/完整地图.jpg (affine fit of 7 labelled buildings, ~15 m error).
SYNTHETIC = [  # name, centre x, y, width (east), depth (north), levels
    ('药学院实验楼', -268.0, 452.0, 78.0, 52.0, 6),
]
for name, cx, cy, w, h, lv in SYNTHETIC:
    pts = [(cx - w / 2, cy - h / 2), (cx + w / 2, cy - h / 2), (cx + w / 2, cy + h / 2), (cx - w / 2, cy + h / 2)]
    out['buildings'].append({'osmId': '', 'name': name, 'type': 'university', 'levels': lv, 'pts': flat(pts)})

# Gates: main (south-west, barrier near 龙眠大道 / metro), plus the other mapped gate nodes.
for nid, (name, kind) in {'13898315962': ('南门', 'main'), '13898315973': ('东南门', 'side')}.items():
    if nid in nodes: out['gates'].append({'name': name, 'kind': kind, 'x': round(xy(nodes[nid])[0], 2), 'y': round(xy(nodes[nid])[1], 2)})

json.dump(out, open(DST, 'w', encoding='utf-8'), ensure_ascii=False, separators=(',', ':'))
print(f"{DST}: {len(out['buildings'])} buildings, {len(out['roads'])} roads "
      f"({sum(r['bridge'] for r in out['roads'])} bridges), {len(out['water'])} water, {len(out['areas'])} areas, "
      f"{len(out['gates'])} gates")
print(f"  outside: {len(out['outerBuildings'])} buildings, {len(out['outerRoads'])} streets, {len(out['rails'])} elevated rail runs, stations {[st['name'] for st in out['stations']]}")
for r in out.get('rivers', []): print('  river', r['name'], len(r['pts']) // 2, r['pts'][:2], r['pts'][-2:])
for w in out['water']: print('  water', w['name'] or '-', len(w['pts']) // 2, [round(v) for v in centroid(unflat(w['pts']))])
