"""Pregled likova: napravi ih (build_characters.py) i renderuj grupnu sliku + krupni kadar lica (EEVEE).

  blender -b Blender\\beograd42_track.blend --python Blender\\scripts\\preview_characters.py -- <izlazni_folder>
Fajl se ne cuva (sluzi samo za pregled).
"""
import bpy, math, os, sys
from mathutils import Vector, Euler

D = os.path.dirname(os.path.abspath(__file__))
OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else D
path = os.path.join(D, "build_characters.py")
exec(compile(open(path, encoding="utf-8").read(), path, "exec"), {"__name__": "__main__"})

sc = bpy.context.scene
# sakrij sve osim likova
for c in bpy.data.collections:
    c.hide_render = c.name != "Characters"
try:
    sc.render.engine = "BLENDER_EEVEE"
except TypeError:
    pass
# niska rezolucija (retro izgled kao u igri); posle se uvecava bez zamucenja (nearest neighbor)
sc.render.resolution_x, sc.render.resolution_y = 480, 270
sc.render.filter_size = 0.5
sc.view_settings.view_transform = "Standard"  # isto kao Unity URP bez tonemappinga
w = sc.world
w.use_nodes = True
bg = next(n for n in w.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs["Color"].default_value = (0.62, 0.75, 0.92, 1)
bg.inputs["Strength"].default_value = 0.9

chars = [o for o in bpy.data.collections["Characters"].objects if o.type == "ARMATURE"]
center = sum((o.location for o in chars), Vector()) / len(chars)

# pod
bpy.ops.mesh.primitive_plane_add(size=30, location=(center.x, center.y, 0))
floor = bpy.context.active_object
fm = bpy.data.materials.new("PrevFloor"); fm.use_nodes = True
next(n for n in fm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.35, 0.36, 0.38, 1)
floor.data.materials.append(fm)

sun = bpy.data.objects.new("PrevSun", bpy.data.lights.new("PrevSun", "SUN"))
sc.collection.objects.link(sun)
sun.data.energy = 2.2
sun.rotation_euler = Euler((math.radians(55), 0, math.radians(-30)))
fill = bpy.data.objects.new("PrevFill", bpy.data.lights.new("PrevFill", "AREA"))
sc.collection.objects.link(fill)
fill.data.energy = 90
fill.data.size = 4
fill.location = center + Vector((-2, -4, 3))
fill.rotation_euler = (Vector(center) - fill.location).to_track_quat("-Z", "Y").to_euler()

cam = bpy.data.objects.new("PrevCam", bpy.data.cameras.new("PrevCam"))
sc.collection.objects.link(cam)
sc.camera = cam


def shot(file, pos, target, lens):
    cam.data.lens = lens
    cam.location = pos
    cam.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
    sc.render.filepath = os.path.join(OUT, file)
    bpy.ops.render.render(write_still=True)


# lik gleda ka -Y, pa je kamera na -Y
shot("chars_group.png", center + Vector((1.2, -4.2, 1.3)), center + Vector((0, 0, 0.85)), 40)
p = chars[0].location
shot("chars_face.png", p + Vector((0.5, -1.6, 1.5)), p + Vector((0, 0, 1.45)), 50)
shot("chars_back.png", center + Vector((-1.0, 3.8, 1.4)), center + Vector((0, 0, 0.9)), 40)
print("RENDERED", OUT)
