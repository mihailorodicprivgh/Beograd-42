using Beograd42.Runner;
using Beograd42.Track;
using UnityEngine;

namespace Beograd42.Core
{
    /// <summary>
    /// Privremeni prikaz stanja trke (km, vreme, brzina, stanje trkaca) dok ne stigne pravi HUD.
    /// Pokrece trku posle kratkog odbrojavanja.
    /// </summary>
    public class RaceDebugHud : MonoBehaviour
    {
        public RunnerController runner;
        public ObstacleSpawner obstacles;
        public float startDelay = 1.0f;

        private RaceSession session;
        private float t;
        private GUIStyle style;

        private void Start() => session = RaceSession.Current;

        private void Update()
        {
            if (session.IsRunning || session.IsFinished) return;
            t += Time.deltaTime;
            if (t >= startDelay) session.StartRace();
        }

        private void OnGUI()
        {
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 22, normal = { textColor = Color.black } };
            var ts = System.TimeSpan.FromSeconds(session.DisplayedTime);
            var seg = runner.track != null ? runner.track.SegmentAt(session.Distance) : null;
            GUI.Label(new Rect(20, 20, 900, 200),
                $"{session.Difficulty.displayName}  {session.DisplayedKm:0.00} / {session.Difficulty.raceLengthKm} km\n" +
                $"Vreme: {(int)ts.TotalHours}:{ts.Minutes:00}:{ts.Seconds:00}   Brzina: {session.CurrentSpeed:0.0} m/s\n" +
                $"Stanje: {runner.StateMachine.Current?.Name}   Traka: {runner.Lane}   Sudari: {obstacles.HitCount}\n" +
                $"Deonica: {seg?.section}" + (session.IsFinished ? "\nCILJ!" : ""), style);
        }
    }
}
