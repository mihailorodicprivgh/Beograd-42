using UnityEngine;

namespace Beograd42.Crowd
{
    /// <summary>Navijac za bacanje pet: IK pruza desnu ruku preko ograde ka tacki Reach (dlan ka trkacu).</summary>
    [RequireComponent(typeof(Animator))]
    public class FanReach : MonoBehaviour
    {
        public Vector3 Reach { get; set; }
        public float Weight { get; set; } = 1f;

        private Animator anim;

        private void Awake() => anim = GetComponent<Animator>();

        private void OnAnimatorIK(int layerIndex)
        {
            anim.SetIKPositionWeight(AvatarIKGoal.RightHand, Weight);
            anim.SetIKPosition(AvatarIKGoal.RightHand, Reach);
            anim.SetLookAtWeight(Weight * 0.7f);
            anim.SetLookAtPosition(Reach + Vector3.back * 2f);
        }
    }
}
