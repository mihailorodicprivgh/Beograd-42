using Beograd42.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Beograd42.UI
{
    /// <summary>Glavni meni: naslov sa "startnim brojem" 42 i cetiri dugmeta.</summary>
    public class MainMenuScreen : MenuScreen
    {
        protected override string BackScene => null;
        protected override Selectable FirstSelected => run;

        private Button run;

        protected override void BuildContent(RectTransform root)
        {
            // naslov: BEOGRAD + zuti startni broj 42
            UiKit.Label(root, "BEOGRADSKI MARATON", 30, new Vector2(0, 1), new Vector2(124, -120), new Vector2(900, 44), color: UiKit.Muted);
            UiKit.Label(root, "BEOGRAD", 150, new Vector2(0, 1), new Vector2(112, -160), new Vector2(900, 170), TextAnchor.UpperLeft);
            var bib = UiKit.Rect(root, "Bib", new Vector2(0, 1), new Vector2(890, -168), new Vector2(240, 170), Color.white);
            bib.localRotation = Quaternion.Euler(0, 0, -4f);
            UiKit.Rect(bib, "BibStripe", new Vector2(0.5f, 1), new Vector2(0, 0), new Vector2(240, 30), UiKit.RaceBlue);
            var num = UiKit.Label(bib, "42", 130, new Vector2(0.5f, 0.5f), new Vector2(0, -12), new Vector2(240, 150), TextAnchor.MiddleCenter, new Color(0.08f, 0.09f, 0.13f));
            num.GetComponent<Shadow>().enabled = false;
            UiKit.Label(root, "Trči kroz Beograd od starta do cilja. Pij vodu, daj petaka navijačima\ni pazi gde gaziš – ulice nisu baš najčistije.",
                30, new Vector2(0, 1), new Vector2(124, -350), new Vector2(1000, 90), TextAnchor.UpperLeft, UiKit.Muted, bold: false);

            var size = new Vector2(560, 92);
            run = UiKit.Button(root, "TRČI", new Vector2(0, 1), new Vector2(120, -500), size, () => GameManager.Load(Scenes.RaceSelect), 46);
            var board = UiKit.Button(root, "Lista najboljih", new Vector2(0, 1), new Vector2(120, -608), size, () => GameManager.Load(Scenes.Leaderboard));
            var how = UiKit.Button(root, "Kako se igra", new Vector2(0, 1), new Vector2(120, -716), size, () => GameManager.Load(Scenes.HowToPlay));
#if UNITY_WEBGL && !UNITY_EDITOR
            UiKit.ChainVertical(run, board, how);   // u pregledacu nema "Izlaz"
#else
            var quit = UiKit.Button(root, "Izlaz", new Vector2(0, 1), new Vector2(120, -824), size, Quit);
            UiKit.ChainVertical(run, board, how, quit);
#endif
            UiKit.Label(root, "HZS 9.0  •  Unity 6", 24, new Vector2(1, 0), new Vector2(-60, 40), new Vector2(600, 40), TextAnchor.LowerRight, new Color(1, 1, 1, 0.6f), bold: false);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
