using Beograd42.Config;
using UnityEngine.InputSystem;

namespace Beograd42.Gameplay
{
    /// <summary>Petak sa navijacima: mali bonus energije i kratak bonus brzine.</summary>
    public class HighFiveCheck : SkillCheck
    {
        protected override string PromptText => "Pritisni E za petaka sa navijačima!";

        protected override bool EvaluateInput()
        {
            var kb = Keyboard.current;
            return kb != null && kb.eKey.wasPressedThisFrame;
        }

        protected override void OnSuccess()
        {
            if (Difficulty == null) return;
            energy?.Restore(Difficulty.highFiveBonusEnergy);
            // bonus brzine ide kroz RaceSession (vremenski modifikator), ne dira se trkac
            session?.AddTimedModifier(Difficulty.highFiveBoostMultiplier, Difficulty.highFiveBoostSeconds);
        }
    }
}
