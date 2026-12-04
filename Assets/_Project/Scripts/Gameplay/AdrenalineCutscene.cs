using System;
using System.Collections.Generic;
using Beograd42.Core;
using Beograd42.Runner;
using UnityEngine;
using UnityEngine.UI;

namespace Beograd42.Gameplay
{
    /// <summary>
    /// Uvod u finis oluju (~4,4 s stvarnog vremena, igra skoro stoji):
    /// 1) kamera prilazi grudima trkaca  2) telo postaje providno, kamera "ulazi" do srca
    /// 3) srce kuca sve brze, a svaki otkucaj salje talas adrenalina (svetleci impulsi) ka glavi, rukama i nogama;
    ///    telo se boji od plave ka narandzastoj, ekran pulsira crveno  4) kamera izlazi, krece oluja.
    /// Kameru preuzima u LateUpdate posle CameraFollow, pa se glatko vraca u obican kadar.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class AdrenalineCutscene : MonoBehaviour
    {
        public const float Duration = 4.4f;
        public bool Playing { get; private set; }

        private RunnerController runner;
        private Action done;
        private float t;
        private Transform chest, head;
        private Transform[] limbs;
        private Renderer[] renderers;
        private Material[][] originals;
        private Material ghost;
        private GameObject heart;
        private float beatClock, nearClip;
        private int beats;
        private readonly List<(Transform dot, Vector3 from, Transform to, float age)> pulses = new();
        private RawImage vignette;
        private Text title, subtitle;

        public void Play(RunnerController r, Action onDone)
        {
            runner = r;
            done = onDone;
            t = 0f;
            beatClock = 0f;
            beats = 0;
            Playing = true;
            nearClip = Camera.main.nearClipPlane;
            var anim = r.Animator != null ? r.Animator.GetComponent<Animator>() : null;
            chest = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Chest) ?? anim.GetBoneTransform(HumanBodyBones.Spine) : r.transform;
            head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : r.transform;
            limbs = anim != null && anim.isHuman
                ? new[] { head, anim.GetBoneTransform(HumanBodyBones.LeftHand), anim.GetBoneTransform(HumanBodyBones.RightHand),
                          anim.GetBoneTransform(HumanBodyBones.LeftFoot), anim.GetBoneTransform(HumanBodyBones.RightFoot) }
                : new[] { r.transform };
            renderers = (r.Animator != null ? r.Animator.gameObject : r.gameObject).GetComponentsInChildren<Renderer>();
            originals = new Material[renderers.Length][];
            for (int i = 0; i < renderers.Length; i++) originals[i] = renderers[i].sharedMaterials;
            // providno telo: isti providan shader kao cestice (sigurno ukljucen u build)
            ghost = new Material(Vfx.Material);
            ghost.SetTexture("_BaseMap", Texture2D.whiteTexture);
            heart = BuildHeart();
            heart.SetActive(false);
            BuildOverlay();
        }

        private void LateUpdate()
        {
            if (!Playing) return;
            float dt = Time.unscaledDeltaTime;
            t += dt;
            var cam = Camera.main;
            var c = chest.position;
            var fwd = Vector3.forward;

            // --- kamera: obican kadar -> ispred grudi -> unutra -> nazad ---
            var front = c + fwd * 1.7f + Vector3.up * 0.15f;
            var inside = c + fwd * 0.85f + Vector3.left * 0.04f + Vector3.up * 0.05f;   // tik ispred grudi: srce + providno telo
            Vector3 pos; float w;
            // prilaz lukom (desno oko trkaca), da kamera ne prolazi kroz telo i stalno gleda u njega
            if (t < 0.8f) { w = Smooth(t / 0.8f); pos = front + Vector3.right * (2.6f * Mathf.Sin(Mathf.PI * w)) + Vector3.back * (1.5f * Mathf.Sin(Mathf.PI * w)); }
            else if (t < 1.5f) { w = 1f; pos = Vector3.Lerp(front, inside, Smooth((t - 0.8f) / 0.7f)); }
            else if (t < 3.6f) { w = 1f; pos = inside + UnityEngine.Random.insideUnitSphere * 0.008f * beats; } // drhtanje uz otkucaje
            else { w = 1f - Smooth((t - 3.6f) / 0.8f); pos = Vector3.Lerp(inside, front, Smooth((t - 3.6f) / 0.4f)); }
            var camPos = Vector3.Lerp(cam.transform.position, pos, w);
            // gleda u srce sa stvarne pozicije kamere (ne sa ciljne), pa je trkac uvek u kadru
            var look = Quaternion.LookRotation(HeartPos() - camPos, Vector3.up);
            cam.transform.SetPositionAndRotation(camPos, Quaternion.Slerp(cam.transform.rotation, look, Mathf.Clamp01(w * 1.6f)));
            cam.nearClipPlane = 0.01f;   // kamera je par cm od srca

            // --- providno telo + srce ---
            bool xray = t > 1.0f && t < 3.9f;
            SetGhost(xray);
            heart.SetActive(xray);
            float spread = Mathf.Clamp01((t - 1.6f) / 1.8f);   // koliko je adrenalina vec u telu
            ghost.SetColor("_BaseColor", Color.Lerp(new Color(0.45f, 0.7f, 1f, 0.22f), new Color(1f, 0.55f, 0.15f, 0.32f), spread));

            if (xray)
            {
                heart.transform.position = HeartPos();
                heart.transform.rotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                // otkucaji: od ~1,1 do ~4,5 u sekundi
                float rate = Mathf.Lerp(1.1f, 4.5f, spread);
                beatClock += dt * rate;
                if (beatClock >= 1f) { beatClock -= 1f; Beat(spread); }
                float ph = beatClock;
                float pump = ph < 0.15f ? Mathf.Sin(ph / 0.15f * Mathf.PI) : 0f;   // kratak, jak udar
                heart.transform.localScale = Vector3.one * (0.2f * (1f + pump * 0.35f));
            }
            UpdatePulses(dt);

            // --- ekran: crveni puls uz otkucaje, natpis na kraju ---
            float flash = Mathf.Clamp01(1f - beatClock * 4f) * spread;
            vignette.color = new Color(0.9f, 0.05f, 0.05f, xray ? 0.15f + 0.5f * flash : Mathf.Max(0f, vignette.color.a - dt * 2f));
            title.enabled = subtitle.enabled = t > 2.9f && t < 4.4f;
            if (title.enabled)
            {
                float k = Mathf.Clamp01((t - 2.9f) / 0.15f);
                title.rectTransform.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, k);
                float a = Mathf.Clamp01((4.4f - t) / 0.3f);
                title.color = new Color(1f, 0.85f, 0.2f, a);
                subtitle.color = new Color(1f, 1f, 1f, a * Mathf.Clamp01((t - 3.05f) / 0.2f));
            }

            if (t >= Duration) Finish();
        }

        private Vector3 HeartPos() => chest.position + Vector3.forward * 0.08f + Vector3.left * 0.06f + Vector3.up * 0.02f;

        /// <summary>Jedan otkucaj: crveni blesak oko srca + talas impulsa ka glavi, rukama i nogama.</summary>
        private void Beat(float spread)
        {
            beats++;
            Vfx.Burst(HeartPos(), VfxKind.Sparkle, 0.25f + spread * 0.3f);
            int per = 1 + Mathf.RoundToInt(spread * 2f);
            foreach (var l in limbs)
            {
                if (l == null) continue;
                for (int i = 0; i < per; i++)
                {
                    var dot = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(dot.GetComponent<Collider>());
                    dot.transform.localScale = Vector3.one * 0.035f;
                    var m = new Material(ghost);
                    m.SetColor("_BaseColor", new Color(1f, 0.6f + 0.3f * UnityEngine.Random.value, 0.1f, 1f));
                    dot.GetComponent<Renderer>().sharedMaterial = m;
                    pulses.Add((dot.transform, HeartPos() + UnityEngine.Random.insideUnitSphere * 0.04f, l, -i * 0.06f));
                }
            }
        }

        private void UpdatePulses(float dt)
        {
            for (int i = pulses.Count - 1; i >= 0; i--)
            {
                var p = pulses[i];
                p.age += dt;
                float k = Mathf.Clamp01(p.age / 0.45f);
                if (k >= 1f || !Playing && p.age > 0f) { Destroy(p.dot.gameObject); pulses.RemoveAt(i); continue; }
                // blagi luk (kao kroz krvni sud), a ne prava linija
                var mid = Vector3.Lerp(p.from, p.to.position, 0.5f) + Vector3.forward * 0.08f;
                var a = Vector3.Lerp(p.from, mid, k);
                var b = Vector3.Lerp(mid, p.to.position, k);
                p.dot.position = Vector3.Lerp(a, b, k);
                p.dot.gameObject.SetActive(p.age >= 0f);
                pulses[i] = p;
            }
        }

        private void SetGhost(bool on)
        {
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                if (!on) { renderers[i].sharedMaterials = originals[i]; continue; }
                var arr = new Material[originals[i].Length];
                for (int k = 0; k < arr.Length; k++) arr[k] = ghost;
                renderers[i].sharedMaterials = arr;
            }
        }

        /// <summary>Uglasto srce: dve "komore" (kocke pod uglom) + vrh, crveno i svetlo.</summary>
        private GameObject BuildHeart()
        {
            var root = new GameObject("AdrenalineHeart");
            var m = new Material(ghost);
            m.SetColor("_BaseColor", new Color(0.95f, 0.08f, 0.12f, 1f));
            var dark = new Material(ghost);
            dark.SetColor("_BaseColor", new Color(0.35f, 0.02f, 0.05f, 1f));
            // tamna "senka" malo iza i veca - srce dobija obrub i dubinu (shader je neosvetljen)
            void Part(Vector3 p, Vector3 s, float rz)
            {
                Cube(p + new Vector3(0.04f, -0.04f, 0.12f), s * 1.12f, rz, dark);
                Cube(p, s, rz, m);
            }
            void Cube(Vector3 p, Vector3 s, float rz, Material mat)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(g.GetComponent<Collider>());
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = p;
                g.transform.localScale = s;
                g.transform.localRotation = Quaternion.Euler(0f, 0f, rz);
                g.GetComponent<Renderer>().sharedMaterial = mat;
            }
            Part(new Vector3(-0.28f, 0.25f, 0f), new Vector3(0.62f, 0.62f, 0.5f), 45f);
            Part(new Vector3(0.28f, 0.25f, 0f), new Vector3(0.62f, 0.62f, 0.5f), 45f);
            Part(new Vector3(0f, -0.12f, 0f), new Vector3(0.78f, 0.78f, 0.48f), 45f);
            Part(new Vector3(0.12f, 0.62f, 0f), new Vector3(0.16f, 0.4f, 0.16f), -12f);  // aorta
            return root;
        }

        private void BuildOverlay()
        {
            var root = UI.UiKit.Canvas(transform, "AdrenalineCanvas", 40, 0.35f);
            // radijalna vinjeta (providna u sredini)
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = x / (n - 1f) * 2f - 1f, dy = y / (n - 1f) * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0f, 1f, (r - 0.45f) / 0.7f)));
            }
            tex.Apply();
            var go = new GameObject("Vignette", typeof(RectTransform), typeof(RawImage));
            var rt = (RectTransform)go.transform;
            rt.SetParent(root, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            vignette = go.GetComponent<RawImage>();
            vignette.texture = tex;
            vignette.raycastTarget = false;
            vignette.color = new Color(1, 0, 0, 0);
            title = UI.UiKit.Label(root, "ADRENALIN!", 130, new Vector2(0.5f, 0.5f), new Vector2(0, 200), new Vector2(1400, 170), TextAnchor.MiddleCenter);
            title.GetComponent<Shadow>().effectDistance = new Vector2(6, -6);
            title.enabled = false;
            subtitle = UI.UiKit.Label(root, "Beskonačna energija – ali nema sprinta!\nSve zavisi od kazaljke.", 46,
                new Vector2(0.5f, 0.5f), new Vector2(0, 70), new Vector2(1400, 130), TextAnchor.MiddleCenter);
            subtitle.enabled = false;
        }

        private void Finish()
        {
            Playing = false;
            Camera.main.nearClipPlane = nearClip;
            SetGhost(false);
            if (heart != null) Destroy(heart);
            foreach (var p in pulses) if (p.dot != null) Destroy(p.dot.gameObject);
            pulses.Clear();
            Destroy(vignette.canvas.gameObject);
            done?.Invoke();
        }

        private static float Smooth(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));
    }
}
