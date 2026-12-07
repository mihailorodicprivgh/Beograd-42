# Beograd 42

Runner igra u kojoj trčiš Beogradski maraton kroz grad: od Bulevara kralja Aleksandra, preko Brankovog mosta i Novog Beograda, do Mosta na Adi, Zemuna i cilja na Terazijama. Projekat za HZS 9.0 (FONIS), tema Beogradski maraton.

- Engine: Unity 6 (6000.3.29f1), C#, URP, Input System, ciljna platforma WebGL (itch.io)
- Staza, znamenitosti, zgrade i likovi: Blender 5.2 (skripte u `Blender/scripts/`)
- Tri težine: Easy (5 km), Medium (polumaraton), Hard (42,2 km); brzina raste kroz trku

## Komande

| Taster | Radnja |
|---|---|
| A / D (ili strelice) | promena trake |
| W (ili strelica gore) | skok |
| Shift | sprint (troši energiju) |
| E | skill check: voda, bacanje pet |
| A / D naizmenično | probijanje zida |
| Space | finiš oluja |
| Esc | pauza |
| M | isključi / uključi zvuk |

## Šta igra ima

- stvarne deonice Beograda: bulevar, Slavija, Nemanjina, Brankov most, Kalemegdan, Novi Beograd, Ušće, Most na Adi, Zemun i Gardoš, Terazije
- navijači, punktovi sa vodom, bacanje pet, zid i finiš oluja
- prepreke iz beogradskih ulica (rupe, otvoren šaht, trotinet, smeće, pas lutalica) i spori trkači sa različitim tempom
- težina raste kroz trku (gušće prepreke i veća brzina)
- leaderboard preko Supabase-a

## Izvori (Blender)

| Fajl | Šta radi |
|---|---|
| `build_track.py` | modularni segmenti staze (30 m, 3 trake), prepreke i table |
| `build_landmarks.py` | low-poly znamenitosti duž trase |
| `build_osm.py` | pozadinske zgrade iz OpenStreetMap podataka (`Blender/osm/`) |
| `build_route.py` | staze 5 km / 21 km / 42 km i izvoz `route_*.json` za Unity |
| `build_characters.py` | likovi (trkač, navijači, spori trkači) |

Pokretanje u Blenderu: `blender -b Blender\beograd42_track.blend --python Blender\scripts\<skripta>.py`

## Zasluge i licence

Svi spoljni resursi su CC0 (javno dobro), osim podataka iz OpenStreetMap-a.

- Podaci o zgradama i ulicama: © OpenStreetMap contributors, licenca ODbL (https://www.openstreetmap.org/copyright)
- Trasa: 38. Beogradski maraton 2025 (beograd.rs, bgdmarathon.org)
- Animacije likova: Quaternius, Universal Animation Library (UAL) i UAL 2, CC0
- Pas lutalica: Shiba Inu (poly.pizza/m/y4wdQpg767), CC0
- Muzika, Freesound (CC0):
  - trka: „Cyber Race" – jammerboy70 (https://freesound.org/s/398640/)
  - meni: „Lofi Beat C Major 70bpm" – Seth_Makes_Sounds (https://freesound.org/s/659440/)
  - adrenalinski finiš: „Chiptuned ROck Music" – Bertsz (https://freesound.org/s/545455/)
- Zvučni efekti, Freesound (CC0): „Jump - Platformer" – colorsCrimsonTears (580309); „BodyHit1" – Shakedown_M (685204);
  „Gulp, single swallow" – UnderASpell (693249); „Short Crowd Cheer" – qubodup (182571); „Click - Basic" – GameAudio (220197);
  „Correct Answer Ding" i „8-Bit Error Buzz" – Qvantor (878603, 878325); „Game Success Fanfare Short" – el_boss (677858);
  „high-five-clap" – nuelo_emmpm (616211); „beepC#" (237707); „AF Crowd Oof Wince 1" (678666); „Small Splash" (425140);
  „Step on a slug (Splat!) 1" (447929); „Metal Impact 2" (334679); „stepping on manhole" (758399);
  „Squeeze some plastic" (445973); „ScooterDing" (827456); „Vintage Debris Smash" (848472); „Short Dog Bark" (827323).
  Stranica svakog zvuka: `https://freesound.org/s/<broj>/`
