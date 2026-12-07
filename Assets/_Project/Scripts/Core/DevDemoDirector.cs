#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Beograd42.Core
{
    /// <summary>
    /// Samo za razvoj: sam "odigra" demo za predaju i snima ga (DevScreenRecorder): meni, uputstvo, lista najboljih,
    /// izbor tezine, cela Easy trka (auto-igrac, pauza), upis rezultata u bazu, pa najzanimljiviji delovi Hard trke.
    /// Cekanja su u kadrovima (fps), pa tempo snimka ne zavisi od brzine Editora. markers.txt = pocetak svakog dela.
    /// </summary>
    public class DevDemoDirector : MonoBehaviour
    {
        public string outDir;
        public int fps = 30;
        public string playerName = "Mihailo";
        public bool Done { get; private set; }
        public string Step { get; private set; } = "start";

        private readonly List<string> markers = new();
        private DevScreenRecorder rec;

        public static DevDemoDirector Run(string dir)
        {
            var go = new GameObject("DevDemoDirector");
            DontDestroyOnLoad(go);
            var d = go.AddComponent<DevDemoDirector>();
            d.outDir = dir;
            d.StartCoroutine(d.Script());
            return d;
        }

        private IEnumerator Wait(float seconds)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(seconds * fps));
            for (int i = 0; i < n; i++) yield return null;
        }

        private void Mark(string label)
        {
            Step = label;
            markers.Add($"{rec.Frame / (float)fps:0.00}\t{label}");
            File.WriteAllLines(Path.Combine(outDir, "markers.txt"), markers);
        }

        private static bool Click(string label)
        {
            foreach (var b in FindObjectsByType<Button>(FindObjectsSortMode.None))
            {
                var t = b.GetComponentInChildren<Text>();
                if (t != null && Norm(t.text).Contains(Norm(label)) && b.isActiveAndEnabled)
                {
                    b.Select();
                    b.onClick.Invoke();
                    return true;
                }
            }
            Debug.LogWarning("DevDemoDirector: nema dugmeta " + label);
            return false;
        }

        /// <summary>Velika slova bez kvacica (TRČI == TRCI), da natpisi na dugmadima ne zavise od dijakritika.</summary>
        private static string Norm(string s)
        {
            var d = s.ToUpperInvariant().Replace("Đ", "DJ").Normalize(System.Text.NormalizationForm.FormD);
            var sb = new System.Text.StringBuilder();
            foreach (var c in d)
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) sb.Append(c);
            return sb.ToString();
        }

        private IEnumerator WaitScene(string name, float timeout = 60f)
        {
            int n = Mathf.RoundToInt(timeout * fps);
            for (int i = 0; i < n && SceneManager.GetActiveScene().name != name; i++) yield return null;
            yield return Wait(0.3f);
        }

        private IEnumerator Script()
        {
            Directory.CreateDirectory(outDir);
            yield return WaitScene(Scenes.MainMenu);
            rec = DevScreenRecorder.Begin(Path.Combine(outDir, "frames"), fps);

            Mark("Glavni meni");
            yield return Wait(5f);
            Click("Kako se igra");
            Mark("Kako se igra");
            yield return Wait(10f);
            Click("Nazad");
            yield return Wait(1.5f);
            Click("Lista najboljih");
            Mark("Lista najboljih (Supabase)");
            yield return Wait(6f);
            Click("Nazad");
            yield return Wait(1.5f);
            Click("TRČI");
            yield return WaitScene(Scenes.RaceSelect);
            Mark("Izbor trke i tezine");
            yield return Wait(2f);
            yield return PickCard(1);
            yield return Wait(2f);
            yield return PickCard(2);
            yield return Wait(2f);
            yield return PickCard(0);
            yield return Wait(2f);
            Click("KRENI");

            // ---- Easy: cela trka (5 km) ----
            yield return WaitScene(Scenes.Race);
            Mark("Easy trka - start");
            var auto = StartAutoPlay();
            yield return Wait(22f);
            Mark("Pauza (Esc)");
            SetPaused(true);
            yield return Wait(4f);
            SetPaused(false);
            Mark("Easy trka - nastavak");
            yield return WaitScene(Scenes.Results, 400f);
            Mark("Rezultati");
            yield return Wait(4f);
            SetName(playerName);
            yield return Wait(1.5f);
            Click("POSALJI");
            Mark("Upis rezultata u bazu");
            yield return Wait(6f);
            Click("Lista najboljih");
            Mark("Lista najboljih posle upisa");
            yield return Wait(6f);

            // ---- Hard: najzanimljiviji delovi maratona ----
            Click("TRCI");
            yield return WaitScene(Scenes.RaceSelect);
            yield return Wait(1f);
            yield return PickCard(2);
            yield return Wait(1.5f);
            Click("KRENI");
            yield return WaitScene(Scenes.Race);
            auto = StartAutoPlay();
            Mark("Hard (maraton) - start, Bulevar kralja Aleksandra");
            yield return Wait(18f);
            foreach (var (meters, label, seconds) in new (float, string, float)[]
            {
                (300f, "Slavija i navijaci", 14f),
                (615f, "Brankov most i Kalemegdan", 14f),
                (930f, "Novi Beograd - Usce, punkt sa vodom", 14f),
                (1900f, "Most na Adi", 14f),
                (3450f, "Zemun - Gardos", 12f),
                (4100f, "Zid", 18f),
                (5050f, "Kneza Milosa", 10f),
                (5470f, "Finis oluja i cilj na Terazijama", 0f),
            })
            {
                Teleport(meters);
                Mark(label);
                if (seconds > 0f) yield return Wait(seconds);
            }
            yield return WaitScene(Scenes.Results, 200f);
            Mark("Rezultati maratona");
            yield return Wait(6f);
            Mark("kraj");
            DevScreenRecorder.End();
            Done = true;
        }

        private IEnumerator PickCard(int index)
        {
            var screen = FindFirstObjectByType<UI.RaceSelectScreen>();
            var m = typeof(UI.RaceSelectScreen).GetMethod("Select", BindingFlags.NonPublic | BindingFlags.Instance);
            m?.Invoke(screen, new object[] { index });
            yield return null;
        }

        private static GameObject StartAutoPlay()
        {
            var go = new GameObject("DemoAutoPlay");
            var cap = go.AddComponent<DevFrameCapture>();
            cap.duration = 0f;
            cap.autoPlay = true;
            cap.scriptedActions = false;
            return go;
        }

        private static void SetPaused(bool paused)
        {
            var flow = FindFirstObjectByType<UI.RaceFlow>();
            typeof(UI.RaceFlow).GetMethod("SetPaused", BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public)
                ?.Invoke(flow, new object[] { paused });
        }

        private static void SetName(string name)
        {
            var screen = FindFirstObjectByType<UI.ResultsScreen>();
            var f = typeof(UI.ResultsScreen).GetField("nameField", BindingFlags.NonPublic | BindingFlags.Instance);
            if (f?.GetValue(screen) is InputField field) field.text = name;
        }

        /// <summary>Skok na distancu: zone iza se oznace kao zavrsene (bez poruke "promasio si"), puna energija.</summary>
        private static void Teleport(float meters)
        {
            var s = RaceSession.Current;
            var dir = FindFirstObjectByType<Gameplay.SkillCheckDirector>();
            if (dir != null)
            {
                var zf = typeof(Gameplay.SkillCheckDirector).GetField("zones", BindingFlags.NonPublic | BindingFlags.Instance);
                if (zf?.GetValue(dir) is List<Gameplay.SkillCheckDirector.Zone> zones)
                    foreach (var z in zones) if (z.start < meters + 5f) z.done = true;
            }
            typeof(RaceSession).GetProperty("Distance").SetValue(s, meters);
            Track.TrackSpawner.Instance.ResetTo(meters);
            FindFirstObjectByType<Gameplay.EnergySystem>()?.Restore(9999f);
        }
    }
}
#endif
