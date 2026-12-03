namespace Beograd42.Gameplay
{
    /// <summary>Punkt sa vodom: pritisni E dok je pokazivac u zoni i energija se vraca (Savrseno = vise).</summary>
    public class WaterCheck : TimingSkillCheck
    {
        protected override string PromptText => "Punkt sa vodom! Pritisni E u zoni!";

        protected override void OnSuccess()
        {
            if (Difficulty != null) energy?.Restore(Difficulty.waterRestoreAmount * RewardMultiplier);
        }
    }
}
