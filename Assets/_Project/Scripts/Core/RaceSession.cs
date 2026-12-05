using System;
using System.Collections.Generic;
using Beograd42.Config;
using UnityEngine;

namespace Beograd42.Core
{
    /// <summary>
    /// Stanje jedne trke: predjena distanca, vreme, brzina i dogadjaji (Observer patern).
    /// HUD, zvuk i statistika slusaju dogadjaje i ne zavise jedni od drugih.
    /// </summary>
    [DefaultExecutionOrder(-100)] // pre TrackSpawner/ObstacleSpawner, koji citaju izabranu tezinu u Awake
    public class RaceSession : MonoBehaviour
    {
        public static RaceSession Current { get; private set; }

        [Tooltip("Koristi se kad se Race scena pokrene direktno (bez menija)")]
        public DifficultyConfig fallbackDifficulty;

        public DifficultyConfig Difficulty { get; private set; }
        /// <summary>Duzina staze u igri (m) = baseSpeed * raceDurationSeconds.</summary>
        public float TrackLength { get; private set; }
        public float Distance { get; private set; }
        public float RaceTime { get; private set; }
        public float CurrentSpeed { get; private set; }
        public bool IsRunning { get; private set; }
        public bool IsFinished { get; private set; }

        /// <summary>Mnozilac brzine zbog energije (1 = puna energija). Postavlja ga EnergySystem.</summary>
        public float EnergySpeedMultiplier { get; internal set; } = 1f;

        /// <summary>Udeo predjene staze 0..1.</summary>
        public float Progress => TrackLength > 0 ? Mathf.Clamp01(Distance / TrackLength) : 0f;
        /// <summary>Kilometri za prikaz: predjenaDistanca / ukupnaDistanca * duzinaTrkeKm.</summary>
        public float DisplayedKm => Progress * Difficulty.raceLengthKm;
        /// <summary>Prikazano trkacko vreme u sekundama (vreme igre * faktor vremena).</summary>
        public float DisplayedTime => RaceTime * Difficulty.timeFactor;

        public event Action<int> OnKmPassed;           // ceo kilometar (1, 2, 3...)
        public event Action<float> OnProgressChanged;  // 0..1
        public event Action OnRaceStarted;
        public event Action OnRaceFinished;

        /// <summary>Izvori koji menjaju brzinu (stanje trkaca, energija...). Proizvod svih se primenjuje.</summary>
        private readonly List<Func<float>> speedSources = new();
        /// <summary>Privremeni bonusi/kazne brzine (npr. bacanje pet navijacu, posrtanje u finisu).</summary>
        private readonly List<TimedModifier> timedModifiers = new();
        private int lastKm;

        private struct TimedModifier { public float multiplier; public float remaining; }

        private void Awake()
        {
            Current = this;
            Difficulty = GameManager.Instance != null && GameManager.Instance.SelectedDifficulty != null
                ? GameManager.Instance.SelectedDifficulty
                : fallbackDifficulty;
            TrackLength = Difficulty.baseSpeed * Difficulty.raceDurationSeconds;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Mnozilac brzine od napretka: sto dalje u trci, to brze (1 na startu -> speedRampMax na cilju).</summary>
        public float SpeedRamp => Mathf.Lerp(1f, Mathf.Max(1f, Difficulty.speedRampMax), Mathf.Pow(Progress, Difficulty.speedRampExponent));

        public void StartRace()
        {
            IsRunning = true;
            OnRaceStarted?.Invoke();
        }

        public void AddSpeedSource(Func<float> source) => speedSources.Add(source);

        public void AddTimedModifier(float multiplier, float duration) =>
            timedModifiers.Add(new TimedModifier { multiplier = multiplier, remaining = duration });

        private void Update()
        {
            if (!IsRunning || IsFinished) return;
            float dt = Time.deltaTime;

            // brzina = bazna * energija * proizvod svih izvora * proizvod vremenskih modifikatora
            float mult = EnergySpeedMultiplier;
            foreach (var s in speedSources) mult *= s();
            for (int i = timedModifiers.Count - 1; i >= 0; i--)
            {
                var m = timedModifiers[i];
                mult *= m.multiplier;
                m.remaining -= dt;
                if (m.remaining <= 0) timedModifiers.RemoveAt(i); else timedModifiers[i] = m;
            }
            CurrentSpeed = Difficulty.baseSpeed * SpeedRamp * mult;

            Distance = Mathf.Min(Distance + CurrentSpeed * dt, TrackLength);
            RaceTime += dt;
            OnProgressChanged?.Invoke(Progress);

            int km = Mathf.FloorToInt(DisplayedKm);
            if (km > lastKm)
            {
                lastKm = km;
                OnKmPassed?.Invoke(km);
            }

            if (Distance >= TrackLength)
            {
                IsFinished = true;
                IsRunning = false;
                CurrentSpeed = 0f;
                OnRaceFinished?.Invoke();
            }
        }
    }
}
