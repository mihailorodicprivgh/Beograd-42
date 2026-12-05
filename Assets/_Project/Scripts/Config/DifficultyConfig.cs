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
        [Tooltip("Ubrzanje kroz trku (kao Subway Surfers): na cilju je brzina baseSpeed * ovaj mnozilac, raste glatko od starta")]
        public float speedRampMax = 1.3f;
        [Tooltip("Oblik ubrzanja: 1 = linearno, <1 = brze ubrzava na pocetku")]
        public float speedRampExponent = 0.85f;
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
        [Tooltip("Bonus energije za uspesno bacanje pet sa navijacima")]
        public float highFiveBonusEnergy = 12f;
        [Tooltip("Mnozilac brzine posle uspesnog bacanja pet")]
        public float highFiveBoostMultiplier = 1.18f;
        [Tooltip("Trajanje bonusa brzine posle bacanja pet (s); Savrseno ga produzava")]
        public float highFiveBoostSeconds = 7f;
        [Tooltip("Broj naizmenicnih pritisaka A/D za prolaz kroz zid")]
        public int wallPressesRequired = 12;
        [Header("Finis oluja (brojcanik sa kazaljkom, Space u zoni)")]
        [Tooltip("Za koliko sekundi kazaljka napravi pun krug")]
        public float stormTurnSeconds = 1.1f;
        [Tooltip("Sirina zone Dobro, udeo kruga (0..1)")]
        [Range(0f, 1f)] public float stormGoodWidth = 0.13f;
        [Tooltip("Sirina zone Savrseno na pocetku zone, udeo kruga (0..1)")]
        [Range(0f, 1f)] public float stormPerfectWidth = 0.035f;
        [Tooltip("Energija za Savrseno u finis oluji")]
        public float finishStormBonusEnergy = 4f;
        [Tooltip("Mnozilac brzine posle Savrseno u finis oluji")]
        public float finishStormBoostMultiplier = 1.1f;
        [Tooltip("Trajanje bonusa brzine posle Savrseno (s)")]
        public float finishStormBoostSeconds = 1.5f;
        [Tooltip("Promasaj u finis oluji: mnozilac brzine i trajanje usporenja (s)")]
        public float stormMissMultiplier = 0.6f;
        public float stormMissSeconds = 1.6f;

        [Header("Prepreke (po segmentu od 30 m, 4 reda)")]
        [Tooltip("Broj prepreka po segmentu na pocetku trke (i ponovo u finis oluji)")]
        public int obstaclesMin = 1;
        public int obstaclesMax = 2;
        [Tooltip("Broj prepreka po segmentu pred finis oluju (najgusce); izmedju raste sa napretkom")]
        public int obstaclesMinPeak = 3;
        public int obstaclesMaxPeak = 4;
        [Tooltip("Sansa da red ima dve prepreke (jedna traka slobodna): na pocetku / pred kraj")]
        [Range(0f, 1f)] public float doubleRowChance = 0.05f;
        [Range(0f, 1f)] public float doubleRowChancePeak = 0.3f;
        [Tooltip("Oblik rasta gustine: 1 = linearno, >1 = sporije na pocetku, naglo pred kraj")]
        public float obstacleRampExponent = 1.3f;
        [Tooltip("Prvih N segmenata bez prepreka (start)")]
        public int safeStartSegments = 4;
    }
}
