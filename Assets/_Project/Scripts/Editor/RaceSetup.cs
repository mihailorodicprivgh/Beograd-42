using System.Collections.Generic;
using System.IO;
using System.Linq;
using Beograd42.Config;
using Beograd42.Core;
using Beograd42.Gameplay;
using Beograd42.Runner;
using Beograd42.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Beograd42.EditorTools
{
    /// <summary>
    /// Editor alat: pravi ScriptableObject konfiguracije (Easy/Medium/Hard, RunnerConfig),
    /// popunjava TrackCatalog iz Art/Models i slaze Race scenu. Pokrece se iz menija Beograd42.
    /// </summary>
    public static class RaceSetup
    {
        private const string ConfigDir = "Assets/_Project/Config";
        private const string ModelsDir = "Assets/_Project/Art/Models";
        private const string RaceScene = "Assets/_Project/Scenes/Race.unity";

        [MenuItem("Beograd42/Napravi konfiguracije tezina")]
        public static void CreateConfigs()
        {
            Directory.CreateDirectory(ConfigDir);
            // vrednosti iz specifikacije (odeljak 7); posle se podesavaju u Inspectoru
            MakeDifficulty("Easy", "5k", "5 km", 5f, 10f, 120f, 15f, 0.6f, 1.4f, 0.25f, 0.08f, 0, 1);
            MakeDifficulty("Medium", "21k", "Polumaraton", 21.0975f, 12f, 240f, 30f, 0.8f, 1.1f, 0.18f, 0.05f, 1, 2);
            MakeDifficulty("Hard", "42k", "Maraton", 42.195f, 13f, 450f, 32f, 0.9f, 0.9f, 0.12f, 0.03f, 1, 3);
            LoadOrCreate<RunnerConfig>($"{ConfigDir}/RunnerConfig.asset");
            AssetDatabase.SaveAssets();
        }

        private static void MakeDifficulty(string file, string id, string display, float km, float speed, float dur,
            float timeFactor, float drain, float pointer, float good, float perfect, int obsMin, int obsMax)
        {
            var c = LoadOrCreate<DifficultyConfig>($"{ConfigDir}/{file}.asset");
            c.raceId = id; c.displayName = display; c.raceLengthKm = km;
            c.baseSpeed = speed; c.raceDurationSeconds = dur; c.timeFactor = timeFactor;
            c.energyDrainPerSecond = drain; c.pointerTravelTime = pointer;
            c.goodZoneWidth = good; c.perfectZoneWidth = perfect;
            c.obstaclesMin = obsMin; c.obstaclesMax = obsMax;
            c.route = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/_Project/Data/Routes/route_{id}.json");
            EditorUtility.SetDirty(c);
        }

        [MenuItem("Beograd42/Osvezi katalog modela")]
        public static TrackCatalog RefreshCatalog()
        {
            var cat = LoadOrCreate<TrackCatalog>($"{ConfigDir}/TrackCatalog.asset");
            cat.entries = AssetDatabase.FindAssets("t:GameObject", new[] { ModelsDir })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx") || p.EndsWith(".prefab")) // prefab: npr. animirani pas Obs_Dog
                .Select(p => new TrackCatalog.Entry
                    { name = Path.GetFileNameWithoutExtension(p), prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p) })
                .OrderBy(e => e.name).ToList();
            EditorUtility.SetDirty(cat);
            AssetDatabase.SaveAssets();
            return cat;
        }

        [MenuItem("Beograd42/Napravi Race scenu")]
        public static string BuildRaceScene()
        {
            CreateConfigs();
            var catalog = RefreshCatalog();
            var hard = AssetDatabase.LoadAssetAtPath<DifficultyConfig>($"{ConfigDir}/Hard.asset");
            var runnerCfg = AssetDatabase.LoadAssetAtPath<RunnerConfig>($"{ConfigDir}/RunnerConfig.asset");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // svetlo, nebo i magla (magla sakriva mesto gde se pozadina pojavljuje)
            var sunGo = new GameObject("Sun");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.75f, 0.82f, 0.95f);
            RenderSettings.ambientEquatorColor = new Color(0.65f, 0.66f, 0.66f);
            RenderSettings.ambientGroundColor = new Color(0.35f, 0.35f, 0.33f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.80f, 0.90f);
            RenderSettings.fogStartDistance = 180f;
            RenderSettings.fogEndDistance = 850f;
            ApplySky();

            var sessionGo = new GameObject("RaceSession");
            var session = sessionGo.AddComponent<RaceSession>();
            session.fallbackDifficulty = hard;

            var trackGo = new GameObject("Track");
            var track = trackGo.AddComponent<TrackSpawner>();
            track.catalog = catalog;

            var obsGo = new GameObject("Obstacles");
            var obstacles = obsGo.AddComponent<ObstacleSpawner>();
            obstacles.track = track;
            obstacles.catalog = catalog;
            obstacles.laneWidth = runnerCfg.laneWidth;

            // trkac: lik igraca (CH_Player, Humanoid) sa Animatorom iz biblioteke animacija
            var runnerGo = new GameObject("Runner");
            var runner = runnerGo.AddComponent<RunnerController>();
            runner.config = runnerCfg;
            runner.track = track;
            runner.obstacles = obstacles;
            var visual = new GameObject("Visual").transform;
            visual.SetParent(runnerGo.transform, false);
            AddPlayerCharacter(visual);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.farClipPlane = 1000f;
            cam.fieldOfView = 60f;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            camGo.AddComponent<CameraFollow>().target = runnerGo.transform;
            camGo.transform.position = new Vector3(0, 3.4f, -6.5f);

            WireGameplay(runner, track, obstacles);

            EditorSceneManager.SaveScene(scene, RaceScene);
            AddToBuildSettings(RaceScene);
            return $"Race scena: {catalog.entries.Count} modela u katalogu";
        }

        /// <summary>
        /// Energija, skill check-ovi (voda, bacanje pet, zid, finis) sa rezijom i HUD na srpskom.
        /// Moze se pozvati vise puta: stari DebugHud/Gameplay/Hud objekti se brisu.
        /// </summary>
        public static string WireGameplay(RunnerController runner, TrackSpawner track, ObstacleSpawner obstacles)
        {
            foreach (var n in new[] { "DebugHud", "Gameplay", "Hud", "Terrain", "Crowd", "Vfx" })
            {
                var old = GameObject.Find(n);
                if (old != null) Object.DestroyImmediate(old);
            }

            // efekti cestica (providan URP Particles/Unlit) + vetar/FOV na kameri
            new GameObject("Vfx").AddComponent<VfxSettings>().particleMaterial = ParticleMat();
            WireSky();
            var camFollow = Object.FindFirstObjectByType<CameraFollow>();
            if (camFollow != null && camFollow.GetComponent<SpeedFx>() == null) camFollow.gameObject.AddComponent<SpeedFx>();

            // tlo ispod cele trase (kopno + reka ispod mostova)
            var terrain = new GameObject("Terrain").AddComponent<RouteTerrain>();
            terrain.track = track;
            terrain.landMaterial = MakeMat("M_TerrainLand", "Universal Render Pipeline/Lit", new Color(0.40f, 0.45f, 0.36f), 0.05f); // sivo-zeleno (zemlja/trava u daljini)
            terrain.waterMaterial = MakeMat("M_TerrainWater", "Universal Render Pipeline/Lit", new Color(0.22f, 0.50f, 0.78f), 0.85f);
            terrain.quayMaterial = MakeMat("M_TerrainQuay", "Universal Render Pipeline/Lit", new Color(0.55f, 0.53f, 0.50f), 0.1f);

            // publika (pecene animacije, instancirano)
            var crowdGo = new GameObject("Crowd");
            var crowd = crowdGo.AddComponent<Crowd.CrowdRenderer>();
            crowd.bank = AssetDatabase.LoadAssetAtPath<Crowd.CrowdBank>("Assets/_Project/Art/Crowd/CrowdBank.asset");
            var crowdSpawner = crowdGo.AddComponent<Crowd.CrowdSpawner>();
            crowdSpawner.track = track;
            crowdSpawner.crowd = crowd;

            var gp = new GameObject("Gameplay");
            var energy = gp.AddComponent<EnergySystem>();
            var director = gp.AddComponent<SkillCheckDirector>();
            director.runner = runner;
            director.track = track;
            director.energy = energy;
            director.water = gp.AddComponent<WaterCheck>();
            director.highFive = gp.AddComponent<HighFiveCheck>();
            director.wall = gp.AddComponent<WallCheck>();
            director.finishStorm = gp.AddComponent<FinishStormCheck>();
            director.finishStormStart = obstacles != null ? obstacles.finishStormStart : 0.94f;
            director.cameraFollow = camFollow;
            director.highFiveFanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Crowd/HighFiveFan.prefab");
            director.waterMarkerMaterial = MakeMat("M_MarkerWater", "Universal Render Pipeline/Unlit", new Color(0.25f, 0.8f, 1f), 0f);
            director.fansMarkerMaterial = MakeMat("M_MarkerFans", "Universal Render Pipeline/Unlit", new Color(1f, 0.8f, 0.1f), 0f);

            var hud = new GameObject("Hud").AddComponent<RaceHud>();
            hud.runner = runner;
            hud.energy = energy;
            hud.director = director;
            hud.track = track;
            hud.obstacles = obstacles;
            return "gameplay + HUD povezani";
        }

        /// <summary>Oblaci (CloudLayer) i zemunske lampe na zicama (StreetWires); dalja ravan kamere za oblake.</summary>
        public static void WireSky()
        {
            foreach (var n in new[] { "Clouds", "StreetWires", "CityDressing", "RiverBanks" })
            {
                var old = GameObject.Find(n);
                if (old != null) Object.DestroyImmediate(old);
            }
            const string matPath = "Assets/_Project/Art/Materials/M_Cloud.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Beograd42/Cloud"));
                AssetDatabase.CreateAsset(m, matPath);
            }
            new GameObject("Clouds").AddComponent<Track.CloudLayer>().cloudMaterial = m;
            new GameObject("StreetWires").AddComponent<Track.StreetWires>().track = Object.FindFirstObjectByType<Track.TrackSpawner>();
            // trolejbuske zice, tramvajske sine, autobusi i stanice
            new GameObject("CityDressing").AddComponent<Track.CityDressing>().track = Object.FindFirstObjectByType<Track.TrackSpawner>();
            // obale reke za pogled sa mostova (grad, splavovi, Kalemegdan, Ada)
            var spawner = Object.FindFirstObjectByType<Track.TrackSpawner>();
            var banks = new GameObject("RiverBanks").AddComponent<Track.RiverBanks>();
            banks.track = spawner;
            banks.buildingMaterial = spawner != null ? spawner.skylineMaterial : null;
            var cam = Camera.main;
            if (cam != null && cam.farClipPlane < 1500f) cam.farClipPlane = 1500f;
        }

        /// <summary>Providan materijal za cestice (URP Particles/Unlit, alfa blend); teksturu daje Vfx u kodu.</summary>
        private static Material ParticleMat()
        {
            const string path = "Assets/_Project/Art/Materials/M_Vfx.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetFloat("_Surface", 1f);   // providan
            m.SetFloat("_Blend", 0f);     // alfa
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Materijal u Art/Materials (napravi ili osvezi boju).</summary>
        private static Material MakeMat(string name, string shader, Color color, float smoothness)
        {
            string path = $"Assets/_Project/Art/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Doda energiju, skill check-ove i HUD u postojecu Race scenu i sacuva je.</summary>
        [MenuItem("Beograd42/Povezi gameplay i HUD u Race sceni")]
        public static string WireRaceScene()
        {
            var scene = EditorSceneManager.OpenScene(RaceScene);
            var r = WireGameplay(Object.FindFirstObjectByType<RunnerController>(), Object.FindFirstObjectByType<TrackSpawner>(),
                Object.FindFirstObjectByType<ObstacleSpawner>());
            EditorSceneManager.SaveScene(scene);
            return r;
        }

        /// <summary>
        /// Nebo: Unity proceduralni skybox (sunce, plavo nebo, svetliji horizont); magla dobija boju horizonta
        /// da se silueta grada u daljini utapa u nebo.
        /// </summary>
        public static void ApplySky()
        {
            const string path = "Assets/_Project/Art/Materials/M_Sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (sky == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                sky = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(sky, path);
            }
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetFloat("_AtmosphereThickness", 0.75f);
            sky.SetColor("_SkyTint", new Color(0.45f, 0.62f, 0.95f));
            sky.SetColor("_GroundColor", new Color(0.55f, 0.58f, 0.62f));
            sky.SetFloat("_Exposure", 1.15f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
            RenderSettings.fogColor = new Color(0.74f, 0.82f, 0.92f);
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
                cam.clearFlags = CameraClearFlags.Skybox;
            DynamicGI.UpdateEnvironment();
        }

        /// <summary>Lik igraca pod 'Visual': CH_Player + Animator (AC_Runner) + RunnerAnimator. Vraca model.</summary>
        public static GameObject AddPlayerCharacter(Transform visual)
        {
            var ac = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(RunnerAnimatorBuilder.ControllerPath);
            if (ac == null) { RunnerAnimatorBuilder.Build(); ac = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(RunnerAnimatorBuilder.ControllerPath); }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Characters/CH_Player.fbx");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, visual);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            var anim = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (model.GetComponent<RunnerAnimator>() == null) model.AddComponent<RunnerAnimator>();
            return model;
        }

        /// <summary>Majica igraca: poseban crveni materijal umesto majica navijaca.</summary>
        private static void ApplyPlayerShirt(GameObject model)
        {
            var matPath = "Assets/_Project/Art/Materials/M_PlayerShirt.mat";
            Directory.CreateDirectory(Path.GetDirectoryName(matPath));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.SetColor("_BaseColor", new Color(0.85f, 0.08f, 0.1f));
                mat.SetFloat("_Smoothness", 0.2f);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
                r.sharedMaterials = r.sharedMaterials.Select(m => m != null && m.name.StartsWith("M_Shirt") ? mat : m).ToArray();
        }

        private static void AddToBuildSettings(string path)
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (list.All(s => s.path != path)) list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }
    }
}
