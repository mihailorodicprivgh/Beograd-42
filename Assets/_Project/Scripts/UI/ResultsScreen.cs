using Beograd42.Core;
using Beograd42.Online;
using UnityEngine;
using UnityEngine.UI;

namespace Beograd42.UI
{
    /// <summary>
    /// Ekran na cilju: vreme, statistika trke i slanje rezultata na listu najboljih (Supabase).
    /// Rezultat stize iz GameManager.LastResult (upisuje ga RaceFlow u Race sceni).
    /// </summary>
    public class ResultsScreen : MenuScreen
    {
        protected override Selectable FirstSelected => submit != null && submit.interactable ? submit : again;

        private Button submit, again;
        private InputField nameField;
        private Text status;
        private LeaderboardService board;
        private RaceResult r;

        protected override void BuildContent(RectTransform root)
        {
            var gm = GameManager.Instance;
            r = gm != null ? gm.LastResult : null;
            board = gameObject.AddComponent<LeaderboardService>();
            board.config = gm != null ? gm.supabase : null;

            if (r == null || r.difficulty == null)
            {
                Header("Rezultat", "Još nema trke");
                again = UiKit.Button(root, "TRČI", new Vector2(0, 1), new Vector2(120, -320), new Vector2(520, 92), () => GameManager.Load(Scenes.RaceSelect), 44);
                BackButton();
                return;
            }

            Header(r.difficulty.displayName + "  •  " + r.difficulty.raceLengthKm.ToString("0.#") + " km", "CILJ!");
            // vreme - najveci broj na ekranu
            UiKit.Label(root, "TVOJE VREME", 28, new Vector2(0, 1), new Vector2(124, -290), new Vector2(600, 40), color: UiKit.Muted);
            UiKit.Label(root, UiKit.FormatTime(r.displayedSeconds), 170, new Vector2(0, 1), new Vector2(112, -320), new Vector2(900, 190), TextAnchor.UpperLeft, UiKit.Bib);

            // statistika
            var stats = UiKit.Rect(root, "Stats", new Vector2(0, 1), new Vector2(120, -540), new Vector2(820, 250), UiKit.Ink);
            Stat(stats, 0, 0, "Savršeno", r.perfects.ToString(), UiKit.Green);
            Stat(stats, 1, 0, "Dobro", r.goods.ToString(), UiKit.Bib);
            Stat(stats, 2, 0, "Promašaj", r.misses.ToString(), UiKit.Red);
            Stat(stats, 0, 1, "Flaše vode", r.waterTaken.ToString(), UiKit.RaceBlue);
            Stat(stats, 1, 1, "Bacanja pet", r.highFives.ToString(), UiKit.RaceBlue);
            Stat(stats, 2, 1, "Sudara", r.obstacleHits.ToString(), r.obstacleHits == 0 ? UiKit.Green : Color.white);

            // desno: slanje na listu
            var panel = UiKit.Rect(root, "Submit", new Vector2(1, 1), new Vector2(-120, -290), new Vector2(700, 420), UiKit.Ink);
            UiKit.Label(panel, "LISTA NAJBOLJIH", 28, new Vector2(0, 1), new Vector2(36, -30), new Vector2(620, 40), color: UiKit.RaceBlue);
            UiKit.Label(panel, "Upiši ime i pošalji vreme.", 28, new Vector2(0, 1), new Vector2(36, -76), new Vector2(620, 40), color: UiKit.Muted, bold: false);
            nameField = UiKit.Input(panel, "Tvoje ime", new Vector2(0, 1), new Vector2(36, -130), new Vector2(628, 80), 20);
            nameField.text = gm.PlayerName;
            submit = UiKit.Button(panel, "POŠALJI", new Vector2(0, 1), new Vector2(36, -230), new Vector2(628, 84), Submit, 40);
            status = UiKit.Label(panel, "", 24, new Vector2(0, 0), new Vector2(36, 16), new Vector2(628, 70), TextAnchor.UpperLeft, bold: false);
            if (r.submitted) { submit.interactable = false; Status("Rezultat je već poslat.", UiKit.Green); }

            // dugmad dole
            var size = new Vector2(400, 84);
            again = UiKit.Button(root, "Trči ponovo", new Vector2(0, 0), new Vector2(120, 80), size, () => GameManager.Load(Scenes.Race), 38);
            var list = UiKit.Button(root, "Lista najboljih", new Vector2(0, 0), new Vector2(560, 80), size, () => GameManager.Load(Scenes.Leaderboard), 38);
            var menu = UiKit.Button(root, "Glavni meni", new Vector2(0, 0), new Vector2(1000, 80), size, () => GameManager.Load(Scenes.MainMenu), 38);
            var nav = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = submit, selectOnRight = list, selectOnLeft = menu };
            again.navigation = nav;
            nav.selectOnLeft = again; nav.selectOnRight = menu; list.navigation = nav;
            nav.selectOnLeft = list; nav.selectOnRight = again; menu.navigation = nav;
            submit.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = nameField, selectOnDown = again };
        }

        private static void Stat(RectTransform parent, int col, int row, string label, string value, Color color)
        {
            var pos = new Vector2(36 + col * 260, -26 - row * 114);
            UiKit.Label(parent, value, 60, new Vector2(0, 1), pos, new Vector2(240, 66), color: color);
            UiKit.Label(parent, label, 24, new Vector2(0, 1), pos + new Vector2(2, -64), new Vector2(240, 34), color: UiKit.Muted, bold: false);
        }

        private void Submit()
        {
            var gm = GameManager.Instance;
            string name = nameField.text.Trim();
            if (name.Length == 0) { Status("Upiši ime pre slanja.", UiKit.Bib); return; }
            gm.PlayerName = name;
            submit.interactable = false;
            Status("Šaljem...", UiKit.Muted);
            board.SubmitScore(name, r.difficulty.raceId, Mathf.RoundToInt(r.difficulty.raceLengthKm), r.TimeMs, (ok, err) =>
            {
                if (ok) { r.submitted = true; Status("Poslato! Pogledaj listu najboljih.", UiKit.Green); }
                else { submit.interactable = true; Status(err, UiKit.Red); }
            });
        }

        private void Status(string msg, Color c)
        {
            status.text = msg;
            status.color = c;
        }
    }
}
