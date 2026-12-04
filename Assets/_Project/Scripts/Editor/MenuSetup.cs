using System.Linq;
using Beograd42.Config;
using Beograd42.Core;
using Beograd42.Gameplay;
using Beograd42.Track;
using Beograd42.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Beograd42.EditorTools
{
    /// <summary>
    /// Pravi scene menija (MainMenu, HowToPlay, RaceSelect, Results, Leaderboard), dodaje RaceFlow (pauza + cilj)
    /// u Race scenu i postavlja redosled scena u Build Settings. Svaki ekran se gradi iz koda (MenuScreen).
    /// </summary>
    public static class MenuSetup
    {
        private const string SceneDir = "Assets/_Project/Scenes/";
        private const string ConfigDir = "Assets/_Project/Config/";
        public const string BackgroundPath = "Assets/_Project/Art/UI/menu_bg.png";

        [MenuItem("Beograd42/Napravi scene menija")]
        public static string BuildAll()
        {
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(BackgroundPath);
            Make<MainMenuScreen>(Scenes.MainMenu, bg);
            Make<HowToPlayScreen>(Scenes.HowToPlay, bg);
            Make<RaceSelectScreen>(Scenes.RaceSelect, bg);
            Make<ResultsScreen>(Scenes.Results, bg);
            Make<LeaderboardScreen>(Scenes.Leaderboard, bg);
            WireRace();

            // MainMenu prvi = scena kojom se build pokrece
            EditorBuildSettings.scenes = new[] { Scenes.MainMenu, Scenes.RaceSelect, Scenes.Race, Scenes.Results, Scenes.Leaderboard, Scenes.HowToPlay }
                .Select(n => new EditorBuildSettingsScene(SceneDir + n + ".unity", true)).ToArray();
            return "scene: " + string.Join(", ", EditorBuildSettings.scenes.Select(s => s.path));
        }

        private static void Make<T>(string name, Texture2D bg) where T : MenuScreen
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // kamera crta samo meni (Screen Space - Camera); u sceni nema nista drugo
            var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
            cam.tag = "MainCamera";
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.05f, 0.06f, 0.09f);
            cam.orthographic = true;
            AddGameManager();
            var screen = new GameObject(name).AddComponent<T>();
            screen.background = bg;
            EditorSceneManager.SaveScene(scene, SceneDir + name + ".unity");
        }

        /// <summary>GameManager sa tezinama i Supabase podacima (Singleton; prvi ucitani ostaje).</summary>
        private static void AddGameManager()
        {
            var gm = new GameObject("GameManager").AddComponent<GameManager>();
            gm.difficulties = new[] { "Easy", "Medium", "Hard" }
                .Select(n => AssetDatabase.LoadAssetAtPath<DifficultyConfig>(ConfigDir + n + ".asset")).ToArray();
            gm.supabase = SupabaseAsset();
        }

        private static SupabaseConfig SupabaseAsset()
        {
            const string path = ConfigDir + "SupabaseConfig.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<SupabaseConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<SupabaseConfig>();
                AssetDatabase.CreateAsset(cfg, path);
            }
            return cfg;
        }

        /// <summary>Race scena: RaceFlow (pauza, statistika, prelaz na rezultate). GameManager se ne dodaje -
        /// trka pokrenuta direktno iz Editora koristi fallbackDifficulty.</summary>
        public static void WireRace()
        {
            var scene = EditorSceneManager.OpenScene(SceneDir + Scenes.Race + ".unity");
            var old = GameObject.Find("RaceFlow");
            if (old != null) Object.DestroyImmediate(old);
            var flow = new GameObject("RaceFlow").AddComponent<RaceFlow>();
            flow.director = Object.FindFirstObjectByType<SkillCheckDirector>();
            flow.obstacles = Object.FindFirstObjectByType<ObstacleSpawner>();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
