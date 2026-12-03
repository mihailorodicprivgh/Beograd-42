using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Beograd42.EditorTools
{
    /// <summary>
    /// Pravi Animator Controller trkaca iz biblioteka animacija (Quaternius UAL/UAL2, CC0):
    ///  - Base sloj: trcanje (Jog/Sprint blend), umor (Walk), vazduh (Jump_Loop), pad (Hit_Knockback -> LayToIdle), cilj (Dance).
    ///  - UpperBody sloj (maska gornjeg dela tela, IK): pijenje vode, bacanje flase, trzaj pri sudaru - noge nastavljaju da trce.
    /// </summary>
    public static class RunnerAnimatorBuilder
    {
        public const string ControllerPath = "Assets/_Project/Art/Animations/AC_Runner.controller";
        public const string MaskPath = "Assets/_Project/Art/Animations/AM_UpperBody.mask";

        private static AnimationClip C(string name)
        {
            var c = CharacterPreview.Clip(name);
            if (c == null) Debug.LogError("Nema klipa " + name);
            return c;
        }

        [MenuItem("Beograd42/Napravi Animator trkaca")]
        public static string Build()
        {
            // maska: samo gornji deo tela (kicma, ruke, glava); noge i koren ostaju iz Base sloja
            var mask = new AvatarMask();
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var p = (AvatarMaskBodyPart)i;
                mask.SetHumanoidBodyPartActive(p, p == AvatarMaskBodyPart.Body || p == AvatarMaskBodyPart.Head ||
                    p == AvatarMaskBodyPart.LeftArm || p == AvatarMaskBodyPart.RightArm ||
                    p == AvatarMaskBodyPart.LeftFingers || p == AvatarMaskBodyPart.RightFingers);
            }
            AssetDatabase.DeleteAsset(MaskPath);
            AssetDatabase.CreateAsset(mask, MaskPath);

            AssetDatabase.DeleteAsset(ControllerPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Sprint", AnimatorControllerParameterType.Float);
            ac.AddParameter("RunRate", AnimatorControllerParameterType.Float);
            ac.AddParameter("Airborne", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Tired", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Finished", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Down", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Flinch", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Trip", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Drink", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            var ps = ac.parameters;
            foreach (var p in ps) if (p.name == "RunRate") p.defaultFloat = 1f;
            ac.parameters = ps;

            // ---------- Base ----------
            var sm = ac.layers[0].stateMachine;
            var tree = new BlendTree { name = "Run", blendParameter = "Sprint", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, ac);
            tree.AddChild(C("Jog_Fwd_Loop"), 0f);
            tree.AddChild(C("Sprint_Loop"), 1f);
            var run = sm.AddState("Run");
            run.motion = tree;
            run.speedParameterActive = true;
            run.speedParameter = "RunRate";
            sm.defaultState = run;

            var tired = sm.AddState("Tired");
            tired.motion = C("Walk_Loop");
            var air = sm.AddState("Air");
            air.motion = C("Jump_Loop");
            var fall = sm.AddState("Knockback");
            fall.motion = C("Hit_Knockback");
            var getUp = sm.AddState("GetUp");
            getUp.motion = C("LayToIdle");
            getUp.speed = 1.5f;
            var finish = sm.AddState("Finish");
            finish.motion = C("Dance_Loop");

            AnimatorStateTransition T(AnimatorState from, AnimatorState to, float dur)
            {
                var t = from.AddTransition(to);
                t.hasExitTime = false;
                t.duration = dur;
                return t;
            }

            T(run, air, 0.08f).AddCondition(AnimatorConditionMode.If, 0, "Airborne");
            T(air, run, 0.12f).AddCondition(AnimatorConditionMode.IfNot, 0, "Airborne");
            T(run, tired, 0.35f).AddCondition(AnimatorConditionMode.If, 0, "Tired");
            T(tired, run, 0.35f).AddCondition(AnimatorConditionMode.IfNot, 0, "Tired");

            var any = sm.AddAnyStateTransition(fall);
            any.hasExitTime = false;
            any.duration = 0.05f;
            any.canTransitionToSelf = false;
            any.AddCondition(AnimatorConditionMode.If, 0, "Down");
            var f2g = fall.AddTransition(getUp);
            f2g.hasExitTime = true;
            f2g.exitTime = 0.9f;
            f2g.duration = 0.1f;
            var g2r = getUp.AddTransition(run);
            g2r.hasExitTime = true;
            g2r.exitTime = 0.85f;
            g2r.duration = 0.2f;

            // bara: okliznuce (Slip_Fall, izvedeno iz Hit_Knockback) -> ustajanje (LayToIdle) -> trcanje.
            // Prelaz krece od 10% klipa (preskace se cucanj sa pocetka Knockback-a), duzi prelaz i sporiji klip
            // da se vidi kako noge odlete i telo padne (ranije je iz trcanja za jedan kadar bio na ledjima).
            SlipClipBuilder.Build();
            var trip = sm.AddState("Trip");
            trip.motion = AssetDatabase.LoadAssetAtPath<AnimationClip>(SlipClipBuilder.Path);
            trip.speed = 0.75f;
            var tripUp = sm.AddState("TripUp");
            tripUp.motion = C("LayToIdle");
            tripUp.speed = 1.3f;
            var anyTrip = sm.AddAnyStateTransition(trip);
            anyTrip.hasExitTime = false;
            anyTrip.duration = 0.18f;
            anyTrip.offset = 0.1f;
            anyTrip.canTransitionToSelf = false;
            anyTrip.AddCondition(AnimatorConditionMode.If, 0, "Trip");
            var t2u = trip.AddTransition(tripUp);
            t2u.hasExitTime = true;
            t2u.exitTime = 0.92f;
            t2u.duration = 0.1f;
            var u2r = tripUp.AddTransition(run);
            u2r.hasExitTime = true;
            u2r.exitTime = 0.85f;
            u2r.duration = 0.2f;

            var anyFin = sm.AddAnyStateTransition(finish);
            anyFin.hasExitTime = false;
            anyFin.duration = 0.3f;
            anyFin.canTransitionToSelf = false;
            anyFin.AddCondition(AnimatorConditionMode.If, 0, "Finished");

            // ---------- UpperBody ----------
            ac.AddLayer(new AnimatorControllerLayer
            {
                name = "UpperBody",
                defaultWeight = 1f,
                avatarMask = mask,
                iKPass = true,
                blendingMode = AnimatorLayerBlendingMode.Override,
                stateMachine = new AnimatorStateMachine { name = "UpperBody", hideFlags = HideFlags.HideInHierarchy },
            });
            var up = ac.layers[1].stateMachine;
            AssetDatabase.AddObjectToAsset(up, ac);
            // bez klipa; tezinu sloja ionako vodi RunnerAnimator (0 dok se nista ne radi rukama)
            var empty = up.AddState("Empty");
            empty.writeDefaultValues = false;
            up.defaultState = empty;
            foreach (var (trigger, clip, speed) in new[] { ("Drink", "Consume", 1.2f), ("Throw", "OverhandThrow", 1.3f), ("Flinch", "Hit_Chest", 1f) })
            {
                var st = up.AddState(trigger);
                st.motion = C(clip);
                st.speed = speed;
                var tin = empty.AddTransition(st);
                tin.hasExitTime = false;
                tin.duration = 0.1f;
                tin.AddCondition(AnimatorConditionMode.If, 0, trigger);
                var tout = st.AddTransition(empty);
                tout.hasExitTime = true;
                tout.exitTime = 0.9f;
                tout.duration = 0.15f;
            }

            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            return "AC_Runner: " + sm.states.Length + " base + " + up.states.Length + " upper stanja";
        }
    }
}
