#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

namespace Beograd42.Core
{
    /// <summary>
    /// Samo za razvoj: snima ceo ekran igre (kamera + UI) kao niz JPG kadrova za demo snimak.
    /// Time.captureFramerate drzi tacan tempo (svaki frejm igre = jedan kadar), bez obzira koliko sporo Editor radi.
    /// Prezivljava promenu scene (DontDestroyOnLoad), pa snima i meni, trku i rezultate u jednom komadu.
    /// </summary>
    public class DevScreenRecorder : MonoBehaviour
    {
        public static DevScreenRecorder Instance { get; private set; }
        public string outDir;
        public int fps = 30;
        public int quality = 88;
        public int Frame { get; private set; }
        public bool Recording { get; private set; }

        public static DevScreenRecorder Begin(string dir, int fps = 30)
        {
            if (Instance == null)
            {
                var go = new GameObject("DevScreenRecorder");
                DontDestroyOnLoad(go);
                Instance = go.AddComponent<DevScreenRecorder>();
            }
            Instance.outDir = dir;
            Instance.fps = fps;
            Directory.CreateDirectory(dir);
            Instance.Recording = true;
            Time.captureFramerate = fps;
            Instance.StopAllCoroutines();
            Instance.StartCoroutine(Instance.Loop());
            return Instance;
        }

        public static void End()
        {
            if (Instance == null) return;
            Instance.Recording = false;
            Time.captureFramerate = 0;
        }

        private IEnumerator Loop()
        {
            var eof = new WaitForEndOfFrame();
            while (Recording)
            {
                yield return eof;
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(outDir, $"{Frame:000000}.jpg"), tex.EncodeToJPG(quality));
                Destroy(tex);
                Frame++;
            }
        }

        private void OnDestroy() { if (Instance == this) { Time.captureFramerate = 0; Instance = null; } }
    }
}
#endif
