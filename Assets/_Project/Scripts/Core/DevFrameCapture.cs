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
        public bool Done { get; private set; }

        private IEnumerator Start()
        {
            if (duration <= 0f) yield break; // obilazak (StartTour) umesto snimanja trke
            Directory.CreateDirectory(outDir);
            var runner = FindFirstObjectByType<RunnerController>();
            var main = Camera.main;
            var side = new GameObject("DevSideCam").AddComponent<Camera>();
            side.enabled = false;
            side.fieldOfView = 40f;
            var rt = new RenderTexture(480, 270, 24);
            var tex = new Texture2D(480, 270, TextureFormat.RGB24, false);
            var ra = runner.GetComponentInChildren<RunnerAnimator>();
            int frame = 0;
            float t0 = Time.time;
            bool drank = false, threw = false, jumped = false, tripped = false, fell = false;
            while (Time.time - t0 < duration)
            {
                float t = Time.time - t0;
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
                yield return new WaitForSeconds(1f / fps);
            }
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
                yield return new WaitForSecondsRealtime(1.2f);
                cap.Save(Camera.main, rt, tex, $"tour_{Mathf.RoundToInt(p * 1000):0000}.png");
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
