using UnityEngine;
using UnityEngine.InputSystem;

namespace Beograd42.Gameplay
{
    /// <summary>
    /// Finis oluja: brojcanik sa kazaljkom koja jednom obidje krug (od vrha, u smeru kazaljke na satu).
    /// Igrac pritisne Space dok je kazaljka u zoni: uski pocetak zone = Savrseno, ostatak = Dobro.
    /// Pritisak van zone ili kazaljka koja obidje ceo krug = Promasaj -> trkac se saplete i uspori.
    /// SkillCheckDirector ih pokrece jedan za drugim do cilja, bez usporenja igre - igrac pritom vozi trake.
    /// </summary>
    public class FinishStormCheck : SkillCheck
    {
        /// <summary>Polozaj kazaljke 0..1 (udeo kruga od vrha, u smeru kazaljke).</summary>
        public float Pointer { get; private set; }
        /// <summary>Pocetak zone 0..1 (nasumicno za svaki krug).</summary>
        public float ZoneStart { get; private set; }
        public float GoodWidth => Difficulty != null ? Difficulty.stormGoodWidth : 0.13f;
        public float PerfectWidth => Difficulty != null ? Difficulty.stormPerfectWidth : 0.035f;

        private float TurnTime => Difficulty != null ? Mathf.Max(0.4f, Difficulty.stormTurnSeconds) : 1.1f;
        protected override string PromptText => "FINIŠ! Space kad kazaljka uđe u zonu";
        protected override float WindowSeconds => TurnTime;

        private float t;

        protected override void OnPrepare()
        {
            t = 0f;
            Pointer = 0f;
            // zona nikad odmah na vrhu (igrac mora da stigne da reaguje), ni preko kraja kruga
            ZoneStart = Random.Range(0.3f, 0.95f - GoodWidth);
        }

        protected override bool EvaluateInput()
        {
            t += Time.unscaledDeltaTime;
            Pointer = Mathf.Clamp01(t / TurnTime);
            if (!Core.GameInput.WasPressed(Key.Space)) return false;

            float d = Pointer - ZoneStart;
            if (d >= 0f && d <= PerfectWidth) { LastResult = SkillResult.Perfect; return true; }
            if (d >= 0f && d <= GoodWidth) { LastResult = SkillResult.Good; return true; }
            FailNow();
            return false;
        }

        protected override void OnSuccess()
        {
            if (Difficulty == null || LastResult != SkillResult.Perfect) return;
            energy?.Restore(Difficulty.finishStormBonusEnergy);
            session?.AddTimedModifier(Difficulty.finishStormBoostMultiplier, Difficulty.finishStormBoostSeconds);
        }

        protected override void OnFail()
        {
            if (Difficulty == null) return;
            session?.AddTimedModifier(Difficulty.stormMissMultiplier, Difficulty.stormMissSeconds);
        }
    }
}
