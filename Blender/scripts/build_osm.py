"""Beograd 42 - pozadinske zgrade iz OpenStreetMap podataka (© OpenStreetMap contributors, ODbL).

Ulaz: Overpass JSON fajlovi (zgrade + ulice) za deonice trase, u OSM_DIR.
Ideja: za izabranu ulicu trase pravimo glatku osu, a svaku zgradu blizu ulice prebacimo u
"ispravljene" koordinate (s = predjeno duz ulice, d = bocni odmak). Tako krivudava ulica postaje
prav koridor za runner, a zgrade zadrzavaju pravi oblik, raspored i visinu.
Fasade se primaknu do ivice trotoara (sirina pravog bulevara se sabije), pa se koridor sece na
module od MODULE_LEN metara koje Unity nize preko object poola.
"""
import bpy, bmesh, json, math, random, sys, importlib
from mathutils import Vector

SCRIPTS = r"C:\Users\PC\UnityProjects\Beograd42\Blender\scripts"
OSM_DIR = r"C:\Users\PC\UnityProjects\Beograd42\Blender\osm"
if SCRIPTS not in sys.path:
    sys.path.insert(0, SCRIPTS)
import build_track as bt
importlib.reload(bt)
from build_track import mat, clear_collection

MODULE_LEN = 120.0       # duzina pozadinskog modula (4 segmenta staze)
FACADE_X = 9.0           # fasada najblize zgrade pocinje na |x| = 9 m (ivica trotoara)
MAX_D = 110.0            # zgrade dalje od ovoga (posle sabijanja) se ne uzimaju
BIN = 15.0               # korak za glacanje ose ulice

# (oblast, ulica, podrazumevani broj spratova (min,max), seed)
CORRIDORS = [
    ("start", "Bulevar kralja Aleksandra", (3, 6), 1),
    ("slavija", "Beogradska", (4, 7), 2),
    ("slavija", "Nemanjina", (4, 8), 3),
    ("terazije", "Terazije", (5, 8), 4),
    ("novibeograd", "Bulevar Mihajla Pupina", (6, 16), 5),
    ("zemun", "Glavna", (2, 4), 6),
]
EXCLUDE_BUILDING = {"church", "cathedral", "chapel", "roof", "construction", "ruins", "garage", "garages", "shed", "kiosk"}
EXCLUDE_NAMES = ("Skupštin", "Скупштин", "Svetog Marka", "Светог Марка", "Moskva", "Москва", "Albanija", "Албанија",
                 "Beograđanka", "Београђанка")

# Linearne boje (Blender/Unity linear): oker, losos, siva, zuta, terakota, bez, plavo-siva, krem, braon
FACADES = [(0.62, 0.42, 0.18), (0.70, 0.35, 0.25), (0.42, 0.42, 0.42), (0.78, 0.62, 0.25), (0.55, 0.25, 0.15),
           (0.72, 0.60, 0.45), (0.35, 0.42, 0.50), (0.80, 0.74, 0.58), (0.40, 0.28, 0.20)]
ROOFS = [(0.45, 0.25, 0.18), (0.38, 0.38, 0.40), (0.55, 0.32, 0.22)]


TEX_PATH = r"C:\Users\PC\UnityProjects\Beograd42\Assets\_Project\Art\Textures\facade_windows.png"
BAY_W, FLOOR_H = 3.0, 3.2   # jedan "bay" teksture = jedan prozor jednog sprata


def facade_texture():
    """Proceduralna tekstura 128x128: beli zid + tamni prozor sa okvirom. Boja fasade se mnozi u materijalu."""
    img = bpy.data.images.get("facade_windows")
    if img:
        return img
    import os
    S = 128
    img = bpy.data.images.new("facade_windows", S, S)
    px = []
    for y in range(S):
        for x in range(S):
            u, v = x / S, y / S
            if 0.22 < u < 0.78 and 0.22 < v < 0.82:          # prozor
                inner = 0.27 < u < 0.73 and 0.27 < v < 0.77
                c = (0.20, 0.25, 0.31) if inner else (0.92, 0.92, 0.90)
                if inner and abs(u - 0.5) < 0.012:              # srednja precka
                    c = (0.92, 0.92, 0.90)
            elif v < 0.06:                                     # razdelni venac izmedju spratova
                c = (0.80, 0.80, 0.78)
            else:
                c = (1.0, 1.0, 1.0)
            px += [c[0], c[1], c[2], 1.0]
    img.pixels = px
    os.makedirs(os.path.dirname(TEX_PATH), exist_ok=True)
    img.filepath_raw = TEX_PATH
    img.file_format = "PNG"
    img.save()
    return img


def facade_mat(i):
    """Materijal fasade: tekstura prozora pomnozena bojom fasade (u Unityju: Base Map + Color)."""
    name = f"M_Facade{i}"
    m = bpy.data.materials.get(name)
    if m and m.get("b42_tex"):
        return m
    m = mat(f"Facade{i}", FACADES[i])
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = facade_texture()
    tex.interpolation = "Closest"
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs["Factor"].default_value = 1.0
    mix.inputs[6].default_value = (*FACADES[i], 1.0)     # A = boja fasade
    nt.links.new(tex.outputs["Color"], mix.inputs[7])     # B = tekstura
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    m["b42_tex"] = True
    return m


def assign_uvs(bm):
    """UV u metrima: zidovi -> (duz zida / BAY_W, visina / FLOOR_H), krovovi -> planarno odozgo."""
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        if abs(f.normal.z) < 0.5:
            d = Vector((-f.normal.y, f.normal.x, 0.0))
            if d.length < 1e-6:
                continue
            d.normalize()
            for l in f.loops:
                l[uv].uv = (l.vert.co.dot(d) / BAY_W, l.vert.co.z / FLOOR_H)
        else:
            for l in f.loops:
                l[uv].uv = (l.vert.co.x / 10.0, l.vert.co.y / 10.0)


def roof_mat(i):
    return mat(f"Roof{i}", ROOFS[i])


def load(area):
    j = json.load(open(f"{OSM_DIR}\\{area}.json", encoding="utf-8"))
    nodes = {e["id"]: (e["lat"], e["lon"]) for e in j["elements"] if e["type"] == "node"}
    lat0 = sum(v[0] for v in nodes.values()) / len(nodes)
    lon0 = sum(v[1] for v in nodes.values()) / len(nodes)
    kx = 111320.0 * math.cos(math.radians(lat0))

    def xy(nid):  # lokalne metarske koordinate: x istok, y sever
        la, lo = nodes[nid]
        return Vector(((lo - lon0) * kx, (la - lat0) * 111320.0))

    ways = [e for e in j["elements"] if e["type"] == "way"]
    return ways, nodes, xy


def street_axis(ways, nodes, xy, name):
    """Glatka osa ulice: tacke svih traka ulice, PCA pravac, usrednjavanje po binovima duz pravca."""
    pts = []
    for w in ways:
        t = w.get("tags", {})
        if "highway" in t and (t.get("name:sr-Latn") == name or t.get("name") == name):
            pts += [xy(n) for n in w["nodes"] if n in nodes]
    c = sum(pts, Vector((0, 0))) / len(pts)
    sxx = sum((p.x - c.x) ** 2 for p in pts); syy = sum((p.y - c.y) ** 2 for p in pts)
    sxy = sum((p.x - c.x) * (p.y - c.y) for p in pts)
    ang = 0.5 * math.atan2(2 * sxy, sxx - syy)
    u = Vector((math.cos(ang), math.sin(ang))); n = Vector((-u.y, u.x))
    bins = {}
    for p in pts:  # usrednjavanje gusto rasporedjenih tacaka obe kolovozne trake
        k = int(((p - c).dot(u)) // BIN)
        bins.setdefault(k, []).append(p)
    poly = []
    for k in sorted(bins):
        b = bins[k]
        poly.append(sum(b, Vector((0, 0))) / len(b))
    for _ in range(2):  # blago glacanje
        poly = [poly[0]] + [(poly[i - 1] + poly[i] * 2 + poly[i + 1]) / 4 for i in range(1, len(poly) - 1)] + [poly[-1]]
    return poly


def project(poly, cum, p):
    """Najbliza tacka na polyline -> (s, d); d > 0 desno u smeru kretanja."""
    best = None
    for i in range(len(poly) - 1):
        a, b = poly[i], poly[i + 1]
        ab = b - a; L = ab.length
        if L < 1e-6:
            continue
        t = max(0.0, min(1.0, (p - a).dot(ab) / (L * L)))
        q = a + ab * t
        dist = (p - q).length
        if best is None or dist < best[0]:
            tang = ab / L
            right = Vector((tang.y, -tang.x))
            best = (dist, cum[i] + L * t, (p - q).dot(right), t, i)
    _, s, d, t, i = best
    # zgrade iza krajeva ose se ne racunaju (t=0 na prvom ili t=1 na poslednjem segmentu)
    edge = (i == 0 and t <= 0.0) or (i == len(poly) - 2 and t >= 1.0)
    return s, d, edge


def building_height(t, rnd, lv_range):
    if "height" in t:
        try:
            return float(str(t["height"]).split()[0])
        except ValueError:
            pass
    if "building:levels" in t:
        try:
            return float(str(t["building:levels"]).split(";")[0]) * 3.2 + 1.0
        except ValueError:
            pass
    return rnd.randint(*lv_range) * 3.2 + 1.0


def build_corridor(area, street, lv_range, seed, col):
    rnd = random.Random(seed)
    ways, nodes, xy = load(area)
    poly = street_axis(ways, nodes, xy, street)
    cum = [0.0]
    for a, b in zip(poly, poly[1:]):
        cum.append(cum[-1] + (b - a).length)
    total = cum[-1]

    # 1) kandidati: zgrade u (s, d) prostoru
    cands = []
    for w in ways:
        t = w.get("tags", {})
        if "building" not in t or t.get("building") in EXCLUDE_BUILDING:
            continue
        if any(x in t.get("name", "") for x in EXCLUDE_NAMES):
            continue
        ring = [xy(n) for n in w["nodes"] if n in nodes]
        if len(ring) < 4:
            continue
        if (ring[0] - ring[-1]).length < 0.01:
            ring = ring[:-1]
        sd = [project(poly, cum, p) for p in ring]
        if any(e for _, _, e in sd):
            continue
        ds = [d for _, d, _ in sd]
        if min(ds) < 0 < max(ds):  # zgrada preko ose ulice (npr. nadvoznjak) - preskoci
            continue
        cands.append((t, [(s, d) for s, d, _ in sd]))

    # 2) sabijanje sirine: najblize fasade na svakoj strani pomeri na FACADE_X
    near = {1: [], -1: []}
    for _, sd in cands:
        side = 1 if sd[0][1] > 0 else -1
        near[side].append(min(abs(d) for _, d in sd))
    shift = {k: (sorted(v)[max(0, len(v) // 20)] if v else 10.0) for k, v in near.items()}  # 5. percentil

    # 3) ekstruzija u modulima
    bms = {}
    for t, sd in cands:
        side = 1 if sd[0][1] > 0 else -1
        pts = []
        for s, d in sd:
            nd = FACADE_X + max(0.0, abs(d) - shift[side])
            pts.append(Vector((side * nd, s, 0)))
        if min(abs(p.x) for p in pts) > MAX_D:
            continue
        cs = sum(p.y for p in pts) / len(pts)
        mod = int(cs // MODULE_LEN)
        key = (mod, "R" if side > 0 else "L")  # leva i desna strana su posebni moduli
        bm = bms.setdefault(key, bmesh.new())
        y0 = mod * MODULE_LEN
        verts = [bm.verts.new((p.x, p.y - y0, 0.0)) for p in pts]
        try:
            f = bm.faces.new(verts)
        except ValueError:
            continue
        f.normal_update()
        if f.normal.z < 0:
            f.normal_flip()
        h = building_height(t, rnd, lv_range)
        fi, ri = rnd.randrange(len(FACADES)), rnd.randrange(len(ROOFS))
        ext = bmesh.ops.extrude_face_region(bm, geom=[f])
        new_faces = [g for g in ext["geom"] if isinstance(g, bmesh.types.BMFace)]
        for v in (g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)):
            v.co.z += h
        f.material_index = len(FACADES) + ri  # donje lice (ne vidi se)
        for nf in new_faces:
            nf.material_index = len(FACADES) + ri  # krov
            for e in nf.edges:
                for lf in e.link_faces:
                    if lf is not nf and lf is not f:
                        lf.material_index = fi  # zidovi
    names = []
    for (mod, side), bm in sorted(bms.items()):
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.z < -0.99], context="FACES")  # dna zgrada
        assign_uvs(bm)
        name = "BG_" + street.replace(" ", "") + f"_{mod:02d}_{side}"
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        for i in range(len(FACADES)):
            me.materials.append(facade_mat(i))
        for i in range(len(ROOFS)):
            me.materials.append(roof_mat(i))
        o = bpy.data.objects.new(name, me)
        o["osm_area"] = area
        o["street"] = street
        o["module"] = mod
        o["side"] = side
        col.objects.link(o)
        names.append(name)
    return names, total


def main():
    col = clear_collection("OSMBackground")
    for m in [m for m in bpy.data.materials if m.name.startswith("M_Facade")]:  # paleta se mozda promenila
        bpy.data.materials.remove(m)
    report = []
    xoff = 0.0
    for area, street, lv, seed in CORRIDORS:
        names, total = build_corridor(area, street, lv, seed, col)
        for n in names:  # pregled: svaki koridor u svojoj koloni, moduli redom po Y
            o = bpy.data.objects[n]
            o.location = (xoff, 600 + o["module"] * MODULE_LEN, 0)
        report.append((street, len(names), int(total)))
        xoff += 280
    print("OK", report)


if globals().get("__name__") != "build_osm":
    main()
