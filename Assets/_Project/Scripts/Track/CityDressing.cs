using System.Collections.Generic;
using UnityEngine;

namespace Beograd42.Track
{
    /// <summary>
    /// Beogradski ulicni detalji uz stazu (po Street View snimcima): stubovi i zice trolejbusa u centru,
    /// tramvajske sine (Slavija, Kneza Milosa), parkirani crveni gradski autobusi i stanice sa nadstresnicom.
    /// Sve se pravi iz kocki (uglast stil igre) kad se segment postavi i brise iza kamere.
    /// </summary>
    public class CityDressing : MonoBehaviour
    {
        public TrackSpawner track;
        [Tooltip("Deonice sa zicama trolejbusa")]
        public string[] trolleySections = { "Bulevar kralja", "Slavija", "Kneza", "Terazije" };
        [Tooltip("Deonice sa tramvajskim sinama")]
        public string[] tramSections = { "Slavija", "Kneza" };
        [Tooltip("Deonice sa parkiranim autobusima i stanicama")]
        public string[] busSections = { "Bulevar kralja", "Slavija", "Novi Beograd", "Zid", "Kneza" };
        [Range(0f, 1f)] public float busChance = 0.2f, stopChance = 0.16f;
        public float poleX = 7.0f, sideX = 7.3f;

        private GameObject trolleyProto, railProto, busProto, stopProto;
        private readonly List<GameObject> live = new();
        private readonly Dictionary<Color, Material> mats = new();

        private void Start()
        {
            trolleyProto = Proto(BuildTrolley);
            railProto = Proto(BuildRails);
            busProto = Proto(BuildBus);
            stopProto = Proto(BuildStop);
            track.OnSegmentSpawned += HandleSegment;
        }

        private static GameObject Proto(System.Action<GameObject> build)
        {
            var g = new GameObject("proto");
            build(g);
            g.SetActive(false);
            return g;
        }

        private static bool In(string section, string[] list)
        {
            if (string.IsNullOrEmpty(section)) return false;
            foreach (var s in list) if (section.Contains(s)) return true;
            return false;
        }

        private void HandleSegment(RouteSegment seg, GameObject go)
        {
            bool flat = seg.segment != "Seg_Uphill" && seg.segment != "Seg_Downhill" && seg.segment != "Seg_Bridge";
            if (!flat) return;
            if (In(seg.section, trolleySections)) Place(trolleyProto, new Vector3(0f, seg.z, seg.y), 0f);
            if (In(seg.section, tramSections)) Place(railProto, new Vector3(0f, seg.z + 0.005f, seg.y), 0f);

            // autobus ili stanica samo na obicnim segmentima (voda je desno, navijaci levo)
            if (!In(seg.section, busSections) || (seg.segment != "Seg_Plain" && seg.segment != "Seg_Boulevard")) return;
            var rnd = new System.Random(seg.index * 7919 + 13);
            double r = rnd.NextDouble();
            int side = rnd.NextDouble() < 0.5 ? -1 : 1;
            float z = seg.y + 15f;
            if (NearLandmark(z, side)) return;
            if (r < busChance)
                Place(busProto, new Vector3(side * sideX, seg.z, z), side > 0 ? 0f : 180f);
            else if (r < busChance + stopChance)
                Place(stopProto, new Vector3(side * (sideX + 0.3f), seg.z, z), side > 0 ? 0f : 180f);
        }

        /// <summary>Znamenitost na toj strani u blizini - ne stavljaj autobus u nju.</summary>
        private bool NearLandmark(float z, int side)
        {
            var route = track.Route;
            if (route?.landmarks == null) return false;
            foreach (var l in route.landmarks)
            {
                if (l.name.EndsWith("_Route")) { if (Mathf.Abs(l.y - z) < l.halfAlong + 20f) return true; continue; }
                if ((l.side == "R" ? 1 : -1) == side && Mathf.Abs(l.y - z) < l.halfAlong + 20f) return true;
            }
            return false;
        }

        private void Place(GameObject proto, Vector3 pos, float yaw)
        {
            var g = Instantiate(proto, pos, Quaternion.Euler(0f, yaw, 0f), transform);
            g.SetActive(true);
            live.Add(g);
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            float limit = cam.transform.position.z - 45f;
            for (int i = live.Count - 1; i >= 0; i--)
                if (live[i].transform.position.z < limit) { Destroy(live[i]); live.RemoveAt(i); }
        }

        // ---------------- modeli ----------------

        private Material M(Color c)
        {
            if (!mats.TryGetValue(c, out var m))
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
                m.SetFloat("_Smoothness", 0.25f);
                mats[c] = m;
            }
            return m;
        }

        private GameObject Box(GameObject root, Color c, Vector3 pos, Vector3 size, bool shadow = true)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(root.transform, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = M(c);
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        private void Wire(GameObject root, Color c, Vector3 a, Vector3 b, float t = 0.06f)
        {
            var g = Box(root, c, (a + b) * 0.5f, new Vector3(t, t, Vector3.Distance(a, b)), false);
            g.transform.localRotation = Quaternion.LookRotation(b - a);
        }

        static readonly Color PoleCol = new(0.22f, 0.27f, 0.25f), WireCol = new(0.08f, 0.08f, 0.09f);

        /// <summary>Par stubova, poprecno uze i dva para kontaktnih zica duz segmenta (30 m).</summary>
        private void BuildTrolley(GameObject root)
        {
            root.name = "TrolleyWires";
            foreach (int s in new[] { -1, 1 })
            {
                float x = s * poleX;
                Box(root, PoleCol, new Vector3(x, 4.25f, 0f), new Vector3(0.24f, 8.5f, 0.24f));
                Box(root, PoleCol, new Vector3(x, 0.35f, 0f), new Vector3(0.42f, 0.7f, 0.42f));         // podnozje
                Box(root, PoleCol, new Vector3(x, 8.55f, 0f), new Vector3(0.32f, 0.12f, 0.32f));        // kapa
                Wire(root, PoleCol, new Vector3(x, 7.9f, 0f), new Vector3(x - s * 1.6f, 7.55f, 0f), 0.08f); // konzola
            }
            Wire(root, WireCol, new Vector3(-poleX, 7.6f, 0f), new Vector3(0f, 7.3f, 0f));
            Wire(root, WireCol, new Vector3(0f, 7.3f, 0f), new Vector3(poleX, 7.6f, 0f));
            foreach (float x in new[] { -2.1f, -1.5f, 1.5f, 2.1f })
            {
                Wire(root, WireCol, new Vector3(x, 6.7f, 0f), new Vector3(x, 6.7f, 30f), 0.055f);
                Wire(root, WireCol, new Vector3(x, 6.7f, 0f), new Vector3(x, 7.33f, 0f), 0.035f);      // vesaljka
                Box(root, PoleCol, new Vector3(x, 6.72f, 0f), new Vector3(0.12f, 0.08f, 0.25f), false); // izolator
            }
        }

        /// <summary>Dva tramvajska koloseka (sirina 1 m) izmedju traka staze.</summary>
        private void BuildRails(GameObject root)
        {
            root.name = "TramRails";
            var steel = new Color(0.55f, 0.55f, 0.57f);
            var groove = new Color(0.10f, 0.10f, 0.11f);
            foreach (float c in new[] { -1.25f, 1.25f })
                foreach (float x in new[] { c - 0.5f, c + 0.5f })
                {
                    Box(root, groove, new Vector3(x, 0.006f, 15f), new Vector3(0.16f, 0.012f, 30f), false);
                    Box(root, steel, new Vector3(x + 0.05f, 0.012f, 15f), new Vector3(0.06f, 0.014f, 30f), false);
                }
        }

        /// <summary>Crveni zglobni gradski autobus (12 m), nos ka +Z.</summary>
        private void BuildBus(GameObject root)
        {
            root.name = "CityBus";
            var red = new Color(0.72f, 0.07f, 0.06f);
            var dark = new Color(0.08f, 0.09f, 0.11f);
            var glass = new Color(0.13f, 0.18f, 0.24f);
            var white = new Color(0.88f, 0.88f, 0.86f);
            Box(root, red, new Vector3(0f, 1.75f, 0f), new Vector3(2.5f, 2.5f, 12f));                 // telo
            Box(root, dark, new Vector3(0f, 0.42f, 0f), new Vector3(2.4f, 0.3f, 11.8f));               // podnozje
            Box(root, white, new Vector3(0f, 3.08f, 0f), new Vector3(2.3f, 0.18f, 11f));               // krov
            Box(root, white, new Vector3(0f, 3.25f, -2.5f), new Vector3(1.4f, 0.3f, 2.4f));            // klima
            Box(root, glass, new Vector3(0f, 2.15f, 0f), new Vector3(2.54f, 1.05f, 10.6f));            // prozori
            Box(root, glass, new Vector3(0f, 1.85f, 6.0f), new Vector3(2.2f, 1.7f, 0.06f));            // vetrobran
            Box(root, new Color(1f, 0.62f, 0.1f), new Vector3(0f, 2.82f, 6.02f), new Vector3(1.6f, 0.28f, 0.05f), false); // linija
            Box(root, glass, new Vector3(0f, 2.1f, -6.0f), new Vector3(2.0f, 0.9f, 0.06f));            // zadnje staklo
            Box(root, red * 0.7f, new Vector3(0f, 1.75f, 0.2f), new Vector3(2.52f, 2.5f, 0.12f));      // zglob (harmonika)
            foreach (float z in new[] { 4.2f, -0.6f, -4.4f })
                Box(root, dark, new Vector3(-1.27f, 1.45f, z), new Vector3(0.03f, 2.1f, 1.2f), false); // vrata (strana ka trotoaru)
            foreach (float z in new[] { 3.6f, -3.8f })
                foreach (int s in new[] { -1, 1 })
                    Box(root, dark, new Vector3(s * 1.12f, 0.5f, z), new Vector3(0.36f, 1.0f, 1.0f));  // tockovi
            foreach (int s in new[] { -1, 1 })
                Box(root, new Color(1f, 0.95f, 0.75f), new Vector3(s * 0.85f, 0.85f, 6.02f), new Vector3(0.35f, 0.18f, 0.04f), false); // farovi
        }

        /// <summary>Stanica: nadstresnica sa staklenim zidom, klupa i tabla sa linijama. Staklo ka stazi (-X lokalno).</summary>
        private void BuildStop(GameObject root)
        {
            root.name = "BusStop";
            var frame = new Color(0.20f, 0.22f, 0.24f);
            var glass = new Color(0.45f, 0.58f, 0.66f);
            var roof = new Color(0.30f, 0.33f, 0.36f);
            Box(root, frame, new Vector3(0.6f, 1.25f, -2f), new Vector3(0.1f, 2.5f, 0.1f));
            Box(root, frame, new Vector3(0.6f, 1.25f, 2f), new Vector3(0.1f, 2.5f, 0.1f));
            Box(root, glass, new Vector3(0.6f, 1.35f, 0f), new Vector3(0.05f, 2.0f, 3.9f));            // zadnji staklo
            Box(root, glass, new Vector3(0.05f, 1.35f, -2f), new Vector3(1.1f, 2.0f, 0.05f));          // bocno
            Box(root, roof, new Vector3(0.1f, 2.58f, 0f), new Vector3(1.6f, 0.14f, 4.4f));             // krov
            Box(root, new Color(0.95f, 0.75f, 0.1f), new Vector3(-0.68f, 2.58f, 0f), new Vector3(0.04f, 0.14f, 4.4f), false); // zuta ivica
            Box(root, new Color(0.45f, 0.30f, 0.18f), new Vector3(0.35f, 0.48f, 0.4f), new Vector3(0.4f, 0.08f, 2.2f));      // klupa
            Box(root, frame, new Vector3(0.35f, 0.24f, 0.4f), new Vector3(0.3f, 0.48f, 0.08f));
            // tabla sa linijama na stubu ispred
            Box(root, frame, new Vector3(-0.5f, 1.4f, 3.0f), new Vector3(0.08f, 2.8f, 0.08f));
            Box(root, new Color(0.92f, 0.92f, 0.9f), new Vector3(-0.5f, 2.55f, 3.0f), new Vector3(0.06f, 0.6f, 0.5f));
            Box(root, new Color(0.10f, 0.25f, 0.6f), new Vector3(-0.53f, 2.68f, 3.0f), new Vector3(0.02f, 0.18f, 0.46f), false);
        }
    }
}
