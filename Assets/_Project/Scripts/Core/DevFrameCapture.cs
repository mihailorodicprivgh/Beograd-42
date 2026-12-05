#if UNITY_EDITOR
using System.Collections;
using System.IO;
using Beograd42.Runner;
using Beograd42.Runner.States;
using UnityEngine;

namespace Beograd42.Core
{
    /// <summary>
    /// Samo za razvoj (Editor): u Play modu snima kadrove iz kamere igre i bocne kamere po vremenu igre,
    /// i usput okida radnje trkaca (pijenje, bacanje, skok, pad) da bi se animacije videle u pravoj trci.
    /// </summary>
    public class DevFrameCapture : MonoBehaviour
    {
        public string outDir;
        public float duration = 11f;
        public float fps = 12f;
        public bool scriptedActions = true;
        [Tooltip("Auto-igrac: sam resava skill check-ove (E u zoni, A/D za zid, Space za finis) preko Input System-a")]
        public bool autoPlay;
        [Tooltip("Auto-igrac namerno promasuje skalu (test ishoda Promasaj)")]
        public bool autoMiss;
        [Tooltip("Rezolucija snimka (vise = ostriji GIF/MP4)")]
        public int width = 1280, height = 720;
        [Tooltip("Hvataj po stvarnom vremenu: usporenje (slow-mo) se na snimku i vidi kao usporeno")]
        public bool realtime = true;
        public bool Done { get; private set; }
        [Tooltip("Obilazak: dodatni kadrovi sa kamerom okrenutom za ove uglove (npr. -70, 70 za pogled sa mosta)")]
        public float[] tourYaws;

        private bool keyDown;
        private int mashToggle;
        private float lastPointer;

        private void Update()
        {
            if (autoPlay) AutoPlay(); // svaki frejm, da pogodi zonu na skali
        }

        /// <summary>Auto-igrac: simulira pritiske preko GameInput (radi i kad Editor nije u fokusu), najvise jedan na 2 frejma.</summary>
        private void AutoPlay()
        {
            if (keyDown) { keyDown = false; return; }
            var dir = FindFirstObjectByType<Gameplay.SkillCheckDirector>();
            var a = dir != null ? dir.Active : null;
            // pred zonu (voda desno, navijaci levo) predji u pravu traku
            if (a == null && dir != null && dir.ZoneAhead != null && dir.ZoneAheadDistance < 70f)
            {
                var runner = FindFirstObjectByType<RunnerController>();
                if (runner.Lane != dir.ZoneAhead.lane)
                {
                    GameInput.Simulate(runner.Lane < dir.ZoneAhead.lane ? UnityEngine.InputSystem.Key.D : UnityEngine.InputSystem.Key.A);
                    keyDown = true;
                    return;
                }
            }
            if ((a == null || a is Gameplay.FinishStormCheck) && Dodge()) return;
            if (a == null || !a.IsActive) { GameInput.SimulateHold(UnityEngine.InputSystem.Key.E, false); return; }
            if (a is Gameplay.WaterCheck w)
            {
                // flasa: drzi E do ~93% (autoMiss: drzi dok se ne prelije)
                GameInput.SimulateHold(UnityEngine.InputSystem.Key.E, autoMiss || w.Fill < 0.93f);
                return;
            }
            UnityEngine.InputSystem.Key key;
            if (a is Gameplay.TimingSkillCheck t)
            {
                // pritisak se racuna u sledecem frejmu -> predvidi gde ce pokazivac tada biti
                float pred = t.Pointer + (t.Pointer - lastPointer);
                lastPointer = t.Pointer;
                float d = Mathf.Abs(pred - t.ZoneCenter);
                bool fire = autoMiss ? d > t.GoodWidth * 2f && t.Pointer > 0.1f : d < t.GoodWidth * 0.3f;
                if (!fire) return;
                key = UnityEngine.InputSystem.Key.E;
            }
            else if (a is Gameplay.FinishStormCheck s)
            {
                // brojcanik: pritisni kad ce kazaljka (sledeci frejm) biti malo posle pocetka zone
                float pred = s.Pointer + (s.Pointer - lastPointer);
                lastPointer = s.Pointer;
                float d = pred - s.ZoneStart;
                bool fire = autoMiss ? d > s.GoodWidth * 1.5f : d > s.PerfectWidth * 0.3f && d < s.GoodWidth * 0.6f;
                if (!fire) return;
                key = UnityEngine.InputSystem.Key.Space;
            }
            else if (a is Gameplay.WallCheck)
                key = (mashToggle++ & 1) == 0 ? UnityEngine.InputSystem.Key.A : UnityEngine.InputSystem.Key.D;
            else key = UnityEngine.InputSystem.Key.Space;
            GameInput.Simulate(key);
            keyDown = true;
        }

        /// <summary>Auto-igrac izbegava prepreku ispred sebe: prelazi u slobodnu susednu traku, inace skace.</summary>
        private bool Dodge()
        {
            var runner = FindFirstObjectByType<RunnerController>();
            var obs = FindFirstObjectByType<Track.ObstacleSpawner>();
            if (runner == null || obs == null || runner.SteerLocked) return false;
            float rz = runner.transform.position.z;
            bool Blocked(int lane, float from, float to)
            {
                foreach (var o in obs.Active)
                {
                    if (o == null || !o.isActiveAndEnabled) continue;
                    float dz = o.transform.position.z - rz;
                    if (dz < from || dz > to) continue;
                    if (o.kind == Track.ObstacleKind.Dog) return true;
                    if (Mathf.RoundToInt(o.transform.position.x / 2.5f) == lane) return true;
                }
                return false;
            }
            if (!Blocked(runner.Lane, 0.5f, 11f)) return false;
            foreach (int step in new[] { -1, 1 })
            {
                int l = runner.Lane + step;
                if (l < -1 || l > 1 || Blocked(l, -1f, 12f)) continue;
                GameInput.Simulate(step < 0 ? UnityEngine.InputSystem.Key.A : UnityEngine.InputSystem.Key.D);
                keyDown = true;
                return true;
            }
            if (Blocked(runner.Lane, 0.5f, 3.5f)) { GameInput.Simulate(UnityEngine.InputSystem.Key.W); keyDown = true; return true; }
            return false;
        }

        private IEnumerator Start()
        {
            if (duration <= 0f) yield break; // obilazak (StartTour) umesto snimanja trke
            Directory.CreateDirectory(outDir);
            var runner = FindFirstObjectByType<RunnerController>();
            var main = Camera.main;
            var side = new GameObject("DevSideCam").AddComponent<Camera>();
            side.enabled = false;
            side.fieldOfView = 40f;
            var rt = new RenderTexture(width, height, 24) { antiAliasing = 4 };
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var ra = runner.GetComponentInChildren<RunnerAnimator>();
            int frame = 0;
            // captureFramerate: svaki frejm igre traje tacno 1/fps (bez obzira koliko sporo Editor radi) -> svaki frejm = kadar
            if (realtime) Time.captureFramerate = Mathf.RoundToInt(fps);
            int framesLeft = Mathf.RoundToInt(duration * fps);
            float Now() => realtime ? (duration * fps - framesLeft) / fps : Time.time;
            float t0 = realtime ? 0f : Now();
            bool drank = false, threw = false, jumped = false, tripped = false, fell = false;
            while (Now() - t0 < duration)
            {
                float t = Now() - t0;
                if (scriptedActions && ra != null)
                {
                    if (!drank && t > 1f) { ra.PlayDrink(); drank = true; }
                    if (!threw && t > 3f) { ra.PlayThrow(); threw = true; }
                    if (!jumped && t > 5f) { jumped = true; SimulateJump(runner); }
                    if (!tripped && t > 6.3f) { tripped = true; runner.StateMachine.ChangeState(new StumbleState(runner, runner.config.tripMultiplier, runner.config.tripDuration, false, StumbleKind.Trip)); }
                    if (!fell && t > 8.3f) { fell = true; runner.StateMachine.ChangeState(new StumbleState(runner, 0f, runner.config.knockdownDuration, false)); }
                }
                var p = runner.transform.position;
                side.transform.position = p + new Vector3(3.4f, 1.2f, 0f);   // cisto sa strane (bez ugla koji lazno izgleda kao koso trcanje)
                side.transform.LookAt(p + Vector3.up * 0.9f);
                Save(main, rt, tex, $"game_{frame:000}.png");
                Save(side, rt, tex, $"side_{frame:000}.png");
                frame++;
                if (realtime) { framesLeft--; yield return null; }
                else yield return new WaitForSeconds(1f / fps);
            }
            if (realtime) Time.captureFramerate = 0;
            Destroy(side.gameObject);
            Done = true;
        }

        /// <summary>
        /// Obilazak grada: trkac se "teleportuje" na zadate udele staze (refleksija na RaceSession.Distance),
        /// i posle kratkog cekanja snima se kadar kamere igre: tour_&lt;procenat&gt;.png.
        /// </summary>
        public static IEnumerator Tour(MonoBehaviour host, string outDir, float[] progress, System.Action done)
        {
            Directory.CreateDirectory(outDir);
            var session = RaceSession.Current;
            var track = FindFirstObjectByType<Track.TrackSpawner>();
            var prop = typeof(RaceSession).GetProperty("Distance");
            var rt = new RenderTexture(640, 360, 24);
            var tex = new Texture2D(640, 360, TextureFormat.RGB24, false);
            var cap = host as DevFrameCapture;
            foreach (var p in progress)
            {
                prop.SetValue(session, p * track.Route.lengthMeters);
                track.ResetTo(p * track.Route.lengthMeters);
                yield return new WaitForSecondsRealtime(1.2f);
                cap.Save(Camera.main, rt, tex, $"tour_{Mathf.RoundToInt(p * 1000):0000}.png");
                // dodatni pogledi levo/desno (npr. sa mosta) - privremena kamera iznad trkaca
                if (cap.tourYaws != null && cap.tourYaws.Length > 0)
                {
                    var go = new GameObject("TourSideCam");
                    var c = go.AddComponent<Camera>();
                    c.CopyFrom(Camera.main);
                    go.transform.position = Camera.main.transform.position + Vector3.up * 1.5f;
                    foreach (var y in cap.tourYaws)
                    {
                        go.transform.rotation = Quaternion.Euler(4f, y, 0f);
                        cap.Save(c, rt, tex, $"tour_{Mathf.RoundToInt(p * 1000):0000}_y{Mathf.RoundToInt(y) + 180:000}.png");
                    }
                    Destroy(go);
                }
            }
            done?.Invoke();
        }

        /// <summary>Pokreni obilazak (poziva se iz Editora preko script_eval).</summary>
        public void StartTour(float[] progress)
        {
            scriptedActions = false;
            duration = 0f;
            StartCoroutine(Tour(this, outDir, progress, () => Done = true));
        }

        /// <summary>Skok kao da je pritisnut taster (privatni brojac skoka, preko refleksije - samo za test).</summary>
        private static void SimulateJump(RunnerController runner)
        {
            var f = typeof(RunnerController).GetField("jumpTime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            f?.SetValue(runner, 0f);
        }

        private void Save(Camera cam, RenderTexture rt, Texture2D tex, string name)
        {
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(outDir, name), tex.EncodeToPNG());
        }
    }
}
#endif
