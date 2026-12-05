using System;
using System.Collections.Generic;
using Beograd42.Core;
using UnityEngine;

namespace Beograd42.Track
{
    /// <summary>
    /// Pravi stazu ispred trkaca po rasporedu iz route_*.json: segmenti, OSM pozadina, tlo i znamenitosti.
    /// Sve sto ostane iza kamere vraca se u ObjectPool, a ispred se dodaje novo.
    /// </summary>
    public class TrackSpawner : MonoBehaviour
    {
        public TrackCatalog catalog;

        [Header("Koliko daleko se gradi (m ispred trkaca)")]
        public float segmentsAhead = 330f;
        public float backgroundAhead = 900f;
        public float landmarksAhead = 1400f;
        [Tooltip("Koliko iza trkaca objekti ostaju pre vracanja u pool (kamera je iza trkaca)")]
        public float keepBehind = 40f;
        [Tooltip("Zamena za jednobojni 'Skyline' materijal iz Blendera: fasade sa prozorima (SkylineWindows shader)")]
        public Material skylineMaterial;
        private readonly HashSet<int> skylined = new();

        /// <summary>Silueta grada dobija boje fasada i prozore umesto sivih blokova (jednom po objektu iz pool-a).</summary>
        private void ApplySkyline(GameObject go)
        {
            if (skylineMaterial == null || !skylined.Add(go.GetInstanceID())) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name.Contains("Skyline")) { mats[i] = skylineMaterial; changed = true; }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>Dogadjaj kad se segment postavi (ObstacleSpawner ubacuje prepreke).</summary>
        public event Action<RouteSegment, GameObject> OnSegmentSpawned;

        public RouteData Route { get; private set; }

        private RaceSession session;
        private ObjectPool pool;
        private readonly List<Placed> live = new();
        private readonly List<Item> items = new();   // svi elementi trase sortirani po pocetku
        private int nextItem;

        private struct Item
        {
            public string model;
            public Vector3 pos;
            public float yaw;
            public float start, end;     // opseg po Z koji zauzima
            public float ahead;          // koliko unapred se pravi
            public RouteSegment segment; // != null za segmente staze
        }

        private struct Placed
        {
            public GameObject go;
            public float end;
        }

        /// <summary>Staza aktivne trke (za visinu tla kod pokretnih prepreka).</summary>
        public static TrackSpawner Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            session = FindFirstObjectByType<RaceSession>();
            pool = new ObjectPool(transform);
            Route = RouteData.FromJson(session.Difficulty.route);
            BuildItemList();
        }

        /// <summary>Pretvori route JSON u jedan sortiran spisak stvari za postavljanje.</summary>
        private void BuildItemList()
        {
            float seg = Route.segmentLength, mod = Route.moduleLength;
            foreach (var s in Route.segments)
                items.Add(new Item { model = s.segment, pos = new Vector3(0, s.z, s.y), start = s.y, end = s.y + seg,
                                     ahead = segmentsAhead, segment = s });
            rivers = RouteTerrain.RiverZones(Route);
            foreach (var b in Route.background)
                if (RiverOverlap(b.y, b.y + mod) < 0.35f * mod) // zgrade ne stoje na reci (RouteTerrain)
                    items.Add(new Item { model = b.module, pos = new Vector3(0, 0, b.y), start = b.y, end = b.y + mod,
                                         ahead = backgroundAhead });
            FillMissingSides(mod);
            for (float z = 0; z < Route.lengthMeters; z += mod)
                if (RiverOverlap(z, z + mod) <= 0f) // ispod mosta je reka, ne tlo
                    items.Add(new Item { model = "BG_Ground", pos = new Vector3(0, 0, z), start = z, end = z + mod,
                                         ahead = backgroundAhead });
            foreach (var l in Route.landmarks)
                items.Add(new Item { model = l.name, pos = new Vector3(l.x, PobednikLift(l), l.y), yaw = l.YawDegrees,
                                     start = l.y - l.halfAlong, end = l.y + l.halfAlong, ahead = landmarksAhead });
            // sortiraj po trenutku kad treba da se pojavi (start - ahead)
            items.Sort((a, b) => (a.start - a.ahead).CompareTo(b.start - b.ahead));
        }

        /// <summary>
        /// Za svaki modul (120 m) proveri da li postoje i leva i desna strana. Prazna strana dobija park
        /// (drvored + silueta grada iza) - ne tudje fasade, da ulica ostane prepoznatljiva. Mostovi i reka ostaju otvoreni.
        /// </summary>
        private void FillMissingSides(float mod)
        {
            var have = new HashSet<(int, char)>();
            foreach (var b in Route.background)
            {
                int k = Mathf.RoundToInt(b.y / mod);
                if (b.module.EndsWith("_L")) have.Add((k, 'L'));
                else if (b.module.EndsWith("_R")) have.Add((k, 'R'));
            }
            int slots = Mathf.CeilToInt(Route.lengthMeters / mod);
            for (int k = 0; k < slots; k++)
            {
                float y = k * mod;
                if (RiverOverlap(y, y + mod) > 0f || NearBridge(y, y + mod)) continue;
                foreach (char side in new[] { 'L', 'R' })
                {
                    if (have.Contains((k, side))) continue;
                    string model = "BG_ParkStrip_" + side;
                    items.Add(new Item { model = model, pos = new Vector3(0, 0, y), start = y, end = y + mod, ahead = backgroundAhead });
                }
            }
        }

        /// <summary>Pobednik stoji na vrhu brda Kalemegdan (RiverBanks) kad je na rtu pored reke; inace na tlu.</summary>
        private float PobednikLift(RouteLandmark l)
        {
            if (l.name != "LM_Pobednik" || l.x > -175f) return 0f;
            foreach (var (a, _) in rivers)
                if (l.y > a - 260f && l.y < a + 22f) return RiverBanks.KalemegdanTop;
            return 0f;
        }

        /// <summary>Da li je u opsegu (ili do 60 m od njega) segment mosta.</summary>
        private bool NearBridge(float z0, float z1)
        {
            foreach (var s in Route.segments)
                if (s.segment == "Seg_Bridge" && s.y + Route.segmentLength > z0 - 60f && s.y < z1 + 60f) return true;
            return false;
        }

        private List<(float a, float b)> rivers;

        /// <summary>Koliko metara opsega [z0, z1] lezi iznad reke.</summary>
        private float RiverOverlap(float z0, float z1)
        {
            float sum = 0f;
            foreach (var (a, b) in rivers) sum += Mathf.Max(0f, Mathf.Min(b, z1) - Mathf.Max(a, z0));
            return sum;
        }

        // Prvo postavljanje ide tek u LateUpdate: tada su svi Start-ovi (navijaci, prepreke, zice) vec prijavljeni
        // na OnSegmentSpawned. Ranije je Start ovde dolazio prvi i prvih ~330 m ostajalo bez publike na tribinama.
        private void LateUpdate() => Refresh(session.Distance);

        private void Refresh(float d)
        {
            // dodaj sve sto je uslo u vidno polje ispred trkaca
            while (nextItem < items.Count && items[nextItem].start - items[nextItem].ahead <= d)
            {
                var it = items[nextItem++];
                // posle preskoka napred (snimanje, teleport) stare delove samo preskoci - nisu vise u kadru
                if (it.end < d - keepBehind) continue;
                var prefab = catalog.Get(it.model);
                if (prefab == null) { Debug.LogWarning($"TrackCatalog: nema modela {it.model}"); continue; }
                var go = pool.Get(prefab, it.pos, Quaternion.Euler(0, it.yaw, 0));
                ApplySkyline(go);
                live.Add(new Placed { go = go, end = it.end });
                if (it.segment != null) OnSegmentSpawned?.Invoke(it.segment, go);
            }
            // vrati u pool sve sto je ostalo iza kamere
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (live[i].end < d - keepBehind)
                {
                    pool.Release(live[i].go);
                    live.RemoveAt(i);
                }
            }
        }

        /// <summary>Preskok na drugu distancu (snimanje, teleport): vrati sve u pool i postavi stazu oko tacke.</summary>
        public void ResetTo(float d)
        {
            foreach (var p in live) pool.Release(p.go);
            live.Clear();
            nextItem = 0;
            Refresh(d);
        }

        /// <summary>Visina tla na distanci z (uspon 0 -> 1.5 m, spust 1.5 -> 0 m, inace 0).</summary>
        public float GroundHeightAt(float z)
        {
            if (Route == null) return 0f;
            int i = Mathf.Clamp(Mathf.FloorToInt(z / Route.segmentLength), 0, Route.segments.Length - 1);
            var s = Route.segments[i];
            float t = Mathf.Clamp01((z - s.y) / Route.segmentLength);
            return s.segment switch
            {
                "Seg_Uphill" => 1.5f * t,
                "Seg_Downhill" => 1.5f * (1f - t),
                _ => 0f,
            };
        }

        /// <summary>Segment staze na distanci z.</summary>
        public RouteSegment SegmentAt(float z)
        {
            int i = Mathf.Clamp(Mathf.FloorToInt(z / Route.segmentLength), 0, Route.segments.Length - 1);
            return Route.segments[i];
        }
    }
}
