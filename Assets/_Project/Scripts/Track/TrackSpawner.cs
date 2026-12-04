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

        private void Awake()
        {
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
                items.Add(new Item { model = l.name, pos = new Vector3(l.x, 0, l.y), yaw = l.YawDegrees,
                                     start = l.y - l.halfAlong, end = l.y + l.halfAlong, ahead = landmarksAhead });
            // sortiraj po trenutku kad treba da se pojavi (start - ahead)
            items.Sort((a, b) => (a.start - a.ahead).CompareTo(b.start - b.ahead));
        }

        // gusti gradski blokovi kojima se popunjava strana bez zgrada (OSM tu nije dao nista)
        private static readonly string[] FillerBase = { "BG_Glavna_00", "BG_Nemanjina_02", "BG_Glavna_03", "BG_Nemanjina_04", "BG_Glavna_05", "BG_Nemanjina_00" };

        /// <summary>
        /// Za svaki modul (120 m) proveri da li postoje i leva i desna strana; prazna strana (koja nije iznad reke)
        /// dobija zamenski blok zgrada - da se ne vidi prazno sivo tlo.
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
                if (RiverOverlap(y, y + mod) >= 0.35f * mod) continue;
                foreach (char side in new[] { 'L', 'R' })
                {
                    if (have.Contains((k, side))) continue;
                    string model = FillerBase[k % FillerBase.Length] + "_" + side;
                    items.Add(new Item { model = model, pos = new Vector3(0, 0, y), start = y, end = y + mod, ahead = backgroundAhead });
                }
            }
        }

        private List<(float a, float b)> rivers;

        /// <summary>Koliko metara opsega [z0, z1] lezi iznad reke.</summary>
        private float RiverOverlap(float z0, float z1)
        {
            float sum = 0f;
            foreach (var (a, b) in rivers) sum += Mathf.Max(0f, Mathf.Min(b, z1) - Mathf.Max(a, z0));
            return sum;
        }

        private void Start() => Refresh(session.Distance);

        private void LateUpdate() => Refresh(session.Distance);

        private void Refresh(float d)
        {
            // dodaj sve sto je uslo u vidno polje ispred trkaca
            while (nextItem < items.Count && items[nextItem].start - items[nextItem].ahead <= d)
            {
                var it = items[nextItem++];
                var prefab = catalog.Get(it.model);
                if (prefab == null) { Debug.LogWarning($"TrackCatalog: nema modela {it.model}"); continue; }
                var go = pool.Get(prefab, it.pos, Quaternion.Euler(0, it.yaw, 0));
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
