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
        [Tooltip("Maksimalna energija trkaca")]
        public float maxEnergy = 100f;
        [Tooltip("Osnovni trosak energije po predjenom metru")]
        public float energyDrainPerMeter = 0.024f;
        [Tooltip("Koliko puta se brze trosi energija dok igrac sprintuje")]
        public float sprintDrainMultiplier = 3f;
        [Tooltip("Regeneracija energije u sekundi dok igrac ne sprintuje")]
        public float energyRegenPerSecond = 0.06f;
        [Tooltip("Ispod ovog udela energije (0..1) trkac usporava")]
        [Range(0f, 1f)] public float lowEnergyThreshold = 0.3f;
        [Tooltip("Mnozilac brzine kad je energija ispod praga")]
        public float lowEnergySpeedMultiplier = 0.7f;
        [Tooltip("Mnozilac brzine kad je energija na nuli")]
        public float exhaustedSpeedMultiplier = 0.5f;
        [Tooltip("Mnozilac brzine dok igrac drzi sprint (Shift)")]
        public float sprintSpeedMultiplier = 1.25f;

        [Header("Skill check")]
        [Tooltip("Vreme za koje pokazivac predje celu skalu (s)")]
        public float pointerTravelTime = 0.9f;
        [Tooltip("Sirina zone Dobro, udeo skale (0..1)")]
        [Range(0f, 1f)] public float goodZoneWidth = 0.12f;
        [Tooltip("Sirina zone Savrseno, udeo skale (0..1)")]
        [Range(0f, 1f)] public float perfectZoneWidth = 0.03f;
        [Tooltip("Koliko dugo traje prozor za unos u skill check-u (s)")]
        public float skillCheckWindowSeconds = 1.2f;
        [Tooltip("Koliko energije vrati uzeta flasa vode")]
        public float waterRestoreAmount = 30f;
        [Tooltip("Mnozilac nagrade za pogodak u zonu Savrseno")]
        public float perfectRewardMultiplier = 1.5f;
        [Tooltip("Bonus energije za uspesan petak sa navijacima")]
        public float highFiveBonusEnergy = 12f;
        [Tooltip("Mnozilac brzine posle uspesnog petaka")]
        public float highFiveBoostMultiplier = 1.08f;
        [Tooltip("Trajanje bonusa brzine posle petaka (s)")]
        public float highFiveBoostSeconds = 3f;
        [Tooltip("Broj naizmenicnih pritisaka A/D za prolaz kroz zid")]
        public int wallPressesRequired = 12;
        [Tooltip("Broj pritisaka Space za finis oluju")]
        public int finishStormPressesRequired = 14;

        [Header("Prepreke (po segmentu od 30 m)")]
        public int obstaclesMin = 1;
        public int obstaclesMax = 3;
        [Tooltip("Prvih N segmenata bez prepreka (start)")]
        public int safeStartSegments = 4;
    }
}
