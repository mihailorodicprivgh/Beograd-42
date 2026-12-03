"""Beograd 42 - likovi u retro stilu (PS1/PS2 estetika, kao Mouthwashing / Schedule I).

Kako se pravi lik:
  1. Telo je JEDAN neprekinut low-poly mesh: Skin modifikator preko "skeleta" od tacaka (bez kugli i spojeva).
  2. Glava je zaobljena kocka (krupna, crtana), nos i usi su mali low-poly delovi.
  3. Sve boje i detalji su u MALOJ teksturi (256x256, piksel-art, point filter): lice je nacrtano u teksturi
     (oci, obrve, usta, senke), tkanina ima sum, patike prugu, startni broj je ispisan piksel-fontom.
  4. Rig ima Mixamo imena kostiju i automatske tezine -> Unity Humanoid prenosi gotove animacije (Mixamo/Quaternius).
Lik je u T-pozi i gleda ka -Y. Animacije se NE prave ovde.
"""
import bpy, bmesh, math, os, random
import numpy as np
from mathutils import Vector

COL_NAME = "Characters"
TEX_DIR = r"C:\Users\PC\UnityProjects\Beograd42\Assets\_Project\Art\Textures\Characters"
TEX_W, TEX_H = 512, 256   # atlas: levo 4x4 polja, desno lice (128x128) i traka tela po visini (32 px)
TILE = 64          # mala polja atlasa (koza, majica, sorc...)
ARM_U, ARM_F = 0.23, 0.20
HEAD_SCALE = 1.0   # glava je uglasta kocka (bez subdivizije, ne skuplja se)

# linearne boje
SKIN_TONES = [(0.80, 0.50, 0.36), (0.66, 0.40, 0.26), (0.45, 0.26, 0.16), (0.86, 0.58, 0.46), (0.30, 0.17, 0.10)]
HAIR_COLORS = [(0.06, 0.04, 0.03), (0.25, 0.12, 0.05), (0.75, 0.52, 0.20), (0.45, 0.10, 0.03), (0.60, 0.60, 0.60)]

# raspored atlasa: (kolona, red) polja od 64px; lice zauzima gornju desnu cetvrtinu (128x128)
TILES = {"skin": (0, 0), "shirt": (1, 0), "shorts": (2, 0), "shoes": (3, 0),
         "socks": (0, 1), "hair": (1, 1), "sole": (2, 1), "bib": (3, 1), "skin_dark": (0, 2), "shirt_dark": (1, 2)}
FACE_ORIGIN = (256, 128)  # px, 128x128
STRIP_X, STRIP_W = 384, 32  # traka tela: boja po visini (patike, carape, koza, sorc, majica)
STRIP_H_M = 1.6             # visina tela (m) koju pokriva traka

# 3x5 piksel font za startne brojeve
FONT = {"0": "111101101101111", "1": "010110010010111", "2": "111001111100111", "3": "111001111001111",
        "4": "101101111001001", "5": "111100111001111", "6": "111100111101111", "7": "111001010010010",
        "8": "111101111101111", "9": "111101111001111"}


# ============================ TEKSTURA (piksel-art) ============================
def srgb(c):
    """Linearna boja -> sRGB 0..1 (slike se cuvaju u sRGB)."""
    return np.array([(x * 12.92 if x <= 0.0031308 else 1.055 * x ** (1 / 2.4) - 0.055) for x in c])


class Atlas:
    def __init__(self, rnd):
        self.px = np.zeros((TEX_H, TEX_W, 4), dtype=np.float32)
        self.px[..., 3] = 1.0
        self.rnd = rnd

    def rect(self, x0, y0, w, h, col):
        self.px[y0:y0 + h, x0:x0 + w, :3] = col

    def noisy_tile(self, name, col, amount=0.06, stripes=None):
        """Polje boje sa zrnastim sumom (tkanina/koza) - daje 'prljav' retro izgled."""
        tx, ty = TILES[name]
        x0, y0 = tx * TILE, ty * TILE
        base = srgb(col)
        n = np.array([[self.rnd.uniform(-amount, amount) for _ in range(TILE)] for _ in range(TILE)])
        for k in range(3):
            self.px[y0:y0 + TILE, x0:x0 + TILE, k] = np.clip(base[k] + n, 0, 1)
        if stripes:  # npr. pruga na patikama ili porub majice
            for (sy, sh, scol) in stripes:
                self.px[y0 + sy:y0 + sy + sh, x0:x0 + TILE, :3] = srgb(scol)

    def ellipse(self, cx, cy, rx, ry, col):
        y, x = np.ogrid[:TEX_H, :TEX_W]
        m = ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 <= 1.0
        self.px[m, :3] = col

    def digits(self, text, x0, y0, scale, col):
        x = x0
        for ch in text:
            bits = FONT.get(ch, "000000000000000")
            for r in range(5):
                for c in range(3):
                    if bits[r * 3 + c] == "1":
                        # red 0 je vrh cifre; slika ide odozdo nagore
                        self.rect(x + c * scale, y0 + (4 - r) * scale, scale, scale, col)
            x += 4 * scale

    def save(self, path):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        name = os.path.splitext(os.path.basename(path))[0]
        img = bpy.data.images.get(name) or bpy.data.images.new(name, TEX_W, TEX_H)
        img.scale(TEX_W, TEX_H)
        img.pixels = self.px.flatten().tolist()
        img.filepath_raw = path
        img.file_format = "PNG"
        img.save()
        return img


def paint_face(atlas, b, skin_col):
    """Lice u polju 128x128: koza, senke, oci, obrve, nos, usta. Koordinate: (0,0) dole levo."""
    fx, fy = FACE_ORIGIN
    S = 128
    skin = srgb(skin_col)
    dark = srgb(tuple(c * 0.72 for c in skin_col))
    blush = srgb((min(1, skin_col[0] * 1.05), skin_col[1] * 0.65, skin_col[2] * 0.62))
    n = np.array([[atlas.rnd.uniform(-0.03, 0.03) for _ in range(S)] for _ in range(S)])
    for k in range(3):
        atlas.px[fy:fy + S, fx:fx + S, k] = np.clip(skin[k] + n, 0, 1)
    E = lambda cx, cy, rx, ry, col: atlas.ellipse(fx + cx, fy + cy, rx, ry, col)
    R = lambda x, y, w, h, col: atlas.rect(fx + x, fy + y, w, h, col)
    white, black = np.array([0.96, 0.95, 0.90]), np.array([0.05, 0.04, 0.05])
    # oci: krupne, malo razlicite (smesno), zenice gledaju malo u stranu
    for side, (cx, rs) in enumerate(((42, 1.0), (86, b["eye_asym"]))):
        E(cx, 70, 15 * rs, 18 * rs, white)
        E(cx + (3 if side == 0 else 1), 67, 7 * rs, 9 * rs, black)
        R(cx + 3, 72, 3, 3, white)  # odsjaj
        # donja senka oka (umor posle 30 km)
        R(cx - 12, 49, 24, 2, dark)
    # obrve: debele, nagnute
    t = int(b["brow_tilt"] * 300)
    bc = srgb(b["hair_color"])
    for cx, s in ((42, -1), (86, 1)):
        for i in range(26):
            yy = 94 + (i - 13) * s * t // 26
            R(cx - 13 + i, yy, 1, 6, bc)
    # senka nosa (sam nos je geometrija) i rumeni obrazi
    E(64, 50, 9, 5, dark)
    E(26, 44, 10, 6, blush)
    E(102, 44, 10, 6, blush)
    # usta: siroko otvorena, zadihana, sa zubima i jezikom
    E(64, 28, 22, 11, np.array([0.18, 0.04, 0.05]))
    R(47, 33, 34, 5, white)
    E(64, 21, 11, 5, np.array([0.85, 0.40, 0.45]))
    if b.get("mustache"):
        for cx in (52, 76):
            E(cx, 40, 13, 5, bc)
    if b.get("stubble"):
        for _ in range(140):
            x, y = atlas.rnd.randrange(30, 98), atlas.rnd.randrange(8, 42)
            R(x, y, 1, 1, dark)


def paint_body_strip(a, b, outfit):
    """Traka 32 px x 256 px: boja tela po visini (0 = tlo, vrh = STRIP_H_M metara)."""
    hz = b["hip_z"]
    row = lambda z: int(round(z / STRIP_H_M * TEX_H))
    dk = lambda c, k=0.65: tuple(x * k for x in c)
    bands = [  # (od z, do z, boja)
        (0.0, 0.035, (0.85, 0.85, 0.82)),          # djon
        (0.035, 0.15, outfit["shoes"]),            # patika
        (0.15, 0.24, outfit["socks"]),             # carapa
        (0.24, hz * 0.74, b["skin"]),              # noga
        (hz * 0.74, hz + 0.11, outfit["shorts"]),  # sorc
        (hz + 0.11, hz + 0.51, outfit["shirt"]),   # majica
        (hz + 0.51, STRIP_H_M, b["skin"]),         # vrat
    ]
    for z0, z1, col in bands:
        r0, r1 = row(z0), max(row(z1), row(z0) + 1)
        base = srgb(col)
        for r in range(r0, min(r1, TEX_H)):
            for k in range(3):
                a.px[r, STRIP_X:STRIP_X + STRIP_W, k] = np.clip(
                    base[k] + np.array([a.rnd.uniform(-0.05, 0.05) for _ in range(STRIP_W)]), 0, 1)
    # detalji: bela pruga na patici, porub sorca i majice (tamnija linija), pertle
    a.rect(STRIP_X, row(0.07), STRIP_W, 3, srgb((0.95, 0.95, 0.95)))
    a.rect(STRIP_X, row(hz * 0.74), STRIP_W, 2, srgb(dk(outfit["shorts"])))
    a.rect(STRIP_X, row(hz + 0.11), STRIP_W, 2, srgb(dk(outfit["shirt"])))
    if outfit.get("short_stripe"):
        a.rect(STRIP_X, row(hz * 0.74) + 3, STRIP_W, 2, srgb((0.9, 0.9, 0.9)))


def build_atlas(name, b, outfit, rnd):
    a = Atlas(rnd)
    a.noisy_tile("skin", b["skin"], 0.03)
    a.noisy_tile("skin_dark", tuple(c * 0.78 for c in b["skin"]), 0.03)
    a.noisy_tile("shirt", outfit["shirt"], 0.06, stripes=[(0, 4, tuple(c * 0.6 for c in outfit["shirt"]))])
    a.noisy_tile("shirt_dark", tuple(c * 0.7 for c in outfit["shirt"]), 0.05)
    a.noisy_tile("shorts", outfit["shorts"], 0.07, stripes=[(26, 5, (0.9, 0.9, 0.9))] if outfit.get("short_stripe") else None)
    a.noisy_tile("shoes", outfit["shoes"], 0.05, stripes=[(30, 7, (0.95, 0.95, 0.95))])
    a.noisy_tile("socks", outfit["socks"], 0.05)
    a.noisy_tile("hair", b["hair_color"], 0.10)
    a.noisy_tile("sole", (0.85, 0.85, 0.82), 0.04)
    # startni broj: beli papir, crne cifre piksel-fontom, 4 "zihernadle"
    a.noisy_tile("bib", (0.92, 0.92, 0.88), 0.03)
    if outfit.get("bib"):
        tx, ty = TILES["bib"]
        txt = outfit["bib"]
        sc = 5 if len(txt) <= 2 else (4 if len(txt) == 3 else 3)
        w = len(txt) * 4 * sc - sc
        a.digits(txt, tx * TILE + (TILE - w) // 2, ty * TILE + (TILE - 5 * sc) // 2, sc, srgb((0.02, 0.02, 0.02)))
        for (px, py) in ((3, 3), (TILE - 6, 3), (3, TILE - 6), (TILE - 6, TILE - 6)):
            a.rect(tx * TILE + px, ty * TILE + py, 3, 3, srgb((0.5, 0.5, 0.55)))
    paint_body_strip(a, b, outfit)
    paint_face(a, b, b["skin"])
    return a.save(os.path.join(TEX_DIR, f"T_{name}.png"))


# ============================ GEOMETRIJA ============================
def skeleton_points(b):
    """Tacke 'skeleta' za Skin modifikator: (ime, pozicija, radijus x, radijus y)."""
    hz, hw, sh, be, L = b["hip_z"], b["hip_w"], b["shoulder_w"], b["belly"], b["limb"]
    P = [
        ("pelvis", (0, 0, hz + 0.02), 0.17 + be * 0.4, 0.12 + be * 0.4),
        ("belly", (0, 0, hz + 0.20), 0.165 + be, 0.125 + be * 1.2),
        ("chest", (0, 0, hz + 0.38), sh - 0.02, 0.13),
        ("neck", (0, 0, hz + 0.50), 0.06, 0.06),
        ("neck_top", (0, 0, hz + 0.60), 0.06, 0.06),
    ]
    for s, side in ((1, "L"), (-1, "R")):
        P += [
            (f"shoulder.{side}", (s * sh, 0, hz + 0.42), 0.068 * L, 0.068 * L),
            (f"elbow.{side}", (s * (sh + ARM_U), 0, hz + 0.42), 0.054 * L, 0.054 * L),
            (f"wrist.{side}", (s * (sh + ARM_U + ARM_F), 0, hz + 0.42), 0.044 * L, 0.044 * L),
            (f"hand.{side}", (s * (sh + ARM_U + ARM_F + 0.10), 0, hz + 0.42), 0.035, 0.058),
            (f"hip.{side}", (s * hw, 0, hz - 0.04), 0.10 * L, 0.10 * L),
            (f"knee.{side}", (s * hw, 0, hz * 0.52), 0.068 * L, 0.068 * L),
            (f"ankle.{side}", (s * hw, 0.01, 0.10), 0.055, 0.055),
            (f"toe.{side}", (s * hw, -0.18, 0.05), 0.065, 0.05),
        ]
    E = [("pelvis", "belly"), ("belly", "chest"), ("chest", "neck"), ("neck", "neck_top")]
    for side in "LR":
        E += [("chest", f"shoulder.{side}"), (f"shoulder.{side}", f"elbow.{side}"), (f"elbow.{side}", f"wrist.{side}"),
              (f"wrist.{side}", f"hand.{side}"), ("pelvis", f"hip.{side}"), (f"hip.{side}", f"knee.{side}"),
              (f"knee.{side}", f"ankle.{side}"), (f"ankle.{side}", f"toe.{side}")]
    return P, E


def build_body_mesh(name, b):
    """Jedan neprekinut mesh tela: Skin modifikator + jedna subdivizija (low-poly ali bez 'kocki')."""
    P, E = skeleton_points(b)
    idx = {n: i for i, (n, *_r) in enumerate(P)}
    me = bpy.data.meshes.new(name + "_Body")
    me.from_pydata([p[1] for p in P], [(idx[a], idx[c]) for a, c in E], [])
    o = bpy.data.objects.new(name + "_Body", me)
    bpy.context.scene.collection.objects.link(o)
    sk = o.modifiers.new("skin", "SKIN")
    sk.branch_smoothing = 0.6
    sk.use_smooth_shade = True
    for i, (_n, _p, rx, ry) in enumerate(P):
        me.skin_vertices[0].data[i].radius = (rx, ry)
    me.skin_vertices[0].data[idx["pelvis"]].use_root = True
    bpy.context.view_layer.objects.active = o
    o.select_set(True)
    bpy.ops.object.modifier_apply(modifier="skin")  # bez subdivizije: uglasti udovi (PS1/PS2 izgled)
    o.select_set(False)
    return o


def rounded_box(name, center, size, subdiv=2, bevel=0.18):
    """Uglasta kutija sa oborenim ivicama (bez zaobljavanja): 'subdiv' se ignorise, ostaje zbog poziva."""
    bpy.ops.mesh.primitive_cube_add(size=1, location=center)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    m = o.modifiers.new("bev", "BEVEL")
    m.width = min(size) * bevel
    m.segments = 1          # jedna kosa ivica = low-poly, ne oblo
    m.limit_method = "NONE"
    bpy.ops.object.modifier_apply(modifier="bev")
    return o


def build_head(name, b):
    """Glava: zaobljena kocka (crtana, krupna) + nos + usi + kosa. Vraca listu objekata i centar glave."""
    hz, hr = b["hip_z"], b["head_r"]
    hc = Vector((0, 0, hz + 0.56 + hr * 0.95))  # dno glave ulazi u vrat (nema "lebdenja")
    parts = []
    k = HEAD_SCALE
    head = rounded_box("head", hc, (hr * 2.0 * k, hr * 1.85 * k, hr * 2.2 * k), 2)
    head["part"] = "head"
    parts.append(head)
    nr = b["nose_r"]
    nose = rounded_box("nose", hc + Vector((0, -hr * 0.98, -hr * 0.12)), (nr * 1.5, nr * 1.6, nr * 1.9), 1)
    nose["part"] = "nose"
    parts.append(nose)
    for s in (1, -1):
        ear = rounded_box("ear", hc + Vector((s * hr * 1.08, hr * 0.05, -hr * 0.05)), (0.035, 0.08, 0.11), 1)
        ear["part"] = "skin_dark"
        parts.append(ear)
    parts += build_hair(b, hc, hr)
    return parts, hc


def build_hair(b, hc, hr):
    style = b["hair"]
    out = []

    def cap(scale=1.06, lift=0.0, cut=0.35):
        """Uglasta frizura: ploca preko temena (do linije cela) + ploca preko potiljka."""
        k = scale * HEAD_SCALE
        top_z0 = hc.z + hr * cut
        top_z1 = hc.z + hr * 1.1 * k + lift
        top = rounded_box("hair", Vector((0, hr * 0.03, (top_z0 + top_z1) / 2)),
                          (hr * 2.0 * k, hr * 1.85 * k, top_z1 - top_z0), bevel=0.25)
        back = rounded_box("hair_back", hc + Vector((0, hr * 0.62, -hr * 0.05)),
                           (hr * 2.0 * k, hr * 0.7, hr * 1.4), bevel=0.25)
        for o in (top, back):
            o["part"] = "hair"
        return [top, back]

    if style == "short":
        out += cap(1.06, 0.0, 0.40)
    elif style == "bald":
        for s in (1, -1):
            t = rounded_box("tuft", hc + Vector((s * hr * 0.95, hr * 0.25, hr * 0.1)), (0.05, hr * 1.1, hr * 0.7), 1)
            t["part"] = "hair"
            out.append(t)
    elif style == "ponytail":
        out += cap(1.06, 0.0, 0.40)
        t = rounded_box("tail", hc + Vector((0, hr * 1.15, -hr * 0.1)), (hr * 0.45, hr * 0.45, hr * 1.2), 1)
        t["part"] = "hair"
        out.append(t)
    elif style == "afro":
        a = rounded_box("afro", hc + Vector((0, hr * 0.15, hr * 0.45)), (hr * 2.7, hr * 2.5, hr * 2.2), 2)
        a["part"] = "hair"
        out.append(a)
    elif style == "mohawk":
        m = rounded_box("mohawk", hc + Vector((0, hr * 0.1, hr * 1.1)), (hr * 0.35, hr * 1.9, hr * 0.7), 1)
        m["part"] = "hair"
        out.append(m)
    if b.get("cap"):
        c = rounded_box("cap", hc + Vector((0, hr * 0.02, hr * 0.72)), (hr * 2.1 * HEAD_SCALE, hr * 1.95 * HEAD_SCALE, hr * 0.95 * HEAD_SCALE), 2)
        c["part"] = "shirt_dark"
        v = rounded_box("visor", hc + Vector((0, -hr * 1.25, hr * 0.48)), (hr * 1.7, hr * 1.0, 0.03), 1)
        v["part"] = "shirt_dark"
        out += [c, v]
    if b.get("headband"):
        # frotir traka: spljosten torus oko glave, iznad obrva
        bpy.ops.mesh.primitive_torus_add(major_radius=hr * 1.43, minor_radius=0.022,
                                         major_segments=4, minor_segments=4, location=hc + Vector((0, 0, hr * 0.68)),
                                         rotation=(0, 0, math.radians(45)))  # 4 segmenta = kvadratna traka
        hb = bpy.context.active_object
        hb.name = "band"
        hb.scale = (1.0, 0.93, 1.3)
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        hb["part"] = "sole"  # beli frotir
        out.append(hb)
    return out


def build_bib(b):
    """Startni broj spreda i na ledjima (kamera u igri gleda trkaca otpozadi)."""
    hz, be = b["hip_z"], b["belly"]
    planes = []
    for front in (True, False):
        # Skin telo je simetricno spreda-pozadi (stomak = ledja), pa obe ploce idu na istu dubinu
        y = (-(0.125 + be * 1.2) - 0.02) if front else (0.125 + be * 1.2 + 0.02)
        bpy.ops.mesh.primitive_plane_add(size=1, location=(0, y, hz + 0.28),
                                         rotation=(math.radians(90), 0, 0 if front else math.pi))
        o = bpy.context.active_object
        o.scale = (0.19, 0.15, 1)
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        planes.append(o)
    bpy.ops.object.select_all(action="DESELECT")
    for o in planes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = planes[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o["part"] = "bib"
    return o


# ============================ ZONE I UV ============================
def classify_body_face(c, b, outfit):
    """Koja tekstura ide na lice tela (po visini i polozaju centra poligona)."""
    hz, sh = b["hip_z"], b["shoulder_w"]
    if c.z < 0.075:
        return "sole"
    if c.z < 0.15:
        return "shoes"
    if c.z < 0.24:
        return "socks"
    if hz * 0.74 < c.z < hz + 0.11 and abs(c.x) < b["hip_w"] + 0.16:
        return "shorts"
    if hz + 0.11 <= c.z < hz + 0.51 and abs(c.x) < (sh + (0.12 if outfit.get("sleeves") else 0.02)):
        return "shirt"
    return "skin"


def tile_uv(tile, p, n):
    """Planarna projekcija u polje atlasa (1 m = polje), unutar polja sa marginom (bez prelivanja)."""
    tx, ty = TILES[tile]
    a = max(range(3), key=lambda k: abs(n[k]))
    u, v = [(p.y, p.z), (p.x, p.z), (p.x, p.y)][a]
    m = 2.0 / TILE
    fu = (u * 2.3) % 1.0
    fv = (v * 2.3) % 1.0
    return ((tx + m + fu * (1 - 2 * m)) * TILE / TEX_W, (ty + m + fv * (1 - 2 * m)) * TILE / TEX_H)


def strip_uv(p, n, cen):
    """Telo: V = visina (traka sa bojama po visini -> ciste ravne granice odece), U = sum unutar trake."""
    a = 0 if abs(n.x) > abs(n.y) else 1
    fu = ((cen.y if a == 0 else cen.x) * 3.0) % 1.0
    off = (p.y - cen.y) if a == 0 else (p.x - cen.x)
    u = min(max(fu + off * 3.0, 0.05), 0.95)
    v = min(max(p.z / STRIP_H_M, 0.002), 0.998)
    return ((STRIP_X + u * STRIP_W) / TEX_W, v)


def assign_uvs(obj, b, outfit, hc):
    me = obj.data
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.verify()
    hr = b["head_r"]
    lay = bm.faces.layers.int.get("part")
    for f in bm.faces:
        part = PART_IDS[f[lay]] if lay else "body"
        cen = f.calc_center_median()
        if part == "body":
            # ruke (van ramena) -> koza/rukav; ostatak tela -> traka po visini (ciste granice odece)
            sleeve_x = b["shoulder_w"] + (0.12 if outfit.get("sleeves") else 0.0)
            if abs(cen.x) > b["shoulder_w"] + 0.01 and cen.z > b["hip_z"] + 0.2:
                zone = "shirt" if abs(cen.x) < sleeve_x else "skin"
            else:
                for l in f.loops:
                    l[uv].uv = strip_uv(l.vert.co, f.normal, cen)
                continue
        else:
            zone = part
        if zone == "head":
            # prednja strana glave -> lice (projekcija spreda), ostalo -> koza
            if f.normal.y < -0.25:
                fx, fy = FACE_ORIGIN
                hw_ = hr * HEAD_SCALE
                for l in f.loops:
                    p = l.vert.co - hc
                    u = min(max(0.5 + p.x / (hw_ * 1.75), 0.0), 1.0)
                    v = min(max(0.5 + p.z / (hw_ * 1.95), 0.0), 1.0)
                    l[uv].uv = ((fx + u * 128) / TEX_W, (fy + v * 128) / TEX_H)
                continue
            zone = "skin"
        if zone == "nose":
            zone = "skin_dark" if f.normal.z < -0.3 else "skin"
        if zone == "bib":
            tx, ty = TILES["bib"]
            bz = b["hip_z"] + 0.28
            for l in f.loops:
                p = l.vert.co
                u = 0.5 + (p.x if f.normal.y < 0 else -p.x) / 0.19
                v = 0.5 + (p.z - bz) / 0.15
                l[uv].uv = ((tx + u) * TILE / TEX_W, (ty + v) * TILE / TEX_H)
            continue
        for l in f.loops:
            # svi uglovi poligona koriste projekciju centra + pomeraj (polje se ne prekida usred poligona)
            l[uv].uv = tile_uv(zone, cen + (l.vert.co - cen) * 0.999, f.normal)
    bm.to_mesh(me)
    bm.free()


PART_IDS = ["body", "head", "nose", "skin_dark", "hair", "shirt_dark", "sole", "bib"]


def tag_part(o, part):
    """Upisi oznaku dela (int) u svaki poligon - prezivljava spajanje mesheva."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    lay = bm.faces.layers.int.get("part") or bm.faces.layers.int.new("part")
    for f in bm.faces:
        f[lay] = PART_IDS.index(part)
    bm.to_mesh(o.data)
    bm.free()


# ============================ RIG (Mixamo imena) ============================
def build_rig(name, b, hc):
    hz, hw, sh, hr = b["hip_z"], b["hip_w"], b["shoulder_w"], b["head_r"]
    az = hz + 0.42
    bones = [
        ("Hips", (0, 0, hz), (0, 0, hz + 0.12), None),
        ("Spine", (0, 0, hz + 0.12), (0, 0, hz + 0.26), "Hips"),
        ("Spine1", (0, 0, hz + 0.26), (0, 0, hz + 0.40), "Spine"),
        ("Spine2", (0, 0, hz + 0.40), (0, 0, hz + 0.48), "Spine1"),
        ("Neck", (0, 0, hz + 0.48), (0, 0, hz + 0.57), "Spine2"),
        ("Head", (0, 0, hz + 0.57), (0, 0, hc.z + hr * 1.1), "Neck"),
    ]
    for s, side in ((1, "Left"), (-1, "Right")):
        bones += [
            (f"{side}Shoulder", (s * 0.05, 0, az), (s * sh, 0, az), "Spine2"),
            (f"{side}Arm", (s * sh, 0, az), (s * (sh + ARM_U), 0, az), f"{side}Shoulder"),
            (f"{side}ForeArm", (s * (sh + ARM_U), 0, az), (s * (sh + ARM_U + ARM_F), 0, az), f"{side}Arm"),
            (f"{side}Hand", (s * (sh + ARM_U + ARM_F), 0, az), (s * (sh + ARM_U + ARM_F + 0.10), 0, az), f"{side}ForeArm"),
            (f"{side}UpLeg", (s * hw, 0, hz - 0.04), (s * hw, 0, hz * 0.52), "Hips"),
            (f"{side}Leg", (s * hw, 0, hz * 0.52), (s * hw, 0.01, 0.10), f"{side}UpLeg"),
            (f"{side}Foot", (s * hw, 0.01, 0.10), (s * hw, -0.12, 0.05), f"{side}Leg"),
            (f"{side}ToeBase", (s * hw, -0.12, 0.05), (s * hw, -0.20, 0.05), f"{side}Foot"),
        ]
    arm = bpy.data.armatures.new(name + "_Rig")
    ob = bpy.data.objects.new(name, arm)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    for n, h, t, p in bones:
        e = arm.edit_bones.new(n)
        e.head, e.tail = h, t
        if p:
            e.parent = arm.edit_bones[p]
    bpy.ops.object.mode_set(mode="OBJECT")
    return ob


def vertex_parts(mesh):
    """Oznaka dela (PART_IDS) za svako teme, iz int atributa poligona."""
    lay = mesh.data.attributes.get("part")
    vp = {}
    for p in mesh.data.polygons:
        for vi in p.vertices:
            vp[vi] = PART_IDS[lay.data[p.index].value]
    return vp


def seg_dist(p, a, c):
    """Udaljenost tacke p od duzi a-c."""
    ab = c - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (p - (a + ab * t)).length


def fix_arm_and_bib_weights(mesh, b, rig):
    """Proceduralne tezine (umesto automatskih, koje su kod sireg torza bile nesimetricne i vezivale
    stomak za ramena -> 'trzanje' ruke/tela u animaciji). Tezine zavise samo od polozaja temena,
    pa su leva i desna strana iste:
    - trup: samo kicma (Hips..Neck); ruke: rame->saka sa blagim prelazom u zglobu; noge: kosti iste strane;
    - prelaz grudi->rame: linearno Spine2->Shoulder po |x|;
    - startni broj (zasebna ploca): samo kicma."""
    vg = mesh.vertex_groups
    vp = vertex_parts(mesh)
    hz, sh, az = b["hip_z"], b["shoulder_w"], b["hip_z"] + 0.42
    zcut = hz + 0.60  # iznad: glava (vec cvrsto na Head)
    joints = [sh, sh + ARM_U, sh + ARM_U + ARM_F]
    chain = ["Shoulder", "Arm", "ForeArm", "Hand"]
    blend = 0.03
    segs = {bn.name: (bn.head_local.copy(), bn.tail_local.copy()) for bn in rig.data.bones}
    spine = ["Hips", "Spine", "Spine1", "Spine2", "Neck"]
    leg = ["UpLeg", "Leg", "Foot", "ToeBase"]

    def set_weights(v, weights):
        for g in list(v.groups):
            vg[g.group].remove([v.index])
        tot = sum(weights.values())
        for n, w in weights.items():
            if w / tot > 0.001:
                (vg.get(n) or vg.new(name=n)).add([v.index], w / tot, "REPLACE")

    def nearest_blend(p, names):
        d = sorted((seg_dist(p, *segs[n]), n) for n in names)[:2]
        return {n: 1.0 / max(x, 0.01) ** 4 for x, n in d}

    for v in mesh.data.vertices:
        if vp.get(v.index) != "body" or v.co.z > zcut:
            continue
        p, ax = v.co, abs(v.co.x)
        side = "Left" if p.x > 0 else "Right"
        r = (p.y ** 2 + (p.z - az) ** 2) ** 0.5
        if ax >= sh - 0.01 and r < 0.09 * b["limb"] + 0.03:
            # ruka: segment po |x| + linearni prelaz oko zgloba
            k = sum(1 for j in joints if ax > j)
            w = {side + chain[k]: 1.0}
            for i, j in enumerate(joints):
                if abs(ax - j) < blend:
                    t = (ax - j + blend) / (2 * blend)
                    w = {side + chain[i]: 1 - t, side + chain[i + 1]: t}
            set_weights(v, w)
        elif sh - 0.09 < ax < sh - 0.01 and r < 0.13 and p.z > hz + 0.3:
            t = (ax - (sh - 0.09)) / 0.08
            set_weights(v, {"Spine2": 1 - t, side + "Shoulder": t})
        elif p.z < hz - 0.02 and ax > 0.015:
            set_weights(v, nearest_blend(p, [side + n for n in leg] + ["Hips"]))
        else:
            set_weights(v, nearest_blend(p, spine))

    # startni broj: samo kicma (po visini, x=0), da ga ramena ne povlace
    for v in mesh.data.vertices:
        if vp.get(v.index) == "bib":
            set_weights(v, nearest_blend(Vector((0, 0, v.co.z)), spine))


# ============================ LIK ============================
def make_character(name, b, outfit, seed=1):
    rnd = random.Random(seed)
    body = build_body_mesh(name, b)
    tag_part(body, "body")
    parts = [body]
    head_parts, hc = build_head(name, b)
    for p in head_parts:
        tag_part(p, p["part"])
    parts += head_parts
    if outfit.get("bib"):
        bib = build_bib(b)
        tag_part(bib, "bib")
        parts.append(bib)
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    mesh = bpy.context.active_object
    mesh.name = name + "_Mesh"
    for p in mesh.data.polygons:
        p.use_smooth = False  # ravno senceni poligoni (fasetiran PS1/PS2 izgled)
    assign_uvs(mesh, b, outfit, hc)

    # materijal: jedna tekstura sa point filterom (piksel-art), bez sjaja
    img = build_atlas(name, b, outfit, rnd)
    m = bpy.data.materials.get("M_" + name) or bpy.data.materials.new("M_" + name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    tex = next((n for n in nt.nodes if n.type == "TEX_IMAGE"), None) or nt.nodes.new("ShaderNodeTexImage")
    tex.image = img
    tex.interpolation = "Closest"
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.9
    mesh.data.materials.clear()
    mesh.data.materials.append(m)

    # rig + automatske tezine; glava i kosa su cvrsto na kosti Head
    rig = build_rig(name, b, hc)
    bpy.ops.object.select_all(action="DESELECT")
    mesh.select_set(True)
    rig.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    head_vg = mesh.vertex_groups.get("Head") or mesh.vertex_groups.new(name="Head")
    zcut = b["hip_z"] + 0.60
    for v in mesh.data.vertices:
        if v.co.z > zcut:
            for g in list(v.groups):
                mesh.vertex_groups[g.group].remove([v.index])
            head_vg.add([v.index], 1.0, "REPLACE")
    fix_arm_and_bib_weights(mesh, b, rig)

    col = bpy.data.collections.get(COL_NAME)
    for o in (rig, mesh):
        for c in list(o.users_collection):
            c.objects.unlink(o)
        col.objects.link(o)
    return rig, mesh


def body_type(skin, hair, hair_color, head_r=0.17, belly=0.0, limb=1.0, nose_r=0.045, hip_z=0.80,
              eye_asym=0.9, brow_tilt=0.03, **extra):
    d = dict(skin=skin, hair=hair, hair_color=hair_color, head_r=head_r, belly=belly, limb=limb, nose_r=nose_r,
             hip_z=hip_z, hip_w=0.095 + belly * 0.3, shoulder_w=0.20 + belly * 0.2, eye_asym=eye_asym, brow_tilt=brow_tilt)
    d.update(extra)
    return d


PROTOTYPES = [
    ("CH_Player", body_type(SKIN_TONES[0], "short", HAIR_COLORS[1], headband=True),
     dict(shirt=(0.70, 0.04, 0.05), shorts=(0.04, 0.05, 0.16), shoes=(0.05, 0.35, 0.85), socks=(0.85, 0.85, 0.85),
          bib="42", short_stripe=True)),
    ("CH_Uncle", body_type(SKIN_TONES[1], "bald", HAIR_COLORS[0], head_r=0.18, belly=0.07, nose_r=0.06, mustache=True,
                           stubble=True, brow_tilt=0.05),
     dict(shirt=(0.85, 0.60, 0.04), shorts=(0.08, 0.08, 0.08), shoes=(0.80, 0.18, 0.04), socks=(0.10, 0.40, 0.15),
          bib="1337")),
    ("CH_Runner2", body_type(SKIN_TONES[3], "ponytail", HAIR_COLORS[2], head_r=0.165, limb=0.92, nose_r=0.04,
                             cap=True, eye_asym=0.95, brow_tilt=-0.02),
     dict(shirt=(0.08, 0.55, 0.38), shorts=(0.40, 0.06, 0.45), shoes=(0.85, 0.85, 0.85), socks=(0.90, 0.30, 0.50),
          bib="7")),
    # ---- ostali trkaci (spori trkaci na stazi) ----
    ("CH_Runner3", body_type(SKIN_TONES[0], "short", HAIR_COLORS[3], head_r=0.175, limb=1.05, headband=True, stubble=True),
     dict(shirt=(0.95, 0.45, 0.05), shorts=(0.05, 0.05, 0.05), shoes=(0.95, 0.95, 0.20), socks=(0.95, 0.95, 0.95),
          bib="88")),
    ("CH_Runner4", body_type(SKIN_TONES[2], "bald", HAIR_COLORS[0], head_r=0.18, belly=0.10, nose_r=0.055, brow_tilt=0.06),
     dict(shirt=(0.15, 0.35, 0.85), shorts=(0.60, 0.60, 0.62), shoes=(0.10, 0.10, 0.10), socks=(0.20, 0.20, 0.80),
          bib="404")),
    ("CH_Runner5", body_type(SKIN_TONES[3], "ponytail", HAIR_COLORS[0], head_r=0.16, limb=0.95, cap=True, eye_asym=0.85),
     dict(shirt=(0.90, 0.20, 0.55), shorts=(0.05, 0.05, 0.12), shoes=(0.30, 0.85, 0.55), socks=(0.95, 0.95, 0.95),
          bib="21")),
    # ---- publika (bez startnog broja, majice sa rukavima) ----
    ("CH_FanDeda", body_type(SKIN_TONES[1], "bald", HAIR_COLORS[4], head_r=0.19, belly=0.12, nose_r=0.065, mustache=True,
                             brow_tilt=0.07),
     dict(shirt=(0.85, 0.85, 0.80), shorts=(0.25, 0.20, 0.15), shoes=(0.20, 0.12, 0.06), socks=(0.30, 0.30, 0.30), sleeves=True)),
    ("CH_FanBaka", body_type(SKIN_TONES[0], "ponytail", HAIR_COLORS[4], head_r=0.175, belly=0.08, nose_r=0.05, limb=0.92),
     dict(shirt=(0.45, 0.15, 0.50), shorts=(0.15, 0.15, 0.25), shoes=(0.10, 0.10, 0.10), socks=(0.60, 0.45, 0.40), sleeves=True)),
    ("CH_FanTata", body_type(SKIN_TONES[2], "short", HAIR_COLORS[0], head_r=0.18, belly=0.06, stubble=True, mustache=True),
     dict(shirt=(0.75, 0.08, 0.10), shorts=(0.15, 0.25, 0.45), shoes=(0.90, 0.90, 0.90), socks=(0.90, 0.90, 0.90), sleeves=True)),
    ("CH_FanMama", body_type(SKIN_TONES[3], "ponytail", HAIR_COLORS[3], head_r=0.165, limb=0.95, eye_asym=0.92),
     dict(shirt=(0.10, 0.60, 0.65), shorts=(0.85, 0.85, 0.85), shoes=(0.95, 0.40, 0.55), socks=(0.95, 0.95, 0.95), sleeves=True)),
    ("CH_FanKlinac", body_type(SKIN_TONES[4], "short", HAIR_COLORS[0], head_r=0.20, limb=0.85, cap=True, nose_r=0.035),
     dict(shirt=(0.95, 0.85, 0.10), shorts=(0.10, 0.30, 0.70), shoes=(0.85, 0.15, 0.10), socks=(0.95, 0.95, 0.95), sleeves=True)),
    ("CH_FanTinejdzer", body_type(SKIN_TONES[0], "short", HAIR_COLORS[2], head_r=0.17, limb=1.02, stubble=True),
     dict(shirt=(0.08, 0.08, 0.10), shorts=(0.30, 0.32, 0.35), shoes=(0.95, 0.95, 0.95), socks=(0.10, 0.10, 0.10), sleeves=True)),
]


def main():
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    col = bpy.data.collections.get(COL_NAME)
    if col:
        for o in list(col.objects):
            bpy.data.objects.remove(o, do_unlink=True)
    else:
        col = bpy.data.collections.new(COL_NAME)
        bpy.context.scene.collection.children.link(col)
    out = []
    for i, (n, b, o) in enumerate(PROTOTYPES):
        rig, mesh = make_character(n, b, o, seed=i + 1)
        rig.location = (i * 1.3, -2000, 0)   # van staze (red likova za pregled)
        out.append((n, len(mesh.data.polygons)))
    print("CHARS", out)


if globals().get("__name__") != "build_characters":
    main()
