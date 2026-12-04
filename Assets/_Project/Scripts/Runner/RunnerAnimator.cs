using Beograd42.Core;
using UnityEngine;

namespace Beograd42.Runner
{
    /// <summary>
    /// Most izmedju logike trkaca i Animatora (AC_Runner): brzina -> Jog/Sprint, skok, pad, umor, cilj.
    /// Gornji sloj (pijenje, bacanje flase, trzaj) se pali samo dok traje radnja.
    /// Pijenje: IK privlaci saku ustima, jer nasi likovi imaju vecu glavu i krace ruke od rig-a biblioteke.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class RunnerAnimator : MonoBehaviour
    {
        [Tooltip("Brzina (m/s) pri kojoj Jog ide normalnom brzinom; vece brzine ubrzavaju korak")]
        public float jogReferenceSpeed = 9f;
        [Tooltip("Odnos brzina/osnovna brzina od kog pocinje Sprint animacija")]
        public float sprintFrom = 1.05f;
        [Tooltip("Pomeraj usta od kosti glave (lokalno: napred, dole)")]
        public Vector3 mouthOffset = new(0f, -0.06f, 0.16f);

        /// <summary>Trkac je iscrpljen (energija ispod praga): hoda umesto da trci.</summary>
        public bool Tired { get; set; }
        /// <summary>Spoljni kod moze da ga ugasi (npr. kad brzinu odredjuje nesto drugo).</summary>
        public float SpeedOverride { get; set; } = -1f;

        private Animator anim;
        private RunnerController runner;
        private float upperWeight;
        private BottleProp bottle;
        private static readonly int SprintId = Animator.StringToHash("Sprint");
        private static readonly int RunRateId = Animator.StringToHash("RunRate");
        private static readonly int AirborneId = Animator.StringToHash("Airborne");
        private static readonly int TiredId = Animator.StringToHash("Tired");
        private static readonly int FinishedId = Animator.StringToHash("Finished");
        private static readonly int DownId = Animator.StringToHash("Down");
        private static readonly int FlinchId = Animator.StringToHash("Flinch");
        private static readonly int TripId = Animator.StringToHash("Trip");
        private static readonly int DrinkId = Animator.StringToHash("Drink");
        private static readonly int ThrowId = Animator.StringToHash("Throw");
        private static readonly int DrinkState = Animator.StringToHash("Drink");
        private static readonly int EmptyState = Animator.StringToHash("Empty");
        /// <summary>Trenutna tezina gornjeg sloja (za proveru).</summary>
        public float UpperWeight => upperWeight;

        private void Awake()
        {
            anim = GetComponent<Animator>();
            anim.applyRootMotion = false;
            runner = GetComponentInParent<RunnerController>();
            if (!TryGetComponent(out bottle)) bottle = gameObject.AddComponent<BottleProp>();
        }

        private void Update()
        {
            var session = RaceSession.Current;
            if (session == null) return;
            float speed = SpeedOverride >= 0f ? SpeedOverride : session.CurrentSpeed;
            float base01 = speed / Mathf.Max(1f, session.Difficulty.baseSpeed);
            anim.SetFloat(SprintId, Mathf.Clamp01((base01 - sprintFrom) / 0.15f), 0.15f, Time.deltaTime);
            anim.SetFloat(RunRateId, Mathf.Clamp(speed / jogReferenceSpeed, 0.6f, 1.6f));
            anim.SetBool(AirborneId, runner != null && runner.IsAirborne);
            anim.SetBool(TiredId, Tired);
            anim.SetBool(FinishedId, session.IsFinished);

            // gornji sloj: tezina 1 dok traje radnja (ili prelaz u nju), inace 0
            bool busy = anim.GetCurrentAnimatorStateInfo(1).shortNameHash != EmptyState || anim.IsInTransition(1)
                        || HandTargetWeight > 0f; // bacanje pet: IK na gornjem sloju
            upperWeight = Mathf.MoveTowards(upperWeight, busy ? 1f : 0f, Time.deltaTime * 8f);
            anim.SetLayerWeight(1, upperWeight);
        }

        /// <summary>Prosecan ugao kukova (linija leva-desna noga) u stepenima - provera da trkac trci pravo.</summary>
        public float AvgHipsYaw { get; private set; }

        private void LateUpdate()
        {
            var l = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            var r = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if (l == null || r == null) return;
            var v = r.position - l.position;
            v.y = 0f;
            var f = Quaternion.Inverse(transform.rotation) * Vector3.Cross(v.normalized, Vector3.up);
            AvgHipsYaw = Mathf.Lerp(AvgHipsYaw, Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, 0.05f);
        }

        public void PlayDown() => anim.SetTrigger(DownId);
        public void PlayFlinch() => anim.SetTrigger(FlinchId);
        public void PlayTrip() => anim.SetTrigger(TripId);
        public void PlayDrink()
        {
            anim.SetTrigger(DrinkId);
            if (bottle != null) bottle.OnDrink();
        }

        public void PlayThrow()
        {
            anim.SetTrigger(ThrowId);
            if (bottle != null) bottle.OnThrow();
        }

        /// <summary>bacanje pet: leva saka ide ka ovoj tacki (tezina 0..1); postavlja SkillCheckDirector.</summary>
        public Vector3 HandTarget { get; set; }
        public float HandTargetWeight { get; set; }

        /// <summary>
        /// Pijenje: leva saka (u kojoj je flasa) ide ka ustima, glatko na pocetku i kraju gutljaja.
        /// bacanje pet: leva saka ka ruci navijaca (HandTarget).
        /// </summary>
        private void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != 1) return;
            if (HandTargetWeight > 0f)
            {
                anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, HandTargetWeight);
                anim.SetIKPosition(AvatarIKGoal.LeftHand, HandTarget);
                return;
            }
            var st = anim.GetCurrentAnimatorStateInfo(1);
            float w = 0f;
            if (st.shortNameHash == DrinkState)
            {
                float t = st.normalizedTime;
                w = Mathf.Clamp01(Mathf.Min((t - 0.1f) / 0.2f, (0.9f - t) / 0.2f)) * upperWeight;
            }
            anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, w);
            if (w <= 0f) return;
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            var root = transform;
            anim.SetIKPosition(AvatarIKGoal.LeftHand,
                head.position + root.right * mouthOffset.x + root.up * mouthOffset.y + root.forward * mouthOffset.z);
        }
    }
}
