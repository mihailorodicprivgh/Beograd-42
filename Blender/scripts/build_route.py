"""Beograd 42 - slaganje cele trase od modularnih segmenata (pregled u Blenderu + plan za Unity).

Duzina staze u igri = baseSpeed * raceDurationSeconds (iz DifficultyConfig), npr. Hard: 13 * 450 = 5850 m.
Segmenti se nizu duz +Y kao linked duplicates (dele mesh, pa je scena lagana).
Isti raspored (lista RouteEntry) se izvozi u JSON i koristi ga TrackSpawner u Unityju.
"""
import bpy, json, math, random, sys
from mathutils import Vector

SEG_LEN = 30.0
OUT_JSON = r"C:\Users\PC\UnityProjects\Beograd42\Assets\_Project\Data\Routes\route_{}.json"  # TextAsset za TrackSpawner

RACES = {  # kljuc: (duzina staze u m, broj punktova sa vodom, polumaraton/maraton deonice)
    "42k": dict(length=13 * 450, water=8),
    "21k": dict(length=12 * 240, water=4),
    "5k": dict(length=10 * 120, water=1),
}

# Deonice trase (procenat staze -> segment po defaultu, znamenitost, strana, odmak od ose)
SECTIONS = {
    "42k": [
        (0.00, "Bulevar kralja Aleksandra", "Seg_Boulevard", [("LM_SvetiMarko", 0.01, 1, 45), ("LM_NarodnaSkupstina", 0.035, -1, 45)]),
        (0.05, "Slavija - Nemanjina", "Seg_Plain", [("LM_HramSvetogSave", 0.06, 1, 80)]),
        (0.10, "Brankov most", "Seg_Bridge", [("LM_Pobednik", 0.115, -1, 260)]),
        (0.15, "Novi Beograd - Usce", "Seg_Boulevard", [("LM_Usce", 0.17, 1, 60)]),
        (0.30, "Most na Adi", "Seg_Bridge", [("LM_MostNaAdi_Route", 0.34, 1, 16)]),
        (0.38, "Novi Beograd - Bezanija", "Seg_Boulevard", []),
        (0.55, "Zemun - Glavna", "Seg_Plain", [("LM_Gardos", 0.60, -1, 24)]),
        (0.70, "Zid - povratak preko bulevara", "Seg_Plain", []),
        (0.85, "Kneza Milosa", "Seg_Boulevard", [("LM_Beogradjanka", 0.88, 1, 38)]),
        (0.94, "Finis - Terazije", "Seg_Plain", [("LM_HotelMoskva", 0.965, 1, 30), ("LM_PalataAlbanija", 0.985, -1, 25)]),
    ],
    "21k": [
        (0.00, "Bulevar kralja Aleksandra", "Seg_Boulevard", [("LM_SvetiMarko", 0.02, 1, 45), ("LM_NarodnaSkupstina", 0.06, -1, 45)]),
        (0.10, "Slavija - Nemanjina", "Seg_Plain", [("LM_HramSvetogSave", 0.12, 1, 80)]),
        (0.20, "Brankov most", "Seg_Bridge", [("LM_Pobednik", 0.23, -1, 260)]),
        (0.28, "Novi Beograd - Usce", "Seg_Boulevard", [("LM_Usce", 0.32, 1, 60)]),
        (0.48, "Most na Adi", "Seg_Bridge", [("LM_MostNaAdi_Route", 0.56, 1, 16)]),  # 16% = ~460 m, sajle +-210 m
        (0.64, "Novi Beograd - povratak", "Seg_Boulevard", []),
        (0.85, "Kneza Milosa", "Seg_Boulevard", [("LM_Beogradjanka", 0.88, 1, 38)]),
        (0.94, "Finis - Terazije", "Seg_Plain", [("LM_HotelMoskva", 0.965, 1, 30), ("LM_PalataAlbanija", 0.985, -1, 25)]),
    ],
    "5k": [
        (0.00, "Bulevar kralja Aleksandra", "Seg_Boulevard", [("LM_SvetiMarko", 0.04, 1, 45), ("LM_NarodnaSkupstina", 0.15, -1, 45)]),
        (0.30, "Slavija", "Seg_Plain", [("LM_HramSvetogSave", 0.35, 1, 80)]),
        (0.60, "Kneza Milosa", "Seg_Boulevard", [("LM_Beogradjanka", 0.68, 1, 38)]),
        (0.94, "Finis - Terazije", "Seg_Plain", [("LM_HotelMoskva", 0.955, 1, 30), ("LM_PalataAlbanija", 0.98, -1, 25)]),
    ],
}


MODULE_LEN = 120.0
# Koje OSM ulice (iz build_osm.CORRIDORS) cine pozadinu svake deonice. Mostovi nemaju zgrade.
SECTION_BG = {
    "Bulevar kralja Aleksandra": ["Bulevar kralja Aleksandra"],
    "Slavija - Nemanjina": ["Beogradska", "Nemanjina"], "Slavija": ["Beogradska", "Nemanjina"],
    "Novi Beograd - Usce": ["Bulevar Mihajla Pupina"], "Novi Beograd - Bezanija": ["Bulevar Mihajla Pupina"],
    "Novi Beograd - povratak": ["Bulevar Mihajla Pupina"], "Zid - povratak preko bulevara": ["Bulevar Mihajla Pupina"],
    "Zemun - Glavna": ["Glavna"], "Kneza Milosa": ["Nemanjina", "Terazije"], "Finis - Terazije": ["Terazije"],
}


def bg_modules(street):
    """OSM moduli jedne ulice: {broj_modula: {"L": obj, "R": obj}} sortirano."""
    col = bpy.data.collections.get("OSMBackground")
    out = {}
    if not col:
        return out
    for o in col.objects:
        if o.get("street") == street:
            out.setdefault(o["module"], {})[o["side"]] = o
    return dict(sorted(out.items()))


def ground_mesh():
    """Tlo (plocnik/trava) ispod pozadinskog modula: 240 x MODULE_LEN m, malo ispod asfalta."""
    me = bpy.data.meshes.get("BG_Ground")
    if me:
        return me
    import bmesh
    me = bpy.data.meshes.new("BG_Ground")
    bm = bmesh.new()
    for x0, x1, m in ((-120, -8, 0), (8, 120, 0)):
        vs = [bm.verts.new(c) for c in ((x0, 0, -0.02), (x1, 0, -0.02), (x1, MODULE_LEN, -0.02), (x0, MODULE_LEN, -0.02))]
        bm.faces.new(vs).material_index = m
    bm.to_mesh(me)
    bm.free()
    me.materials.append(bt_mat("Ground", (0.38, 0.40, 0.36)))
    return me


def bt_mat(name, color):
    m = bpy.data.materials.get("M_" + name)
    if m is None:
        m = bpy.data.materials.new("M_" + name)
        m.use_nodes = True
        next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (*color, 1)
        m.diffuse_color = (*color, 1)
    return m


def section_at(sections, p):
    cur = sections[0]
    for s in sections:
        if p >= s[0]:
            cur = s
    return cur


def plan(race, seed=7):
    """Vrati listu segmenata (ime) za celu stazu: start, deonice, voda na ~12%, navijaci, uspon, cilj."""
    cfg, sections = RACES[race], SECTIONS[race]
    n = int(round(cfg["length"] / SEG_LEN))
    rnd = random.Random(seed)
    segs = []
    for i in range(n):
        p = i / n
        segs.append(section_at(sections, p)[2])
        if section_at(sections, p)[2] == "Seg_Boulevard" and rnd.random() < 0.25:
            segs[-1] = "Seg_Plain"  # malo raznolikosti
    segs[1] = "Seg_Start"
    busy = ("Seg_Water", "Seg_Bridge", "Seg_Start", "Seg_Uphill", "Seg_Downhill")
    # uspon: Brankova ka mostu (realno uzbrdo pa nizbrdo)
    for sec in sections:
        if sec[1] == "Brankov most":
            i = int(n * sec[0]) - 2
            segs[i], segs[i + 1] = "Seg_Uphill", "Seg_Downhill"
    # punktovi sa vodom ravnomerno (ne u finisu, ne na mostu ni usponu)
    for k in range(cfg["water"]):
        i = int(n * (k + 1) / (cfg["water"] + 1) * 0.94)
        while segs[i] in busy:
            i += 1
        segs[i] = "Seg_Water"
    # navijacke zone izmedju punktova
    for k in range(cfg["water"] + 1):
        i = int(n * (k + 0.5) / (cfg["water"] + 1) * 0.94)
        if i > 2 and segs[i] not in busy and segs[i + 1] not in busy:
            segs[i] = segs[i + 1] = "Seg_Fans"
    # finis: navijaci u poslednjih 6%, cilj na kraju
    for i in range(int(n * 0.94), n):
        segs[i] = "Seg_Fans" if i % 2 == 0 else "Seg_Plain"
    # cilj: Seg_Finish ima ciljnu liniju na svom pocetku, pa ide tacno na kraj staze (y = n * SEG_LEN),
    # a iza njega jos nekoliko segmenata da se posle cilja ne vidi praznina
    segs += ["Seg_Finish", "Seg_Fans", "Seg_Plain", "Seg_Plain"]
    return segs, n


def build_route(race):
    sections = SECTIONS[race]
    col = bpy.data.collections.get("Route_" + race)
    if col:
        for o in list(col.objects):
            bpy.data.objects.remove(o, do_unlink=True)
    else:
        col = bpy.data.collections.new("Route_" + race)
        bpy.context.scene.collection.children.link(col)
    segs, n = plan(race)
    total = n * SEG_LEN
    xbase = {"42k": 400.0, "21k": 900.0, "5k": 1400.0}[race]  # pregled: trase jedna pored druge
    z = 0.0
    entries = []
    for i, name in enumerate(segs):
        src = bpy.data.objects[name]
        o = bpy.data.objects.new(f"{race}_{i:03d}_{name}", src.data)  # linked duplicate
        o.location = (xbase, i * SEG_LEN, z)
        col.objects.link(o)
        entries.append({"index": i, "segment": name, "y": i * SEG_LEN, "z": z,
                        "section": section_at(sections, i / n)[1]})
        # Seg_Uphill (0 -> 1.5 m) i Seg_Downhill (1.5 -> 0 m) vec imaju nagib u mesh-u, pa z ostaje 0
    landmarks = []
    for sec in sections:
        for lm, p, side, off in sec[3]:
            src = bpy.data.objects.get(lm)
            if not src:
                continue
            o = bpy.data.objects.new(f"{race}_{lm}", src.data)
            o.location = (xbase + side * off, p * total, 0)
            if not lm.endswith("_Route"):  # _Route varijante su vec orijentisane duz staze
                o.rotation_euler.z = math.radians(-90 if side > 0 else 90)  # fasada (-Y) okrenuta ka stazi
            col.objects.link(o)
            # duzina koju znamenitost zauzima duz staze (posle rotacije je to njena X ili Y dimenzija)
            along = src.dimensions.y if lm.endswith("_Route") else src.dimensions.x
            # udaljenost fasade od ose staze: lokalni -Y (fasada) posle rotacije gleda ka stazi
            front = off + min(v[1] for v in src.bound_box) if not lm.endswith("_Route") else 0.0
            landmarks.append({"name": lm, "y": p * total, "x": side * off, "progress": p,
                              "side": "R" if side > 0 else "L", "halfAlong": along / 2 + 15, "frontX": front})
    background = place_background(race, sections, total, xbase, landmarks, col)
    with open(OUT_JSON.format(race), "w", encoding="utf-8") as f:
        json.dump({"race": race, "segmentLength": SEG_LEN, "moduleLength": MODULE_LEN, "lengthMeters": total,
                   "segments": entries, "landmarks": landmarks, "background": background},
                  f, ensure_ascii=False, indent=1)
    counts = {}
    for s in segs:
        counts[s] = counts.get(s, 0) + 1
    return race, n, int(total), counts


def place_background(race, sections, total, xbase, landmarks, col):
    """Nizanje OSM modula (L/R) i tla duz deonica; strana sa znamenitoscu ostaje prazna oko nje."""
    cursor = {}  # po ulici: sledeci modul (da se isti blokovi ne ponavljaju odmah)
    placed = []
    gm = ground_mesh()
    for k, sec in enumerate(sections):
        y0 = sec[0] * total
        y1 = (sections[k + 1][0] if k + 1 < len(sections) else 1.0) * total
        streets = SECTION_BG.get(sec[1], [])
        y = y0
        si = 0
        while y < y1 - 1.0:
            g = bpy.data.objects.new(f"{race}_ground_{int(y)}", gm)  # tlo svuda, i ispod mostova se ne vidi
            g.location = (xbase, y, 0)
            col.objects.link(g)
            if streets:
                street = streets[si % len(streets)]
                mods = bg_modules(street)
                if mods:
                    keys = list(mods)
                    idx = cursor.get(street, 0) % len(keys)
                    cursor[street] = idx + 1
                    if idx + 1 >= len(keys):
                        si += 1  # ulica potrosena -> sledeca ulica deonice
                    for side, obj in mods[keys[idx]].items():
                        near = [l for l in landmarks if l["side"] == side and
                                abs(l["y"] - (y + MODULE_LEN / 2)) < l["halfAlong"] + MODULE_LEN / 2]
                        if near:
                            # umesto praznog tla: park pored znamenitosti; ispred nje samo uska traka
                            # (zivica + drvored) ako je njena fasada dovoljno daleko od ulice
                            l = near[0]
                            overlaps = abs(l["y"] - (y + MODULE_LEN / 2)) < l["halfAlong"] - 15 + MODULE_LEN / 2 + 5
                            park = None
                            if not overlaps:
                                park = f"BG_Park_{side}"
                            elif l.get("frontX", 0) > 24:   # traka je siroka do 21 m
                                park = f"BG_ParkStrip_{side}"
                            if park and bpy.data.objects.get(park):
                                o = bpy.data.objects.new(f"{race}_{park}_{int(y)}", bpy.data.objects[park].data)
                                o.location = (xbase, y, 0)
                                col.objects.link(o)
                                placed.append({"module": park, "y": y})
                            continue
                        o = bpy.data.objects.new(f"{race}_{obj.name}_{int(y)}", obj.data)
                        o.location = (xbase, y, 0)
                        col.objects.link(o)
                        placed.append({"module": obj.name, "y": y})
            y += MODULE_LEN
    return placed


def main():
    print("OK", [build_route(r) for r in ("42k", "21k", "5k")])


if globals().get("__name__") != "build_route":
    main()
