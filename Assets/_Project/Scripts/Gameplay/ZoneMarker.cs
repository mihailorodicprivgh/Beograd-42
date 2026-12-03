using UnityEngine;

namespace Beograd42.Gameplay
{
    /// <summary>
    /// Oznaka zone u svetu (ne u UI-u): veliki "!" koji lebdi iznad mesta gde trkac treba da dodje,
    /// sa svetlim prstenom na asfaltu i strelicama u traci pre njega. "!" poskakuje i okrece se ka kameri,
    /// a nestaje kad mu se trkac sasvim priblizi (da ne prekrije ekran).
    /// </summary>
    public class ZoneMarker : MonoBehaviour
    {
        public Transform bang;      // "!" (stubic + tacka)
        public Transform ring;      // prsten na asfaltu
        public Transform runner;
        public float hideDistance = 9f;

        private float baseY;

        private void Start() => baseY = bang != null ? bang.localPosition.y : 0f;

        private void Update()
        {
            float t = Time.unscaledTime;
            if (bang != null)
            {
                bang.localPosition = new Vector3(0f, baseY + Mathf.Sin(t * 3f) * 0.25f, 0f);
                var cam = Camera.main;
                if (cam != null)
                {
                    var d = cam.transform.position - bang.position;
                    d.y = 0f;
                    if (d.sqrMagnitude > 0.01f) bang.rotation = Quaternion.LookRotation(-d);
                }
                if (runner != null) bang.gameObject.SetActive(transform.position.z - runner.position.z > hideDistance);
            }
            if (ring != null)
            {
                float s = 1f + 0.12f * Mathf.Sin(t * 5f);
                ring.localScale = new Vector3(s, 1f, s);
            }
        }
    }
}
