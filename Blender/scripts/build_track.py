"""Beograd 42 - generator modularnih segmenata staze (Blender 5.x).

Konvencija: trkac trci u +Y, X je bocno (+X = desno), Z je gore, 1 jedinica = 1 m.
Segment je dug SEG_LEN i ide od y=0 do y=SEG_LEN, tako da se u Unityju nizu jedan za drugim.
Trake: centri na x = -2.5 / 0 / +2.5 (leva/srednja/desna). Voda je desno, navijaci levo.
Svaki segment se spaja u jedan mesh sa vise materijala (manje draw callova u WebGL-u).
Pokretanje: exec(open(r"...\\build_track.py").read()) ili blender --python build_track.py
"""
import bpy, bmesh, math, random
from mathutils import Vector

SEG_LEN = 30.0
LANE_W = 2.5
ROAD_HALF = 4.5          # asfalt od -4.5 do 4.5
CURB_W, CURB_H = 0.3, 0.15
WALK_W = 3.2             # trotoar
PREVIEW_GAP = 26.0       # razmak segmenata u Blender pregledu (po X)

# ---------- paleta (ravne boje, low-poly) ----------
PALETTE = {
    "Asphalt": (0.09, 0.09, 0.10), "LaneWhite": (0.92, 0.92, 0.90), "RaceBlue": (0.05, 0.30, 0.85),
    "Curb": (0.55, 0.55, 0.55), "Sidewalk": (0.62, 0.60, 0.57), "Fence": (0.80, 0.82, 0.85),
    "Bark": (0.25, 0.16, 0.10), "Leaf": (0.20, 0.45, 0.18), "Leaf2": (0.30, 0.55, 0.20),
    "Water": (0.10, 0.35, 0.55), "Concrete": (0.70, 0.70, 0.68), "Steel": (0.35, 0.40, 0.45),
    "Table": (0.95, 0.95, 0.95), "Cup": (0.95, 0.55, 0.10), "BannerBlue": (0.05, 0.25, 0.70),
    "BannerRed": (0.80, 0.10, 0.12), "Text": (1.0, 1.0, 1.0), "Skin": (0.85, 0.65, 0.50),
    "Grass": (0.25, 0.50, 0.20), "Cone": (1.0, 0.35, 0.05), "Bleacher": (0.40, 0.42, 0.48),
}
SHIRTS = [(0.85, 0.15, 0.15), (0.10, 0.35, 0.85), (0.95, 0.85, 0.15), (0.15, 0.65, 0.30),
          (0.95, 0.95, 0.95), (0.60, 0.20, 0.70), (0.95, 0.50, 0.10)]


def mat(name, color=None):
    """Vrati (ili napravi) flat materijal; boja ide na Principled BSDF ulaz."""
    m = bpy.data.materials.get("M_" + name)
    if m is None:
        m = bpy.data.materials.new("M_" + name)
        m.use_nodes = True
        bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        c = color or PALETTE[name]
        bsdf.inputs["Base Color"].default_value = (*c, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.85
        m.diffuse_color = (*c, 1.0)
    return m


def shirt_mat(i):
    return mat(f"Shirt{i}", SHIRTS[i % len(SHIRTS)])


# ---------- primitivi (svi vracaju objekat, kasnije se spajaju) ----------
def box(name, x0, x1, y0, y1, z0, z1, material):
    bpy.ops.mesh.primitive_cube_add(size=1)
    o = bpy.context.active_object
    o.name = name
    o.scale = (x1 - x0, y1 - y0, z1 - z0)
    o.location = ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)
    o.data.materials.append(material)
    return o


def cyl(name, x, y, z, r, h, material, verts=8):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=h, location=(x, y, z + h / 2))
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(material)
    return o


def cone(name, x, y, z, r, h, material, verts=8):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r, radius2=0, depth=h, location=(x, y, z + h / 2))
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(material)
    return o


def ico(name, x, y, z, r, material, sub=1):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=r, location=(x, y, z))
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(material)
    return o


def text_mesh(name, body, x, y, z, size, material, rot=(math.radians(90), 0, 0)):
    """Tekst pretvoren u mesh (da FBX izvoz radi bez fontova)."""
    bpy.ops.object.text_add(location=(x, y, z), rotation=rot)
    o = bpy.context.active_object
    o.data.body = body
    o.data.size = size
    o.data.align_x = "CENTER"
    o.data.align_y = "CENTER"
    o.data.extrude = 0.02
    bpy.ops.object.convert(target="MESH")
    o = bpy.context.active_object
    o.name = name
    o.data.materials.clear()
    o.data.materials.append(material)
    return o


# ---------- delovi ulice ----------
def road(parts, y0=0.0, y1=SEG_LEN, dashed=True):
    """Asfalt, isprekidane linije traka, plava trkacka linija, ivicnjaci i trotoari."""
    parts.append(box("road", -ROAD_HALF, ROAD_HALF, y0, y1, -0.1, 0.0, mat("Asphalt")))
    for lx in (-LANE_W / 2, LANE_W / 2):
        y = y0 + 1.5
        while y < y1 - 0.1:
            parts.append(box("dash", lx - 0.06, lx + 0.06, y, min(y + 3.0, y1), 0.0, 0.005, mat("LaneWhite")))
            y += 6.0
    parts.append(box("blue_line", -0.1, 0.1, y0, y1, 0.0, 0.006, mat("RaceBlue")))  # plava linija maratona
    for s in (-1, 1):
        cx0, cx1 = sorted((s * ROAD_HALF, s * (ROAD_HALF + CURB_W)))
        parts.append(box("curb", cx0, cx1, y0, y1, -0.1, CURB_H, mat("Curb")))
        wx0, wx1 = sorted((s * (ROAD_HALF + CURB_W), s * (ROAD_HALF + CURB_W + WALK_W)))
        parts.append(box("walk", wx0, wx1, y0, y1, -0.1, CURB_H, mat("Sidewalk")))


def fence(parts, side, y0=0.0, y1=SEG_LEN, x=None):
    """Ograda za kontrolu publike: stubici + dve precke."""
    x = x if x is not None else side * (ROAD_HALF + 0.55)
    y = y0 + 1.25
    while y < y1:
        parts.append(box("post", x - 0.03, x + 0.03, y - 0.03, y + 0.03, CURB_H, CURB_H + 1.1, mat("Fence")))
        y += 2.5
    for z in (0.55, 1.15):
        parts.append(box("rail", x - 0.025, x + 0.025, y0, y1, CURB_H + z - 0.03, CURB_H + z, mat("Fence")))


def tree(parts, x, y, rnd):
    h = rnd.uniform(2.2, 3.0)
    parts.append(cyl("trunk", x, y, CURB_H, 0.12, h, mat("Bark"), 6))
    parts.append(ico("crown", x, y, CURB_H + h + 0.9, rnd.uniform(1.1, 1.5), mat(rnd.choice(["Leaf", "Leaf2"]))))


def person(parts, x, y, z, rnd, scale=1.0, facing=0.0, arm_up=False):
    """Low-poly covek: noge, telo u boji majice, glava, ruke. ~100 trouglova."""
    s = scale
    shirt = shirt_mat(rnd.randrange(len(SHIRTS)))
    legs = box("legs", x - 0.16 * s, x + 0.16 * s, y - 0.1 * s, y + 0.1 * s, z, z + 0.8 * s, mat("Steel"))
    body = box("torso", x - 0.22 * s, x + 0.22 * s, y - 0.13 * s, y + 0.13 * s, z + 0.8 * s, z + 1.4 * s, shirt)
    head = ico("head", x, y, z + 1.58 * s, 0.15 * s, mat("Skin"), 1)
    grp = [legs, body, head]
    for side in (-1, 1):
        ax = x + side * 0.28 * s
        if arm_up and side == -facing_sign(facing):
            grp.append(box("arm", ax - 0.05 * s, ax + 0.05 * s, y - 0.05 * s, y + 0.05 * s, z + 1.35 * s, z + 1.95 * s, mat("Skin")))
        else:
            grp.append(box("arm", ax - 0.05 * s, ax + 0.05 * s, y - 0.05 * s, y + 0.05 * s, z + 0.85 * s, z + 1.4 * s, shirt))
    if facing:
        for o in grp:
            o.rotation_euler.z = facing
            o.location = rotate_about(o.location, Vector((x, y, z)), facing)
    parts.extend(grp)


def facing_sign(f):
    return 1 if f >= 0 else -1


def rotate_about(p, c, ang):
    d = p - c
    return Vector((c.x + d.x * math.cos(ang) - d.y * math.sin(ang), c.y + d.x * math.sin(ang) + d.y * math.cos(ang), p.z))


def crowd_row(parts, side, rnd, y0=1.0, y1=SEG_LEN - 1.0, density=0.7, x=None, z=CURB_H, scale_rng=(0.9, 1.05)):
    """Red navijaca iza ograde, okrenuti ka stazi."""
    x = x if x is not None else side * (ROAD_HALF + 1.1)
    y = y0
    face = math.radians(90) * (1 if side < 0 else -1)
    while y < y1:
        if rnd.random() < density:
            person(parts, x + rnd.uniform(-0.2, 0.2), y, z, rnd, rnd.uniform(*scale_rng), face, arm_up=rnd.random() < 0.35)
        y += rnd.uniform(0.6, 0.9)


def lamp(parts, s, y):
    """Ulicna bandera na spoljnoj ivici trotoara, sa krakom i svetiljkom iznad kolovoza."""
    x = s * (ROAD_HALF + CURB_W + WALK_W - 0.35)
    h = 6.2
    parts.append(cyl("lamp_pole", x, y, CURB_H, 0.08, h, mat("LampPost", (0.13, 0.14, 0.15)), 6))
    xa = x - s * 2.4
    x0, x1 = sorted((x, xa))
    parts.append(box("lamp_arm", x0, x1, y - 0.05, y + 0.05, CURB_H + h - 0.1, CURB_H + h, mat("LampPost", (0.13, 0.14, 0.15))))
    parts.append(box("lamp_head", xa - 0.35, xa + 0.35, y - 0.18, y + 0.18, CURB_H + h - 0.22, CURB_H + h, mat("LampPost", (0.13, 0.14, 0.15))))
    parts.append(box("lamp_glass", xa - 0.3, xa + 0.3, y - 0.14, y + 0.14, CURB_H + h - 0.26, CURB_H + h - 0.22, mat("LampLight", (1.0, 0.93, 0.75))))


def bin_(parts, s, y):
    """Kanta za smece (gradsko zelena) uz spoljnu ivicu trotoara."""
    x = s * (ROAD_HALF + CURB_W + WALK_W - 0.4)
    parts.append(cyl("bin", x, y, CURB_H, 0.28, 0.85, mat("BinGreen", (0.07, 0.24, 0.14)), 8))
    parts.append(cyl("bin_lid", x, y, CURB_H + 0.85, 0.31, 0.06, mat("LampPost", (0.13, 0.14, 0.15)), 8))


def bench(parts, s, y):
    """Klupa okrenuta ka ulici: drvena sedalica i naslon na metalnim nogama."""
    x = s * (ROAD_HALF + CURB_W + WALK_W - 0.55)
    wood, iron = mat("BenchWood", (0.45, 0.28, 0.15)), mat("LampPost", (0.13, 0.14, 0.15))
    for dy in (-0.8, 0.8):
        parts.append(box("bench_leg", x - 0.25, x + 0.25, y + dy - 0.04, y + dy + 0.04, CURB_H, CURB_H + 0.45, iron))
    parts.append(box("bench_seat", x - 0.25, x + 0.25, y - 0.95, y + 0.95, CURB_H + 0.42, CURB_H + 0.48, wood))
    bx = x + s * 0.22
    parts.append(box("bench_back", bx - 0.04, bx + 0.04, y - 0.95, y + 0.95, CURB_H + 0.55, CURB_H + 0.95, wood))


def street_furniture(parts, rnd, trees=False):
    """Bandere na obe strane (naizmenicno) + po neka kanta/klupa: ulica ne deluje prazno."""
    # y birani izmedju drveca (drvece je na y = 5/15/25 +-1)
    for s, y in ((-1, 10.0), (1, 20.0)):
        lamp(parts, s, y)
    for s in (-1, 1):
        if rnd.random() < 0.6:
            bin_(parts, s, 1.5 + rnd.uniform(-0.5, 0.5))
        if not trees and rnd.random() < 0.5:
            bench(parts, s, 12.5 + rnd.uniform(-1, 1))


# ---------- segmenti ----------
def seg_boulevard(parts, rnd):
    """Obican bulevar sa drvoredom i ogradama."""
    road(parts)
    for s in (-1, 1):
        fence(parts, s)
        for y in (5.0, 15.0, 25.0):
            tree(parts, s * (ROAD_HALF + CURB_W + WALK_W - 0.9), y + rnd.uniform(-1, 1), rnd)
    street_furniture(parts, rnd, trees=True)


def seg_plain(parts, rnd):
    """Ulica bez drveca (za deonice gde pozadinske zgrade dominiraju)."""
    road(parts)
    for s in (-1, 1):
        fence(parts, s)
    street_furniture(parts, rnd)


def seg_water(parts, rnd):
    """Punkt sa vodom: dugi sto sa casama u DESNOJ strani, baner VODA."""
    road(parts)
    fence(parts, -1)
    x = ROAD_HALF + 0.75
    parts.append(box("table_top", x - 0.4, x + 0.4, 6.0, 24.0, 0.85, 0.9, mat("Table")))
    for y in (6.5, 12.0, 18.0, 23.5):
        for dx in (-0.3, 0.3):
            parts.append(box("table_leg", x + dx - 0.03, x + dx + 0.03, y - 0.03, y + 0.03, CURB_H, 0.85, mat("Steel")))
    y = 6.4
    while y < 23.8:
        for dx in (-0.2, 0.05, 0.25):
            parts.append(cyl("cup", x + dx, y, 0.9, 0.045, 0.12, mat("Cup"), 6))
        y += 0.45
    for y in (8.0, 15.0, 22.0):  # volonteri iza stola
        person(parts, x + 1.1, y, CURB_H, rnd, 1.0, math.radians(-90))
    # baner na dva stuba
    bx = ROAD_HALF + 2.6
    for yy in (10.0, 20.0):
        parts.append(cyl("pole", bx, yy, CURB_H, 0.06, 3.2, mat("Steel"), 6))
    parts.append(box("banner", bx - 0.04, bx + 0.04, 10.0, 20.0, 2.2, 3.3, mat("BannerBlue")))
    parts.append(text_mesh("txt_voda", "VODA", bx - 0.07, 15.0, 2.75, 0.85, mat("Text"),
                           rot=(math.radians(90), 0, math.radians(-90))))


def seg_fans(parts, rnd):
    """Navijacka zona: tribina i gust red navijaca LEVO (deca sa ispruzenom rukom za petak)."""
    road(parts)
    fence(parts, -1)
    fence(parts, 1)
    crowd_row(parts, -1, rnd, density=0.95)
    # deca uz ogradu (manji, ruka gore) - mete za HighFive
    for y in (7.0, 15.0, 23.0):
        person(parts, -(ROAD_HALF + 0.85), y, CURB_H, rnd, 0.6, math.radians(-90), arm_up=True)
    # tribina u tri reda
    for i in range(3):
        x0 = -(ROAD_HALF + CURB_W + 1.6 + i * 0.9)
        parts.append(box("bleacher", x0 - 0.9, x0, 1.0, SEG_LEN - 1.0, -0.1, CURB_H + 0.45 * (i + 1), mat("Bleacher")))
        crowd_row(parts, -1, rnd, density=0.8, x=x0 - 0.45, z=CURB_H + 0.45 * (i + 1))
    crowd_row(parts, 1, rnd, density=0.35)


def seg_bridge(parts, rnd):
    """Most: deck bez trotoara sa zgradama, celicna ograda, nosaci, voda ispod."""
    half = ROAD_HALF + CURB_W + 1.8
    parts.append(box("deck", -half, half, 0, SEG_LEN, -1.2, -0.1, mat("Concrete")))
    parts.append(box("road", -ROAD_HALF, ROAD_HALF, 0, SEG_LEN, -0.1, 0.0, mat("Asphalt")))
    for lx in (-LANE_W / 2, LANE_W / 2):
        y = 1.5
        while y < SEG_LEN:
            parts.append(box("dash", lx - 0.06, lx + 0.06, y, min(y + 3, SEG_LEN), 0, 0.005, mat("LaneWhite")))
            y += 6
    parts.append(box("blue_line", -0.1, 0.1, 0, SEG_LEN, 0, 0.006, mat("RaceBlue")))
    for s in (-1, 1):
        cx0, cx1 = sorted((s * ROAD_HALF, s * half))
        parts.append(box("walk", cx0, cx1, 0, SEG_LEN, -0.1, CURB_H, mat("Sidewalk")))
        fence(parts, s, x=s * (half - 0.1))
        parts.append(box("girder", s * half - 0.3, s * half + 0.3, 0, SEG_LEN, -2.4, -1.2, mat("Steel")))
    parts.append(box("water", -60, 60, 0, SEG_LEN, -9.0, -8.9, mat("Water")))


def seg_uphill(parts, rnd, rise=1.5):
    """Uspon: nagnut segment (y 0..30, z 0..rise). Posle njega ide seg_downhill."""
    start = len(parts)
    seg_boulevard(parts, rnd)
    shear_parts(parts[start:], rise)


def seg_downhill(parts, rnd, rise=1.5):
    start = len(parts)
    seg_plain(parts, rnd)
    shear_parts(parts[start:], -rise, base=rise)


def shear_parts(objs, rise, base=0.0):
    """Nagib: svaka tacka se podigne proporcionalno y (posle primene transformacija)."""
    for o in objs:
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in objs:
        o.select_set(False)
        for v in o.data.vertices:
            v.co.z += base + rise * (v.co.y / SEG_LEN)


def seg_start(parts, rnd):
    seg_plain(parts, rnd)
    gate(parts, 15.0, "START", mat("BannerBlue"))
    crowd_row(parts, -1, rnd, density=0.9)
    crowd_row(parts, 1, rnd, density=0.9)


def seg_finish(parts, rnd):
    """Cilj na Terazijama: kapija CILJ + ciljna linija na POCETKU segmenta (y=0 = kraj staze u igri),
    ostatak segmenta je izlazna zona posle cilja. Publika sa obe strane."""
    seg_plain(parts, rnd)
    gate(parts, 0.0, "CILJ", mat("BannerRed"))
    parts.append(box("finish_line", -ROAD_HALF, ROAD_HALF, -0.3, 0.3, 0.0, 0.007, mat("LaneWhite")))
    crowd_row(parts, -1, rnd, density=1.0)
    crowd_row(parts, 1, rnd, density=1.0)


def gate(parts, y, label, banner_mat):
    """Lucna kapija (start/cilj) preko cele ulice."""
    w = ROAD_HALF + CURB_W + 0.4
    for s in (-1, 1):
        parts.append(box("gate_leg", s * w - 0.35, s * w + 0.35, y - 0.35, y + 0.35, 0, 5.0, banner_mat))
    parts.append(box("gate_top", -w - 0.35, w + 0.35, y - 0.35, y + 0.35, 5.0, 6.4, banner_mat))
    parts.append(text_mesh("txt_gate", label, 0, y - 0.38, 5.7, 1.0, mat("Text")))
    parts.append(text_mesh("txt_gate_b", "BEOGRADSKI MARATON", 0, y - 0.38, 5.15, 0.35, mat("Text")))


# ---------- prepreke i rekviziti (posebni objekti, origin na tlu) ----------
def prop_cone(parts, rnd):
    parts.append(box("base", -0.25, 0.25, -0.25, 0.25, 0, 0.05, mat("Cone")))
    parts.append(cone("cone", 0, 0, 0.05, 0.2, 0.65, mat("Cone"), 8))
    parts.append(cyl("stripe", 0, 0, 0.3, 0.125, 0.1, mat("LaneWhite"), 8))


def prop_cups(parts, rnd):
    """Prosuta voda + bacene case (preskace se)."""
    parts.append(cyl("puddle", 0, 0, 0.0, 1.0, 0.01, mat("Water"), 12))
    for i in range(7):
        c = cyl("cup", rnd.uniform(-0.8, 0.8), rnd.uniform(-0.8, 0.8), 0.045, 0.045, 0.12, mat("Cup"), 6)
        c.rotation_euler = (math.radians(90), 0, rnd.uniform(0, 6.28))
        parts.append(c)


def prop_barrier(parts, rnd):
    """Niska barijera / ivicnjak preko trake (preskace se)."""
    for x in (-0.9, 0.9):
        parts.append(box("leg", x - 0.05, x + 0.05, -0.05, 0.05, 0, 0.5, mat("Steel")))
    parts.append(box("plank", -1.1, 1.1, -0.04, 0.04, 0.3, 0.55, mat("BannerRed")))
    parts.append(box("stripe", -0.5, 0.5, -0.045, 0.045, 0.33, 0.52, mat("LaneWhite")))


# ---- "prljave ulice" (pouka igre: Beograd ne cisti dovoljno ni na dan maratona) ----
def blob(name, x, y, z, rx, ry, rz, material, sub=1):
    o = ico(name, x, y, z, 1.0, material, sub)
    o.scale = (rx, ry, rz)
    return o


def prop_dog_poop(parts, rnd):
    """Pseci izmet na asfaltu (karikirano veci da se vidi iz daljine) + par muva. Okliznuce kao bara."""
    brown, dark = mat("PoopBrown", (0.09, 0.045, 0.015)), mat("PoopDeep", (0.05, 0.025, 0.01))
    parts.append(blob("p1", 0, 0, 0.09, 0.30, 0.26, 0.11, brown))
    parts.append(blob("p2", 0.02, 0.01, 0.20, 0.21, 0.18, 0.09, dark))
    parts.append(blob("p3", 0.03, 0.0, 0.29, 0.12, 0.11, 0.07, brown))
    for i in range(3):
        parts.append(blob("fly", rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), rnd.uniform(0.45, 0.7), 0.03, 0.03, 0.02, mat("Fly", (0.02, 0.02, 0.02)), 0))


def prop_poop_smear(parts, rnd):
    """Razmazan izmet posle okliznuca: dug tanak trag u smeru trcanja (+Y)."""
    brown = mat("PoopBrown", (0.09, 0.045, 0.015))
    parts.append(blob("smear", 0, 0.5, 0.012, 0.22, 0.95, 0.012, brown))
    parts.append(blob("smear2", 0.08, 1.3, 0.01, 0.12, 0.35, 0.01, mat("PoopDeep", (0.05, 0.025, 0.01))))
    parts.append(blob("rest", -0.05, -0.2, 0.05, 0.2, 0.18, 0.05, brown))


def prop_pothole(parts, rnd):
    """Rupa u asfaltu: tamno udubljenje sa izlomljenom ivicom i komadima asfalta."""
    parts.append(cyl("hole", 0, 0, -0.005, 0.75, 0.012, mat("PotholeDark", (0.03, 0.03, 0.03)), 9))
    parts.append(cyl("water", 0.1, 0.05, 0.0, 0.35, 0.012, mat("Water"), 7))
    for i in range(9):
        a = i / 9 * 6.283 + rnd.uniform(-0.2, 0.2)
        r = 0.8 + rnd.uniform(-0.05, 0.15)
        c = box("chunk", -0.12, 0.12, -0.09, 0.09, 0, rnd.uniform(0.04, 0.09), mat("AsphaltChunk", (0.16, 0.16, 0.17)))
        c.location = (math.cos(a) * r, math.sin(a) * r, 0)
        c.rotation_euler.z = rnd.uniform(0, 3.14)
        parts.append(c)


def prop_manhole(parts, rnd):
    """Otvoren saht bez poklopca; poklopac odvaljen pored, preko njega prevrnut cunj."""
    parts.append(cyl("rim", 0, 0, 0.0, 0.55, 0.04, mat("Steel"), 12))
    parts.append(cyl("hole", 0, 0, 0.0, 0.45, 0.045, mat("PotholeDark", (0.03, 0.03, 0.03)), 12))
    lid = cyl("lid", 0, 0, 0.0, 0.48, 0.05, mat("LidIron", (0.20, 0.19, 0.18)), 12)
    lid.location = (0.75, -0.35, 0.0)
    lid.rotation_euler = (0, math.radians(12), 0)
    parts.append(lid)
    c = cone("cone_down", 0, 0, 0, 0.18, 0.6, mat("Cone"), 8)
    c.rotation_euler = (0, math.radians(90), math.radians(30))
    c.location = (-0.7, 0.3, 0.17)
    parts.append(c)


def prop_trash_bags(parts, rnd):
    """Prepune kese sa smecem nasred trake (+ prosute limenke i papir)."""
    black = mat("TrashBag", (0.04, 0.04, 0.05))
    for x, y, s in ((-0.35, 0.0, 1.0), (0.3, 0.1, 0.9), (0.0, -0.25, 0.8), (0.05, 0.25, 0.7)):
        parts.append(blob("bag", x, y, 0.3 * s, 0.38 * s, 0.34 * s, 0.32 * s, black))
        parts.append(blob("knot", x, y, 0.62 * s, 0.07, 0.07, 0.1, black, 0))
    for i in range(5):
        can = cyl("can", rnd.uniform(-0.8, 0.8), rnd.uniform(-0.7, 0.7), 0.035, 0.035, 0.12, mat(rnd.choice(["BannerRed", "Steel", "Leaf"])), 6)
        can.rotation_euler = (math.radians(90), 0, rnd.uniform(0, 6.28))
        parts.append(can)
    for i in range(3):
        parts.append(box("paper", -0.1, 0.1, -0.08, 0.08, 0, 0.01, mat("Table")))
        parts[-1].location = (rnd.uniform(-0.9, 0.9), rnd.uniform(-0.8, 0.8), 0)
        parts[-1].rotation_euler.z = rnd.uniform(0, 3)


def prop_scooter(parts, rnd):
    """Bacen iznajmljeni trotinet koji lezi preko trake (zelen-beli)."""
    green, white, black = mat("ScooterGreen", (0.10, 0.55, 0.25)), mat("Table"), mat("TrashBag", (0.04, 0.04, 0.05))
    # prevrnut na bok (gradjen direktno u lezecoj pozi): daska popreko trake (X), stub lezi na tlu ka +Y,
    # upravljac strci uvis sa kraja stuba; tockovi leze ravno (osovina vertikalna)
    parts.append(box("deck", -0.55, 0.45, 0.0, 0.07, 0.0, 0.18, green))
    parts.append(box("stem", 0.38, 0.46, 0.07, 1.05, 0.04, 0.12, white))
    parts.append(box("bar", 0.38, 0.46, 0.98, 1.04, 0.0, 0.56, black))
    for x in (0.47, -0.52):
        parts.append(cyl("wheel", x, 0.035, 0.0, 0.11, 0.06, black, 8))


def prop_dog(parts, rnd):
    """Lutalica (low-poly pas) koji trci u +X: telo, glava sa njuskom i usima, noge, rep. Visina ~0,5 m."""
    fur, dark = mat("DogFur", (0.55, 0.38, 0.20)), mat("DogDark", (0.25, 0.16, 0.08))
    parts.append(box("body", -0.35, 0.35, -0.13, 0.13, 0.25, 0.50, fur))
    parts.append(box("head", 0.30, 0.55, -0.11, 0.11, 0.42, 0.66, fur))
    parts.append(box("snout", 0.55, 0.70, -0.06, 0.06, 0.45, 0.55, dark))
    for s in (-1, 1):
        parts.append(box("ear", 0.33, 0.42, s * 0.06 - 0.03, s * 0.06 + 0.03, 0.66, 0.76, dark))
    for x in (-0.25, 0.25):
        for s in (-1, 1):
            parts.append(box("leg", x - 0.05, x + 0.05, s * 0.08 - 0.04, s * 0.08 + 0.04, 0.0, 0.27, dark))
    t = box("tail", -0.55, -0.33, -0.03, 0.03, 0.45, 0.50, fur)
    t.rotation_euler.y = math.radians(-30)
    parts.append(t)


def prop_slow_runner(parts, rnd):
    person(parts, 0, 0, 0, rnd, 1.0)


def prop_km_sign(parts, rnd):
    """Tabla za kilometre (broj se ispisuje u Unityju TextMeshPro-om)."""
    parts.append(cyl("pole", 0, 0, 0, 0.06, 2.6, mat("Steel"), 6))
    parts.append(box("board", -0.7, 0.7, -0.05, 0.05, 1.9, 2.8, mat("BannerBlue")))


def prop_water_sign(parts, rnd):
    prop_km_sign(parts, rnd)
    parts.append(text_mesh("txt", "VODA 200 m", 0, -0.07, 2.35, 0.28, mat("Text")))


SEGMENTS = {
    "Seg_Boulevard": seg_boulevard, "Seg_Plain": seg_plain, "Seg_Water": seg_water, "Seg_Fans": seg_fans,
    "Seg_Bridge": seg_bridge, "Seg_Uphill": seg_uphill, "Seg_Downhill": seg_downhill,
    "Seg_Start": seg_start, "Seg_Finish": seg_finish,
}
PROPS = {
    "Obs_Cone": prop_cone, "Obs_Cups": prop_cups, "Obs_Barrier": prop_barrier, "Obs_SlowRunner": prop_slow_runner,
    "Obs_DogPoop": prop_dog_poop, "Obs_PoopSmear": prop_poop_smear, "Obs_Pothole": prop_pothole,
    "Obs_Manhole": prop_manhole, "Obs_TrashBags": prop_trash_bags, "Obs_Scooter": prop_scooter, "Obs_Dog": prop_dog,
    "Prop_KmSign": prop_km_sign, "Prop_WaterSign": prop_water_sign,
}


def clear_collection(name):
    col = bpy.data.collections.get(name)
    if col:
        for o in list(col.objects):
            bpy.data.objects.remove(o, do_unlink=True)
    else:
        col = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(col)
    return col


def build(name, fn, col, offset, seed):
    """Napravi delove, spoji ih u jedan objekat sa originom na (0,0,0) segmenta, pomeri ga za pregled."""
    rnd = random.Random(seed)
    parts = []
    fn(parts, rnd)
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    o.data.name = name
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")  # kursor je u (0,0,0)
    for c in list(o.users_collection):
        c.objects.unlink(o)
    col.objects.link(o)
    o.location = offset
    return o


def main():
    bpy.context.scene.cursor.location = (0, 0, 0)
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for n in ("Cube", "Light", "Camera"):
        if n in bpy.data.objects and n == "Cube":
            bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
    seg_col = clear_collection("TrackSegments")
    prop_col = clear_collection("TrackProps")
    for i, (n, fn) in enumerate(SEGMENTS.items()):
        build(n, fn, seg_col, (i * PREVIEW_GAP, 0, 0), 42 + i)
    for i, (n, fn) in enumerate(PROPS.items()):
        build(n, fn, prop_col, (i * 3.0, -8.0, 0), 100 + i)
    print("OK", [o.name for o in seg_col.objects], [o.name for o in prop_col.objects])


# Kad se fajl uvozi kao modul (iz build_landmarks.py) ne gradi segmente ponovo.
if globals().get("__name__") != "build_track":
    main()
