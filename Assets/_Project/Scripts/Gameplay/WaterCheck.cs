using UnityEngine.InputSystem;

namespace Beograd42.Gameplay
{
    /// <summary>Punkt sa vodom: pritisni E u prozoru i energija se vraca.</summary>
    public class WaterCheck : SkillCheck
    {
        protected override string PromptText => "Pritisni E da uzmeš vodu!";

        protected override bool EvaluateInput()
        {
            var kb = Keyboard.current;
            return kb != null && kb.eKey.wasPressedThisFrame;
        }

        protected override void OnSuccess()
        {
            if (Difficulty != null) energy?.Restore(Difficulty.waterRestoreAmount);
        }
    }
}
