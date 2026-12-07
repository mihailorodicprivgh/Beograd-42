using System.Collections.Generic;
using Beograd42.Core;
using Beograd42.Runner;
using UnityEngine;

namespace Beograd42.Track
{
    /// <summary>
    /// Postavlja prepreke na obicne segmente staze. Gustina zavisi od tezine (DifficultyConfig) i raste
    /// sa napretkom trke; pred kraj se javljaju i redovi sa dve prepreke. U svakom redu je bar jedna
    /// traka slobodna, a traka za punkt sa vodom / navijace ostaje cista.
    /// </summary>
    public class ObstacleSpawner : MonoBehaviour
    {
        public TrackSpawner track;
        public TrackCatalog catalog;
        [Tooltip("Ista sirina trake kao u RunnerConfig")]
        public float laneWidth = 2.5f;
        [Tooltip("Brzina sporog trkaca (m/s) kad mu se igrac priblizi")]
        public float slowRunnerSpeed = 6f;
        [Tooltip("Rasipanje brzine sporih trkaca (0.3 = od 70% do 130% slowRunnerSpeed)")]
        [Range(0f, 0.6f)] public float slowRunnerSpread = 0.3f;
        private const float SlowRunnerMeetDistance = 40f;
        [Tooltip("Od ovog udela staze pocinje finis oluja: gustina prepreka se vraca na pocetnu")]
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
            ("Obs_SlowRunner", ObstacleKind.SlowRunner, false, 0.3f, 8, null),   // maraton je pun sporih trkaca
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
        [Tooltip("Sansa da prazan red dobije sporog trkaca (vise rekreativaca na stazi u svim tezinama)")]
        [Range(0f, 1f)] public float extraSlowRunnerChance = 0.55f;

        // i kod tribina i punktova sa vodom ima prepreka; traka za zonu ostaje cista (ZoneLaneAt)
        private static readonly HashSet<string> AllowedSegments = new()
            { "Seg_Boulevard", "Seg_Plain", "Seg_Bridge", "Seg_Fans", "Seg_Water", "Seg_Uphill", "Seg_Downhill" };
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
                // cisto i dok traje check (usporeno, trkac stoji u toj traci) i kod bacanja pet (navijac ~10 m dalje)
                if (z > zn.start - zoneClearDistance && z < zn.start + 30f) return zn.lane;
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
            // spori trkaci se ne gomilaju: ako je u susednoj traci vec trkac blizu, ovaj se preskace
            if (kind == ObstacleKind.SlowRunner)
            {
                foreach (var a in active)
                {
                    if (!a.isActiveAndEnabled || a.kind != ObstacleKind.SlowRunner) continue;
                    if (Mathf.Abs(a.transform.position.z - pos.z) > 11f) continue;
                    if (Mathf.Abs(a.transform.position.x - pos.x) > laneWidth * 0.5f) continue;
                    return null;
                }
            }
            // svaki spori trkac ima svoj tempo (rekreativci nisu isti): +-30% oko slowRunnerSpeed
            float runSpeed = kind == ObstacleKind.SlowRunner
                ? slowRunnerSpeed * Mathf.Lerp(1f - slowRunnerSpread, 1f + slowRunnerSpread, (float)rnd.NextDouble())
                : 0f;
            if (kind == ObstacleKind.SlowRunner)
            {
                // spori trkac trci od trenutka kad se pojavi (ranije je stajao u mestu do 40 m ispred igraca).
                // Pomeri ga unazad tako da na planirano mesto stigne kad mu igrac bude 40 m iza - isti raspored
                // traka kao pre, samo sto se vidi kako trci.
                float gap = pos.z - session.Distance - SlowRunnerMeetDistance;
                float playerSpeed = Mathf.Max(1f, session.Difficulty.baseSpeed * session.SpeedRamp);
                if (gap > 0f) pos.z -= gap * runSpeed / playerSpeed;
            }
            // na usponu/spustu tlo nije na 0: prepreka stoji na asfaltu, ne utonula u brdo
            pos.y += track.GroundHeightAt(pos.z);
            var go = pool.Get(prefab, pos, Quaternion.identity);
            if (!go.TryGetComponent(out Obstacle o)) o = go.AddComponent<Obstacle>();
            o.kind = kind;
            o.jumpable = jumpable;
            o.depth = depth;
            o.lesson = lesson;
            o.forwardSpeed = runSpeed;
            o.ClearAside();   // objekat iz poola mozda je ranije bio sklonjen u stranu
            o.enabled = true;
            active.Add(o);
            return o;
        }

        // redovi prepreka unutar segmenta od 30 m (razmak 7,5 m)
        private static readonly float[] Rows = { 4.5f, 12f, 19.5f, 27f };
        [Tooltip("Najmanji razmak izmedju dva reda sa dve prepreke (m)")]
        public float doubleRowSpacing = 14f;
        // pamti se preko granice segmenta, da pravila vaze i izmedju susednih segmenata
        private float lastDoubleZ = -999f, lastSlowZ = -999f, lastSingleZ = -999f;
        private int lastDoubleFree, lastSingleLane;

        /// <summary>
        /// Gustina prepreka (0..1) na udelu staze p: raste od starta do finis oluje (najgusce pred kraj),
        /// a u samoj finis oluji pada nazad na pocetnu - igrac tada lupa Space i istovremeno vozi trake.
        /// </summary>
        public float DensityAt(float p, out bool storm)
        {
            storm = p >= finishStormStart;
            return storm ? 0f : Mathf.Pow(Mathf.Clamp01(p / finishStormStart), session.Difficulty.obstacleRampExponent);
        }

        private void HandleSegment(RouteSegment seg, GameObject segmentObject)
        {
            var cfg = session.Difficulty;
            if (!AllowedSegments.Contains(seg.segment)) return;
            if (seg.index < cfg.safeStartSegments) return;

            float t = DensityAt(seg.y / track.Route.lengthMeters, out bool storm);
            float min = Mathf.Lerp(cfg.obstaclesMin, cfg.obstaclesMinPeak, t);
            float max = Mathf.Lerp(cfg.obstaclesMax, cfg.obstaclesMaxPeak, t);
            int count = Mathf.RoundToInt(Mathf.Lerp(min, max, (float)rnd.NextDouble()));
            float doubleChance = storm ? 0f : Mathf.Lerp(cfg.doubleRowChance, cfg.doubleRowChancePeak, t);

            // koji redovi dobijaju prepreku: nasumicnih min(count, 4); visak preko 4 postaje dupli red
            var order = new List<int> { 0, 1, 2, 3 };
            for (int i = order.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            var used = new bool[Rows.Length];
            for (int i = 0; i < Mathf.Min(count, Rows.Length); i++) used[order[i]] = true;
            int extra = Mathf.Max(0, count - Rows.Length);

            // pas lutalica: samo na ulici (na mostu nema zgrada iza kojih bi se krio), umesto treceg reda
            bool dog = !storm && seg.segment != "Seg_Bridge" && rnd.NextDouble() < dogChance && ZoneLaneAt(seg.y + Rows[2]) == NoZone;
            if (dog) used[2] = false;

            for (int i = 0; i < Rows.Length; i++)
            {
                float z = seg.y + Rows[i];
                int keep = ZoneLaneAt(z);   // pred punktom sa vodom / navijacima ta traka ostaje cista
                if (!used[i])
                {
                    // prazan red: cesto samo spori trkac (gomila rekreativaca), ali ne pored psa i ne odmah posle duplog reda
                    bool besideDog = dog && i >= 1;
                    if (!besideDog && rnd.NextDouble() < extraSlowRunnerChance && z - lastDoubleZ >= 9f)
                    {
                        int sl = rnd.Next(-1, 2);
                        if (sl == keep) sl = 0;
                        if (sl != keep)
                        {
                            var st = Types[0];
                            lastSlowZ = z;
                            Spawn(st.model, new Vector3(sl * laneWidth, seg.z, z), st.kind, st.jumpable, st.depth, st.lesson);
                        }
                    }
                    continue;
                }
                bool nearDog = dog && (i == 1 || i == 3);
                // dupli red (jedna slobodna traka) - nikad odmah posle drugog duplog reda, ni ispred sporog trkaca
                // (on krene napred kad mu se pridje i mogao bi da zatvori slobodnu traku)
                bool wantDouble = extra > 0 || rnd.NextDouble() < doubleChance;
                bool canDouble = !nearDog && z - lastDoubleZ >= doubleRowSpacing && z - lastSlowZ >= 12f;
                if (wantDouble && canDouble)
                {
                    if (extra > 0) extra--;
                    int free = keep != NoZone ? keep : rnd.Next(-1, 2);
                    // slobodna traka ne sme biti ona koju je zatvarao red neposredno pre (nema vremena za dve promene)
                    if (keep == NoZone && z - lastSingleZ < 9f && free == lastSingleLane) free = free == 0 ? (rnd.Next(2) == 0 ? -1 : 1) : 0;
                    for (int lane = -1; lane <= 1; lane++)
                        if (lane != free) SpawnRow(z, lane, seg.z, allowSlow: false);
                    lastDoubleZ = z;
                    lastDoubleFree = free;
                    continue;
                }

                int l = rnd.Next(-1, 2);
                if (l == keep) l = 0;
                // odmah posle duplog reda ne zatvaraj njegovu slobodnu traku
                if (z - lastDoubleZ < 9f && l == lastDoubleFree) l = l == 0 ? (keep == 1 ? -1 : 1) : 0;
                SpawnRow(z, l, seg.z, allowSlow: true);
                lastSingleZ = z;
                lastSingleLane = l;
            }

            if (dog)
            {
                var o = Spawn(DogModel, new Vector3(0f, seg.z, seg.y + Rows[2]), ObstacleKind.Dog, true, 0.2f,
                    "Psi lutalice i dalje trce ulicama.");
                if (o != null)
                {
                    if (!o.TryGetComponent(out StrayDog d)) d = o.gameObject.AddComponent<StrayDog>();
                    d.Init(rnd.Next(2) == 0 ? -1 : 1);
                }
            }
        }

        /// <summary>Jedna prepreka nasumicne vrste u traci lane na distanci z.</summary>
        private void SpawnRow(float z, int lane, float height, bool allowSlow)
        {
            int k = PickType();
            while (!allowSlow && Types[k].kind == ObstacleKind.SlowRunner) k = PickType();
            var t = Types[k];
            if (t.kind == ObstacleKind.SlowRunner) lastSlowZ = z;
            Spawn(t.model, new Vector3(lane * laneWidth, height, z), t.kind, t.jumpable, t.depth, t.lesson);
        }

        /// <summary>Sudar: izmet se posle okliznuca razmaze po asfaltu (zamena modela tragom).</summary>
        public void NotifyHit(Obstacle o)
        {
            HitCount++;
            if (o.kind != ObstacleKind.DogPoop) return;
            var sp = o.transform.position;
            sp.y -= track.GroundHeightAt(sp.z);   // Spawn ponovo dodaje visinu tla
            var smear = Spawn(SmearModel, sp, ObstacleKind.DogPoop, true, 0f, null);
            if (smear != null) smear.enabled = false; // trag vise nije prepreka (depth 0 + ugasen)
            active.Remove(o);
            pool.Release(o.gameObject);
        }

        [Tooltip("Do ovoliko metara ispred igraca se trazi zid bez prolaza (spori trkac se tada skloni u stranu)")]
        public float mercyWindow = 50f;
        /// <summary>Koliko puta je spori trkac morao da se skloni (dijagnostika balansa).</summary>
        public static int TotalMercyRemovals;

        /// <summary>
        /// Garancija prolaza: spojevi duplih redova i sporih trkaca umeju da zatvore sve tri trake.
        /// U tom slucaju se uklanja prepreka koja igracu najvise smeta (u njegovoj traci, ako tu postoji).
        /// </summary>
        private void Mercy(float d)
        {
            // Pravi zid = sve tri trake zauzete u uskom pojasu (wallBand), i bar jedna prepreka je spori trkac
            // (staticne prepreke spawner vec rasporedjuje sa slobodnom trakom). Nista se ne brise pred igracem:
            // spori trkac se skloni ka ivici staze, sto izgleda prirodno.
            foreach (var a in active)
            {
                if (!a.isActiveAndEnabled || a.kind != ObstacleKind.SlowRunner || a.SteppingAside) continue;
                float az = a.transform.position.z - d;
                if (az < 6f || az > mercyWindow) continue;
                int aLane = LaneOf(a);
                if (aLane == NoLane) continue;
                var blocked = new bool[3];
                blocked[aLane + 1] = true;
                foreach (var o in active)
                {
                    if (o == a || !o.isActiveAndEnabled || o.SteppingAside) continue;
                    if (Mathf.Abs(o.transform.position.z - a.transform.position.z) > wallBand) continue;
                    int l = LaneOf(o);
                    if (l != NoLane) blocked[l + 1] = true;
                }
                if (!(blocked[0] && blocked[1] && blocked[2])) continue;
                TotalMercyRemovals++;
                a.StepAside(CurbX(aLane));
                return;   // jedan po frejmu je dovoljno
            }
        }

        private const int NoLane = 99;
        [Tooltip("Sirina pojasa (m) u kom tri zauzete trake cine zid bez prolaza")]
        public float wallBand = 7f;

        /// <summary>Traka prepreke (-1/0/1) ili NoLane ako je van traka (npr. sklonjena na ivicu).</summary>
        private int LaneOf(Obstacle o)
        {
            float lx = o.transform.position.x / laneWidth;
            if (Mathf.Abs(lx) > 1.3f) return NoLane;
            return Mathf.Clamp(Mathf.RoundToInt(lx), -1, 1);
        }

        /// <summary>X ivice staze na koju se trkac iz trake lane sklanja (srednja traka bira stranu nasumicno).</summary>
        private float CurbX(int lane)
        {
            int side = lane != 0 ? lane : (rnd.Next(2) == 0 ? -1 : 1);
            return side * laneWidth * 1.6f;
        }

        /// <summary>
        /// Skill check zona mora da bude dostupna: spori trkaci (koji se pomeraju) umeju da uđu u njenu traku
        /// bas kad igrac treba tamo da pređe. Zato se iz trake zone uklanja sve sto se tu nadje pre izazova.
        /// </summary>
        private void ZoneGuard(float d)
        {
            zones ??= Gameplay.SkillCheckDirector.ZonesFor(track.Route);
            foreach (var zn in zones)
            {
                if (zn.done) continue;
                if (zn.start < d - 10f) continue;
                if (zn.start > d + 60f) break;
                for (int i = active.Count - 1; i >= 0; i--)
                {
                    var o = active[i];
                    // samo spori trkaci (oni ulecu u traku zone); skloni se ka ivici, ne nestaje
                    if (!o.isActiveAndEnabled || o.kind != ObstacleKind.SlowRunner || o.SteppingAside) continue;
                    float z = o.transform.position.z;
                    if (z < zn.start - zoneClearDistance || z > zn.start + 32f) continue;
                    if (LaneOf(o) != zn.lane) continue;
                    TotalMercyRemovals++;
                    o.StepAside(CurbX(zn.lane));
                }
            }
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
            ZoneGuard(d);
            Mercy(d);
        }
    }
}
