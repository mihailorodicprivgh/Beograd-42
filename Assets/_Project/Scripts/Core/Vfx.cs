using UnityEngine;

namespace Beograd42.Core
{
    /// <summary>Vrste kratkih efekata (praske cestica).</summary>
    public enum VfxKind
    {
        Splash,    // kapi vode (bara, pijenje, flasa pada)
        Splat,     // izmet se razleti
        Dust,      // prasina (pad, doskok, kese)
        Clap,      // zvezdice kod bacanja pet
        Confetti,  // konfete (navijaci, cilj)
        Sparkle,   // zlatne iskre (Savrseno)
    }

    /// <summary>
    /// Proceduralni efekti cestica bez prefaba: svaki poziv napravi mali ParticleSystem koji se sam unisti.
    /// Materijal (URP Particles/Unlit, providan) dolazi iz scene (VfxSettings), tekstura mekog kruga se pravi u kodu.
    /// Cestice idu po vremenu igre, pa su u usporenju (cutscene) i one usporene.
    /// </summary>
    public static class Vfx
    {
        private static Material mat;
        private static Texture2D dot;

        /// <summary>Postavlja VfxSettings na pocetku scene.</summary>
        public static void Init(Material particleMaterial)
        {
            if (particleMaterial == null) return;
            mat = new Material(particleMaterial);
            mat.SetTexture("_BaseMap", Dot());
        }

        public static Material Material => mat;

        /// <summary>Meki beli krug 32x32 (alfa opada ka ivici).</summary>
        public static Texture2D Dot()
        {
            if (dot != null) return dot;
            dot = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16, 16)) / 16f;
                    dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1f - d * d)));
                }
            dot.Apply();
            return dot;
        }

        public static void Burst(Vector3 pos, VfxKind kind, float scale = 1f)
        {
            if (mat == null) return;
            var go = new GameObject("Vfx_" + kind);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.duration = 0.2f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f * scale;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;

            int count;
            float life;
            switch (kind)
            {
                case VfxKind.Splash:
                    count = 26; life = 0.7f;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f * scale, 5f * scale);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.06f * scale, 0.14f * scale);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.8f, 1f, 0.9f), new Color(0.85f, 0.95f, 1f, 0.9f));
                    main.gravityModifier = 1.6f;
                    shape.shapeType = ParticleSystemShapeType.Hemisphere;
                    go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                    break;
                case VfxKind.Splat:
                    count = 18; life = 0.6f;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f * scale, 3.5f * scale);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f * scale, 0.18f * scale);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.25f, 0.13f, 0.05f), new Color(0.12f, 0.06f, 0.02f));
                    main.gravityModifier = 2f;
                    shape.shapeType = ParticleSystemShapeType.Hemisphere;
                    go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                    break;
                case VfxKind.Dust:
                    count = 16; life = 1.1f;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f * scale, 1.6f * scale);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.35f * scale, 0.8f * scale);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.72f, 0.66f, 0.55f), new Color(0.6f, 0.58f, 0.55f, 0.45f));
                    main.gravityModifier = -0.05f;
                    shape.shapeType = ParticleSystemShapeType.Circle;
                    shape.radius = 0.5f * scale;
                    go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                    break;
                case VfxKind.Clap:
                    count = 22; life = 0.6f;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(2f * scale, 4.5f * scale);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.08f * scale, 0.2f * scale);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.4f), new Color(1f, 0.7f, 0.1f));
                    main.gravityModifier = 0.3f;
                    break;
                case VfxKind.Confetti:
                    count = 60; life = 2.2f;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(3f * scale, 7f * scale);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.07f * scale, 0.14f * scale);
                    var g = new Gradient();
                    g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.2f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.85f, 0.1f), 0.33f),
                                      new GradientColorKey(new Color(0.2f, 0.8f, 1f), 0.66f), new GradientColorKey(new Color(0.4f, 1f, 0.4f), 1f) },
                              new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
                    main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
                    main.gravityModifier = 0.6f;
                    shape.shapeType = ParticleSystemShapeType.Cone;
                    shape.angle = 35f;
                    go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                    break;
                default: // Sparkle
                    count = 30; life = 0.8f;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(1f * scale, 2.5f * scale);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.05f * scale, 0.12f * scale);
                    main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.6f), new Color(1f, 0.8f, 0.2f));
                    main.gravityModifier = -0.2f;
                    shape.radius = 0.6f * scale;
                    break;
            }
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
            col.color = new ParticleSystem.MinMaxGradient(Fade());
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, kind == VfxKind.Dust ? 1.8f : 0.4f));
            ps.Emit(count);
            Object.Destroy(go, life + 0.3f);
        }

        private static Gradient fade;

        /// <summary>Gradijent koji samo gasi alfu na kraju zivota cestice.</summary>
        private static Gradient Fade()
        {
            if (fade != null) return fade;
            fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return fade;
        }
    }
}
