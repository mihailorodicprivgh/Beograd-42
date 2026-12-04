using UnityEngine;
using UnityEngine.UI;

namespace Beograd42.UI
{
    /// <summary>Kako se igra: kontrole, cetiri izazova i pouka o (ne)cistim ulicama.</summary>
    public class HowToPlayScreen : MenuScreen
    {
        protected override Selectable FirstSelected => back;
        private Button back;

        protected override void BuildContent(RectTransform root)
        {
            Header("Uputstvo", "Kako se igra");

            // levo: kontrole
            var keys = UiKit.Rect(root, "Keys", new Vector2(0, 1), new Vector2(120, -290), new Vector2(560, 560), UiKit.Ink);
            UiKit.Label(keys, "KONTROLE", 28, new Vector2(0, 1), new Vector2(36, -30), new Vector2(480, 40), color: UiKit.RaceBlue);
            string[,] k =
            {
                { "A / D", "leva / desna traka" },
                { "W", "skok" },
                { "Shift", "sprint (troši energiju)" },
                { "E", "voda i bacanje pet" },
                { "Space", "finiš oluja" },
                { "Esc", "pauza" },
            };
            for (int i = 0; i < k.GetLength(0); i++)
            {
                var y = -96 - i * 74;
                var cap = UiKit.Rect(keys, "Key", new Vector2(0, 1), new Vector2(36, y), new Vector2(150, 56), Color.white);
                var kt = UiKit.Label(cap, k[i, 0], 28, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 56), TextAnchor.MiddleCenter, new Color(0.08f, 0.09f, 0.13f));
                kt.GetComponent<Shadow>().enabled = false;
                UiKit.Label(keys, k[i, 1], 30, new Vector2(0, 1), new Vector2(210, y), new Vector2(330, 56), bold: false);
            }

            // sredina: izazovi
            var ch = UiKit.Rect(root, "Challenges", new Vector2(0, 1), new Vector2(720, -290), new Vector2(1080, 400), UiKit.Ink);
            UiKit.Label(ch, "IZAZOVI NA STAZI", 28, new Vector2(0, 1), new Vector2(36, -30), new Vector2(900, 40), color: UiKit.RaceBlue);
            string[,] c =
            {
                { "Voda", "Pređi u DESNU traku kad vidiš plavo „!“. Drži E da napuniš flašu i pusti pre vrha." },
                { "Baci pet", "Pređi u LEVU traku kod navijača. Pritisni E dok je pokazivač u žutoj zoni – dugo ubrzanje." },
                { "Adrenalin", "Pred ciljem dobijaš beskonačnu energiju, ali bez sprinta – brzina zavisi samo od kazaljke." },
                { "Finiš", "Pred ciljem se vrti kazaljka: Space kad uđe u zonu, inače usporiš. I pritom izbegavaj prepreke!" },
            };
            for (int i = 0; i < c.GetLength(0); i++)
            {
                var y = -84 - i * 76;
                UiKit.Label(ch, c[i, 0], 32, new Vector2(0, 1), new Vector2(36, y), new Vector2(160, 64), TextAnchor.UpperLeft, UiKit.Bib);
                UiKit.Label(ch, c[i, 1], 26, new Vector2(0, 1), new Vector2(190, y + 2), new Vector2(860, 64), TextAnchor.UpperLeft, bold: false);
            }

            // pouka igre
            var lesson = UiKit.Rect(root, "Lesson", new Vector2(0, 1), new Vector2(720, -720), new Vector2(1080, 160), new Color(0.45f, 0.08f, 0.06f, 0.9f));
            UiKit.Label(lesson, "ZAŠTO PREPREKE?", 28, new Vector2(0, 1), new Vector2(36, -24), new Vector2(900, 40), color: new Color(1f, 0.75f, 0.7f));
            UiKit.Label(lesson, "Prosuta voda, kese smeća, pseći izmet, rupe – beogradske ulice nisu dovoljno čiste.\nSvaka prepreka u igri je nešto što bi neko trebalo da počisti, i na stazi i van nje.",
                25, new Vector2(0, 1), new Vector2(36, -66), new Vector2(1020, 90), TextAnchor.UpperLeft, bold: false);

            back = BackButton();
        }
    }
}
