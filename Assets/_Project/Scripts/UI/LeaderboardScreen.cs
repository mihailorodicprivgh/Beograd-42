using System.Collections.Generic;
using Beograd42.Config;
using Beograd42.Core;
using Beograd42.Online;
using UnityEngine;
using UnityEngine.UI;

namespace Beograd42.UI
{
    /// <summary>Lista najboljih: jezicci po trci (5 km / polumaraton / maraton) i top 10 iz Supabase-a.</summary>
    public class LeaderboardScreen : MenuScreen
    {
        protected override Selectable FirstSelected => tabs.Count > 0 ? tabs[current] : null;

        private const int Rows = 10;
        private readonly List<Button> tabs = new();
        private readonly List<Image> tabMarks = new();
        private Text[,] cells;
        private Text status;
        private LeaderboardService board;
        private DifficultyConfig[] races;
        private int current;

        protected override void BuildContent(RectTransform root)
        {
            Header("Najbrži trkači", "Lista najboljih");
            var gm = GameManager.Instance;
            races = gm != null && gm.difficulties != null ? gm.difficulties : new DifficultyConfig[0];
            board = gameObject.AddComponent<LeaderboardService>();
            board.config = gm != null ? gm.supabase : null;
            // posle trke otvori listu te trke
            if (gm != null && gm.SelectedDifficulty != null) current = Mathf.Max(0, System.Array.IndexOf(races, gm.SelectedDifficulty));

            for (int i = 0; i < races.Length; i++)
            {
                int idx = i;
                var b = UiKit.Button(root, races[i].displayName, new Vector2(0, 1), new Vector2(120 + i * 380, -290), new Vector2(360, 80), () => Show(idx), 36);
                b.gameObject.AddComponent<SelectRelay>().onSelect = () => Show(idx);
                tabs.Add(b);
                tabMarks.Add(UiKit.Rect(root, "TabMark", new Vector2(0, 1), new Vector2(120 + i * 380, -376), new Vector2(360, 8), UiKit.Bib).GetComponent<Image>());
            }
            for (int i = 0; i < tabs.Count; i++)
            {
                var n = new Navigation { mode = Navigation.Mode.Explicit };
                n.selectOnLeft = tabs[(i - 1 + tabs.Count) % tabs.Count];
                n.selectOnRight = tabs[(i + 1) % tabs.Count];
                tabs[i].navigation = n;
            }

            // tabela: mesto, ime, vreme
            var table = UiKit.Rect(root, "Table", new Vector2(0, 1), new Vector2(120, -410), new Vector2(1100, 560), UiKit.Ink);
            cells = new Text[Rows, 3];
            for (int r = 0; r < Rows; r++)
            {
                float y = -20 - r * 52;
                if (r % 2 == 1) UiKit.Rect(table, "Stripe", new Vector2(0, 1), new Vector2(0, y + 2), new Vector2(1100, 52), new Color(1, 1, 1, 0.04f));
                cells[r, 0] = UiKit.Label(table, "", 32, new Vector2(0, 1), new Vector2(36, y), new Vector2(90, 50), color: UiKit.Muted);
                cells[r, 1] = UiKit.Label(table, "", 32, new Vector2(0, 1), new Vector2(140, y), new Vector2(640, 50), bold: false);
                cells[r, 2] = UiKit.Label(table, "", 32, new Vector2(0, 1), new Vector2(800, y), new Vector2(260, 50), TextAnchor.MiddleRight);
            }
            status = UiKit.Label(table, "", 32, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 200), TextAnchor.MiddleCenter, UiKit.Muted, bold: false);

            BackButton();
            UiKit.Button(root, "TRČI", new Vector2(0, 0), new Vector2(460, 80), new Vector2(300, 84), () => GameManager.Load(Scenes.RaceSelect), 36);
            if (races.Length > 0) Show(current);
        }

        private void Show(int i)
        {
            if (i < 0 || i >= races.Length) return;
            current = i;
            for (int k = 0; k < tabMarks.Count; k++) tabMarks[k].enabled = k == i;
            Fill(null);
            status.text = "Učitavam...";
            var race = races[i];
            board.FetchTop(race.raceId, Mathf.RoundToInt(race.raceLengthKm), Rows, (ok, rows, err) =>
            {
                if (current != i) return;   // u medjuvremenu izabran drugi jezicak
                if (!ok) { Fill(null); status.text = err; return; }
                Fill(rows);
                status.text = rows.Count == 0 ? "Još niko nije istrčao ovu trku. Budi prvi!" : "";
            });
        }

        private void Fill(List<LeaderboardService.ScoreRow> rows)
        {
            string me = GameManager.Instance != null ? GameManager.Instance.PlayerName : "";
            for (int r = 0; r < Rows; r++)
            {
                bool has = rows != null && r < rows.Count;
                cells[r, 0].text = has ? $"{r + 1}." : "";
                cells[r, 1].text = has ? rows[r].player_name : "";
                cells[r, 2].text = has ? LeaderboardService.FormatTime(rows[r].time_ms) : "";
                // igracevo ime i prva tri mesta istaknuti
                var c = has && !string.IsNullOrEmpty(me) && rows[r].player_name == me ? UiKit.Bib : Color.white;
                cells[r, 1].color = c;
                cells[r, 0].color = r < 3 ? UiKit.Bib : UiKit.Muted;
            }
        }
    }
}
