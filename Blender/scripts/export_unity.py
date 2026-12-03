"""Beograd 42 - izvoz modela iz beograd42_track.blend u Unity (FBX, jedan fajl po objektu).

Pokretanje bez prozora:
  blender -b Blender\\beograd42_track.blend --python Blender\\scripts\\export_unity.py
Svaki objekat se izvozi sa originom u (0,0,0) (lokacija pregleda se privremeno resetuje).
Osa: Blender +Y (smer trcanja) -> Unity +Z, Blender +X (desno) -> Unity +X, Blender Z (gore) -> Unity Y.
"""
import bpy, os, math
from mathutils import Matrix

AXIS_FORWARD = os.environ.get("B42_AXIS_FORWARD", "-Z")
ONLY = os.environ.get("B42_ONLY", "")  # npr. "Seg_Water" za probu jednog objekta
ROOT = r"C:\Users\PC\UnityProjects\Beograd42\Assets\_Project\Art\Models"
GROUPS = {  # kolekcija -> podfolder
    "TrackSegments": "Segments",
    "TrackProps": "Props",
    "Landmarks": "Landmarks",
    "OSMBackground": "Background",
}


def export_object(o, folder):
    os.makedirs(folder, exist_ok=True)
    loc, rot = o.location.copy(), o.rotation_euler.copy()
    o.location = (0, 0, 0)
    o.rotation_euler = (0, 0, 0)
    # Sa axis_forward=-Z Unity uvozi mesh okrenut za 180 stepeni. Mesh se pre izvoza okrene za 180
    # (pa vrati posle), tako da u Unityju geometrija ide 0..+Z, desno je +X, a transform nema rotaciju.
    flip = Matrix.Rotation(math.pi, 4, "Z")
    o.data.transform(flip)
    # Konkavni OSM krovovi (n-goni) bi u Unityju bili odbaceni kao "self-intersecting":
    # Blender ih trianguliše ispravno pre izvoza (privremeni modifikator).
    tri = o.modifiers.new("b42_tri", "TRIANGULATE")
    tri.quad_method = "BEAUTY"
    tri.ngon_method = "BEAUTY"
    bpy.ops.object.select_all(action="DESELECT")
    o.hide_set(False)
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(folder, o.name + ".fbx"),
        use_selection=True, object_types={"MESH"},
        apply_scale_options="FBX_SCALE_UNITS", global_scale=1.0,
        axis_forward=AXIS_FORWARD, axis_up="Y", bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type="FACE",
        path_mode="STRIP", embed_textures=False, add_leaf_bones=False, bake_anim=False,
    )
    o.modifiers.remove(tri)
    o.data.transform(flip.inverted())
    o.location, o.rotation_euler = loc, rot


def main():
    # sve kolekcije moraju biti vidljive da bi selekcija radila
    def walk(lc):
        lc.exclude = False
        lc.hide_viewport = False
        for c in lc.children:
            walk(c)
    walk(bpy.context.view_layer.layer_collection)
    count = 0
    for col_name, sub in GROUPS.items():
        col = bpy.data.collections.get(col_name)
        if not col:
            continue
        for o in col.objects:
            if o.type == "MESH" and (not ONLY or o.name == ONLY):
                export_object(o, os.path.join(ROOT, sub))
                count += 1
    # tlo pozadinskog modula (mesh postoji samo u trasi kao linked duplicate)
    me = bpy.data.meshes.get("BG_Ground")
    if me and not ONLY:
        g = bpy.data.objects.new("BG_Ground", me)
        bpy.context.scene.collection.objects.link(g)
        export_object(g, os.path.join(ROOT, "Background"))
        bpy.data.objects.remove(g, do_unlink=True)
        count += 1
    print("EXPORTED", count)


main()
