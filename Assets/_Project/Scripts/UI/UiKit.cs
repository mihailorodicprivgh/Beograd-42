using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Beograd42.UI
{
    /// <summary>
    /// Zajednicki gradivni blokovi menija (Canvas, panel, tekst, dugme, polje za unos), pravljeni iz koda.
    /// Jedna paleta i jedan font za sve ekrane, da meniji izgledaju kao deo iste igre.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Ink = new(0.05f, 0.06f, 0.09f, 0.86f);
        public static readonly Color InkSoft = new(0.05f, 0.06f, 0.09f, 0.6f);
        public static readonly Color RaceBlue = new(0.16f, 0.55f, 0.95f);
        public static readonly Color Bib = new(0.98f, 0.80f, 0.15f);       // zuta kao startni broj
        public static readonly Color Muted = new(0.75f, 0.8f, 0.9f);
        public static readonly Color Red = new(0.95f, 0.3f, 0.25f);
        public static readonly Color Green = new(0.3f, 0.95f, 0.4f);

        private static Font font;
        public static Font Font => font != null ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        private static Sprite white;
        private static Sprite White => white != null ? white : white = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);

        /// <summary>Canvas preko celog ekrana (1920x1080 referenca) + EventSystem sa Input System modulom.</summary>
        public static RectTransform Canvas(Transform parent, string name, int sortOrder = 0, float planeDistance = 1f)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var c = go.GetComponent<Canvas>();
            // Screen Space - Camera (kao HUD): UI se crta kroz kameru, pa se vidi i na snimcima iz igre
            var cam = Camera.main;
            c.renderMode = cam != null ? RenderMode.ScreenSpaceCamera : RenderMode.ScreenSpaceOverlay;
            c.worldCamera = cam;
            c.planeDistance = planeDistance;
            c.sortingOrder = sortOrder;
            var s = go.GetComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(1920, 1080);
            s.matchWidthOrHeight = 0.5f;
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            return (RectTransform)go.transform;
        }

        /// <summary>Pravougaonik: sidro + pivot u istoj tacki, pozicija i velicina u referentnim pikselima.</summary>
        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color? color = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            if (color.HasValue)
            {
                var img = go.AddComponent<Image>();
                img.sprite = White;
                img.color = color.Value;
            }
            return rt;
        }

        /// <summary>Rastegnut preko celog roditelja (pozadina, zatamnjenje).</summary>
        public static Image Stretch(Transform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = White;
            img.color = color;
            return img;
        }

        public static Text Label(Transform parent, string text, int size, Vector2 anchor, Vector2 pos, Vector2 box,
            TextAnchor align = TextAnchor.MiddleLeft, Color? color = null, bool bold = true)
        {
            var rt = Rect(parent, "Text", anchor, pos, box);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = size;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.alignment = align;
            t.color = color ?? Color.white;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = text;
            var o = rt.gameObject.AddComponent<Shadow>();
            o.effectColor = new Color(0, 0, 0, 0.6f);
            o.effectDistance = new Vector2(2, -2);
            return t;
        }

        /// <summary>
        /// Dugme: tamna ploca sa plavom ivicom levo; na prelaz misa/izbor tastaturom postaje zuto.
        /// </summary>
        public static Button Button(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Action onClick, int fontSize = 40)
        {
            var rt = Rect(parent, "Btn_" + text, anchor, pos, size, Ink);
            var img = rt.GetComponent<Image>();
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;   // boje menja ButtonPop (tamno -> zuto)
            var accent = Rect(rt, "Accent", new Vector2(0, 0.5f), Vector2.zero, new Vector2(10, size.y), RaceBlue);
            accent.GetComponent<Image>().raycastTarget = false;
            var label = Label(rt, text, fontSize, new Vector2(0, 0.5f), new Vector2(34, 0), new Vector2(size.x - 40, size.y));
            var pop = rt.gameObject.AddComponent<ButtonPop>();
            pop.bg = img;
            pop.label = label;
            b.onClick.AddListener(() => Core.AudioManager.Play(Core.Sfx.Click, 0.8f));
        if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        /// <summary>Polje za unos teksta (ime trkaca).</summary>
        public static InputField Input(Transform parent, string placeholder, Vector2 anchor, Vector2 pos, Vector2 size, int maxChars)
        {
            var rt = Rect(parent, "Input", anchor, pos, size, new Color(1, 1, 1, 0.92f));
            var f = rt.gameObject.AddComponent<InputField>();
            var ph = Label(rt, placeholder, 36, new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(size.x - 48, size.y), color: new Color(0.3f, 0.32f, 0.38f, 0.7f), bold: false);
            ph.GetComponent<Shadow>().enabled = false;
            var tx = Label(rt, "", 36, new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(size.x - 48, size.y), color: new Color(0.06f, 0.07f, 0.1f));
            tx.GetComponent<Shadow>().enabled = false;
            tx.supportRichText = false;
            f.textComponent = tx;
            f.placeholder = ph;
            f.characterLimit = maxChars;
            f.targetGraphic = rt.GetComponent<Image>();
            return f;
        }

        /// <summary>Vertikalna navigacija tastaturom (strelice) kroz niz dugmadi.</summary>
        public static void ChainVertical(params Selectable[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                var n = items[i].navigation;
                n.mode = Navigation.Mode.Explicit;
                n.selectOnUp = items[(i - 1 + items.Length) % items.Length];
                n.selectOnDown = items[(i + 1) % items.Length];
                items[i].navigation = n;
            }
        }

        public static string FormatTime(float seconds)
        {
            var ts = TimeSpan.FromSeconds(seconds);
            return $"{(int)ts.TotalHours}:{ts.Minutes:00}:{ts.Seconds:00}";
        }
    }

    /// <summary>
    /// Izabrano dugme (mis ili tastatura) postaje zuto i malo "iskoci".
    /// Koristi nerealno vreme, pa radi i dok je igra pauzirana.
    /// </summary>
    public class ButtonPop : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public Image bg;
        public Text label;
        public Color normalBg = UiKit.Ink;

        private bool on;
        private float s = 1f;

        public void OnPointerEnter(PointerEventData e) => on = true;
        public void OnPointerExit(PointerEventData e) => on = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
        public void OnSelect(BaseEventData e) => on = true;
        public void OnDeselect(BaseEventData e) => on = false;

        private void Update()
        {
            s = Mathf.MoveTowards(s, on ? 1.04f : 1f, Time.unscaledDeltaTime * 0.6f);
            transform.localScale = new Vector3(s, s, 1f);
            if (bg != null) bg.color = on ? UiKit.Bib : normalBg;
            if (label != null) label.color = on ? new Color(0.06f, 0.07f, 0.1f) : Color.white;
        }
    }
}
