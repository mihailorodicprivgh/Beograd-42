using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Beograd42.EditorTools
{
    /// <summary>
    /// Pregled likova sa animacijom iz biblioteke (bez Play moda): PlayableGraph rucno uzorkuje klip,
    /// kamera snima kadrove u niskoj rezoluciji (retro izgled). Koristi se za proveru likova i animacija.
    /// </summary>
    public static class CharacterPreview
    {
        private const string Chars = "Assets/_Project/Art/Characters/";
        private const string AnimsDir = "Assets/_Project/Art/Animations";

        public static AnimationClip Clip(string name)
        {
            // sve biblioteke u Art/Animations (UAL, UAL2); ime klipa je "Rig|<ime>" ili samo "<ime>"
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { AnimsDir }))
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                    if (o is AnimationClip c && !c.name.StartsWith("__preview__") &&
                        (c.name == name || c.name.EndsWith("|" + name))) return c;
            return null;
        }

        /// <summary>Svi klipovi iz biblioteka u Art/Animations (bez T-poze i pomocnih __preview__).</summary>
        public static string[] AllClipNames()
        {
            var names = new System.Collections.Generic.List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { AnimsDir }))
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(guid)))
                    if (o is AnimationClip c && !c.name.StartsWith("__") && !c.name.EndsWith("A_TPose")) names.Add(c.name);
            names.Sort();
            return names.ToArray();
        }

        /// <summary>Za svaki klip snimi kadrove (15 fps) jednog lika: outDir/&lt;klip&gt;/f_XX.png.</summary>
        public static string RenderAll(string character, string outDir, Vector3 camPos, Vector3 camTarget)
        {
            int n = 0;
            foreach (var name in AllClipNames())
            {
                var clip = Clip(name);
                int frames = Mathf.Clamp(Mathf.CeilToInt(clip.length * 15f), 6, 60);
                string safe = name.Substring(name.IndexOf('|') + 1);
                Render(name, new[] { character }, camPos, camTarget, frames, Path.Combine(outDir, safe), "f", 320, 240);
                n++;
            }
            return n + " klipova";
        }

        /// <summary>Snimi 'frames' kadrova klipa za sve likove; kamera na (camPos) gleda ka (camTarget).</summary>
        public static string Render(string clipName, string[] characters, Vector3 camPos, Vector3 camTarget,
            int frames, string outDir, string prefix, int w = 480, int h = 270)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var clip = Clip(clipName);
            if (clip == null) return "nema klipa " + clipName;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Hard;
            sun.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 3f;
            var gm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            gm.SetColor("_BaseColor", new Color(0.22f, 0.22f, 0.24f));
            ground.GetComponent<Renderer>().sharedMaterial = gm;

            // SampleAnimation (a ne PlayableGraph): u edit modu pouzdano pomera i kosti i skin
            // Skin se u edit modu racuna jednom po frejmu editora, pa se svaki kadar "pece" (BakeMesh)
            // u staticni proxy mesh, inace bi svi kadrovi imali istu pozu.
            var actors = new GameObject[characters.Length];
            var homes = new Vector3[characters.Length];
            var skins = new SkinnedMeshRenderer[characters.Length];
            var baked = new Mesh[characters.Length];
            for (int i = 0; i < characters.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Chars + characters[i] + ".fbx");
                actors[i] = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                homes[i] = new Vector3((i - (characters.Length - 1) * 0.5f) * 1.3f, 0, 0);
                skins[i] = actors[i].GetComponentInChildren<SkinnedMeshRenderer>();
                baked[i] = new Mesh();
                var proxy = new GameObject(characters[i] + "_Baked");
                proxy.AddComponent<MeshFilter>().sharedMesh = baked[i];
                proxy.AddComponent<MeshRenderer>().sharedMaterials = skins[i].sharedMaterials;
                proxy.transform.SetParent(skins[i].transform, false);
                skins[i].enabled = false;
            }

            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.72f, 0.85f);
            cam.fieldOfView = 45f;
            cam.transform.position = camPos;
            cam.transform.LookAt(camTarget);
            var rt = new RenderTexture(w, h, 24) { filterMode = FilterMode.Point };
            cam.targetTexture = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            Directory.CreateDirectory(outDir);

            for (int f = 0; f < frames; f++)
            {
                double t = clip.length * f / frames;
                for (int i = 0; i < characters.Length; i++)
                {
                    clip.SampleAnimation(actors[i], (float)t);
                    actors[i].transform.SetPositionAndRotation(homes[i], Quaternion.identity);
                    skins[i].BakeMesh(baked[i], true);
                }
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, $"{prefix}_{f:00}.png"), tex.EncodeToPNG());
            }
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            return $"{clip.name}: {frames} kadrova, duzina {clip.length:0.00}s";
        }
    }
}
