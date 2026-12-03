using UnityEngine;
using UnityEngine.InputSystem;

namespace Beograd42.Gameplay
{
    /// <summary>
    /// Punkt sa vodom - mini igra punjenja flase: drzi E i voda puni flasu (sve brze), pusti E da stane.
    /// Sto je flasa punija, to vise energije; ako se prelije (preko vrha) - nista.
    /// Zona "Savrseno" je pri samom vrhu (od 90%).
    /// </summary>
    public class WaterCheck : SkillCheck
    {
        [Tooltip("Pocetna brzina punjenja (udeo flase u sekundi)")]
        public float fillRate = 0.45f;
        [Tooltip("Ubrzanje punjenja (sto je punija, brze se puni)")]
        public float fillAcceleration = 0.7f;
        [Tooltip("Koliko sekundi igrac ima da pocne da puni")]
        public float startTimeout = 2.5f;
        [Tooltip("Od ovog nivoa je Savrseno")]
        public float perfectFrom = 0.9f;

        /// <summary>Nivo vode u flasi 0..1 (preko 1 = prelilo se).</summary>
        public float Fill { get; private set; }
        public bool Overflowed { get; private set; }
        public bool Filling { get; private set; }
        public float PerfectFrom => perfectFrom;

        protected override string PromptText => "Drži E da napuniš flašu - pusti pre vrha!";
        protected override float WindowSeconds => startTimeout + 4f;

        private float waited;
        private bool started;

        protected override void OnPrepare()
        {
            Fill = 0f;
            Overflowed = Filling = started = false;
            waited = 0f;
        }

        protected override bool EvaluateInput()
        {
            float dt = Time.unscaledDeltaTime;
            bool held = Core.GameInput.IsHeld(Key.E);
            if (!started)
            {
                waited += dt;
                if (held) started = true;
                else
                {
                    if (waited > startTimeout) FailNow(); // nije ni poceo
                    return false;
                }
            }
            if (held)
            {
                Filling = true;
                Fill += (fillRate + fillAcceleration * Fill) * dt;
                if (Fill > 1f) { Overflowed = true; Filling = false; FailNow(); } // prelilo se
                return false;
            }
            // pustio E: gotovo
            Filling = false;
            LastResult = Fill >= perfectFrom ? SkillResult.Perfect : SkillResult.Good;
            return Fill > 0.02f;
        }

        protected override void OnSuccess()
        {
            // energija srazmerno nivou vode (puna flasa = 1,4 x osnovna nagrada)
            if (Difficulty != null) energy?.Restore(Difficulty.waterRestoreAmount * 1.4f * Mathf.Clamp01(Fill));
        }
    }
}
