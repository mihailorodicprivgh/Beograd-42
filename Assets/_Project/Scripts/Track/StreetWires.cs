using System.Collections.Generic;
using UnityEngine;

namespace Beograd42.Track
{
    /// <summary>
    /// Zemunska Glavna: ulicne lampe obesene o zice razapete preko ulice (prepoznatljiv prizor iz Zemuna).
    /// Na svakom segmentu cija deonica sadrzi "Zemun" postavi se jedna zica sa dve lampe; uklanja se iza kamere.
    /// </summary>
    public class StreetWires : MonoBehaviour
    {
        public TrackSpawner track;
        [Tooltip("Deonica (RouteSegment.section) koja dobija zice")]
        public string sectionContains = "Zemun";
        public float height = 7.6f, span = 9.6f;

        private GameObject proto;
        private readonly List<GameObject> live = new();

        private void Start()
        {
            proto = BuildProto();
            proto.SetActive(false);
            track.OnSegmentSpawned += (seg, go) =>
            {
                if (seg.section == null || !seg.section.Contains(sectionContains)) return;
                var w = Instantiate(proto, new Vector3(0f, seg.z, seg.y + 15f), Quaternion.identity, transform);
                w.SetActive(true);
                live.Add(w);
            };
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            for (int i = live.Count - 1; i >= 0; i--)
                if (live[i].transform.position.z < cam.transform.position.z - 20f) { Destroy(live[i]); live.RemoveAt(i); }
        }

        /// <summary>Zica sa blagim ugibom (3 dela) + dve lampe (kucica + svetli disk ispod).</summary>
        private GameObject BuildProto()
        {
            var root = new GameObject("StreetWire");
            var dark = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.12f, 0.12f, 0.13f) };
            var glow = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.95f, 0.92f, 0.8f) };
            float sag = 0.45f;
            Vector3 a = new(-span, height, 0f), m1 = new(-span / 3f, height - sag, 0f), m2 = new(span / 3f, height - sag, 0f), b = new(span, height, 0f);
            Segment(root, dark, a, m1); Segment(root, dark, m1, m2); Segment(root, dark, m2, b);
            foreach (var x in new[] { -span / 3f, span / 3f })
            {
                Box(root, dark, new Vector3(x, height - sag - 0.35f, 0f), new Vector3(0.9f, 0.35f, 0.55f));      // kucica lampe
                Box(root, glow, new Vector3(x, height - sag - 0.55f, 0f), new Vector3(0.75f, 0.06f, 0.42f));     // svetlo
            }
            return root;
        }

        private static void Segment(GameObject root, Material m, Vector3 p0, Vector3 p1)
        {
            var g = Box(root, m, (p0 + p1) * 0.5f, new Vector3(Vector3.Distance(p0, p1), 0.04f, 0.04f));
            g.transform.localRotation = Quaternion.FromToRotation(Vector3.right, p1 - p0);
        }

        private static GameObject Box(GameObject root, Material m, Vector3 pos, Vector3 size)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = m;
            g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }
    }
}
