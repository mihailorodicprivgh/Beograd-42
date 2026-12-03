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

        // modeli iz Blendera -> vrsta prepreke, tezina (koliko cesto), "pouka" za HUD.
        // Vecina prepreka prikazuje koliko su beogradske ulice neociscene cak i na dan maratona.
        private static readonly (string model, ObstacleKind kind, bool jumpable, float depth, int weight, string lesson)[] Types =
        {
            ("Obs_SlowRunner", ObstacleKind.SlowRunner, false, 0.3f, 3, null),
            ("Obs_Cups", ObstacleKind.SpilledWater, true, 0.9f, 2, "Prosute case niko ne kupi..."),
            ("Obs_DogPoop", ObstacleKind.DogPoop, true, 0.3f, 3, "Neko nije pokupio za svojim psom!"),
            ("Obs_Pothole", ObstacleKind.Pothole, true, 0.75f, 2, "Rupa u asfaltu - jos od prosle godine."),
            ("Obs_Manhole", ObstacleKind.OpenManhole, true, 0.5f, 1, "Saht bez poklopca. Opet."),
            ("Obs_TrashBags", ObstacleKind.TrashBags, true, 0.5f, 2, "Smece nije odneto ni za maraton."),
            ("Obs_Scooter", ObstacleKind.Scooter, true, 0.3f, 2, "Trotinet bacen nasred ulice."),
            ("Obs_Barrier", ObstacleKind.Barrier, true, 0.15f, 1, "Radovi na putu - kao i uvek."),
        };
        private const string SmearModel = "Obs_PoopSmear";
        private const string DogModel = "Obs_Dog";
        [Tooltip("Sansa da na obicnom segmentu (ne na mostu) istrci pas lutalica")]
        [Range(0f, 1f)] public float dogChance = 0.12f;

        private static readonly HashSet<string> AllowedSegments = new() { "Seg_Boulevard", "Seg_Plain", "Seg_Bridge" };
        private int totalWeight;

        private void Awake()
        {
            session = FindFirstObjectByType<RaceSession>();
            pool = new ObjectPool(transform);
            rnd = new System.Random(42);
            foreach (var t in Types) totalWeight += t.weight;
            track.OnSegmentSpawned += HandleSegment;
        }

        private const int NoZone = 99;
        [Tooltip("Koliko metara pre zone (voda/navijaci) traka za tu zonu ostaje bez prepreka")]
        public float zoneClearDistance = 45f;
        private List<Gameplay.SkillCheckDirector.Zone> zones;

        /// <summary>Traka koja mora ostati cista na distanci z (ili NoZone).</summary>
        private int ZoneLaneAt(float z)
        {
            zones ??= Gameplay.SkillCheckDirector.ZonesFor(track.Route);
            foreach (var zn in zones)
                if (z > zn.start - zoneClearDistance && z < zn.start + 6f) return zn.lane;
            return NoZone;
        }

        private int PickType()
        {
            int r = rnd.Next(totalWeight);
            for (int i = 0; i < Types.Length; i++)
            {
                r -= Types[i].weight;
                if (r < 0) return i;
            }
            return 0;
        }

        private Obstacle Spawn(string model, Vector3 pos, ObstacleKind kind, bool jumpable, float depth, string lesson)
        {
            var prefab = catalog.Get(model);
            if (prefab == null) return null;
            var go = pool.Get(prefab, pos, Quaternion.identity);
            if (!go.TryGetComponent(out Obstacle o)) o = go.AddComponent<Obstacle>();
            o.kind = kind;
            o.jumpable = jumpable;
            o.depth = depth;
            o.lesson = lesson;
            o.forwardSpeed = kind == ObstacleKind.SlowRunner ? slowRunnerSpeed : 0f;
            o.enabled = true;
            active.Add(o);
            return o;
        }

        private void HandleSegment(RouteSegment seg, GameObject segmentObject)
        {
            var cfg = session.Difficulty;
            if (!AllowedSegments.Contains(seg.segment)) return;
            if (seg.index < cfg.safeStartSegments) return;
            if (seg.y / track.Route.lengthMeters >= finishStormStart) return;

            int count = rnd.Next(cfg.obstaclesMin, cfg.obstaclesMax + 1);
            float[] rows = { 7f, 15f, 23f };
            // pas lutalica: samo na ulici (na mostu nema zgrada iza kojih bi se krio), umesto jednog reda prepreka
            bool dog = seg.segment != "Seg_Bridge" && rnd.NextDouble() < dogChance && ZoneLaneAt(seg.y + rows[1]) == NoZone;
            for (int i = 0; i < count && i < rows.Length; i++)
            {
                if (dog && i == 1) continue;
                int lane = rnd.Next(-1, 2); // jedna prepreka po redu = uvek dve slobodne trake
                // pred punktom sa vodom / navijacima traka u koju igrac mora da predje ostaje cista
                int keep = ZoneLaneAt(seg.y + rows[i]);
                if (lane == keep) lane = 0; // pomeri prepreku u srednju traku
                var t = Types[PickType()];
                Spawn(t.model, new Vector3(lane * laneWidth, seg.z, seg.y + rows[i]), t.kind, t.jumpable, t.depth, t.lesson);
            }
            if (dog)
            {
                var o = Spawn(DogModel, new Vector3(0f, seg.z, seg.y + rows[1]), ObstacleKind.Dog, true, 0.2f,
                    "Psi lutalice i dalje trce ulicama.");
                if (o != null)
                {
                    if (!o.TryGetComponent(out StrayDog d)) d = o.gameObject.AddComponent<StrayDog>();
                    d.Init(rnd.Next(2) == 0 ? -1 : 1);
                }
            }
        }

        /// <summary>Sudar: izmet se posle okliznuca razmaze po asfaltu (zamena modela tragom).</summary>
        public void NotifyHit(Obstacle o)
        {
            HitCount++;
            if (o.kind != ObstacleKind.DogPoop) return;
            var smear = Spawn(SmearModel, o.transform.position, ObstacleKind.DogPoop, true, 0f, null);
            if (smear != null) smear.enabled = false; // trag vise nije prepreka (depth 0 + ugasen)
            active.Remove(o);
            pool.Release(o.gameObject);
        }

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
