"""
Pas lutalica: Quaternius "Shiba Inu" (CC0, poly.pizza/m/y4wdQpg767) -> FBX za Unity sa animacijama.
Model se skalira na visinu ~0.6 m; zadrzavaju se samo akcije "AnimalArmature|*" (bez duplikata).
Pokretanje: blender -b --python Blender/scripts/export_dog.py
"""
import os
import bpy
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "Blender", "source", "shiba", "ShibaInu.glb")
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Animals", "Dog_Shiba.fbx")
HEIGHT = 0.6

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
for o in list(bpy.data.objects):
    if o.type == "EMPTY" or (o.type == "MESH" and o.name.startswith("Icosphere")):
        if o.type == "EMPTY" and o.children:
            continue
        bpy.data.objects.remove(o, do_unlink=True)
for a in list(bpy.data.actions):
    if not a.name.startswith("AnimalArmature|"):
        bpy.data.actions.remove(a)
for a in list(bpy.data.actions):   # posle brisanja duplikata, da imena ne dobiju ".001"
    a.name = a.name.split("|", 1)[1]
    a.use_fake_user = True

arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
mesh = next(o for o in bpy.data.objects if o.type == "MESH")
bpy.context.view_layer.update()
pts = [mesh.matrix_world @ Vector(c) for c in mesh.bound_box]
h = max(p.z for p in pts) - min(p.z for p in pts)
top = next(o for o in bpy.data.objects if o.parent is None)
top.scale = top.scale * (HEIGHT / h)
bpy.context.view_layer.update()
pts = [mesh.matrix_world @ Vector(c) for c in mesh.bound_box]
print("DOG_BOUNDS", [round(min(p[i] for p in pts), 3) for i in range(3)], [round(max(p[i] for p in pts), 3) for i in range(3)])
print("ACTIONS", [a.name for a in bpy.data.actions])

os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=False, apply_scale_options="FBX_SCALE_ALL",
                         bake_space_transform=False, add_leaf_bones=False, bake_anim=True,
                         bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                         bake_anim_simplify_factor=0.0, object_types={"ARMATURE", "MESH"})
print("DOG_EXPORTED", OUT)
