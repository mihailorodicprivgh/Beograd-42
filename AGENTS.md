# Beograd 42 — uputstvo za agente

Runner igra o Beogradskom maratonu za HZS 9.0 (rok **7.12.2026. 23:59**). Unity 6 (6000.3.29f1, URP,
samo Input System), cilj je WebGL build na itch.io. Staza, znamenitosti, zgrade i likovi se prave
skriptama u Blenderu 5.2.

## Pravila projekta
- Identifikatori u kodu su na engleskom, a tekst u igri na srpskom (latinica). Važne delove koda prati kratak komentar.
- Posle svakog završenog dela ide commit sa porukom na srpskom („Dodat …“, „Ispravljeno …“), pa push na `main`.
- Rezultati se ne čuvaju u PlayerPrefs. Leaderboard ide preko Supabase-a.
- Obavezni obrasci: Singleton (GameManager), State (RunnerStateMachine), Observer (događaji
  RaceSession/HUD), Template Method, Object Pool (ObjectPool/TrackSpawner).
- Animacije se ne prave ručno. Izvor su Quaternius UAL i UAL2 (CC0): `Assets/_Project/Art/Animations/UAL_Standard.fbx`, `UAL2_Standard.fbx`.
  Animator trkača pravi `Beograd42/Napravi Animator trkaca` (`RunnerAnimatorBuilder` → `AC_Runner.controller`), a
  `RunnerAnimator` ga vodi iz logike. Snimak iz Play moda: komponenta `DevFrameCapture` (samo Editor).
- Korisnik želi da vidi rezultat (render, GIF) pre nego što se nastavi u istom pravcu.

## Struktura
- `Assets/_Project/Scripts/{Core,Runner,Track,Config,Editor}`, namespace `Beograd42.*`
- `Assets/_Project/Config/`: Easy/Medium/Hard (DifficultyConfig), RunnerConfig, TrackCatalog
- `Assets/_Project/Scenes/`: `MainMenu` (prva u buildu), `RaceSelect`, `Race` (igriva trka), `Results`, `Leaderboard`,
  `HowToPlay`, plus `TrackPreview` (samo za razvoj). Scene menija pravi `Beograd42/Napravi scene menija` (`MenuSetup`);
  ekrani se grade iz koda (`Scripts/UI`, `MenuScreen` = Template Method, `UiKit`). Pauza: `RaceFlow` + `GamePause`.
- `Assets/_Project/Art/Models` (101 FBX staze), `Art/Characters` (CH_*.fbx), `Art/Textures/Characters`
- `Assets/_Project/Data/Routes/route_*.json`: trase 5/21/42 km
- `Blender/scripts/`: build_track, build_landmarks, build_osm, build_route, build_characters,
  export_unity, export_characters, rebuild_all, preview_characters
- Editor meni `Beograd42/*` (RaceSetup, TrackPreviewBuilder)

## Komande
- Blender bez prozora:
  `& "C:\Program Files\Blender Foundation\Blender 5.2\blender.exe" -b Blender\beograd42_track.blend --python Blender\scripts\<skripta>.py`
  - staza: `rebuild_all.py` (`B42_ONLY` filtrira izvoz)
  - likovi: `export_characters.py`, a zatim u Unityju ImportAsset ForceUpdate za `Art/Characters/*.fbx`
- Unity: Editor mora biti pokrenut (pipeline port 7801). Koristi `tools.unity.script_eval`. Kompilaciju čekaj sa
  `unity command script recompile_status --project-path C:\Users\PC\UnityProjects\Beograd42`.
  **Ne pravi petlje nad `console_status`.**
- Pregled animacije lika: `Beograd42.EditorTools.CharacterPreview.Render(clip, chars, camPos, target, frames, outDir, prefix)`
- Git: `C:\Program Files\Git\cmd\git.exe` (nije na PATH-u). Remote je `mihailorodicprivgh/Beograd-42`.

## Zamke (već naučeno)
- Izvoz staze: `axis_forward=-Z`, a mesh se pre izvoza rotira za 180° oko Z, pa je u Unityju +Z napred i +X desno.
- Likovi: FBX sa `bake_space_transform`. Humanoid avatar se pri svakom uvozu mapira iznova (`CharacterImportSettings`),
  jer zastareo skelet u `.meta` obara lika i odvaja delove tela. Za UAL biblioteku je `bakeAxisConversion=true`, za likove `false`.
- Težine likova su proceduralne (`fix_arm_and_bib_weights`), ne `ARMATURE_AUTO`. Startni broj prati samo kičmu.
- Pregled u edit modu: skin se preračunava jednom po frejmu editora, zato `CharacterPreview` za svaki kadar radi BakeMesh.
- Blender 5.x: string atributi lica pucaju pri `join`, pa koristi int (`PART_IDS`).
- Editor van fokusa vrti Play mode sporo. Unos se simulira kroz `InputSystem.QueueStateEvent`.
