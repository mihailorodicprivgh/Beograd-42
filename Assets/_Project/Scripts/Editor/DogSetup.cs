using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Beograd42.EditorTools
{
    /// <summary>
    /// Pas lutalica (Quaternius Shiba Inu, CC0): podesava uvoz (Generic rig, Gallop/Idle u petlji),
    /// pravi AC_Dog (Idle -> Gallop preko bool "Run") i prefab Obs_Dog u Art/Models/Props, koji katalog
    /// koristi umesto starog kockastog psa. Model je okrenut tako da pas trci u +X (kao sto StrayDog ocekuje).
    /// </summary>
    public static class DogSetup
    {
        private const string ModelPath = "Assets/_Project/Art/Animals/Dog_Shiba.fbx";
        private const string ControllerPath = "Assets/_Project/Art/Animals/AC_Dog.controller";
        private const string PrefabPath = "Assets/_Project/Art/Models/Props/Obs_Dog.prefab";

        [MenuItem("Beograd42/Napravi psa lutalicu")]
        public static string Build()
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            var clips = imp.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = c.name.Substring(c.name.LastIndexOf('|') + 1); // "AnimalArmature|Gallop" -> "Gallop"
                c.loopTime = c.name.Contains("Gallop") && !c.name.Contains("Jump") || c.name.StartsWith("Idle") || c.name == "Walk";
                c.lockRootHeightY = c.keepOriginalPositionY = true;
                c.lockRootRotation = c.keepOriginalOrientation = true;
                c.lockRootPositionXZ = c.keepOriginalPositionXZ = true;
            }
            imp.clipAnimations = clips;
            imp.SaveAndReimport();

            var anims = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview")).ToDictionary(c => c.name);
            AssetDatabase.DeleteAsset(ControllerPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Run", AnimatorControllerParameterType.Bool);
            var sm = ac.layers[0].stateMachine;
            var idle = sm.AddState("Idle");
            idle.motion = anims["Idle"];
            var run = sm.AddState("Gallop");
            run.motion = anims["Gallop"];
            run.speed = 1.3f; // brzi galop da prati brzinu pretrcavanja (7 m/s)
            sm.defaultState = idle;
            var t = idle.AddTransition(run);
            t.AddCondition(AnimatorConditionMode.If, 0, "Run");
            t.hasExitTime = false;
            t.duration = 0.1f;
            var back = run.AddTransition(idle);
            back.AddCondition(AnimatorConditionMode.IfNot, 0, "Run");
            back.hasExitTime = false;
            back.duration = 0.2f;

            // prefab: koren (Obstacle + StrayDog dodaje spawner) -> model okrenut u +X
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var root = new GameObject("Obs_Dog");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.transform.SetParent(root.transform, false);
            var head = inst.GetComponentsInChildren<Transform>().First(x => x.name == "Head");
            var dir = head.position - inst.transform.position;
            dir.y = 0f;
            inst.transform.localRotation = Quaternion.FromToRotation(dir.normalized, Vector3.right);
            if (!inst.TryGetComponent(out Animator anim)) anim = inst.AddComponent<Animator>(); // ?? ne radi sa Unity null
            anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullCompletely;
            foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = false;
            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            return $"clips={anims.Count} headDir={dir}";
        }
    }
}
