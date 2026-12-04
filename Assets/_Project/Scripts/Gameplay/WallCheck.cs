using UnityEngine;
using UnityEngine.InputSystem;

namespace Beograd42.Gameplay
{
    /// <summary>
    /// Zid (posle 30 km): igrac brzo naizmenicno pritiska A i D da se probije.
    /// Promasaj kosta kratko usporavanje.
    /// </summary>
    public class WallCheck : SkillCheck
    {
        [Tooltip("Zid postoji samo posle ovoliko kilometara")]
        public float minKm = 30f;

        private int presses;
        private int lastKey; // 0 = nijedan, 1 = A, 2 = D

        // "zid" = maratonska kriza: oko 30. km telo ostane bez goriva i noge ne slusaju (nije pravi zid na stazi)
        protected override string PromptText => "KRIZA! Noge ne slušaju – lupaj A, D, A, D da prebrodiš!";
        public override float MashProgress => Difficulty != null ? (float)presses / Difficulty.wallPressesRequired : 0f;
        protected override float WindowSeconds => 3f;
        // u maratonu posle 30 km; u kracim trkama na 70% staze (da i one imaju "zid")
        protected override bool IsAvailable => Difficulty != null && session != null &&
                                               session.DisplayedKm >= Mathf.Min(minKm, Difficulty.raceLengthKm * 0.7f);

        protected override void OnPrepare()
        {
            presses = 0;
            lastKey = 0;
        }

        protected override bool EvaluateInput()
        {
            // racuna se samo promena tastera - naizmenicno A, D, A, D...
            if (Core.GameInput.WasPressed(Key.A) && lastKey != 1) { lastKey = 1; presses++; }
            else if (Core.GameInput.WasPressed(Key.D) && lastKey != 2) { lastKey = 2; presses++; }
            return Difficulty != null && presses >= Difficulty.wallPressesRequired;
        }

        protected override void OnFail()
        {
            // nije se probio kroz zid: kratko usporavanje
            if (Difficulty != null) session?.AddTimedModifier(Difficulty.lowEnergySpeedMultiplier, 2f);
        }
    }
}
