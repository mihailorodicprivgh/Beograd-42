"""Beograd 42 - pozadinski grad (OSM) + staza + trase u jednom prolazu, pa izvoz u Unity (bez prozora).

  blender -b Blender\\beograd42_track.blend --python Blender\\scripts\\rebuild_city.py
"""
import os

D = os.path.dirname(os.path.abspath(__file__))
for name in ("build_landmarks.py", "build_osm.py", "rebuild_all.py"):   # rebuild_all: staza, trase, .blend, izvoz
    path = os.path.join(D, name)
    exec(compile(open(path, encoding="utf-8").read(), path, "exec"), {"__name__": "__main__", "__file__": path})
print("REBUILD_CITY_OK")
