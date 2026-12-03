using UnityEngine;

namespace Beograd42.Runner
{
    /// <summary>Kamera iza i iznad trkaca; bocno prati trkaca malo sporije, da prelaz u traku izgleda glatko.</summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new(0f, 3.4f, -6.5f);
        public float lookAhead = 8f;
        public float lookHeight = 1.2f;
        [Tooltip("Koliko brzo kamera prati trkaca bocno")]
        public float lateralSmooth = 8f;

        private float x;

        private void LateUpdate()
        {
            if (target == null) return;
            var p = target.position;
            x = Mathf.Lerp(x, p.x * 0.7f, 1f - Mathf.Exp(-lateralSmooth * Time.deltaTime));
            transform.position = new Vector3(x + offset.x, offset.y + Mathf.Min(p.y, 1.5f), p.z + offset.z);
            transform.LookAt(new Vector3(x, lookHeight + Mathf.Min(p.y, 1.5f), p.z + lookAhead));
        }
    }
}
