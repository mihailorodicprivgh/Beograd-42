using Beograd42.Gameplay;
using Beograd42.Runner;
using Beograd42.Track;
using UnityEngine;
using UnityEngine.UI;

namespace Beograd42.Core
{
    /// <summary>
    /// HUD trke (srpski, latinica). Gradi se iz koda pri pokretanju (Canvas + Text/Image), bez prefaba.
    /// Observer: slusa RaceSession (km, cilj), EnergySystem (energija), SkillCheckDirector/SkillCheck (prompt, ishod)
    /// i ne zavisi od toga ko ih pokrece. Takodje vodi odbrojavanje pre starta (3, 2, 1, KRENI!).
    /// </summary>
    public class RaceHud : MonoBehaviour
    {
        public RunnerController runner;
        public EnergySystem energy;
        public SkillCheckDirector director;
        public TrackSpawner track;
        public ObstacleSpawner obstacles;
        [Tooltip("Trajanje odbrojavanja pre starta (s)")]
        public float countdown = 3f;

        private static readonly Color Panel = new(0.05f, 0.06f, 0.09f, 0.72f);
        private static readonly Color RaceBlue = new(0.16f, 0.55f, 0.95f);
        private static readonly Color Good = new(0.98f, 0.80f, 0.15f);
        private static readonly Color Perfect = new(0.30f, 0.95f, 0.40f);

        private RaceSession session;
        private Font font;
        private RectTransform hudRoot;
        private Text kmText, timeText, sectionText, centerText, promptText, resultText, lessonText, toastText, hintText;
        private Image energyFill, progressFill, skillGood, skillPerfect, skillPointer, mashFill;
        private RectTransform skillPanel, finishPanel, bottlePanel;
        private Image bottleFill;
        private RectTransform energyIcon;
        private Image energyIconImg;
        private RectTransform dialPanel, dialPointer;
        private Image dialGood, dialPerfect;
        private Text dialPrompt;
        private Text finishText;
        private float countdownLeft, resultTimer, lessonTimer, toastTimer, nextExhaustToast;
        private Obstacle shownHit;
        private SkillCheck shown;

        private void Start()
        {
            session = RaceSession.Current;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
            countdownLeft = countdown;

            // Observer: dogadjaji iz sesije, energije i skill check-ova
            session.OnKmPassed += km => { if (km % 5 == 0 || km == 1) Toast($"{km}. kilometar!"); };
            session.OnRaceFinished += ShowFinish;
            // energija "skace" oko nule (mala regeneracija), pa poruka ide najvise jednom u 15 s
            if (energy != null) energy.Exhausted += () =>
            {
                if (Time.time < nextExhaustToast) return;
                nextExhaustToast = Time.time + 15f;
                Toast("Nemaš snage... hodaš! Uzmi vodu.");
            };
            if (director != null)
            {
                director.CheckStarted += c => shown = c;
                foreach (var c in new SkillCheck[] { director.water, director.highFive, director.wall, director.finishStorm })
                    if (c != null) c.Completed += ok => ShowResult(c.LastResult);
                director.water.Completed += ok =>
                {
                    if (director.water.Overflowed) { resultText.text = "PRELILO SE!"; }
                    else if (ok) resultText.text += $"  +{Mathf.RoundToInt(director.water.Fill * 100)}% flaše";
                };
                director.ZoneMissed += z => Toast(z.kind == SkillCheckDirector.ZoneKind.Water
                    ? "Promašio si punkt sa vodom! (desna traka)"
                    : "Navijači su ostali bez bacanja pet! (leva traka)");
            }
        }

        private void Update()
        {
            UpdateCountdown();
            var ts = System.TimeSpan.FromSeconds(session.DisplayedTime);
            kmText.text = $"{session.DisplayedKm:0.0} km <size=26>/ {session.Difficulty.raceLengthKm:0.#}</size>";
            timeText.text = $"{(int)ts.TotalHours}:{ts.Minutes:00}:{ts.Seconds:00}";
            var seg = track != null ? track.SegmentAt(session.Distance) : null;
            sectionText.text = seg?.section ?? "";
            progressFill.fillAmount = session.Progress;

            if (energy != null)
            {
                float e = energy.Normalized;
                energyFill.fillAmount = e;
                energyFill.color = e < 0.15f ? new Color(0.95f, 0.25f, 0.2f) : e < 0.35f ? Good : new Color(0.35f, 0.85f, 0.35f);
                // adrenalin: puna traka koja tinja narandzasto-crveno (beskonacna energija)
                if (energy.Adrenaline)
                    energyFill.color = Color.Lerp(new Color(1f, 0.45f, 0.1f), new Color(1f, 0.15f, 0.1f), 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f));
                // munja: pulsira pri sprintu, siva kad nema snage
                float pulse = energy.IsSprinting ? 1f + 0.18f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 12f)) : 1f;
                energyIcon.localScale = new Vector3(pulse, pulse, 1f);
                energyIconImg.color = e <= 0.01f ? new Color(0.55f, 0.55f, 0.6f) : Color.white;
            }

            UpdateSkill();   // najava zone je u svetu (znak "!" - ZoneMarker), ne u UI-u
            UpdateLesson();
            Fade(resultText, ref resultTimer);
            Fade(toastText, ref toastTimer);
        }

        private void UpdateCountdown()
        {
            if (session.IsRunning || session.IsFinished)
            {
                if (countdownLeft > -1f) { countdownLeft -= Time.deltaTime; centerText.text = countdownLeft > -1f ? "KRENI!" : ""; }
                if (countdownLeft <= -1f) hintText.enabled = false;
                return;
            }
            countdownLeft -= Time.deltaTime;
            centerText.text = Mathf.CeilToInt(Mathf.Max(countdownLeft, 0.01f)).ToString();
            if (countdownLeft <= 0f) { countdownLeft = 0f; session.StartRace(); }
        }

        private void UpdateSkill()
        {
            bool on = shown != null && shown.IsActive;
            bool storm = on && shown is FinishStormCheck;
            skillPanel.gameObject.SetActive(on && !storm);
            dialPanel.gameObject.SetActive(storm);
            bottlePanel.gameObject.SetActive(on && shown is WaterCheck);
            if (!on) return;
            if (shown is FinishStormCheck f)
            {
                // brojcanik: zona pocinje na ZoneStart (u smeru kazaljke od vrha), kazaljka na Pointer
                dialPrompt.text = f.Prompt;
                dialGood.fillAmount = f.GoodWidth;
                dialPerfect.fillAmount = f.PerfectWidth;
                dialGood.rectTransform.localEulerAngles = dialPerfect.rectTransform.localEulerAngles = new Vector3(0f, 0f, -f.ZoneStart * 360f);
                dialPointer.localEulerAngles = new Vector3(0f, 0f, -f.Pointer * 360f);
                return;
            }
            if (shown is WaterCheck w)
            {
                // flasa: nivo vode, zona Savrseno pri vrhu; crveno kad je blizu prelivanja
                promptText.text = shown.Prompt;
                skillGood.enabled = skillPerfect.enabled = skillPointer.enabled = mashFill.enabled = false;
                bottleFill.fillAmount = Mathf.Clamp01(w.Fill);
                bottleFill.color = w.Fill > 0.97f ? new Color(0.95f, 0.3f, 0.25f) : new Color(0.3f, 0.7f, 1f);
                return;
            }
            promptText.text = shown.Prompt;
            bool timing = shown is TimingSkillCheck;
            skillGood.enabled = skillPerfect.enabled = skillPointer.enabled = timing;
            mashFill.enabled = !timing;
            if (shown is TimingSkillCheck t)
            {
                PlaceZone(skillGood.rectTransform, t.ZoneCenter, t.GoodWidth);
                PlaceZone(skillPerfect.rectTransform, t.ZoneCenter, t.PerfectWidth);
                PlaceZone(skillPointer.rectTransform, t.Pointer, 0.008f);
            }
            else mashFill.fillAmount = shown.MashProgress;
        }

        private static readonly string[] Curses = { "#$@!", "%&*!", "@#!?", "$#%&!", "*@#$!" };

        /// <summary>Sudar: kratka crtana psovka (#$@!) iskoci iznad glave trkaca i odlebdi nagore.</summary>
        private void UpdateLesson()
        {
            if (runner != null && runner.LastHit != shownHit)
            {
                shownHit = runner.LastHit;
                if (shownHit != null)
                {
                    lessonText.text = Curses[Random.Range(0, Curses.Length)];
                    lessonTimer = 1.2f;
                }
            }
            lessonTimer -= Time.unscaledDeltaTime;
            bool on = lessonTimer > 0f && runner != null;
            lessonText.enabled = on;
            if (!on) return;
            float age = 1.2f - lessonTimer;
            var cam = Camera.main;
            var world = runner.transform.position + Vector3.up * (2.2f + age * 0.6f);
            var screen = cam.WorldToScreenPoint(world);
            if (screen.z < 0f) { lessonText.enabled = false; return; }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(hudRoot, screen, cam, out var local);
            var rt = lessonText.rectTransform;
            rt.anchoredPosition = local;
            // "pop": brzo naraste pa se smiri, na kraju izbledi
            float s = age < 0.12f ? Mathf.Lerp(0.3f, 1.25f, age / 0.12f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((age - 0.12f) / 0.15f));
            rt.localScale = new Vector3(s, s, 1f);
            rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Sin(age * 30f) * 6f * Mathf.Clamp01(1f - age * 2f));
            var c = lessonText.color;
            c.a = Mathf.Clamp01(lessonTimer / 0.3f);
            lessonText.color = c;
        }

        private void ShowResult(SkillResult r)
        {
            (resultText.text, resultText.color) = r switch
            {
                SkillResult.Perfect => ("SAVRŠENO!", Perfect),
                SkillResult.Good => ("DOBRO!", Good),
                _ => ("PROMAŠAJ", new Color(0.95f, 0.3f, 0.25f)),
            };
            resultTimer = 1.4f;
        }

        private void Toast(string msg)
        {
            toastText.text = msg;
            toastTimer = 2.5f;
        }

        private void ShowFinish()
        {
            var ts = System.TimeSpan.FromSeconds(session.DisplayedTime);
            int hits = obstacles != null ? obstacles.HitCount : 0;
            finishText.text = $"CILJ!\n<size=40>{session.Difficulty.displayName}  •  {(int)ts.TotalHours}:{ts.Minutes:00}:{ts.Seconds:00}</size>\n" +
                              $"<size=28>Sudara sa preprekama: {hits}</size>";
            finishPanel.gameObject.SetActive(true);
        }

        private static void Fade(Text t, ref float timer)
        {
            timer -= Time.deltaTime;
            var c = t.color;
            c.a = Mathf.Clamp01(timer / 0.4f);
            t.color = c;
        }

        private static void PlaceZone(RectTransform rt, float center, float width)
        {
            rt.anchorMin = new Vector2(Mathf.Clamp01(center - width * 0.5f), 0f);
            rt.anchorMax = new Vector2(Mathf.Clamp01(center + width * 0.5f), 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        // ---------- gradnja UI-a ----------
        private void Build()
        {
            var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            // Screen Space - Camera: HUD se crta kroz kameru igre (vidi se i na snimcima iz DevFrameCapture)
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Camera.main;
            canvas.planeDistance = 0.5f;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            var root = canvasGo.transform;

            // gore levo: km i vreme
            var info = Box(root, "Info", new Vector2(0, 1), new Vector2(24, -24), new Vector2(380, 130), Panel);
            kmText = Label(info, "Km", 50, TextAnchor.UpperLeft, new Vector2(18, -8), new Vector2(360, 64));
            timeText = Label(info, "Time", 34, TextAnchor.UpperLeft, new Vector2(18, -72), new Vector2(360, 48));
            timeText.color = new Color(0.85f, 0.9f, 1f);

            // gore sredina: deonica i napredak trke
            var sec = Box(root, "Section", new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(620, 74), Panel);
            sectionText = Label(sec, "SectionText", 30, TextAnchor.UpperCenter, new Vector2(0, -6), new Vector2(600, 40), center: true);
            var bar = Box(sec, "Progress", new Vector2(0.5f, 1), new Vector2(0, -50), new Vector2(560, 12), new Color(1, 1, 1, 0.18f));
            progressFill = Fill(bar, RaceBlue);

            // dole levo: energija
            // ikona munje (bez teksta) + traka; munja pulsira dok traje sprint
            var en = Box(root, "Energy", new Vector2(0, 0), new Vector2(24, 24), new Vector2(470, 72), Panel, pivotBottom: true);
            var boltGo = new GameObject("Bolt", typeof(RectTransform), typeof(Image));
            energyIcon = (RectTransform)boltGo.transform;
            energyIcon.SetParent(en, false);
            energyIcon.anchorMin = energyIcon.anchorMax = new Vector2(0, 0.5f);
            energyIcon.pivot = new Vector2(0.5f, 0.5f);
            energyIcon.anchoredPosition = new Vector2(40, 0);
            energyIcon.sizeDelta = new Vector2(58, 58);
            energyIconImg = boltGo.GetComponent<Image>();
            energyIconImg.sprite = BoltSprite();
            var ebar = Box(en, "EnergyBar", new Vector2(0, 0.5f), new Vector2(80, 0), new Vector2(370, 28), new Color(1, 1, 1, 0.15f));
            ebar.pivot = new Vector2(0, 0.5f);
            ebar.anchoredPosition = new Vector2(80, 0);
            energyFill = Fill(ebar, Perfect);

            // kontrole (nestaju posle starta)
            hintText = Label(root, "Hint", 26, TextAnchor.LowerCenter, new Vector2(0, 40), new Vector2(1400, 40), center: true, anchor: new Vector2(0.5f, 0));
            hintText.text = "A / D – traka     W – skok     Shift – sprint     E – voda i bacanje pet     Space – finiš     Esc – pauza";

            // sredina: odbrojavanje i kratke poruke
            centerText = Label(root, "Center", 150, TextAnchor.MiddleCenter, new Vector2(0, 120), new Vector2(800, 200), center: true, anchor: new Vector2(0.5f, 0.5f));
            toastText = Label(root, "Toast", 40, TextAnchor.MiddleCenter, new Vector2(0, 320), new Vector2(1200, 60), center: true, anchor: new Vector2(0.5f, 0.5f));
            toastText.color = new Color(1, 1, 1, 0);

            // skill check: tekst + skala (zone i pokazivac) ili traka koja se puni
            skillPanel = Box(root, "Skill", new Vector2(0.5f, 0.5f), new Vector2(0, 200), new Vector2(760, 130), Panel);
            promptText = Label(skillPanel, "Prompt", 32, TextAnchor.UpperCenter, new Vector2(0, -10), new Vector2(740, 44), center: true);
            var sbar = Box(skillPanel, "Bar", new Vector2(0.5f, 1), new Vector2(0, -66), new Vector2(680, 40), new Color(1, 1, 1, 0.15f));
            skillGood = Child(sbar, "Good", Good);
            skillPerfect = Child(sbar, "Perfect", Perfect);
            skillPointer = Child(sbar, "Pointer", Color.white);
            mashFill = Fill(sbar, RaceBlue);
            skillPanel.gameObject.SetActive(false);
            resultText = Label(root, "Result", 64, TextAnchor.MiddleCenter, new Vector2(0, 95), new Vector2(900, 90), center: true, anchor: new Vector2(0.5f, 0.5f));
            resultText.color = new Color(1, 1, 1, 0);

            // flasa za punkt sa vodom (desno od sredine): telo, voda koja raste, zona "Savrseno" pri vrhu, grlic
            bottlePanel = Box(root, "Bottle", new Vector2(0.5f, 0.5f), new Vector2(560, 20), new Vector2(170, 360), new Color(0.85f, 0.92f, 1f, 0.25f));
            var neck = Box(bottlePanel, "Neck", new Vector2(0.5f, 1), new Vector2(0, 44), new Vector2(70, 50), new Color(0.85f, 0.92f, 1f, 0.35f));
            Box(neck, "Cap", new Vector2(0.5f, 1), new Vector2(0, 16), new Vector2(80, 18), RaceBlue);
            var inner = Box(bottlePanel, "Inner", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 340), new Color(0, 0, 0, 0.35f));
            bottleFill = Fill(inner, new Color(0.3f, 0.7f, 1f));
            bottleFill.fillMethod = Image.FillMethod.Vertical;
            bottleFill.fillOrigin = (int)Image.OriginVertical.Bottom;
            var perfect = Child(inner, "PerfectBand", new Color(0.3f, 0.95f, 0.4f, 0.45f));
            perfect.rectTransform.anchorMin = new Vector2(0f, 0.9f);
            perfect.rectTransform.anchorMax = new Vector2(1f, 1f);
            var top = Label(bottlePanel, "Top", 24, TextAnchor.MiddleLeft, new Vector2(95, -10), new Vector2(160, 30), anchor: new Vector2(0.5f, 1));
            top.text = "◄ VRH";
            top.color = Perfect;
            bottlePanel.gameObject.SetActive(false);

            // finis oluja: brojcanik desno od trkaca (staza u sredini ostaje pregledna)
            var ring = RingSprite();
            dialPanel = Box(root, "Dial", new Vector2(0.5f, 0.5f), new Vector2(560, -40), new Vector2(300, 300), new Color(0, 0, 0, 0));
            var ringBg = Child(dialPanel, "Ring", new Color(0.05f, 0.06f, 0.09f, 0.8f));
            ringBg.sprite = ring;
            dialGood = Radial(Child(dialPanel, "Good", Good), ring);
            dialPerfect = Radial(Child(dialPanel, "Perfect", Perfect), ring);
            var center = Box(dialPanel, "Center", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150, 150), new Color(0.05f, 0.06f, 0.09f, 0.6f));
            center.GetComponent<Image>().sprite = DiscSprite();
            var key = Label(center, "Key", 34, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(150, 60), center: true, anchor: new Vector2(0.5f, 0.5f));
            key.text = "SPACE";
            var pv = new GameObject("Pointer", typeof(RectTransform), typeof(Image));
            dialPointer = (RectTransform)pv.transform;
            dialPointer.SetParent(dialPanel, false);
            dialPointer.anchorMin = dialPointer.anchorMax = new Vector2(0.5f, 0.5f);
            dialPointer.pivot = new Vector2(0.5f, 0f);
            dialPointer.anchoredPosition = Vector2.zero;
            dialPointer.sizeDelta = new Vector2(10, 152);
            pv.GetComponent<Image>().color = new Color(0.95f, 0.2f, 0.18f);
            dialPrompt = Label(dialPanel, "DialPrompt", 30, TextAnchor.LowerCenter, new Vector2(0, 40), new Vector2(700, 40), center: true, anchor: new Vector2(0.5f, 1f));
            dialPanel.gameObject.SetActive(false);

            // sudar: crtana psovka iznad glave (polozaj se racuna svaki frejm iz pozicije trkaca)
            hudRoot = (RectTransform)root;
            lessonText = Label(root, "Curse", 72, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(400, 100), center: true, anchor: new Vector2(0.5f, 0.5f));
            lessonText.color = new Color(1f, 0.85f, 0.2f);
            lessonText.GetComponent<Outline>().effectDistance = new Vector2(4, -4);
            lessonText.GetComponent<Outline>().effectColor = new Color(0.55f, 0.05f, 0.05f, 1f);
            lessonText.enabled = false;

            // cilj
            finishPanel = Box(root, "Finish", new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(900, 300), Panel);
            finishText = Label(finishPanel, "FinishText", 110, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(880, 290), center: true, anchor: new Vector2(0.5f, 0.5f));
            finishText.color = Good;
            finishPanel.gameObject.SetActive(false);
        }

        private static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, bool pivotBottom = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(anchor.x, pivotBottom ? 0f : anchor.y == 0.5f ? 0.5f : 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            return rt;
        }

        /// <summary>Luk na prstenu: radijalno punjenje od vrha u smeru kazaljke (fillAmount = duzina luka).</summary>
        private static Image Radial(Image img, Sprite ring)
        {
            img.sprite = ring;
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            return img;
        }

        private static Sprite ringSprite, discSprite, boltSprite;

        /// <summary>Uglasta munja (zuta, tamni obrub) - isti "blokovski" stil kao likovi u igri.</summary>
        private static Sprite BoltSprite()
        {
            if (boltSprite != null) return boltSprite;
            const int n = 128;
            // munja u jedinicama 0..1 (y nagore)
            Vector2[] poly =
            {
                new(0.62f, 0.97f), new(0.22f, 0.46f), new(0.47f, 0.46f), new(0.36f, 0.03f),
                new(0.80f, 0.58f), new(0.54f, 0.58f), new(0.70f, 0.97f),
            };
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var fill = new Color(1f, 0.82f, 0.15f);
            var edge = new Color(0.08f, 0.07f, 0.05f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2((x + 0.5f) / n, (y + 0.5f) / n);
                float d = SignedDist(p, poly);          // < 0 unutra
                Color c = d < -0.035f ? fill : d < 0f ? edge : new Color(0, 0, 0, 0);
                if (d >= 0f && d < 0.012f) c = new Color(edge.r, edge.g, edge.b, 1f - d / 0.012f); // meka spoljna ivica
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return boltSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Udaljenost tacke od ivice poligona, negativna unutra.</summary>
        private static float SignedDist(Vector2 p, Vector2[] poly)
        {
            float best = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[j], b = poly[i];
                if ((b.y > p.y) != (a.y > p.y) && p.x < (a.x - b.x) * (p.y - b.y) / (a.y - b.y) + b.x) inside = !inside;
                var ab = a - b;
                float t = Mathf.Clamp01(Vector2.Dot(p - b, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, b + ab * t));
            }
            return inside ? -best : best;
        }

        /// <summary>Prsten (unutrasnji poluprecnik 70%) sa mekim ivicama, pravljen u kodu.</summary>
        private static Sprite RingSprite() => ringSprite != null ? ringSprite : ringSprite = CircleSprite(0.7f);
        private static Sprite DiscSprite() => discSprite != null ? discSprite : discSprite = CircleSprite(0f);

        private static Sprite CircleSprite(float inner)
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float px = 2f / n;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((1f - r) / px) * (inner > 0f ? Mathf.Clamp01((r - inner) / px) : 1f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        private static Image Fill(RectTransform parent, Color color)
        {
            var img = Child(parent, "Fill", color);
            img.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 0f;
            return img;
        }

        private static Image Child(RectTransform parent, string name, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        private Text Label(Transform parent, string name, int size, TextAnchor align, Vector2 pos, Vector2 box,
            bool center = false, Vector2? anchor = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Outline));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            var a = anchor ?? (center ? new Vector2(0.5f, 1f) : new Vector2(0f, 1f));
            rt.anchorMin = rt.anchorMax = a;
            rt.pivot = new Vector2(a.x, a.y == 0.5f ? 0.5f : a.y);
            rt.anchoredPosition = pos;
            rt.sizeDelta = box;
            var t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = Color.white;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            go.GetComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            return t;
        }
    }
}
