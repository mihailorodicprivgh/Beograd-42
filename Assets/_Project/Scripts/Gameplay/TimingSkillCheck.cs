using UnityEngine;
using UnityEngine.InputSystem;

namespace Beograd42.Gameplay
{
    /// <summary>
    /// Skala sa pokazivacem: pokazivac klizi levo-desno, igrac pritisne taster dok je u zoni.
    /// Uza zona u sredini = Savrseno (veca nagrada), sira = Dobro, van zone = Promasaj odmah.
    /// Sirine zona i brzina pokazivaca dolaze iz DifficultyConfig (teza trka = uze zone, brzi pokazivac).
    /// </summary>
    public abstract class TimingSkillCheck : SkillCheck
    {
        /// <summary>Polozaj pokazivaca 0..1.</summary>
        public float Pointer { get; private set; }
        /// <summary>Sredina zone 0..1 (nasumicna za svako pokretanje).</summary>
        public float ZoneCenter { get; private set; }
        public float GoodWidth => Difficulty != null ? Difficulty.goodZoneWidth : 0.12f;
        public float PerfectWidth => Difficulty != null ? Difficulty.perfectZoneWidth : 0.03f;
        public override bool IsTimingBar => true;

        /// <summary>Taster za ovaj check.</summary>
        protected virtual Key ActionKey => Key.E;
        private float TravelTime => Difficulty != null ? Mathf.Max(0.2f, Difficulty.pointerTravelTime) : 0.9f;
        // dva prolaza pokazivaca (tamo i nazad) + malo vremena
        protected override float WindowSeconds => TravelTime * 2f + 0.3f;

        private float t;

        protected override void OnPrepare()
        {
            t = 0f;
            Pointer = 0f;
            ZoneCenter = Random.Range(0.4f, 0.85f);
        }

        protected override bool EvaluateInput()
        {
            t += Time.unscaledDeltaTime;
            Pointer = Mathf.PingPong(t / TravelTime, 1f);
            if (!Core.GameInput.WasPressed(ActionKey)) return false;

            float d = Mathf.Abs(Pointer - ZoneCenter);
            if (d <= PerfectWidth * 0.5f) { LastResult = SkillResult.Perfect; return true; }
            if (d <= GoodWidth * 0.5f) { LastResult = SkillResult.Good; return true; }
            FailNow();
            return false;
        }

        protected bool WasPerfect => LastResult == SkillResult.Perfect;
        /// <summary>Mnozilac nagrade: Savrseno daje vise.</summary>
        protected float RewardMultiplier => WasPerfect && Difficulty != null ? Difficulty.perfectRewardMultiplier : 1f;
    }
}
