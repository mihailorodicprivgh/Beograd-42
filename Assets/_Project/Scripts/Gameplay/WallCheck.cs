using Beograd42.Config;
using UnityEngine.InputSystem;

namespace Beograd42.Gameplay
{
    /// <summary>
    /// Zid (posle 30 km): igrac brzo naizmenicno pritiska A i D da se probije.
    /// Promasaj kosta kratko usporavanje.
    /// </summary>
    public class WallCheck : SkillCheck
    {
        [UnityEngine.Tooltip("Zid postoji samo posle ovoliko kilometara")]
        public float minKm = 30f;

        private int presses;
        private int lastKey; // 0 = nijedan, 1 = A, 2 = D

        protected override string PromptText => "Zid! Brzo naizmenično pritiskaj A i D!";
        protected override float WindowSeconds => 3f;
        protected override bool IsAvailable => Difficulty != null && session != null && session.DisplayedKm >= minKm;

        protected override void OnPrepare()
        {
            presses = 0;
            lastKey = 0;
        }

        protected override bool EvaluateInput()
        {
            var kb = Keyboard.current;
            if (kb == null) return false;
            // racuna se samo promena tastera - naizmenicno A, D, A, D...
            if (kb.aKey.wasPressedThisFrame && lastKey != 1) { lastKey = 1; presses++; }
            else if (kb.dKey.wasPressedThisFrame && lastKey != 2) { lastKey = 2; presses++; }
            return Difficulty != null && presses >= Difficulty.wallPressesRequired;
        }

        protected override void OnFail()
        {
            // nije se probio kroz zid: kratko usporavanje
            if (Difficulty != null) session?.AddTimedModifier(Difficulty.lowEnergySpeedMultiplier, 2f);
        }
    }
}
