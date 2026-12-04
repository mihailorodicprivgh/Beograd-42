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
    ("zemun", "Glavna", (2, 3), 6),
]
EXCLUDE_BUILDING = {"church", "cathedral", "chapel", "roof", "construction", "ruins", "garage", "garages", "shed", "kiosk"}
EXCLUDE_NAMES = ("Skupštin", "Скупштин", "Svetog Marka", "Светог Марка", "Moskva", "Москва", "Albanija", "Албанија",
                 "Beograđanka", "Београђанка")

# Linearne boje (Blender/Unity linear): oker, losos, siva, zuta, terakota, bez, plavo-siva, krem, braon
FACADES = [(0.62, 0.42, 0.18), (0.70, 0.35, 0.25), (0.42, 0.42, 0.42), (0.78, 0.62, 0.25), (0.55, 0.25, 0.15),
           (0.72, 0.60, 0.45), (0.35, 0.42, 0.50), (0.80, 0.74, 0.58), (0.40, 0.28, 0.20),
           # Zemun (Glavna): svetle stare kuce - bledozuta, krem, pesak, skoro bela
           (0.86, 0.74, 0.42), (0.88, 0.82, 0.62), (0.80, 0.68, 0.48), (0.90, 0.88, 0.80)]
ROOFS = [(0.45, 0.25, 0.18), (0.38, 0.38, 0.40), (0.55, 0.32, 0.22)]

# Stil po oblasti: Zemun = niske kuce (prizemlje + 1-2 sprata) svetlih fasada; ostale oblasti bez ogranicenja
ZEMUN_FACADES = [9, 10, 11, 12, 7, 5]
ZEMUN_MAX_H = 11.0
STYLE = {"area": None}

# Socijalisticke/moderne zgrade (beton + trakasti prozori, staklo): beton, plavo staklo, tamno staklo, bez-beton
MODERN = [(0.58, 0.58, 0.56), (0.34, 0.46, 0.60), (0.22, 0.28, 0.34), (0.66, 0.60, 0.50)]
MODERN_TEX_PATH = r"C:\Users\PC\UnityProjects\Beograd42\Assets\_Project\Art\Textures\facade_modern.png"
BILL_TEX_PATH = r"C:\Users\PC\UnityProjects\Beograd42\Assets\_Project\Art\Textures\billboards.png"
BILL_ADS = 4                          # broj reklama u atlasu (redovi odozdo nagore)


def facade_x():
    """Novi Beograd: zgrade uvucene iza drvoreda i travnjaka (kao Bulevar Mihajla Pupina); inace ivica trotoara."""
    return 16.0 if STYLE["area"] == "novibeograd" else 9.0


def modern_chance(h, near_x):
    """Verovatnoca da zgrada bude socijalisticka/staklena: Novi Beograd skoro sve, centar visoke ponekad."""
    a = STYLE["area"]
    if a == "novibeograd":
        return 0.8
    if a == "zemun":
        return 0.7 if near_x > 30.0 else 0.0   # soliteri iza Glavne
    return 0.3 if h > 14.0 else 0.08


TEX_PATH = r"C:\Users\PC\UnityProjects\Beograd42\Assets\_Project\Art\Textures\facade_windows.png"
BAY_W, FLOOR_H = 3.0, 3.2   # jedan "bay" teksture = jedan prozor jednog sprata


SHOP_TEX_PATH = r"C:\Users\PC\UnityProjects\Beograd42\Assets\_Project\Art\Textures\shopfront.png"
SHOP_H, SHOP_BAY = 4.2, 5.0   # prizemlje (lokali): visina i sirina jednog izloga
SHOPS = [(0.75, 0.12, 0.10), (0.10, 0.40, 0.25), (0.15, 0.30, 0.65), (0.85, 0.60, 0.10)]  # boje tendi


def _save_img(img, path):
    import os
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()


def facade_texture():
    """Proceduralna piksel-tekstura 128x64 = dva "baya" (prozora) jednog sprata, beli zid (boja fasade se mnozi):
    levi prozor sa drvenim salonima, desni sa francuskim balkonom; prozorske klupice, venac i blag sum zida."""
    img = bpy.data.images.get("facade_windows")
    if img and img.size[0] == 128 and img.size[1] == 64:
        return img
    if img:
        bpy.data.images.remove(img)
    W, H = 128, 64
    img = bpy.data.images.new("facade_windows", W, H)
    rnd = random.Random(7)
    px = []
    for y in range(H):
        for x in range(W):
            bay, u, v = x // 64, (x % 64) / 64, y / H
            n = rnd.uniform(-0.035, 0.035)
            c = (0.97 + n, 0.97 + n, 0.95 + n)                     # zid
            if v < 0.07:
                c = (0.78, 0.77, 0.74)                             # venac izmedju spratova
            win = 0.30 < u < 0.70 and 0.24 < v < 0.84
            if 0.27 < u < 0.73 and 0.19 < v < 0.24:
                c = (0.85, 0.85, 0.82)                             # prozorska klupica
            if win:
                inner = 0.33 < u < 0.67 and 0.27 < v < 0.81
                c = (0.92, 0.92, 0.90) if not inner else (0.16, 0.21, 0.27)
                if inner and (abs(u - 0.5) < 0.016 or abs(v - 0.60) < 0.02):
                    c = (0.92, 0.92, 0.90)                         # precke
                if inner and u + v * 0.5 < 0.62 and u > 0.36:
                    c = (0.30, 0.38, 0.46)                         # odsjaj stakla
            if bay == 0 and (0.17 < u < 0.29 or 0.71 < u < 0.83) and 0.24 < v < 0.84:
                c = (0.45, 0.30, 0.18) if (y % 3) else (0.33, 0.21, 0.12)   # saloni (letvice)
            if bay == 1 and 0.28 < u < 0.72 and 0.24 < v < 0.46:
                if v > 0.43 or (x % 4 == 0) or v < 0.27:
                    c = (0.12, 0.12, 0.13)                         # ograda balkona
            px += [min(1, c[0]), min(1, c[1]), min(1, c[2]), 1.0]
    img.pixels = px
    _save_img(img, TEX_PATH)
    return img


def modern_texture():
    """Piksel-tekstura 128x64 (dva baya jednog sprata) socijalisticke/staklene zgrade: betonski parapet,
    trakasti prozor preko cele sirine sa tankim aluminijumskim precima i odsjajem. Belo se mnozi bojom."""
    img = bpy.data.images.get("facade_modern")
    if img:
        return img
    W, H = 128, 64
    img = bpy.data.images.new("facade_modern", W, H)
    rnd = random.Random(5)
    px = []
    for y in range(H):
        for x in range(W):
            v = y / H
            n = rnd.uniform(-0.03, 0.03)
            c = (0.93 + n, 0.93 + n, 0.92 + n)                     # beton/obloga
            if 0.30 < v < 0.92:
                c = (0.30, 0.36, 0.44)                             # staklo
                if (x * 0.6 + y) % 40 < 7:
                    c = (0.52, 0.60, 0.68)                         # odsjaj
                if x % 21 < 2 or abs(v - 0.62) < 0.015:
                    c = (0.80, 0.80, 0.80)                         # aluminijumske precke
            elif 0.26 < v <= 0.30:
                c = (0.62, 0.62, 0.62)                             # senka ispod trake
            px += [c[0], c[1], c[2], 1.0]
    img.pixels = px
    _save_img(img, MODERN_TEX_PATH)
    return img


def modern_mat(i):
    name = f"M_Modern{i}"
    m = bpy.data.materials.get(name)
    if m and m.get("b42_tex"):
        return m
    m = mat(f"Modern{i}", MODERN[i])
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = modern_texture()
    tex.interpolation = "Closest"
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs["Factor"].default_value = 1.0
    mix.inputs[6].default_value = (*MODERN[i], 1.0)
    nt.links.new(tex.outputs["Color"], mix.inputs[7])
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    m["b42_tex"] = True
    return m


# 5x7 piksel-font za natpise na bilbordima (izmisljene reklame, bez pravih brendova)
FONT = {
    "A": ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
    "B": ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
    "E": ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
    "F": ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
    "G": ["01111", "10000", "10000", "10011", "10001", "10001", "01111"],
    "I": ["11111", "00100", "00100", "00100", "00100", "00100", "11111"],
    "J": ["00111", "00010", "00010", "00010", "00010", "10010", "01100"],
    "K": ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
    "M": ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
    "N": ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
    "O": ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
    "P": ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
    "R": ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
    "S": ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
    "T": ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
    "U": ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
    "0": ["01110", "10011", "10101", "10101", "11001", "10001", "01110"],
    "2": ["01110", "10001", "00001", "00110", "01000", "10000", "11111"],
    "4": ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
    "-": ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
    " ": ["00000"] * 7,
}
# (pozadina, boja slova, akcenat, natpis gore, natpis dole, oblik)
ADS = [((0.85, 0.62, 0.10), (0.25, 0.10, 0.05), (0.95, 0.85, 0.55), "BUREK", "0-24", "burek"),
       ((0.10, 0.30, 0.65), (1.0, 1.0, 1.0), (0.95, 0.20, 0.15), "SPRINT", "GAS", "bottle"),
       ((0.35, 0.18, 0.10), (0.98, 0.90, 0.75), (0.95, 0.95, 0.95), "KAFA", "ODMAH", "cup"),
       ((0.80, 0.12, 0.12), (1.0, 1.0, 1.0), (0.98, 0.85, 0.15), "MARATON", "BG 42", "medal")]


def billboard_texture():
    """Atlas 256x512: 4 izmisljene reklame (256x128), svaka sa pozadinom, ilustracijom i piksel-natpisom."""
    img = bpy.data.images.get("billboards")
    if img:
        return img
    W, CH = 256, 128
    H = CH * BILL_ADS
    img = bpy.data.images.new("billboards", W, H)
    buf = [[(0, 0, 0)] * W for _ in range(H)]
    for k, (bg, fg, ac, t1, t2, shape) in enumerate(ADS):
        y0 = k * CH
        for y in range(CH):
            for x in range(W):
                c = bg
                if y < 6 or y > CH - 7 or x < 6 or x > W - 7:
                    c = (0.95, 0.95, 0.95)                         # beli okvir plakata
                elif (x + y) % 64 < 32 and x > 150:
                    c = tuple(min(1, v * 1.12) for v in bg)        # dijagonalne pruge desno
                buf[y0 + y][x] = c
        # ilustracija desno (centar ~ (200, 64))
        cx, cy = 200, 64
        for y in range(CH):
            for x in range(150, W - 8):
                dx, dy = x - cx, y - cy
                hit = None
                if shape == "burek" and (dx / 38) ** 2 + (dy / 22) ** 2 < 1:
                    hit = ac if (dx + dy * 2) % 14 > 3 else tuple(v * 0.8 for v in ac)
                elif shape == "bottle" and ((abs(dx) < 13 and -40 < dy < 22) or (abs(dx) < 5 and 22 <= dy < 38)):
                    hit = ac if not (-12 < dy < 6) else (1.0, 1.0, 1.0)
                elif shape == "cup":
                    if abs(dx) < 24 and -30 < dy < 14:
                        hit = ac
                    elif 24 <= dx < 34 and -18 < dy < 6 and not (24 <= dx < 29 and -12 < dy < 0):
                        hit = ac
                    elif abs(dx + (dy - 22) * 0.3) < 4 and 18 < dy < 44:
                        hit = (0.85, 0.85, 0.85)                   # para
                elif shape == "medal":
                    if dx * dx + (dy + 10) ** 2 < 26 * 26:
                        hit = ac if dx * dx + (dy + 10) ** 2 > 18 * 18 else (0.85, 0.65, 0.10)
                    elif abs(abs(dx) - 10 - (dy - 16) * 0.3) < 6 and 14 < dy < 52:
                        hit = (0.15, 0.25, 0.70)                   # traka medalje
                if hit:
                    buf[y0 + y][x] = hit

        def text(s, x, ytop, scale, col):
            for ch in s:
                g = FONT.get(ch, FONT[" "])
                for r in range(7):
                    for cc in range(5):
                        if g[r][cc] == "1":
                            for a in range(scale):
                                for b in range(scale):
                                    yy = y0 + ytop - r * scale - a
                                    xx = x + cc * scale + b
                                    if 0 <= yy < H and 0 <= xx < W:
                                        buf[yy][xx] = col
                x += 6 * scale

        sc1 = 4 if len(t1) <= 6 else 3
        text(t1, 16, CH - 18, sc1, fg)
        text(t2, 18, CH - 18 - 7 * sc1 - 12, 3, ac)
    img.pixels = [v for row in buf for c in row for v in (c[0], c[1], c[2], 1.0)]
    _save_img(img, BILL_TEX_PATH)
    return img


def billboard_mat():
    m = bpy.data.materials.get("M_Billboard")
    if m and m.get("b42_tex"):
        return m
    m = mat("Billboard", (1.0, 1.0, 1.0))
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = billboard_texture()
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    m["b42_tex"] = True
    return m


def add_billboard(bm, s, x_face, yc, w, z0, ad, uv):
    """Bilbord na fasadi okrenut ka ulici: ram (kutija) + prednja ploca sa reklamom iz atlasa."""
    h = w * 0.5
    xa, xb = s * (x_face - 0.35), s * x_face        # od fasade 0,35 m ka ulici
    r = bmesh.ops.create_cube(bm, size=1.0)
    lo, hi = sorted((xa, xb))
    for v in r["verts"]:
        v.co.x = lo + (v.co.x + 0.5) * (hi - lo)
        v.co.y = yc + v.co.y * (w + 0.3)
        v.co.z = z0 - 0.15 + (v.co.z + 0.5) * (h + 0.3)
    for f in {f for v in r["verts"] for f in v.link_faces}:
        f.material_index = ROOF_RIM
    # ploca malo ispred rama; u = duz ulice gledano sa staze, v = red reklame u atlasu
    xf = s * (x_face - 0.37)
    # gledano sa staze: desno (s>0) leva ivica slike je na +Y, levo (s<0) na -Y
    ys = (yc + w / 2, yc - w / 2) if s > 0 else (yc - w / 2, yc + w / 2)
    vs = [bm.verts.new((xf, ys[0], z0)), bm.verts.new((xf, ys[1], z0)),
          bm.verts.new((xf, ys[1], z0 + h)), bm.verts.new((xf, ys[0], z0 + h))]
    f = bm.faces.new(vs)
    f.normal_update()
    if f.normal.x * s > 0:          # normala mora gledati ka ulici
        f.normal_flip()
    f.material_index = BILL
    v0, v1 = ad / BILL_ADS, (ad + 1) / BILL_ADS
    for l in f.loops:
        u = 0.0 if abs(l.vert.co.y - ys[0]) < 1e-4 else 1.0
        l[uv].uv = (u, v0 if l.vert.co.z < z0 + h / 2 else v1)
    # dva nosaca ispod
    for dy in (-w / 3, w / 3):
        r = bmesh.ops.create_cube(bm, size=1.0)
        for v in r["verts"]:
            v.co.x = lo + (v.co.x + 0.5) * (hi - lo)
            v.co.y = yc + dy + v.co.y * 0.2
            v.co.z = z0 - 1.2 + (v.co.z + 0.5) * 1.1
        for f2 in {f2 for v in r["verts"] for f2 in v.link_faces}:
            f2.material_index = ROOF_RIM


def add_trees(bm, s, rnd):
    """Novi Beograd: travnjak i dva drvoreda izmedju trotoara i uvucenih zgrada."""
    xa, xb = sorted((s * 8.0, s * 15.6))
    f = bm.faces.new([bm.verts.new(c) for c in ((xa, 0, 0.02), (xb, 0, 0.02), (xb, MODULE_LEN, 0.02), (xa, MODULE_LEN, 0.02))])
    f.material_index = TREE + 3
    for ri, rx in enumerate((9.8, 13.6)):
        y = rnd.uniform(1, 4) + (3.5 if ri else 0.0)
        while y < MODULE_LEN - 2:
            tx, h = rx + rnd.uniform(-0.5, 0.5), rnd.uniform(3.0, 4.6)
            r = bmesh.ops.create_cube(bm, size=1.0)
            for v in r["verts"]:
                v.co.x = s * tx + v.co.x * 0.3
                v.co.y = y + v.co.y * 0.3
                v.co.z = (v.co.z + 0.5) * h
            for f in {f for v in r["verts"] for f in v.link_faces}:
                f.material_index = TREE
            r = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=rnd.uniform(1.8, 2.6))
            for v in r["verts"]:
                v.co.z *= 0.9
                v.co += Vector((s * tx, y, h + 1.1))
            mi = TREE + (1 if rnd.random() < 0.5 else 2)
            for f in {f for v in r["verts"] for f in v.link_faces}:
                f.material_index = mi
            y += rnd.uniform(6.5, 9.5)


def shop_texture():
    """Piksel-tekstura prizemlja 64x64 (jedan izlog, 5 m x 4,2 m): podnozje, izlog sa okvirom i vratima,
    prugasta tenda i tabla sa "natpisom". Belo/sivo se mnozi bojom tende."""
    img = bpy.data.images.get("shopfront")
    if img:
        return img
    S = 64
    img = bpy.data.images.new("shopfront", S, S)
    rnd = random.Random(11)
    px = []
    for y in range(S):
        for x in range(S):
            u, v = x / S, y / S
            c = (0.35, 0.35, 0.36)                                  # stub/okvir (tamno sivo)
            if v < 0.06:
                c = (0.28, 0.27, 0.27)                              # podnozje
            elif 0.08 < v < 0.66 and 0.06 < u < 0.94:
                c = (0.14, 0.19, 0.24)                              # staklo
                if 0.62 < u < 0.82 and v < 0.62:
                    c = (0.10, 0.10, 0.11) if 0.64 < u < 0.80 else (0.35, 0.35, 0.36)   # vrata
                elif (u * 1.4 + v) % 0.9 < 0.08:
                    c = (0.34, 0.42, 0.50)                          # odsjaj
            elif 0.68 < v < 0.84:
                c = (1.0, 1.0, 1.0) if (x // 6) % 2 == 0 else (0.72, 0.72, 0.72)   # tenda (pruge)
                if v < 0.70:
                    c = (0.5, 0.5, 0.5)                             # senka tende
            elif 0.86 < v < 0.98:
                c = (0.22, 0.22, 0.24)                              # tabla
                if 0.15 < u < 0.85 and 0.89 < v < 0.95 and rnd.random() < 0.55:
                    c = (0.95, 0.93, 0.85)                          # "slova"
            px += [c[0], c[1], c[2], 1.0]
    img.pixels = px
    _save_img(img, SHOP_TEX_PATH)
    return img


def shop_mat(i):
    """Lokal u prizemlju: tekstura izloga pomnozena bojom tende."""
    name = f"M_Shop{i}"
    m = bpy.data.materials.get(name)
    if m and m.get("b42_tex"):
        return m
    m = mat(f"Shop{i}", SHOPS[i])
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = shop_texture()
    tex.interpolation = "Closest"
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    mix.blend_type = "MULTIPLY"
    mix.inputs["Factor"].default_value = 1.0
    mix.inputs[6].default_value = (*SHOPS[i], 1.0)
    nt.links.new(tex.outputs["Color"], mix.inputs[7])
    nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    m["b42_tex"] = True
    return m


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


def assign_uvs(bm, shop_first=None):
    """UV u metrima: zidovi -> (duz zida / 2 baya, (visina - prizemlje) / FLOOR_H), prizemlje (lokali) ->
    (duz zida / SHOP_BAY, visina / SHOP_H), krovovi -> planarno odozgo."""
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        if abs(f.normal.z) < 0.5:
            d = Vector((-f.normal.y, f.normal.x, 0.0))
            if d.length < 1e-6:
                continue
            d.normalize()
            shop = shop_first is not None and shop_first <= f.material_index < shop_first + len(SHOPS)
            for l in f.loops:
                if shop:
                    l[uv].uv = (l.vert.co.dot(d) / SHOP_BAY, l.vert.co.z / SHOP_H)
                else:
                    l[uv].uv = (l.vert.co.dot(d) / (2 * BAY_W), (l.vert.co.z - SHOP_H) / FLOOR_H)
        else:
            for l in f.loops:
                l[uv].uv = (l.vert.co.x / 10.0, l.vert.co.y / 10.0)


def roof_mat(i):
    return mat(f"Roof{i}", ROOFS[i])


ROOF_RIM = len(FACADES) + len(ROOFS)            # indeks materijala ivice atike
SKYLINE = ROOF_RIM + 1 + len(SHOPS)             # indeks materijala siluete
MODERN0 = SKYLINE + 1                           # socijalisticke/staklene fasade
BILL = MODERN0 + len(MODERN)                    # ploca bilborda
TREE = BILL + 1                                 # kora, lisce, lisce2, trava (drvored Novog Beograda)



def add_building(bm, verts, h, rnd, near_x=9.0):
    """Ekstruzija osnove (lista BMVert na z=0) do visine h: zidovi (fasada), krov sa atikom.
    Vraca False ako osnova nije validan poligon."""
    try:
        f = bm.faces.new(verts)
    except ValueError:
        return False
    f.normal_update()
    if f.normal.z < 0:
        f.normal_flip()
    fi, ri = rnd.randrange(len(FACADES) - 4), rnd.randrange(len(ROOFS))   # zemunske boje samo u Zemunu
    if STYLE["area"] == "zemun":
        fi, ri = rnd.choice(ZEMUN_FACADES), 2   # svetla fasada, crveni crep
    if rnd.random() < modern_chance(h, near_x):
        fi, ri = MODERN0 + rnd.randrange(len(MODERN)), 1   # socijalisticka/staklena zgrada, ravan sivi krov
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    new_faces = [g for g in ext["geom"] if isinstance(g, bmesh.types.BMFace)]
    for v in (g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)):
        v.co.z += h
    f.material_index = len(FACADES) + ri  # donje lice (brise se kasnije)
    for nf in new_faces:
        nf.material_index = len(FACADES) + ri  # krov
        for e in nf.edges:
            for lf in e.link_faces:
                if lf is not nf and lf is not f:
                    lf.material_index = fi  # zidovi
        # atika: uski zidic oko ivice krova (krov se spusti 0,6 m unutar ivice)
        try:
            ins = bmesh.ops.inset_region(bm, faces=[nf], thickness=0.35, depth=0.0)
            for rf in ins["faces"]:
                rf.material_index = ROOF_RIM
            ex = bmesh.ops.extrude_face_region(bm, geom=[nf])
            for v in (g for g in ex["geom"] if isinstance(g, bmesh.types.BMVert)):
                v.co.z -= 0.6
            for g in ex["geom"]:
                if isinstance(g, bmesh.types.BMFace):
                    g.material_index = len(FACADES) + ri
            bmesh.ops.delete(bm, geom=[nf], context="FACES")   # stari gornji poklopac
        except Exception:
            pass
    return True


FRONT_X = 14.0   # zgrada cija je fasada blize od ovoga cini "ulicni front"
MIN_GAP = 7.0    # praznina u frontu veca od ovoga se popunjava


def fill_gaps(bm, fronts, s, rnd, lv_range):
    """Popuni praznine u uličnom frontu modula zgradama (sirina 9-18 m, dubina 12-22 m, uske prolaze ostavi),
    da ulica ne deluje prazno. Zgrade iza fronta (dalje od FRONT_X) ne racunaju se kao front."""
    fx = facade_x()
    front_x = fx + (FRONT_X - FACADE_X)
    iv = sorted((a, b) for a, b, x, _ in fronts if x < front_x)
    gaps, cur = [], 0.0
    for a, b in iv:
        if a - cur > MIN_GAP:
            gaps.append((cur, a))
        cur = max(cur, b)
    if MODULE_LEN - cur > MIN_GAP:
        gaps.append((cur, MODULE_LEN))
    for g0, g1 in gaps:
        y = g0 + rnd.uniform(1.0, 2.5)
        while g1 - y > 6.0:
            w = min(rnd.uniform(9, 18), g1 - y - 1.0)
            if w < 5.0:
                break
            x0 = fx + rnd.uniform(0, 1.5)
            d = rnd.uniform(12, 22)
            # ne zabijaj se u zgradu koja stoji dublje iza praznine
            behind = [x for a, b, x, _ in fronts if x >= front_x and a < y + w and b > y]
            if behind:
                d = min(d, min(behind) - x0 - 0.5)
            if d < 4.0:
                y += w
                continue
            xs = (s * x0, s * (x0 + d))
            vs = [bm.verts.new((x, yy, 0.0)) for x, yy in ((xs[0], y), (xs[1], y), (xs[1], y + w), (xs[0], y + w))]
            h = rnd.randint(*lv_range) * 3.2 + 1.0
            if add_building(bm, vs, h, rnd, near_x=x0):
                fronts.append((y, y + w, x0, h))
            y += w + rnd.uniform(0.0, 2.0)


def add_skyline(bm, mod, side, rnd, mi=None):
    """Silueta grada iza ulice: nizovi jednobojnih blokova (magla ih utapa u horizont),
    da se izmedju i iza zgrada ne vidi praznina."""
    s = 1 if side == "R" else -1
    mi = SKYLINE if mi is None else mi
    for row, (x0, x1, hmin, hmax) in enumerate(((55, 75, 14, 34), (85, 110, 22, 55))):
        y = rnd.uniform(0, 8)
        while y < MODULE_LEN:
            w = rnd.uniform(10, 22)
            d = rnd.uniform(8, 14)
            h = rnd.uniform(hmin, hmax)
            xa = s * rnd.uniform(x0, x1)
            xb = xa + s * d
            ya, yb = y, min(y + w, MODULE_LEN)
            vs = [bm.verts.new((x, yy, z)) for z in (0.0, h) for (x, yy) in
                  ((xa, ya), (xb, ya), (xb, yb), (xa, yb))]
            for q in ((0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)):
                try:
                    f = bm.faces.new([vs[i] for i in q])
                    f.material_index = mi
                except ValueError:
                    pass
            y += w + rnd.uniform(1, 6)
    bmesh.ops.recalc_face_normals(bm, faces=[f for f in bm.faces if f.material_index == mi])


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
    STYLE["area"] = area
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
    fronts = {}  # (modul, strana) -> [(y_min, y_max, najbliza |x|)] za popunu praznina
    for t, sd in cands:
        side = 1 if sd[0][1] > 0 else -1
        pts = []
        for s, d in sd:
            nd = facade_x() + max(0.0, abs(d) - shift[side])
            pts.append(Vector((side * nd, s, 0)))
        if min(abs(p.x) for p in pts) > MAX_D:
            continue
        cs = sum(p.y for p in pts) / len(pts)
        mod = int(cs // MODULE_LEN)
        key = (mod, "R" if side > 0 else "L")  # leva i desna strana su posebni moduli
        bm = bms.setdefault(key, bmesh.new())
        y0 = mod * MODULE_LEN
        verts = [bm.verts.new((p.x, p.y - y0, 0.0)) for p in pts]
        h = building_height(t, rnd, lv_range)
        if area == "zemun" and min(abs(p.x) for p in pts) < 30.0:
            h = min(h, ZEMUN_MAX_H)   # ulicni front Glavne: niske kuce; soliteri Novog Beograda ostaju u pozadini
        near_x = min(abs(p.x) for p in pts)
        if add_building(bm, verts, h, rnd, near_x=near_x):
            ys = [p.y - y0 for p in pts]
            fronts.setdefault(key, []).append((min(ys), max(ys), near_x, h))
    # 4) popuna praznina u uličnom frontu (OSM ima rupe: placevi, raskrsnice, nedostajuci podaci)
    n_mod = int(total // MODULE_LEN) + 1
    for mod in range(n_mod):
        for side in ("L", "R"):
            key = (mod, side)
            if key not in bms and not any(k[0] == mod for k in bms):
                continue  # ceo modul prazan sa obe strane (npr. iza kraja ulice) - ne izmisljaj ulicu
            bm = bms.setdefault(key, bmesh.new())
            fill_gaps(bm, fronts.setdefault(key, []), 1 if side == "R" else -1, rnd, lv_range)
    names = []
    shop_first = len(FACADES) + len(ROOFS) + 1
    for (mod, side), bm in sorted(bms.items()):
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.z < -0.99], context="FACES")  # dna zgrada
        # prizemlje: zidovi se seku na SHOP_H, donji deo postaje lokal (boja tende po fasadi zgrade)
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:],
                               plane_co=(0, 0, SHOP_H), plane_no=(0, 0, 1))
        for f in bm.faces:
            if abs(f.normal.z) < 0.5 and f.material_index < len(FACADES) and f.calc_center_median().z < SHOP_H:
                f.material_index = shop_first + f.material_index % len(SHOPS)
        assign_uvs(bm, shop_first)
        s = 1 if side == "R" else -1
        # bilbordi na visim zgradama uličnog fronta (kao na Slaviji i Bulevaru)
        uv = bm.loops.layers.uv.verify()
        for a, b, x, h in fronts.get((mod, side), []):
            span = b - a
            if x < facade_x() + 2.5 and h >= 12.0 and span >= 10.0 and rnd.random() < 0.3:
                w = min(9.0, span * 0.6)
                z0 = min(max(SHOP_H + 2.5, h * 0.45), h - w * 0.5 - 1.0)
                add_billboard(bm, s, x, (a + b) / 2, w, z0, rnd.randrange(BILL_ADS), uv)
        if area == "novibeograd":
            add_trees(bm, s, rnd)
        add_skyline(bm, mod, side, rnd)
        name = "BG_" + street.replace(" ", "") + f"_{mod:02d}_{side}"
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        for i in range(len(FACADES)):
            me.materials.append(facade_mat(i))
        for i in range(len(ROOFS)):
            me.materials.append(roof_mat(i))
        me.materials.append(mat("RoofRim", (0.62, 0.60, 0.56)))          # ROOF_RIM
        for i in range(len(SHOPS)):
            me.materials.append(shop_mat(i))
        me.materials.append(mat("Skyline", (0.52, 0.60, 0.70)))          # SKYLINE
        for i in range(len(MODERN)):
            me.materials.append(modern_mat(i))                           # MODERN0..
        me.materials.append(billboard_mat())                             # BILL
        for m in (mat("Bark"), mat("Leaf"), mat("Leaf2"), mat("ParkGrass", (0.22, 0.42, 0.16))):
            me.materials.append(m)                                       # TREE..TREE+3
        o = bpy.data.objects.new(name, me)
        o["osm_area"] = area
        o["street"] = street
        o["module"] = mod
        o["side"] = side
        col.objects.link(o)
        names.append(name)
    return names, total


def build_parks(col):
    """Parkovi umesto praznog tla oko znamenitosti: BG_Park_L/R (trava, staze, zivica, drvored, klupe,
    sirok 9-45 m) i BG_ParkStrip_L/R (samo zivica i jedan drvored, 9-15 m, ispred znamenitosti)."""
    rnd = random.Random(99)
    grass, path, hedge = mat("ParkGrass", (0.22, 0.42, 0.16)), mat("ParkPath", (0.60, 0.55, 0.45)), mat("Hedge", (0.12, 0.30, 0.10))
    bark, leaf, leaf2 = mat("Bark"), mat("Leaf"), mat("Leaf2")
    for variant, x1 in (("Park", 45.0), ("ParkStrip", 21.0)):
        for side, s in (("L", -1), ("R", 1)):
            bm = bmesh.new()
            mats = [grass, path, hedge, bark, leaf, leaf2, mat("Skyline", (0.52, 0.60, 0.70))]

            def quad(xa, xb, ya, yb, z, mi):
                xa, xb = sorted((s * xa, s * xb))
                f = bm.faces.new([bm.verts.new(c) for c in ((xa, ya, z), (xb, ya, z), (xb, yb, z), (xa, yb, z))])
                f.material_index = mi

            def cube(xa, xb, ya, yb, za, zb, mi):
                xa, xb = sorted((s * xa, s * xb))
                r = bmesh.ops.create_cube(bm, size=1.0)
                for v in r["verts"]:
                    v.co.x = xa + (v.co.x + 0.5) * (xb - xa)
                    v.co.y = ya + (v.co.y + 0.5) * (yb - ya)
                    v.co.z = za + (v.co.z + 0.5) * (zb - za)
                for f in {f for v in r["verts"] for f in v.link_faces}:
                    f.material_index = mi

            quad(8.0, x1, 0.0, MODULE_LEN, 0.0, 0)
            cube(8.6, 9.4, 0.5, MODULE_LEN - 0.5, 0.0, 0.85, 2)          # zivica uz trotoar
            rows = [11.5, 17.5] if variant == "ParkStrip" else [11.5, 18.0, 30.0, 38.0]
            if variant == "Park":
                quad(23.0, 25.5, 0.0, MODULE_LEN, 0.01, 1)                # setaliste
            for ri, rx in enumerate(rows):
                y = rnd.uniform(2, 6) + (4.0 if ri % 2 else 0.0)
                while y < MODULE_LEN - 2:
                    tx, h = rx + rnd.uniform(-1.2, 1.2), rnd.uniform(2.8, 4.2)
                    cube(tx - 0.14, tx + 0.14, y - 0.14, y + 0.14, 0.0, h, 3)
                    r = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=rnd.uniform(1.6, 2.4))
                    for v in r["verts"]:
                        v.co += Vector((s * tx, y, h + 1.0))
                        v.co.z = h + 1.0 + (v.co.z - h - 1.0) * 0.85
                    mi = 4 if rnd.random() < 0.5 else 5
                    for f in {f for v in r["verts"] for f in v.link_faces}:
                        f.material_index = mi
                    y += rnd.uniform(7, 11)
            if variant == "Park":
                add_skyline(bm, 0, side, rnd, mi=6)   # grad iza parka (da se ne vidi golo tlo do horizonta)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            name = f"BG_{variant}_{side}"
            me = bpy.data.meshes.new(name)
            bm.to_mesh(me)
            bm.free()
            for m in mats:
                me.materials.append(m)
            o = bpy.data.objects.new(name, me)
            o["street"] = "__park__"
            o["module"] = 0
            o["side"] = side
            o.location = (-300 if variant == "Park" else -400, 600, 0)
            col.objects.link(o)


def main():
    col = clear_collection("OSMBackground")
    build_parks(col)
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
