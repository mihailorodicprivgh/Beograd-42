# Beograd 42

Runner igra u kojoj trčiš Beogradski maraton. Projekat za HZS 9.0 (FONIS), tema Beogradski maraton.

- Engine: Unity 6 (6000.3.29f1), C#, ciljna platforma WebGL
- Staza i znamenitosti: Blender 5.2, skripte u `Blender/scripts/`

## Blender izvori

| Fajl | Šta radi |
|---|---|
| `build_track.py` | modularni segmenti staze (30 m, 3 trake), prepreke i table |
| `build_landmarks.py` | low-poly znamenitosti duž trase |
| `build_osm.py` | pozadinske zgrade iz OpenStreetMap podataka (`Blender/osm/`) |
| `build_route.py` | slaže trase 5 km / 21 km / 42 km i izvozi `route_*.json` za Unity |

Pokretanje u Blenderu: `exec(open(r"<putanja>\build_route.py", encoding="utf-8").read())`

## Zasluge i licence

- Podaci o zgradama i ulicama: © OpenStreetMap contributors, licenca ODbL (https://www.openstreetmap.org/copyright)
- Trasa: 38. Beogradski maraton 2025 (beograd.rs, bgdmarathon.org)
