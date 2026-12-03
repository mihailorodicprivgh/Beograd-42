using System.IO;
using Beograd42.Track;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Beograd42.EditorTools
{
    /// <summary>
    /// Editor alat: slozi celu trasu iz route_*.json u scenu TrackPreview (staza, znamenitosti, OSM pozadina)
    /// i snimi kadrove iz ugla trkaca. Sluzi za proveru izvoza iz Blendera, ne koristi se u igri.
    /// </summary>
    public static class TrackPreviewBuilder
    {
        private const string Models = "Assets/_Project/Art/Models/";
        private const string ScenePath = "Assets/_Project/Scenes/TrackPreview.unity";

        [MenuItem("Beograd42/Pregled staze/Maraton (42k)")] private static void Build42() => Build("42k");
        [MenuItem("Beograd42/Pregled staze/Polumaraton (21k)")] private static void Build21() => Build("21k");
        [MenuItem("Beograd42/Pregled staze/5 km")] private static void Build5() => Build("5k");

        public static string Build(string race)
        {
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>($"Assets/_Project/Data/Routes/route_{race}.json");
            var route = RouteData.FromJson(json);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            var root = new GameObject($"Route_{race}").transform;
            var segRoot = new GameObject("Segments").transform; segRoot.SetParent(root);
            var lmRoot = new GameObject("Landmarks").transform; lmRoot.SetParent(root);
            var bgRoot = new GameObject("Background").transform; bgRoot.SetParent(root);

            foreach (var s in route.segments)
                Place($"Segments/{s.segment}", new Vector3(0, s.z, s.y), 0, segRoot);
            foreach (var l in route.landmarks)
                Place($"Landmarks/{l.name}", new Vector3(l.x, 0, l.y), l.YawDegrees, lmRoot);
            foreach (var b in route.background)
                Place($"Background/{b.module}", new Vector3(0, 0, b.y), 0, bgRoot);
            for (float z = 0; z < route.lengthMeters; z += route.moduleLength)
                if (!OverlapsBridge(route, z, z + route.moduleLength)) // ispod mosta je reka, ne tlo
                    Place("Background/BG_Ground", new Vector3(0, 0, z), 0, bgRoot);

            // svetlo i nebo za pregled
            var sun = Object.FindFirstObjectByType<Light>();
            sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            sun.intensity = 1.3f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.72f, 0.80f, 0.90f);
            RenderSettings.fogStartDistance = 150f;
            RenderSettings.fogEndDistance = 900f;
            var cam = Camera.main;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.farClipPlane = 1200f;
            cam.fieldOfView = 60f;
            cam.transform.SetPositionAndRotation(new Vector3(0, 3.5f, -6f), Quaternion.Euler(8f, 0, 0));

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            return $"{race}: {route.segments.Length} segmenata, {route.landmarks.Length} znamenitosti, " +
                   $"{route.background.Length} OSM modula, {route.lengthMeters} m";
        }

        private static bool OverlapsBridge(RouteData route, float z0, float z1)
        {
            foreach (var s in route.segments)
                if (s.segment == "Seg_Bridge" && s.y < z1 && s.y + route.segmentLength > z0) return true;
            return false;
        }

        private static void Place(string model, Vector3 pos, float yaw, Transform parent)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx");
            if (prefab == null) { Debug.LogWarning($"Nema modela {model}"); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        }

        /// <summary>Snimi kadar iz kamere na poziciji z (metri od starta) u PNG.</summary>
        public static void Shot(float z, float yaw, float pitch, string file, float x = 0f, float height = 3.5f)
        {
            var cam = Camera.main;
            cam.transform.SetPositionAndRotation(new Vector3(x, height, z), Quaternion.Euler(pitch, yaw, 0));
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
