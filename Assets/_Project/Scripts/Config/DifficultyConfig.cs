using UnityEngine;

namespace Beograd42.Config
{
    /// <summary>
    /// Podesavanja jedne trke/tezine (Easy = 5 km, Medium = polumaraton, Hard = maraton).
    /// Svi brojevi za balans su ovde, da bi tim mogao da ih menja bez programiranja.
    /// </summary>
    [CreateAssetMenu(fileName = "Difficulty", menuName = "Beograd42/Difficulty Config")]
    public class DifficultyConfig : ScriptableObject
    {
        [Header("Trka")]
        [Tooltip("Kljuc trke u bazi i u imenu route fajla: 5k, 21k ili 42k")]
        public string raceId = "42k";
        [Tooltip("Naziv za prikaz u UI-u")]
        public string displayName = "Maraton";
        [Tooltip("Prava duzina trke u km (za brojac kilometara)")]
        public float raceLengthKm = 42.195f;
        [Tooltip("Raspored staze iz Blendera (route_*.json)")]
        public TextAsset route;

        [Header("Brzina i trajanje")]
        [Tooltip("Bazna brzina trkaca u jedinicama (m) u sekundi")]
        public float baseSpeed = 13f;
        [Tooltip("Ciljno trajanje trke u sekundama (duzina staze = baseSpeed * trajanje)")]
        public float raceDurationSeconds = 450f;
        [Tooltip("Prikazano trkacko vreme = vreme igre * faktor")]
        public float timeFactor = 32f;

        [Header("Energija")]
        public float energyDrainPerSecond = 0.9f;

        [Header("Skill check")]
        [Tooltip("Vreme za koje pokazivac predje celu skalu (s)")]
        public float pointerTravelTime = 0.9f;
        [Tooltip("Sirina zone Dobro, udeo skale (0..1)")]
        [Range(0f, 1f)] public float goodZoneWidth = 0.12f;
        [Tooltip("Sirina zone Savrseno, udeo skale (0..1)")]
        [Range(0f, 1f)] public float perfectZoneWidth = 0.03f;

        [Header("Prepreke (po segmentu od 30 m)")]
        public int obstaclesMin = 1;
        public int obstaclesMax = 3;
        [Tooltip("Prvih N segmenata bez prepreka (start)")]
        public int safeStartSegments = 4;
    }
}
