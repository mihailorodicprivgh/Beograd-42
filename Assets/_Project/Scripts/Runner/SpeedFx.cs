using Beograd42.Core;
using UnityEngine;

namespace Beograd42.Runner
{
    /// <summary>
    /// Osecaj brzine: "vetar" (izduzene crtice koje lete ka kameri) stalno blago duva, a pri sprintu/ubrzanju
    /// (bacanje pet, finis) jaca - vise i brzih crtica - i kamera dobija siri FOV.
    /// Jacina = koliko je trenutna brzina iznad osnovne (1 = +25% i vise).
    /// </summary>
    [RequireComponent(typeof(CameraFollow))]
    public class SpeedFx : MonoBehaviour
    {
        [Tooltip("Dodatni FOV pri punom ubrzanju (stepeni)")]
        public float maxExtraFov = 12f;
        public float baseRate = 18f;
        public float boostRate = 140f;

        private CameraFollow follow;
        private ParticleSystem wind;
        private float boost;

        private void Start()
        {
            follow = GetComponent<CameraFollow>();
            wind = BuildWind();
        }

        private void LateUpdate()
        {
            var s = RaceSession.Current;
            if (s == null) return;
            float target = s.IsRunning ? Mathf.Clamp01((s.CurrentSpeed / Mathf.Max(1f, s.Difficulty.baseSpeed * s.SpeedRamp) - 1f) / 0.25f) : 0f;
            boost = Mathf.MoveTowards(boost, target, Time.unscaledDeltaTime * 2.5f);
            follow.ExtraFov = boost * maxExtraFov;
            if (wind == null) return;
            var em = wind.emission;
            em.rateOverTime = s.IsRunning ? baseRate + boostRate * boost : 0f;
            var main = wind.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(25f + 35f * boost, 35f + 45f * boost);
            main.startColor = new Color(1f, 1f, 1f, 0.18f + 0.3f * boost);
        }

        /// <summary>Crtice vetra: kutija ispred kamere, cestice lete ka kameri (lokalni prostor kamere).</summary>
        private ParticleSystem BuildWind()
        {
            if (Vfx.Material == null) return null;
            var go = new GameObject("Wind");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 22f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // emituje ka kameri
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = 0.9f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.maxParticles = 600;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(14f, 8f, 4f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = Vfx.Material;
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 2f;
            // crtice blizu centra ekrana smetaju: uzi otvor u sredini (cestice se rasporede po ivicama)
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f;
            ps.Play();
            return ps;
        }
    }
}
