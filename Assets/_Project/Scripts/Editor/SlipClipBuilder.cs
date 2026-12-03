using UnityEditor;
using UnityEngine;

namespace Beograd42.EditorTools
{
    /// <summary>
    /// Okliznuce u bari (Slip_Fall.anim): izvedeno iz Hit_Knockback (Quaternius UAL, CC0).
    /// Knockback izgleda kao udarac jer se grudi naglo zabace unazad; ovde se taj trzaj smanjuje,
    /// a dodaje se ono sto okliznuce cini prepoznatljivim: noge odlete napred (prva jace, druga kasni)
    /// i ruke zamahnu uvis dok trkac pada na ledja.
    /// </summary>
    public static class SlipClipBuilder
    {
        public const string Path = "Assets/_Project/Art/Animations/Slip_Fall.anim";

        /// <summary>Zvono 0..1..0 izmedju a i b (vrh na sredini).</summary>
        private static float Bell(float t, float a, float b)
        {
            if (t <= a || t >= b) return 0f;
            float x = (t - a) / (b - a);
            return Mathf.Sin(x * Mathf.PI);
        }

        [MenuItem("Beograd42/Napravi Slip_Fall animaciju")]
        public static string Build() => Build(-1f);   // -1: noge napred i uvis (provereno renderom)

        /// <param name="legSign">smer mišića "Upper Leg Front-Back" za nogu napred (+1 ili -1)</param>
        public static string Build(float legSign)
        {
            var src = CharacterPreview.Clip("Hit_Knockback");
            var clip = Object.Instantiate(src);
            clip.name = "Slip_Fall";
            float len = src.length;
            const int Keys = 30;

            void Edit(string prop, System.Func<float, float, float> f)
            {
                var b = EditorCurveBinding.FloatCurve("", typeof(Animator), prop);
                var cu = AnimationUtility.GetEditorCurve(clip, b);
                if (cu == null) return;
                var n = new AnimationCurve();
                for (int i = 0; i <= Keys; i++)
                {
                    float t = len * i / Keys;
                    n.AddKey(t, f(t / len, cu.Evaluate(t)));
                }
                for (int i = 0; i < n.length; i++) n.SmoothTangents(i, 0f);
                AnimationUtility.SetEditorCurve(clip, b, n);
            }

            // grudi: bez naglog trzaja unazad na pocetku (to je "udarac")
            Edit("Chest Front-Back", (x, v) => v * Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(x / 0.6f)));
            Edit("Spine Front-Back", (x, v) => v - 0.35f * Bell(x, 0.1f, 0.7f));
            // noge: prva (desna) odleti napred i gore, leva kasni - "noge pobegnu ispod tela"
            Edit("Right Upper Leg Front-Back", (x, v) => v + legSign * 1.1f * Bell(x, 0.15f, 0.65f));
            Edit("Left Upper Leg Front-Back", (x, v) => v + legSign * 0.7f * Bell(x, 0.25f, 0.72f));
            Edit("Right Lower Leg Stretch", (x, v) => Mathf.Lerp(v, 0.9f, Bell(x, 0.15f, 0.65f)));
            Edit("Left Lower Leg Stretch", (x, v) => Mathf.Lerp(v, 0.6f, Bell(x, 0.25f, 0.72f)));
            // ruke: zamah uvis i u stranu (trazi ravnotezu)
            foreach (var side in new[] { "Left", "Right" })
            {
                Edit($"{side} Arm Down-Up", (x, v) => v + 0.9f * Bell(x, 0.05f, 0.7f));
                Edit($"{side} Arm Front-Back", (x, v) => v + 0.4f * Bell(x, 0.05f, 0.6f));
                Edit($"{side} Forearm Stretch", (x, v) => Mathf.Lerp(v, 1f, Bell(x, 0.05f, 0.6f)));
            }

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.DeleteAsset(Path);
            AssetDatabase.CreateAsset(clip, Path);
            AssetDatabase.SaveAssets();
            return $"Slip_Fall: {len:0.00}s, legSign={legSign}";
        }
    }
}
