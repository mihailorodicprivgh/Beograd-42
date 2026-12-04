using Beograd42.Config;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Beograd42.Core
{
    /// <summary>Imena scena (redosled u Build Settings postavlja MenuSetup).</summary>
    public static class Scenes
    {
        public const string MainMenu = "MainMenu";
        public const string HowToPlay = "HowToPlay";
        public const string RaceSelect = "RaceSelect";
        public const string Race = "Race";
        public const string Results = "Results";
        public const string Leaderboard = "Leaderboard";
    }

    /// <summary>Rezultat zavrsene trke - Race scena ga upisuje, Results scena ga prikazuje.</summary>
    public class RaceResult
    {
        public DifficultyConfig difficulty;
        public float displayedSeconds;   // prikazano trkacko vreme (s)
        public int obstacleHits;
        public int perfects, goods, misses;
        public int waterTaken, highFives;
        public bool submitted;           // vec poslat na listu (da se ne salje dvaput)
        public int TimeMs => Mathf.RoundToInt(displayedSeconds * 1000f);
    }

    /// <summary>
    /// Singleton koji prezivljava promenu scene (DontDestroyOnLoad).
    /// Cuva ime igraca, izabranu trku/tezinu i rezultat poslednje trke; menja scene.
    /// Svaka scena ima svoj GameManager objekat, pa moze da se pokrene i direktno iz Editora -
    /// prvi koji se ucita ostaje, ostali se unistavaju.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Tooltip("Easy, Medium, Hard (redom 5 km, 21 km, 42 km)")]
        public DifficultyConfig[] difficulties;
        [Tooltip("Supabase podaci za listu najboljih")]
        public SupabaseConfig supabase;

        public string PlayerName { get; set; } = "";
        public DifficultyConfig SelectedDifficulty { get; set; }
        public RaceResult LastResult { get; set; }

        private void Awake()
        {
            // Singleton: ako vec postoji instanca iz ranije scene, ova se unistava.
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            if (SelectedDifficulty == null && difficulties != null && difficulties.Length > 0)
                SelectedDifficulty = difficulties[0];
        }

        /// <summary>Promena scene; pauza i usporenje se uvek resetuju.</summary>
        public static void Load(string scene)
        {
            GamePause.IsPaused = false;
            Time.timeScale = 1f;
            SceneManager.LoadScene(scene);
        }
    }
}
