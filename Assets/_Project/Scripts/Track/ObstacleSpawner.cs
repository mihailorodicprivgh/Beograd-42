using System.Collections.Generic;
using Beograd42.Core;
using UnityEngine;

namespace Beograd42.Track
{
    /// <summary>
    /// Postavlja prepreke na obicne segmente staze (gustina po tezini iz DifficultyConfig).
    /// U svakom redu prepreka je bar jedna traka slobodna, a punkt sa vodom i navijacka zona ostaju cisti.
    /// </summary>
    public class ObstacleSpawner : MonoBehaviour
    {
        public TrackSpawner track;
        public TrackCatalog catalog;
        [Tooltip("Ista sirina trake kao u RunnerConfig")]
        public float laneWidth = 2.5f;
        [Tooltip("Brzina sporog trkaca (m/s) kad mu se igrac priblizi")]
        public float slowRunnerSpeed = 2f;
        [Tooltip("Od ovog udela staze pocinje finis oluja: tu nema prepreka")]
        public float finishStormStart = 0.94f;

        public IReadOnlyList<Obstacle> Active => active;
        public int HitCount { get; private set; }

        private readonly List<Obstacle> active = new();
        private ObjectPool pool;
        private RaceSession session;
        private System.Random rnd;

        // modeli iz Blendera -> vrsta prepreke
        private static readonly (string model, ObstacleKind kind, bool jumpable, float depth)[] Types =
        {
            ("Obs_SlowRunner", ObstacleKind.SlowRunner, false, 0.3f),
            ("Obs_Cups", ObstacleKind.SpilledWater, true, 0.9f),
            ("Obs_Cone", ObstacleKind.Cone, true, 0.3f),
            ("Obs_Barrier", ObstacleKind.Barrier, true, 0.15f),
        };

        private static readonly HashSet<string> AllowedSegments = new() { "Seg_Boulevard", "Seg_Plain", "Seg_Bridge" };

        private void Awake()
        {
            session = FindFirstObjectByType<RaceSession>();
            pool = new ObjectPool(transform);
            rnd = new System.Random(42);
            track.OnSegmentSpawned += HandleSegment;
        }

        private void HandleSegment(RouteSegment seg, GameObject segmentObject)
        {
            var cfg = session.Difficulty;
            if (!AllowedSegments.Contains(seg.segment)) return;
            if (seg.index < cfg.safeStartSegments) return;
            if (seg.y / track.Route.lengthMeters >= finishStormStart) return;

            int count = rnd.Next(cfg.obstaclesMin, cfg.obstaclesMax + 1);
            float[] rows = { 7f, 15f, 23f };
            for (int i = 0; i < count && i < rows.Length; i++)
            {
                int lane = rnd.Next(-1, 2); // jedna prepreka po redu = uvek dve slobodne trake
                var t = Types[rnd.Next(Types.Length)];
                var prefab = catalog.Get(t.model);
                if (prefab == null) continue;
                var pos = new Vector3(lane * laneWidth, seg.z, seg.y + rows[i]);
                var go = pool.Get(prefab, pos, Quaternion.identity);
                if (!go.TryGetComponent(out Obstacle o)) o = go.AddComponent<Obstacle>();
                o.kind = t.kind;
                o.jumpable = t.jumpable;
                o.depth = t.depth;
                o.forwardSpeed = t.kind == ObstacleKind.SlowRunner ? slowRunnerSpeed : 0f;
                active.Add(o);
            }
        }

        public void NotifyHit(Obstacle o) => HitCount++;

        private void LateUpdate()
        {
            // prepreke koje su ostale iza trkaca vracaju se u pool
            float d = session.Distance;
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i].transform.position.z < d - 15f)
                {
                    pool.Release(active[i].gameObject);
                    active.RemoveAt(i);
                }
            }
        }
    }
}
