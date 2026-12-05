#if UNITY_EDITOR
using System.Collections;
using System.IO;
using Beograd42.Runner;
using UnityEngine;

namespace Beograd42.Core
{
    /// <summary>
    /// Samo za razvoj: snima promotivni snimak grada. Kamera igre prolazi stazu zadatom brzinom
    /// (bez sudara i bez skil-cekova), a u svakoj zadatoj tacki snima nekoliko sekundi kadrova.
    /// Kadrovi idu u leg_XX/, pa se posle spajaju u MP4.
    /// </summary>
    public class DevVideoTour : MonoBehaviour
    {
        public string outDir;
        public int width = 1280, height = 720;
        public int fps = 24;
        [Tooltip("Brzina napredovanja u snimku (m/s); igra trci 10-13 m/s")]
        public float speed = 18f;
        [Tooltip("Koliko sekundi snimka po tacki")]
        public float secondsPerStop = 3f;
        [Tooltip("Tacke obilaska kao udeo staze (0..1)")]
        public float[] stops;
        [Tooltip("Opciono: za svaku tacku ugao gledanja u stranu (npr. -55 za pogled levo sa mosta); 0 = napred")]
        public float[] yaws;
        public bool Done { get; private set; }

        /// <summary>Pokreni snimanje (poziva se iz Editora preko script_eval).</summary>
        public void StartVideo() => StartCoroutine(Run());

        private IEnumerator Run()
        {
            var session = RaceSession.Current;
            var track = FindFirstObjectByType<Track.TrackSpawner>();
            if (session == null || track == null)
            {
                Debug.LogError("DevVideoTour: nema trke ili staze");
                yield break;
            }

            Directory.CreateDirectory(outDir);
            var prop = typeof(RaceSession).GetProperty("Distance");
            var rt = new RenderTexture(width, height, 24) { antiAliasing = 4 };
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var cam = Camera.main;
            float length = track.Route.lengthMeters;
            int perStop = Mathf.RoundToInt(secondsPerStop * fps);
            float step = speed / fps;
            var energy = FindFirstObjectByType<Gameplay.EnergySystem>();

            // u snimku nema sudara ni skil-cekova: cist prolaz kroz grad
            RunnerController.Cinematic = true;
            var dir = FindFirstObjectByType<Gameplay.SkillCheckDirector>();
            if (dir != null) dir.enabled = false;
            // bez "X. kilometar!" banera pri svakom preskoku (smeta preko kadra)
            var kmEvent = typeof(RaceSession).GetField("OnKmPassed", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            kmEvent?.SetValue(session, null);

            Time.captureFramerate = fps;
            for (int leg = 0; leg < stops.Length; leg++)
            {
                float d = Mathf.Clamp01(stops[leg]) * length;
                if (energy != null) energy.Restore(9999f);   // bez poruke "nemas snage" u snimku
                track.ResetTo(d);   // staza i publika oko nove tacke (posle skoka napred)
                // drzi tacku dok se segmenti, publika i kamera ne postave posle skoka
                for (int i = 0; i < 40; i++)
                {
                    prop.SetValue(session, d);
                    yield return null;
                }

                string legDir = Path.Combine(outDir, $"leg_{leg:00}");
                Directory.CreateDirectory(legDir);
                for (int f = 0; f < perStop; f++)
                {
                    prop.SetValue(session, d);
                    yield return null;                       // Update i LateUpdate pomere trkaca i kameru
                    // pogled u stranu (npr. Kalemegdan sa mosta): samo za ovaj kadar, CameraFollow vrati napred
                    if (yaws != null && leg < yaws.Length && yaws[leg] != 0f)
                        cam.transform.rotation = Quaternion.Euler(3f, yaws[leg], 0f);
                    Save(cam, rt, tex, Path.Combine(legDir, $"{f:0000}.png"));
                    d += step;
                }
            }

            Time.captureFramerate = 0;
            RunnerController.Cinematic = false;
            Done = true;
        }

        private static void Save(Camera cam, RenderTexture rt, Texture2D tex, string path)
        {
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
        }
    }
}
#endif
