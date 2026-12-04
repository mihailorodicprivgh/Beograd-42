using Beograd42.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Beograd42.UI
{
    /// <summary>
    /// TEMPLATE METHOD za ekrane menija: Start() uvek ide istim redom -
    /// 1) Canvas  2) pozadina (slika grada koja polako klizi + zatamnjenje levo)  3) BuildContent() podklase
    /// 4) izbor prvog dugmeta (radi i tastatura)  5) Esc vodi na BackScene.
    /// Podklase pisu samo svoj sadrzaj.
    /// </summary>
    public abstract class MenuScreen : MonoBehaviour
    {
        [Tooltip("Slika iz igre za pozadinu menija")]
        public Texture2D background;

        protected RectTransform Root { get; private set; }
        /// <summary>Gde vodi Esc (null = nigde).</summary>
        protected virtual string BackScene => Scenes.MainMenu;
        /// <summary>Dugme koje je izabrano na pocetku (navigacija strelicama + Enter).</summary>
        protected virtual Selectable FirstSelected => null;

        private RawImage bg;

        private void Start()
        {
            GamePause.IsPaused = false;
            Time.timeScale = 1f;
            Root = UiKit.Canvas(transform, "Canvas");
            BuildBackdrop();
            BuildContent(Root);
            selectAtFrame = Time.frameCount + 2;   // EventSystem u prvom frejmu brise izbor, pa se bira malo kasnije
        }

        private int selectAtFrame = -1;

        protected abstract void BuildContent(RectTransform root);

        protected virtual void Update()
        {
            // pozadina polako klizi (Ken Burns), da meni ne bude mrtva slika
            if (bg != null)
            {
                float t = Time.unscaledTime * 0.015f;
                bg.uvRect = new Rect(0.04f + Mathf.Sin(t) * 0.035f, 0.04f + Mathf.Cos(t * 0.7f) * 0.02f, 0.9f, 0.9f);
            }
            if (selectAtFrame > 0 && Time.frameCount >= selectAtFrame)
            {
                selectAtFrame = -1;
                if (FirstSelected != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(FirstSelected.gameObject);
            }
            var kb = Keyboard.current;
            if (BackScene != null && kb != null && kb.escapeKey.wasPressedThisFrame) GameManager.Load(BackScene);
            // mis klikne u prazno -> izbor se gubi; strelica ga vraca na prvo dugme
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null && FirstSelected != null
                && kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame))
                EventSystem.current.SetSelectedGameObject(FirstSelected.gameObject);
        }

        private void BuildBackdrop()
        {
            var go = new GameObject("Backdrop", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            var rt = (RectTransform)go.transform;
            rt.SetParent(Root, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            bg = go.GetComponent<RawImage>();
            bg.texture = background;
            bg.color = background != null ? Color.white : new Color(0.12f, 0.16f, 0.24f);
            var fit = go.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = background != null ? (float)background.width / background.height : 16f / 9f;

            // zatamnjenje: jako levo (tekst i dugmad), slabije desno (vidi se grad)
            var shade = new GameObject("Shade", typeof(RectTransform), typeof(RawImage));
            var srt = (RectTransform)shade.transform;
            srt.SetParent(Root, false);
            srt.anchorMin = Vector2.zero;
            srt.anchorMax = Vector2.one;
            srt.offsetMin = srt.offsetMax = Vector2.zero;
            var ramp = new Texture2D(64, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++)
            {
                float a = Mathf.Lerp(0.9f, 0.25f, Mathf.SmoothStep(0f, 1f, x / 63f));
                ramp.SetPixel(x, 0, new Color(0.03f, 0.04f, 0.07f, a));
            }
            ramp.Apply();
            shade.GetComponent<RawImage>().texture = ramp;
            shade.GetComponent<RawImage>().raycastTarget = false;
        }

        /// <summary>Naslov ekrana gore levo: mala plava nadpis-linija + veliki naslov.</summary>
        protected void Header(string kicker, string title)
        {
            UiKit.Rect(Root, "Kicker", new Vector2(0, 1), new Vector2(120, -110), new Vector2(64, 8), UiKit.RaceBlue);
            UiKit.Label(Root, kicker.ToUpperInvariant(), 28, new Vector2(0, 1), new Vector2(200, -92), new Vector2(900, 44), color: UiKit.Muted);
            UiKit.Label(Root, title, 92, new Vector2(0, 1), new Vector2(116, -140), new Vector2(1500, 110), TextAnchor.UpperLeft);
        }

        /// <summary>Dugme "Nazad" dole levo.</summary>
        protected Button BackButton(string scene = Scenes.MainMenu) =>
            UiKit.Button(Root, "‹  Nazad", new Vector2(0, 0), new Vector2(120, 80), new Vector2(300, 84), () => GameManager.Load(scene), 36);
    }
}
