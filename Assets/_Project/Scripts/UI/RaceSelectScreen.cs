using Beograd42.Config;
using Beograd42.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Beograd42.UI
{
    /// <summary>
    /// Izbor trke (= tezine): tri kartice 5 km / polumaraton / maraton, ime trkaca i "Kreni".
    /// Izbor se cuva u GameManager-u (Singleton) i Race scena ga cita u RaceSession.Awake.
    /// </summary>
    public class RaceSelectScreen : MenuScreen
    {
        protected override Selectable FirstSelected => cards.Length > 0 ? cards[selected] : null;

        private Button[] cards = new Button[0];
        private Image[] frames;
        private InputField nameField;
        private int selected;

        protected override void BuildContent(RectTransform root)
        {
            Header("Korak 1 od 2", "Izaberi trku");
            var gm = GameManager.Instance;
            var list = gm != null && gm.difficulties != null ? gm.difficulties : new DifficultyConfig[0];
            cards = new Button[list.Length];
            frames = new Image[list.Length];
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == gm.SelectedDifficulty) selected = i;
                cards[i] = Card(root, list[i], i, new Vector2(120 + i * 560, -300));
            }

            // ime + kreni
            UiKit.Label(root, "TVOJE IME (za listu najboljih)", 26, new Vector2(0, 0), new Vector2(120, 268), new Vector2(800, 40), color: UiKit.Muted);
            nameField = UiKit.Input(root, "npr. Milica", new Vector2(0, 0), new Vector2(120, 176), new Vector2(620, 84), 20);
            nameField.text = gm != null ? gm.PlayerName : "";
            var go = UiKit.Button(root, "KRENI  ›", new Vector2(0, 0), new Vector2(780, 176), new Vector2(420, 84), Go, 44);
            var back = BackButton();
            back.GetComponent<RectTransform>().anchoredPosition = new Vector2(120, 60);
            back.GetComponent<RectTransform>().sizeDelta = new Vector2(240, 70);

            // navigacija: strelice levo/desno izmedju kartica, dole na ime/kreni
            for (int i = 0; i < cards.Length; i++)
            {
                var n = new Navigation { mode = Navigation.Mode.Explicit };
                n.selectOnLeft = cards[(i - 1 + cards.Length) % cards.Length];
                n.selectOnRight = cards[(i + 1) % cards.Length];
                n.selectOnDown = go;
                cards[i].navigation = n;
            }
            var gn = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = cards.Length > 0 ? cards[selected] : null, selectOnLeft = nameField, selectOnDown = back };
            go.navigation = gn;
            Select(selected);
        }

        private Button Card(RectTransform root, DifficultyConfig d, int index, Vector2 pos)
        {
            var size = new Vector2(520, 440);
            // zuti okvir = izabrana kartica (kartica je neprovidna, pa se vidi samo ivica)
            var frame = UiKit.Rect(root, "Frame", new Vector2(0, 1), pos + new Vector2(-7, 7), size + new Vector2(14, 14), UiKit.Bib);
            frames[index] = frame.GetComponent<Image>();
            var card = UiKit.Rect(root, "Card_" + d.raceId, new Vector2(0, 1), pos, size, new Color(0.06f, 0.07f, 0.11f, 1f));
            var (level, levelColor, title, text) = Describe(d);
            UiKit.Label(card, level.ToUpperInvariant(), 28, new Vector2(0, 1), new Vector2(36, -30), new Vector2(440, 40), color: levelColor);
            UiKit.Label(card, $"{d.raceLengthKm:0.#}<size=60> km</size>", 140, new Vector2(0, 1), new Vector2(30, -70), new Vector2(480, 160), TextAnchor.UpperLeft);
            UiKit.Label(card, title, 44, new Vector2(0, 1), new Vector2(36, -236), new Vector2(460, 56));
            UiKit.Label(card, text, 27, new Vector2(0, 1), new Vector2(36, -302), new Vector2(450, 90), TextAnchor.UpperLeft, UiKit.Muted, bold: false);
            UiKit.Label(card, $"oko {Mathf.RoundToInt(d.raceDurationSeconds / 60f)} min igre", 26, new Vector2(0, 0), new Vector2(36, 26), new Vector2(450, 40), color: UiKit.RaceBlue);

            var b = card.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = card.GetComponent<Image>();
            card.gameObject.AddComponent<ButtonPop>();   // samo "iskakanje", boje ostaju (citljiv tekst)
            b.onClick.AddListener(() => { if (selected == index) Go(); else Select(index); });
            // izbor tastaturom (strelice) odmah menja izabranu trku
            card.gameObject.AddComponent<SelectRelay>().onSelect = () => Select(index);
            return b;
        }

        private static (string level, Color color, string title, string text) Describe(DifficultyConfig d) => d.raceId switch
        {
            "5k" => ("Lako", UiKit.Green, "Trka zadovoljstva", "Kratko kroz centar. Široke zone, spor pokazivač."),
            "21k" => ("Srednje", UiKit.Bib, d.displayName, "Preko mostova. Više prepreka, uže zone."),
            _ => ("Teško", UiKit.Red, d.displayName, "Zid na 30. km i finiš oluja pred ciljem."),
        };

        private void Select(int i)
        {
            selected = i;
            for (int k = 0; k < frames.Length; k++) frames[k].enabled = k == i;
            var gm = GameManager.Instance;
            if (gm != null && i < gm.difficulties.Length) gm.SelectedDifficulty = gm.difficulties[i];
        }

        private void Go()
        {
            var gm = GameManager.Instance;
            if (gm != null) gm.PlayerName = nameField.text.Trim();
            GameManager.Load(Scenes.Race);
        }
    }

    /// <summary>Javlja kad je element izabran tastaturom (ISelectHandler).</summary>
    public class SelectRelay : MonoBehaviour, UnityEngine.EventSystems.ISelectHandler
    {
        public System.Action onSelect;
        public void OnSelect(UnityEngine.EventSystems.BaseEventData e) => onSelect?.Invoke();
    }
}
