#if UNITY_EDITOR
using System.IO;
using System.Text;
using Beograd42.Runner;
using UnityEngine;

namespace Beograd42.Core
{
    /// <summary>
    /// Samo za razvoj: dok auto-igrac (DevFrameCapture.autoPlay) trci celu stazu, na svakih ~sekundu igre
    /// upisuje napredak, brzinu, energiju i broj sudara u CSV. Sluzi za proveru balansa (gustina prepreka, ubrzanje).
    /// </summary>
    public class DevRaceLog : MonoBehaviour
    {
        public string path;
        public float timeScale = 2.5f;
        private readonly StringBuilder sb = new("t,dist,progress,speed,ramp,energy,hits,mercy,state\n");
        private float next;
        private bool saved;

        private void Start()
        {
            Time.timeScale = timeScale;
            var cap = gameObject.AddComponent<DevFrameCapture>();
            cap.duration = 0f;       // bez snimanja kadrova, samo auto-igrac
            cap.autoPlay = true;
            cap.scriptedActions = false;
        }

        private void Update()
        {
            var s = RaceSession.Current;
            if (s == null || saved) return;
            // skill check usporava vreme na ~0.2 i vraca na 1: ubrzanje vracamo samo kad je igra na 1
            if (Mathf.Approximately(Time.timeScale, 1f) && timeScale > 1f) Time.timeScale = timeScale;
            if (s.RaceTime >= next)
            {
                next += 1f;
                var runner = FindFirstObjectByType<RunnerController>();
                var obs = FindFirstObjectByType<Track.ObstacleSpawner>();
                var en = FindFirstObjectByType<Gameplay.EnergySystem>();
                sb.Append($"{s.RaceTime:0},{s.Distance:0},{s.Progress:0.000},{s.CurrentSpeed:0.0},{s.SpeedRamp:0.00},{(en != null ? en.Normalized : 0f):0.00},{(obs != null ? obs.HitCount : 0)},{Track.ObstacleSpawner.TotalMercyRemovals},{runner?.StateMachine?.Current?.GetType().Name}\n");
            }
            if (s.IsFinished)
            {
                saved = true;
                Time.timeScale = 1f;
                File.WriteAllText(path, sb.ToString());
            }
        }

        private void OnDestroy() => Time.timeScale = 1f;
    }
}
#endif
