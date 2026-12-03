using Beograd42.Config;
using UnityEngine;

namespace Beograd42.Core
{
    /// <summary>
    /// Singleton koji prezivljava promenu scene (DontDestroyOnLoad).
    /// Cuva izbor iz RaceSelect scene: ime igraca i izabranu trku/tezinu.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Tooltip("Easy, Medium, Hard (redom 5 km, 21 km, 42 km)")]
        public DifficultyConfig[] difficulties;

        public string PlayerName { get; set; } = "Trkac";
        public DifficultyConfig SelectedDifficulty { get; set; }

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
                SelectedDifficulty = difficulties[difficulties.Length - 1];
        }
    }
}
