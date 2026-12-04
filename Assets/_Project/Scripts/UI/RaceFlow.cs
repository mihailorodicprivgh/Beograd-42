using Beograd42.Core;
using Beograd42.Gameplay;
using Beograd42.Track;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Beograd42.UI
{
    /// <summary>
    /// Tok Race scene oko same trke: pauza (Esc), brojanje ishoda skill check-ova (Observer)
    /// i, posle cilja, upis rezultata u GameManager i prelaz na Results scenu.
    /// </summary>
    public class RaceFlow : MonoBehaviour
    {
        public SkillCheckDirector director;
        public ObstacleSpawner obstacles;
        [Tooltip("Koliko se gleda proslava na cilju pre ekrana rezultata (s, stvarno vreme)")]
        public float finishDelay = 4.5f;

        private RaceSession session;
        private RaceResult result;
        private RectTransform pausePanel;
        private Button resume;
        private float finishTimer = -1f;

        private void Start()
        {
            session = RaceSession.Current;
            result = new RaceResult { difficulty = session.Difficulty };
            GamePause.IsPaused = false;

            // Observer: svaki zavrsen check povecava brojac po ishodu
            if (director != null)
            {
                foreach (var c in new SkillCheck[] { director.water, director.highFive, director.wall, director.finishStorm })
                {
                    if (c == null) continue;
                    var check = c;
                    check.Completed += ok =>
                    {
                        if (check.LastResult == SkillResult.Perfect) result.perfects++;
                        else if (ok) result.goods++;
                        else result.misses++;
                        if (ok && check == director.water) result.waterTaken++;
                        if (ok && check == director.highFive) result.highFives++;
                    };
                }
                director.ZoneMissed += _ => result.misses++;
            }
            session.OnRaceFinished += OnFinished;
            BuildPause();
        }

        private void OnFinished()
        {
            result.displayedSeconds = session.DisplayedTime;
            result.obstacleHits = obstacles != null ? obstacles.HitCount : 0;
            if (GameManager.Instance != null) GameManager.Instance.LastResult = result;
            finishTimer = finishDelay;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !session.IsFinished) SetPaused(!GamePause.IsPaused);

            if (finishTimer > 0f && (finishTimer -= Time.unscaledDeltaTime) <= 0f)
                GameManager.Load(GameManager.Instance != null ? Scenes.Results : Scenes.Race);
        }

#if !UNITY_EDITOR
        // u pregledacu: klik van igre (drugi tab) pauzira trku
        private void OnApplicationFocus(bool focus)
        {
            if (!focus && session != null && session.IsRunning) SetPaused(true);
        }
#endif

        public void SetPaused(bool paused)
        {
            GamePause.IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;   // SkillCheckDirector posle nastavka sam vraca usporenje ako treba
            pausePanel.gameObject.SetActive(paused);
            if (paused && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(resume.gameObject);
        }

        private void BuildPause()
        {
            var root = UiKit.Canvas(transform, "PauseCanvas", 50, 0.4f);   // ispred HUD-a (0.5)
            pausePanel = (RectTransform)UiKit.Stretch(root, "Pause", new Color(0.03f, 0.04f, 0.07f, 0.78f)).transform;
            UiKit.Label(pausePanel, "PAUZA", 120, new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(900, 140), TextAnchor.MiddleCenter);
            var size = new Vector2(560, 92);
            resume = UiKit.Button(pausePanel, "Nastavi", new Vector2(0.5f, 0.5f), new Vector2(0, 110), size, () => SetPaused(false), 42);
            var restart = UiKit.Button(pausePanel, "Počni ispočetka", new Vector2(0.5f, 0.5f), new Vector2(0, 0), size, () => GameManager.Load(Scenes.Race));
            var menu = UiKit.Button(pausePanel, "Glavni meni", new Vector2(0.5f, 0.5f), new Vector2(0, -110), size, () => GameManager.Load(Scenes.MainMenu));
            UiKit.ChainVertical(resume, restart, menu);
            UiKit.Label(pausePanel, "Esc – nastavi", 28, new Vector2(0.5f, 0.5f), new Vector2(0, -230), new Vector2(600, 40), TextAnchor.MiddleCenter, UiKit.Muted, bold: false);
            pausePanel.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            GamePause.IsPaused = false;
        }
    }
}
