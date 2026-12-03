using Beograd42.Config;
using UnityEngine.InputSystem;

namespace Beograd42.Gameplay
{
    /// <summary>
    /// Finis oluja: poslednji sprint do cilja - igrac ritmicno pritiska Space.
    /// Uspeh daje kratak bonus brzine, promasaj ne kaznjava (samo propusti priliku).
    /// </summary>
    public class FinishStormCheck : SkillCheck
    {
        [UnityEngine.Tooltip("Ponavljanje finis oluje - za sada samo dokumentacija (jednom po trci)")]
        public bool oncePerRace = true;

        private int presses;

        protected override string PromptText => "Sprint do cilja! Brzo pritiskaj Space!";
        protected override float WindowSeconds => 3.5f;
        public override float MashProgress => Difficulty != null ? (float)presses / Difficulty.finishStormPressesRequired : 0f;

        protected override void OnPrepare() => presses = 0;

        protected override bool EvaluateInput()
        {
            if (Core.GameInput.WasPressed(Key.Space)) presses++;
            return Difficulty != null && presses >= Difficulty.finishStormPressesRequired;
        }

        protected override void OnSuccess()
        {
            if (Difficulty == null) return;
            energy?.Restore(Difficulty.highFiveBonusEnergy);
            session?.AddTimedModifier(Difficulty.highFiveBoostMultiplier, Difficulty.highFiveBoostSeconds);
        }
    }
}
