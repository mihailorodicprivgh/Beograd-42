"""Beograd 42 - ponovo napravi segmente i trase, sacuvaj .blend i izvezi sve u Unity (bez prozora).

  blender -b Blender\\beograd42_track.blend --python Blender\\scripts\\rebuild_all.py
Znamenitosti i OSM pozadina se ne prave ponovo (sporo); za njih pokreni build_landmarks.py / build_osm.py.
"""
import bpy, os

D = os.path.dirname(os.path.abspath(__file__))


def run(name):
    path = os.path.join(D, name)
    exec(compile(open(path, encoding="utf-8").read(), path, "exec"), {"__name__": "__main__", "__file__": path})


run("build_track.py")
run("build_route.py")
bpy.ops.wm.save_mainfile()
run("export_unity.py")
