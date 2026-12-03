"""Napravi likove (build_characters.py) i izvezi svakog kao FBX (armatura + mesh, bez animacija) u Unity.

  blender -b Blender\\beograd42_track.blend --python Blender\\scripts\\export_characters.py
Lik gleda ka -Y u Blenderu -> +Z u Unityju. Animacije dolaze iz biblioteke (Humanoid retargeting u Unityju).
"""
import bpy, os

D = os.path.dirname(os.path.abspath(__file__))
OUT = r"C:\Users\PC\UnityProjects\Beograd42\Assets\_Project\Art\Characters"
path = os.path.join(D, "build_characters.py")
exec(compile(open(path, encoding="utf-8").read(), path, "exec"), {"__name__": "__main__"})

os.makedirs(OUT, exist_ok=True)
col = bpy.data.collections["Characters"]
count = 0
for rig in [o for o in col.objects if o.type == "ARMATURE"]:
    mesh = next(o for o in col.objects if o.parent == rig)
    rig.location = (0, 0, 0)
    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, rig.name + ".fbx"), use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True,  # rig bez rotacije 270 X u Unityju (Humanoid avatar inace lezi)
        add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
        use_armature_deform_only=True, bake_anim=False, path_mode="STRIP", mesh_smooth_type="FACE")
    count += 1
print("EXPORTED_CHARS", count)
