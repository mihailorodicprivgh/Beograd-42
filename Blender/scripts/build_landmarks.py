"""Beograd 42 - low-poly znamenitosti duz trase maratona (Blender 5.x).

Sve je u pravoj razmeri (metri), origin je na tlu u centru osnove, prednja fasada gleda ka -Y
(ka stazi kad se znamenitost postavi pored puta i okrene). Modeli su namerno jednostavni:
prepoznaju se po silueti, ne po detaljima, da bi WebGL build ostao lagan.
"""
import bpy, bmesh, math, random, sys, importlib
from mathutils import Vector

SCRIPTS = r"C:\Users\PC\UnityProjects\Beograd42\Blender\scripts"
if SCRIPTS not in sys.path:
    sys.path.insert(0, SCRIPTS)
import build_track as bt
importlib.reload(bt)
from build_track import box, cyl, cone, ico, text_mesh, mat, build, clear_collection

LM_PAL = {
    "Marble": (0.93, 0.92, 0.88), "DomeGreen": (0.28, 0.52, 0.45), "Gold": (0.95, 0.75, 0.25),
    "Sand": (0.85, 0.75, 0.55), "Cream": (0.93, 0.88, 0.70), "Brick": (0.55, 0.25, 0.17),
    "BrickDark": (0.35, 0.20, 0.15), "Glass": (0.20, 0.32, 0.45), "GlassDark": (0.12, 0.16, 0.22),
    "Window": (0.15, 0.18, 0.22), "RoofRed": (0.65, 0.22, 0.15), "StripeYellow": (0.90, 0.72, 0.35),
    "Bronze": (0.40, 0.30, 0.20), "Stone": (0.68, 0.66, 0.62), "CableWhite": (0.95, 0.95, 0.95),
    "PylonWhite": (0.88, 0.89, 0.90),
}


def lm(name):
    return mat(name, LM_PAL[name])


def frustum(name, x, y, z, r1, r2, h, material, verts=8):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=h, location=(x, y, z + h / 2))
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(material)
    return o


def dome(name, x, y, z, r, material, segs=12, rings=5, squash=1.0):
    """Polulopta (gornja polovina UV sfere) sa osnovom na visini z."""
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=rings * 2, radius=r, location=(x, y, z))
    o = bpy.context.active_object
    o.name = name
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -1e-4], context="VERTS")
    bm.to_mesh(o.data)
    bm.free()
    o.scale.z = squash
    o.data.materials.append(material)
    return o


def beam(name, p0, p1, thick, material):
    """Tanka greda izmedju dve tacke (sajle mosta)."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    bpy.ops.mesh.primitive_cube_add(size=1, location=(p0 + p1) / 2)
    o = bpy.context.active_object
    o.name = name
    o.scale = (thick, thick, d.length)
    o.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
    o.data.materials.append(material)
    return o


def cross(parts, x, y, z, s):
    parts.append(box("cross_v", x - 0.15 * s, x + 0.15 * s, y - 0.15 * s, y + 0.15 * s, z, z + 2.4 * s, lm("Gold")))
    parts.append(box("cross_h", x - 0.8 * s, x + 0.8 * s, y - 0.15 * s, y + 0.15 * s, z + 1.4 * s, z + 1.7 * s, lm("Gold")))


def windows_grid(parts, x0, x1, y_face, z0, z1, floors, cols, w=0.45, h=0.55, depth=0.15, material=None, facing=-1):
    """Niz tamnih prozora na fasadi u ravni y=y_face (facing -1 = fasada gleda ka -Y)."""
    material = material or lm("Window")
    fw = (x1 - x0) / cols
    fh = (z1 - z0) / floors
    for f in range(floors):
        for c in range(cols):
            cx = x0 + fw * (c + 0.5)
            cz = z0 + fh * (f + 0.5)
            ya, yb = sorted((y_face, y_face + facing * depth))
            parts.append(box("win", cx - fw * w / 2, cx + fw * w / 2, ya, yb, cz - fh * h / 2, cz + fh * h / 2, material))


def windows_all_sides(parts, x0, x1, y0, y1, z0, z1, floors, spacing=4.5, w=0.45, h=0.55, material=None):
    """Prozori na sve cetiri fasade kutije (znamenitosti se vide i sa boka dok im trkac prilazi)."""
    material = material or lm("Window")
    fh = (z1 - z0) / floors
    d = 0.15
    for f in range(floors):
        cz = z0 + fh * (f + 0.5)
        za, zb = cz - fh * h / 2, cz + fh * h / 2
        nx = max(1, int((x1 - x0) / spacing))
        fw = (x1 - x0) / nx
        for c in range(nx):  # fasade u ravnima y0 i y1
            cx = x0 + fw * (c + 0.5)
            parts.append(box("win", cx - fw * w / 2, cx + fw * w / 2, y0 - d, y0, za, zb, material))
            parts.append(box("win", cx - fw * w / 2, cx + fw * w / 2, y1, y1 + d, za, zb, material))
        ny = max(1, int((y1 - y0) / spacing))
        fd = (y1 - y0) / ny
        for c in range(ny):  # fasade u ravnima x0 i x1
            cy = y0 + fd * (c + 0.5)
            parts.append(box("win", x0 - d, x0, cy - fd * w / 2, cy + fd * w / 2, za, zb, material))
            parts.append(box("win", x1, x1 + d, cy - fd * w / 2, cy + fd * w / 2, za, zb, material))


# ---------------- znamenitosti ----------------
def lm_hram_svetog_save(parts, rnd):
    """Hram Svetog Save: krstasta osnova ~91x81 m, centralna kupola do ~70 m, 4 zvonika, zlatni krstovi."""
    H = 34.0
    parts.append(box("core", -24, 24, -24, 24, 0, H, lm("Marble")))
    parts.append(box("arm_x", -45, 45, -17, 17, 0, H - 4, lm("Marble")))
    parts.append(box("arm_y", -17, 17, -40, 40, 0, H - 4, lm("Marble")))
    for ang in range(4):  # apside sa polukupolama na krajevima krakova
        a = math.radians(ang * 90)
        dx, dy = math.cos(a), math.sin(a)
        reach = 45 if ang % 2 == 0 else 40
        parts.append(cyl("apse", dx * reach, dy * reach, 0, 15, H - 6, lm("Marble"), 12))
        parts.append(dome("apse_dome", dx * reach, dy * reach, H - 6, 15, lm("DomeGreen"), 12, 4))
        parts.append(dome("arm_dome", dx * 28, dy * 28, H - 4, 11, lm("DomeGreen"), 12, 4, 0.8))
    parts.append(cyl("drum", 0, 0, H, 20, 12, lm("Marble"), 16))
    windows_grid_round(parts, 0, 0, H + 3, 20.1, 16, 5.5)
    parts.append(dome("main_dome", 0, 0, H + 12, 20, lm("DomeGreen"), 16, 6, 0.9))
    parts.append(cyl("lantern", 0, 0, H + 30, 3.2, 5, lm("Marble"), 8))
    parts.append(dome("lantern_dome", 0, 0, H + 35, 3.2, lm("Gold"), 8, 3))
    cross(parts, 0, 0, H + 38, 2.2)
    for sx in (-1, 1):  # cetiri zvonika na uglovima
        for sy in (-1, 1):
            tx, ty = sx * 30, sy * 30
            parts.append(box("tower", tx - 5, tx + 5, ty - 5, ty + 5, 0, 40, lm("Marble")))
            parts.append(dome("tower_dome", tx, ty, 40, 5, lm("DomeGreen"), 10, 3))
            cross(parts, tx, ty, 44.5, 1.0)
    parts.append(box("portal", -9, 9, -47.5, -40, 0, 22, lm("Marble")))
    parts.append(box("portal_door", -5, 5, -47.7, -47.4, 0, 12, lm("Bronze")))
    windows_grid(parts, -42, 42, -17, 10, 26, 1, 6, 0.25, 0.8)


def windows_grid_round(parts, x, y, z, r, n, h):
    """Prozori u krugu oko tambura kupole."""
    for i in range(n):
        a = 2 * math.pi * i / n
        px, py = x + math.cos(a) * r, y + math.sin(a) * r
        o = box("drum_win", px - 0.9, px + 0.9, py - 0.3, py + 0.3, z, z + h, lm("Window"))
        o.rotation_euler.z = a + math.pi / 2
        parts.append(o)


def lm_most_na_adi(parts, rnd):
    """Most na Adi: jedan pilon ~200 m sa lepezom sajli ka kolovozu (raspon prikazan +-200 m)."""
    L, deck_z = 200.0, 18.0
    parts.append(box("deck", -16, 16, -L, L, deck_z - 2.5, deck_z, lm("PylonWhite")))
    parts.append(frustum("pylon", 0, 0, 0, 9, 3.0, 200, lm("PylonWhite"), 4))
    parts.append(frustum("pylon_tip", 0, 0, 200, 3.0, 0.8, 8, lm("PylonWhite"), 4))
    for i in range(1, 15):  # sajle u dve ravni (+y i -y), po dve strane kolovoza
        t = i / 15.0
        zp = 90 + 105 * t
        yd = L * (0.15 + 0.85 * t)
        for sy in (-1, 1):
            for sx in (-1, 1):
                parts.append(beam("cable", (sx * 1.5, 0, zp), (sx * 14, sy * yd, deck_z), 0.35, lm("CableWhite")))
    for yy in (-L, -100, 100, L):
        parts.append(box("pier", -6, 6, yy - 3, yy + 3, 0, deck_z - 2.5, lm("Stone")))


def lm_most_na_adi_route(parts, rnd, road_x=-16.0, half=6.6, L=210.0):
    """Varijanta za stazu: bez sopstvenog kolovoza. Pilon stoji pored Seg_Bridge (origin = baza pilona),
    sajle se kace na ograde nase staze (x = road_x +- half, z = 0), lepeza ide napred i nazad po Y."""
    parts.append(frustum("pylon", 0, 0, -9, 7, 2.5, 209, lm("PylonWhite"), 4))
    parts.append(frustum("pylon_tip", 0, 0, 200, 2.5, 0.6, 8, lm("PylonWhite"), 4))
    # sidrena greda: neprekidna celicna ivica mosta na strani pilona (sajle se kace na nju, ne na ogradu)
    edge = road_x + half + 0.35
    parts.append(box("anchor_beam", edge - 0.35, edge + 0.35, -L - 12, L + 12, -2.4, 0.6, lm("PylonWhite")))
    # poprecna greda pilon -> most (da pilon ne stoji odvojeno od kolovoza)
    parts.append(box("strut", edge, -5.5, -3.0, 3.0, -2.4, 0.0, lm("PylonWhite")))
    # druga (daleka) ivica mosta: ista sidrena greda - sajle sa obe strane staze, kao na pravom mostu
    far = road_x - half - 0.35
    parts.append(box("anchor_beam_far", far - 0.35, far + 0.35, -L - 12, L + 12, -2.4, 0.6, lm("PylonWhite")))
    # sajle u dve ravni (harfa/lepeza): bliza ivica i, preko staze visoko iznad trkaca, daleka ivica
    for i in range(1, 19):
        t = i / 19.0
        zp = 90 + 105 * t
        yd = L * (0.08 + 0.92 * t)
        for sy in (-1, 1):
            for ex, px in ((edge, -1.2), (far, -2.2)):
                parts.append(beam("cable", (px, 0, zp), (ex, sy * yd, 0.6), 0.16, lm("CableWhite")))
                parts.append(box("anchor", ex - 0.45, ex + 0.45, sy * yd - 0.5, sy * yd + 0.5, 0.5, 0.9, mat("AnchorSteel", (0.35, 0.36, 0.38))))


def lm_narodna_skupstina(parts, rnd):
    """Dom Narodne skupstine: siroka fasada, portik sa stubovima, zelena kupola na tamburu."""
    parts.append(box("body", -60, 60, -25, 25, 0, 22, lm("Sand")))
    parts.append(box("wing_l", -60, -40, -30, 25, 0, 24, lm("Sand")))
    parts.append(box("wing_r", 40, 60, -30, 25, 0, 24, lm("Sand")))
    # stepenice u tri stepenika, plice (ranije puna kocka 3 m do same ograde - izgledala kao zid uz stazu)
    for k, (ya, zt) in enumerate(((-34, 1.0), (-31, 2.0), (-28, 3.0))):
        parts.append(box("stairs", -20 + k * 1.5, 20 - k * 1.5, ya, -25, 0, zt, lm("Stone")))
    for i in range(6):  # portik
        x = -12.5 + i * 5
        parts.append(cyl("column", x, -30, 3, 1.0, 15, lm("Cream"), 8))
    parts.append(box("pediment_base", -15, 15, -33, -25, 18, 20, lm("Cream")))
    ped = box("pediment", -15, 15, -33, -25, 20, 26, lm("Cream"))
    parts.append(ped)
    bm = bmesh.new(); bm.from_mesh(ped.data)  # trougao zabata: spoji gornje temena
    for v in bm.verts:
        if v.co.z > 0:
            v.co.x = 0
    bm.to_mesh(ped.data); bm.free()
    parts.append(cyl("drum", 0, 5, 22, 14, 10, lm("Sand"), 16))
    windows_grid_round(parts, 0, 5, 24, 14.1, 12, 5)
    parts.append(dome("dome", 0, 5, 32, 14, lm("DomeGreen"), 16, 6, 1.1))
    parts.append(cyl("lantern", 0, 5, 47, 1.8, 4, lm("Sand"), 8))
    parts.append(dome("lantern_dome", 0, 5, 51, 1.8, lm("DomeGreen"), 8, 3))
    for sx in (-1, 1):  # bocne kupolice
        parts.append(dome("side_dome", sx * 50, -10, 24, 6, lm("DomeGreen"), 10, 3))
    windows_grid(parts, -58, -18, -25, 2, 20, 2, 8)
    windows_grid(parts, 18, 58, -25, 2, 20, 2, 8)
    # bocna krila se vide iz blizine dok trkac prolazi: prozori na svim stranama + venac (ne prazan zid)
    for x0, x1 in ((-60, -40), (40, 60)):
        windows_all_sides(parts, x0, x1, -30, 25, 2, 21, 4, spacing=4.0)
        parts.append(box("cornice", x0 - 0.4, x1 + 0.4, -30.4, 25.4, 21.2, 22.0, lm("Cream")))
        parts.append(box("base", x0 - 0.3, x1 + 0.3, -30.3, 25.3, 0, 1.6, lm("Stone")))
    windows_all_sides(parts, -40, 40, -25, 25, 2, 20, 3, 5.0)          # glavni korpus: bok i ledja
    for wx0 in (-60, 40):
        windows_all_sides(parts, wx0, wx0 + 20, -30, 25, 2, 22, 3, 4.5)  # krila


def lm_hotel_moskva(parts, rnd):
    """Hotel Moskva: secesijska zgrada na uglu Terazija, krem fasada, zelena kupola na uglu."""
    parts.append(box("body", -22, 22, -16, 16, 0, 28, lm("Cream")))
    parts.append(box("cornice", -22.5, 22.5, -16.5, 16.5, 28, 29.5, lm("StripeYellow")))
    parts.append(box("roof", -21, 21, -15, 15, 29.5, 33, lm("DomeGreen")))
    parts.append(box("ground", -22.2, 22.2, -16.2, 16.2, 0, 5, lm("BrickDark")))
    parts.append(cyl("corner_tower", -22, -16, 0, 6, 34, lm("Cream"), 12))
    parts.append(dome("corner_dome", -22, -16, 34, 6, lm("DomeGreen"), 12, 4, 1.4))
    parts.append(cyl("spire", -22, -16, 42, 0.4, 4, lm("Gold"), 6))
    windows_all_sides(parts, -22, 22, -16, 16, 6, 27, 5, 4.0)
    parts.append(text_mesh("txt", "HOTEL MOSKVA", 2, -16.6, 31.2, 2.2, lm("Gold")))


def lm_palata_albanija(parts, rnd):
    """Palata Albanija: 13 spratova, tamna cigla, ravan krov, natpis."""
    parts.append(box("body", -11, 11, -11, 11, 0, 53, lm("BrickDark")))
    parts.append(box("base", -14, 14, -14, 14, 0, 8, lm("Stone")))
    windows_all_sides(parts, -14, 14, -14, 14, 1, 7, 1, 4.5, 0.7, 0.6)
    windows_grid(parts, -10.5, 10.5, -11, 9, 52, 12, 6, 0.55, 0.6)
    parts.append(box("top", -9, 9, -9, 9, 53, 56, lm("BrickDark")))
    parts.append(text_mesh("txt", "ALBANIJA", 0, -11.3, 54.5, 2.2, lm("Text") if False else mat("Text")))


def lm_usce(parts, rnd):
    """Usce toranj: staklena kula ~141 m u Novom Beogradu."""
    parts.append(box("body", -17, 17, -17, 17, 0, 135, lm("Glass")))
    for z in range(8, 135, 8):  # horizontalne trake
        parts.append(box("band", -17.2, 17.2, -17.2, 17.2, z, z + 0.6, lm("GlassDark")))
    parts.append(box("crown", -15, 15, -15, 15, 135, 141, lm("GlassDark")))
    parts.append(box("podium", -35, 35, -30, 30, 0, 12, lm("Stone")))
    windows_all_sides(parts, -35, 35, -30, 30, 1, 11, 2, 6.0, 0.7, 0.6)   # izlozi trznog centra


def lm_beogradjanka(parts, rnd):
    """Beogradjanka: tamna kula ~101 m na kraju Kneza Milosa / Masarikove."""
    parts.append(box("body", -14, 14, -11, 11, 0, 92, lm("GlassDark")))
    parts.append(box("top", -10, 10, -8, 8, 92, 101, lm("GlassDark")))
    parts.append(box("podium", -30, 30, -22, 22, 0, 14, lm("Stone")))
    windows_all_sides(parts, -30, 30, -22, 22, 1, 13, 3, 5.0, 0.7, 0.55)  # robna kuca u postolju
    for z in range(16, 92, 4):
        parts.append(box("band", -14.15, 14.15, -11.15, 11.15, z, z + 0.4, lm("Window")))


def lm_gardos(parts, rnd):
    """Kula Sibinjanin Janka (Gardos, Zemun): ciglana kula ~36 m sa kupastim krovom i kulicama."""
    parts.append(box("base", -9, 9, -9, 9, 0, 22, lm("Brick")))
    parts.append(box("upper", -7, 7, -7, 7, 22, 30, lm("Brick")))
    roof = cone("roof", 0, 0, 30, 9.5, 10, lm("RoofRed"), 4)
    roof.rotation_euler.z = math.radians(45)
    parts.append(roof)
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(cyl("turret", sx * 7, sy * 7, 22, 1.8, 10, lm("Brick"), 8))
            parts.append(cone("turret_roof", sx * 7, sy * 7, 32, 2.2, 5, lm("RoofRed"), 8))
    windows_grid(parts, -8, 8, -9, 4, 20, 2, 3, 0.3, 0.6)
    parts.append(box("wall", -30, 30, -2, 2, 0, 6, lm("Stone")))


def lm_sveti_marko(parts, rnd):
    """Crkva Sv. Marka (kod starta): srpsko-vizantijski stil, prugasta cigla, vise kupola."""
    parts.append(box("nave", -12, 12, -30, 30, 0, 18, lm("StripeYellow")))
    parts.append(box("transept", -22, 22, -8, 8, 0, 18, lm("StripeYellow")))
    for z in range(2, 18, 3):  # crvene pruge
        parts.append(box("stripe", -22.1, 22.1, -30.1, 30.1, z, z + 1.2, lm("Brick")))
    parts.append(cyl("drum", 0, 0, 18, 7, 9, lm("StripeYellow"), 12))
    parts.append(dome("dome", 0, 0, 27, 7, lm("DomeGreen"), 12, 4))
    cross(parts, 0, 0, 34, 1.0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(cyl("small_drum", sx * 9, sy * 16, 18, 3, 5, lm("StripeYellow"), 8))
            parts.append(dome("small_dome", sx * 9, sy * 16, 23, 3, lm("DomeGreen"), 8, 3))
    parts.append(box("bell_tower", -5, 5, -38, -28, 0, 34, lm("StripeYellow")))
    parts.append(dome("bell_dome", 0, -33, 34, 5, lm("DomeGreen"), 10, 3))
    cross(parts, 0, -33, 39, 0.9)


def lm_pobednik(parts, rnd):
    """Pobednik na Kalemegdanu: stub ~14 m na postolju i stilizovana bronzana figura (vidi se u daljini sa Brankovog mosta)."""
    parts.append(box("plinth", -3, 3, -3, 3, 0, 4, lm("Stone")))
    parts.append(cyl("column", 0, 0, 4, 1.2, 14, lm("Stone"), 12))
    parts.append(box("capital", -1.6, 1.6, -1.6, 1.6, 18, 18.6, lm("Stone")))
    parts.append(cyl("legs", 0, 0, 18.6, 0.45, 2.4, lm("Bronze"), 6))
    parts.append(cyl("torso", 0, 0, 21, 0.6, 1.8, lm("Bronze"), 6))
    parts.append(ico("head", 0, 0, 23.2, 0.4, lm("Bronze"), 1))
    parts.append(beam("arm_l", (-0.5, 0, 22.4), (-1.4, -0.3, 21.0), 0.25, lm("Bronze")))   # mac
    parts.append(beam("arm_r", (0.5, 0, 22.4), (1.0, -0.2, 23.6), 0.25, lm("Bronze")))     # soko
    parts.append(ico("falcon", 1.1, -0.2, 23.9, 0.35, lm("Bronze"), 1))
    parts.append(box("fortress_wall", -40, 40, 6, 12, 0, 10, lm("Stone")))


LANDMARKS = {
    "LM_SvetiMarko": lm_sveti_marko, "LM_NarodnaSkupstina": lm_narodna_skupstina,
    "LM_HramSvetogSave": lm_hram_svetog_save, "LM_Pobednik": lm_pobednik, "LM_Usce": lm_usce,
    "LM_MostNaAdi": lm_most_na_adi, "LM_MostNaAdi_Route": lm_most_na_adi_route, "LM_Gardos": lm_gardos, "LM_Beogradjanka": lm_beogradjanka,
    "LM_HotelMoskva": lm_hotel_moskva, "LM_PalataAlbanija": lm_palata_albanija,
}


def main():
    bpy.context.scene.cursor.location = (0, 0, 0)
    col = clear_collection("Landmarks")
    x = 0.0
    for i, (n, fn) in enumerate(LANDMARKS.items()):
        o = build(n, fn, col, (0, 0, 0), 500 + i)
        w = o.dimensions.x
        o.location = (x + w / 2, -300, 0)  # pregled: red znamenitosti iza segmenata
        x += w + 30
    print("OK", [(o.name, len(o.data.polygons), tuple(round(d) for d in o.dimensions)) for o in col.objects])


main()
