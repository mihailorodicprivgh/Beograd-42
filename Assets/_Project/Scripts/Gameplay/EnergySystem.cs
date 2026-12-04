using System;
using Beograd42.Config;
using Beograd42.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Beograd42.Gameplay
{
    /// <summary>
    /// Energija trkaca 0..max (Observer: EnergyChanged, Exhausted).
    /// Trosi se po predjenom metru, jace dok igrac drzi sprint; polako se vraca kad ne sprintuje.
    /// Restore() zovu skill check-ovi (voda, bacanje pet). Ispod praga, a posebno na nuli, trkac usporava:
    /// mnozilac se salje u RaceSession.EnergySpeedMultiplier.
    /// </summary>
    public class EnergySystem : MonoBehaviour
    {
        [Tooltip("Ako je prazno, koristi se RaceSession.Current")]
        public RaceSession session;
        [Tooltip("Taster za sprint (drzi se)")]
        public Key sprintKey = Key.LeftShift;

        /// <summary>Normalizovana energija 0..1 (za HUD).</summary>
        public event Action<float> EnergyChanged;
        /// <summary>Energija je pala na nulu (trkac je iscrpljen).</summary>
        public event Action Exhausted;

        public float Energy { get; private set; }
        public float MaxEnergy => Difficulty != null ? Difficulty.maxEnergy : 100f;
        public float Normalized => MaxEnergy > 0f ? Mathf.Clamp01(Energy / MaxEnergy) : 0f;
        public bool IsExhausted { get; private set; }
        public bool IsSprinting { get; private set; }
        /// <summary>Adrenalin (finis oluja): beskonacna energija, sprint iskljucen. Postavlja SkillCheckDirector.</summary>
        public bool Adrenaline { get; set; }
        /// <summary>Mnozilac brzine zbog energije (1 = puna energija).</summary>
        public float SpeedMultiplier { get; private set; } = 1f;

        private DifficultyConfig Difficulty => session != null ? session.Difficulty : null;
        private float lastDistance;
        private bool wasExhausted;

        private void Start()
        {
            if (session == null) session = RaceSession.Current;
            if (session == null) session = FindFirstObjectByType<RaceSession>();
            if (session == null)
            {
                Debug.LogWarning("EnergySystem: nema RaceSession u sceni, energija se ne trosi.");
                enabled = false;
                return;
            }
            lastDistance = session.Distance;
            Energy = MaxEnergy;
            // sprint (Shift) ubrzava trkaca dok ima energije
            session.AddSpeedSource(() => IsSprinting && Difficulty != null ? Difficulty.sprintSpeedMultiplier : 1f);
            ApplyState();
            EnergyChanged?.Invoke(Normalized);
        }

        private void Update()
        {
            if (Difficulty == null) return;
            bool running = session.IsRunning && !session.IsFinished;
            // adrenalin (finis oluja): energija je beskonacna, ali sprint ne radi - brzinu odredjuju samo skill check-ovi
            if (Adrenaline)
            {
                IsSprinting = false;
                lastDistance = session.Distance;
                SetEnergy(MaxEnergy);
                return;
            }
            IsSprinting = running && GameInput.IsHeld(sprintKey) && !IsExhausted;

            // trosak: predjeni metri * cena po metru, skuplje dok se sprintuje
            float drain = 0f;
            if (running)
            {
                float moved = Mathf.Max(0f, session.Distance - lastDistance);
                drain = moved * Difficulty.energyDrainPerMeter * (IsSprinting ? Difficulty.sprintDrainMultiplier : 1f);
            }
            lastDistance = session.Distance;

            // regeneracija samo kad igrac ne sprintuje
            float regen = running && !IsSprinting ? Difficulty.energyRegenPerSecond * Time.deltaTime : 0f;
            SetEnergy(Energy - drain + regen);
        }

        /// <summary>Vrati energiju (voda, bacanje pet, bonus).</summary>
        public void Restore(float amount)
        {
            if (amount <= 0f) return;
            SetEnergy(Energy + amount);
        }

        private void SetEnergy(float value)
        {
            float before = Energy;
            Energy = Mathf.Clamp(value, 0f, MaxEnergy);
            ApplyState();
            if (!Mathf.Approximately(before, Energy)) EnergyChanged?.Invoke(Normalized);
        }

        /// <summary>Prag iscrpljenosti i mnozilac brzine iz trenutne energije.</summary>
        private void ApplyState()
        {
            var cfg = Difficulty;
            if (cfg == null) return;
            IsExhausted = Energy <= 0.01f;
            SpeedMultiplier = IsExhausted ? cfg.exhaustedSpeedMultiplier
                : Normalized < cfg.lowEnergyThreshold ? cfg.lowEnergySpeedMultiplier
                : 1f;
            session.EnergySpeedMultiplier = SpeedMultiplier;

            if (IsExhausted && !wasExhausted) Exhausted?.Invoke();
            wasExhausted = IsExhausted;
        }
    }
}
