using UnityEngine;

namespace Beograd42.Runner
{
    /// <summary>
    /// Kamera iza i iznad trkaca; bocno prati trkaca malo sporije, da prelaz u traku izgleda glatko.
    /// Cutscene: skill check moze da postavi poseban kadar (pomeraj i tacka gledanja oko trkaca),
    /// u koji kamera glatko pređe i vrati se; prelaz ide po nerealnom vremenu jer je igra tada usporena.
    /// </summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new(0f, 3.4f, -6.5f);
        public float lookAhead = 8f;
        public float lookHeight = 1.2f;
        [Tooltip("Koliko brzo kamera prati trkaca bocno")]
        public float lateralSmooth = 8f;
        [Tooltip("Brzina prelaza u kadar cutscene-a i nazad (1/s, nerealno vreme)")]
        public float cutBlendSpeed = 3f;

        private float x;
        private float cutWeight;
        private bool cutOn;
        private Vector3 cutOffset, cutLook;
        private Camera cam;
        private float baseFov;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            baseFov = cam != null ? cam.fieldOfView : 60f;
        }

        /// <summary>Kadar cutscene-a: kamera na trkac + offset, gleda u trkac + look (svetske ose, trkac gleda u +Z).</summary>
        public void SetCutscene(Vector3 offsetFromRunner, Vector3 lookFromRunner)
        {
            cutOffset = offsetFromRunner;
            cutLook = lookFromRunner;
            cutOn = true;
        }

        public void ClearCutscene() => cutOn = false;

        /// <summary>Dodatni FOV (osecaj brzine pri sprintu/ubrzanju), postavlja SpeedFx.</summary>
        public float ExtraFov { get; set; }

        private void LateUpdate()
        {
            if (target == null) return;
            var p = target.position;
            x = Mathf.Lerp(x, p.x * 0.7f, 1f - Mathf.Exp(-lateralSmooth * Time.deltaTime));
            var pos = new Vector3(x + offset.x, offset.y + Mathf.Min(p.y, 1.5f), p.z + offset.z);
            var look = new Vector3(x, lookHeight + Mathf.Min(p.y, 1.5f), p.z + lookAhead);

            cutWeight = Mathf.MoveTowards(cutWeight, cutOn ? 1f : 0f, Time.unscaledDeltaTime * cutBlendSpeed);
            if (cutWeight > 0f)
            {
                float w = Mathf.SmoothStep(0f, 1f, cutWeight);
                var ground = new Vector3(p.x, p.y - Mathf.Max(0f, p.y - 1.5f), p.z);
                pos = Vector3.Lerp(pos, ground + cutOffset, w);
                look = Vector3.Lerp(look, ground + cutLook, w);
                if (cam != null) cam.fieldOfView = Mathf.Lerp(baseFov + ExtraFov, baseFov - 12f, w); // blago "zumiranje"
            }
            else if (cam != null) cam.fieldOfView = baseFov + ExtraFov;
            transform.position = pos;
            transform.LookAt(look);
        }
    }
}
