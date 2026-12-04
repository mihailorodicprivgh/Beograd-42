using System.Collections.Generic;
using System.IO;
using Beograd42.Crowd;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Beograd42.EditorTools
{
    /// <summary>
    /// Publika i spori trkaci od pravih likova (CH_*):
    /// - Bake(): za svakog navijaca i klip iz UAL biblioteke "ispece" N mesh kadrova u CrowdBank (crta se instancirano)
    /// - BuildSlowRunner(): prefab Obs_SlowRunner (vise trkaca, jedan se prikaze) sa Jog animacijom
    /// </summary>
    public static class CrowdSetup
    {
        private const string Dir = "Assets/_Project/Art/Crowd";
        private const string BankPath = Dir + "/CrowdBank.asset";
        private const string Chars = "Assets/_Project/Art/Characters/";
        private static readonly string[] Fans = { "CH_FanDeda", "CH_FanBaka", "CH_FanTata", "CH_FanMama", "CH_FanKlinac", "CH_FanTinejdzer" };
        private static readonly string[] Clips =
            { "Idle_Rail_Call", "Idle_Rail_Loop", "Dance_Loop", "Idle_TalkingPhone_Loop", "Yes", "Idle_FoldArms_Loop", "Interact", "Idle_Loop" };
        private const int Frames = 8;

        [MenuItem("Beograd42/Ispeci publiku")]
        public static string Bake()
        {
            Directory.CreateDirectory(Dir);
            AssetDatabase.DeleteAsset(BankPath);
            var bank = ScriptableObject.CreateInstance<CrowdBank>();
            AssetDatabase.CreateAsset(bank, BankPath);
            int meshes = 0;
            foreach (var ch in Fans)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Chars + ch + ".fbx");
                if (prefab == null) continue;
                var actor = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                var skin = actor.GetComponentInChildren<SkinnedMeshRenderer>();
                var mat = InstancedMaterial(skin.sharedMaterial, ch);
                foreach (var clipName in Clips)
                {
                    var clip = CharacterPreview.Clip(clipName);
                    if (clip == null) continue;
                    var anim = new CrowdBank.Anim { character = ch, clip = clipName, material = mat, frames = new Mesh[Frames],
                                                    fps = Frames / Mathf.Max(0.3f, clip.length) };
                    for (int f = 0; f < Frames; f++)
                    {
                        clip.SampleAnimation(actor, clip.length * f / Frames);
                        actor.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                        var m = new Mesh { name = $"{ch}_{clipName}_{f}" };
                        skin.BakeMesh(m, false);
                        ToRootSpace(m, skin.transform.localToWorldMatrix);
                        AssetDatabase.AddObjectToAsset(m, bank);
                        anim.frames[f] = m;
                        meshes++;
                    }
                    bank.anims.Add(anim);
                }
                Object.DestroyImmediate(actor);
            }
            EditorUtility.SetDirty(bank);
            AssetDatabase.SaveAssets();
            return $"publika: {bank.anims.Count} animacija, {meshes} mesh kadrova";
        }

        /// <summary>Iz prostora kosti/skina u prostor korena lika (koren je na nuli bez rotacije).</summary>
        private static void ToRootSpace(Mesh m, Matrix4x4 toRoot)
        {
            var v = m.vertices;
            var n = m.normals;
            for (int i = 0; i < v.Length; i++) v[i] = toRoot.MultiplyPoint3x4(v[i]);
            for (int i = 0; i < n.Length; i++) n[i] = toRoot.MultiplyVector(n[i]).normalized;
            m.vertices = v;
            m.normals = n;
            m.RecalculateBounds();
            m.UploadMeshData(false);
        }

        /// <summary>Kopija materijala lika sa ukljucenim GPU instancing-om (materijal iz FBX-a se ne menja).</summary>
        private static Material InstancedMaterial(Material src, string ch)
        {
            string path = $"{Dir}/M_Crowd_{ch}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(src);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.CopyPropertiesFromMaterial(src);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Navijac za bacanje pet: CH_FanTata, stoji uz ogradu (Idle_Rail_Loop) i IK-om pruza ruku (FanReach).</summary>
        [MenuItem("Beograd42/Napravi navijaca za bacanje pet")]
        public static string BuildHighFiveFan()
        {
            Directory.CreateDirectory(Dir);
            string acPath = Dir + "/AC_FanReach.controller";
            AssetDatabase.DeleteAsset(acPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(acPath);
            var layers = ac.layers;
            layers[0].iKPass = true;
            ac.layers = layers;
            var st = ac.layers[0].stateMachine.AddState("Rail");
            st.motion = CharacterPreview.Clip("Idle_Rail_Loop");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Chars + "CH_FanTata.fbx");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (!inst.TryGetComponent(out Animator an)) an = inst.AddComponent<Animator>();
            an.runtimeAnimatorController = ac;
            an.applyRootMotion = false;
            inst.AddComponent<FanReach>();
            const string path = Dir + "/HighFiveFan.prefab";
            PrefabUtility.SaveAsPrefabAsset(inst, path);
            Object.DestroyImmediate(inst);
            return path;
        }

        /// <summary>Prefab sporog trkaca: koren + 5 likova (Jog usporen), SlowRunnerVisual bira jednog.</summary>
        [MenuItem("Beograd42/Napravi spore trkace")]
        public static string BuildSlowRunner()
        {
            Directory.CreateDirectory(Dir);
            string acPath = Dir + "/AC_SlowRunner.controller";
            AssetDatabase.DeleteAsset(acPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(acPath);
            var st = ac.layers[0].stateMachine.AddState("Jog");
            st.motion = CharacterPreview.Clip("Jog_Fwd_Loop");
            st.speed = 0.6f; // spori trkac (~2 m/s)
            st.cycleOffset = 0f;
            // sudar sa igracem: trzaj (Hit_Chest), pa nazad u trcanje
            ac.AddParameter("Bumped", AnimatorControllerParameterType.Trigger);
            var hit = ac.layers[0].stateMachine.AddState("Bumped");
            hit.motion = CharacterPreview.Clip("Hit_Chest");
            hit.speed = 1.1f;
            var into = st.AddTransition(hit);
            into.AddCondition(AnimatorConditionMode.If, 0, "Bumped");
            into.hasExitTime = false;
            into.duration = 0.08f;
            var back = hit.AddTransition(st);
            back.hasExitTime = true;
            back.exitTime = 0.85f;
            back.duration = 0.2f;

            var root = new GameObject("Obs_SlowRunner");
            root.AddComponent<SlowRunnerVisual>();
            foreach (var ch in new[] { "CH_Uncle", "CH_Runner2", "CH_Runner3", "CH_Runner4", "CH_Runner5" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Chars + ch + ".fbx");
                if (prefab == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                if (!inst.TryGetComponent(out Animator an)) an = inst.AddComponent<Animator>();
                an.runtimeAnimatorController = ac;
                an.applyRootMotion = false;
                an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
            const string prefabPath = "Assets/_Project/Art/Models/Props/Obs_SlowRunner.prefab";
            AssetDatabase.DeleteAsset("Assets/_Project/Art/Models/Props/Obs_SlowRunner.fbx"); // stari kockasti
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return "spori trkaci: " + prefabPath;
        }
    }
}
