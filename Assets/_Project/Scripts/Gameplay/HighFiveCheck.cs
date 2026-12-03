namespace Beograd42.Gameplay
{
    /// <summary>Petak sa navijacima: pogodi zonu (E) za bonus energije i kratak bonus brzine.</summary>
    public class HighFiveCheck : TimingSkillCheck
    {
        protected override string PromptText => "Navijači! Pritisni E u zoni za petaka!";

        protected override void OnSuccess()
        {
            if (Difficulty == null) return;
            energy?.Restore(Difficulty.highFiveBonusEnergy * RewardMultiplier);
            // bonus brzine ide kroz RaceSession (vremenski modifikator), ne dira se trkac
            session?.AddTimedModifier(Difficulty.highFiveBoostMultiplier, Difficulty.highFiveBoostSeconds * RewardMultiplier);
        }
    }
}
