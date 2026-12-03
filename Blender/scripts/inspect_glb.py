"""Pregled GLB fajla: objekti, dimenzije, animacije (pokretanje: blender -b --python inspect_glb.py -- <fajl.glb>)."""
import sys
import bpy

path = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=path)
for o in bpy.data.objects:
    print("OBJ", o.type, o.name, tuple(round(v, 3) for v in o.dimensions), [m.name for m in getattr(o.data, "materials", [])] if o.type == "MESH" else "")
for a in bpy.data.actions:
    print("ACT", a.name, tuple(round(v) for v in a.frame_range))
