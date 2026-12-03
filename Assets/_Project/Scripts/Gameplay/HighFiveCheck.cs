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
            // ubrzanje se daje tek kad se ruke dodirnu (SkillCheckDirector -> GiveBoost)
        }

        /// <summary>Bonus brzine u trenutku dodira ruku (vremenski modifikator u RaceSession).</summary>
        public void GiveBoost()
        {
            if (Difficulty == null) return;
            session?.AddTimedModifier(Difficulty.highFiveBoostMultiplier * 1.1f, Difficulty.highFiveBoostSeconds * RewardMultiplier);
        }
    }
}
