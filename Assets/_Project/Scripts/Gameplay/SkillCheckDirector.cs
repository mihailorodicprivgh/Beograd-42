using System;
using System.Collections.Generic;
using Beograd42.Core;
using Beograd42.Runner;
using Beograd42.Runner.States;
using Beograd42.Track;
using UnityEngine;

namespace Beograd42.Gameplay
{
    /// <summary>
    /// Rezija skill check-ova u trci:
    /// - unapred zna gde su punktovi sa vodom (desna traka) i navijacke zone (leva traka) i najavljuje ih
    ///   (ZoneAhead za HUD + oznaka na asfaltu u pravoj traci); check pocinje samo ako je trkac u pravoj traci
    /// - zid (jednom, oko 30. km) i finis oluja (poslednjih ~6% staze)
    /// - dok traje check: usporeno vreme i cutscene kadar kamere (po vrsti check-a)
    /// - voda: posle punjenja trkac pije i baca flasu; iscrpljen trkac (energija 0) hoda
    /// Aktivan je najvise jedan check; HUD slusa CheckStarted i ZoneMissed (Observer).
    /// </summary>
    public class SkillCheckDirector : MonoBehaviour
    {
        public RunnerController runner;
        public TrackSpawner track;
        public EnergySystem energy;
        public WaterCheck water;
        public HighFiveCheck highFive;
        public WallCheck wall;
        public FinishStormCheck finishStorm;
        public CameraFollow cameraFollow;
        [Tooltip("Materijal oznake na asfaltu za punkt sa vodom / navijace")]
        public Material waterMarkerMaterial, fansMarkerMaterial;
        [Tooltip("Od ovog udela staze pocinje finis oluja (isto kao u ObstacleSpawner)")]
        public float finishStormStart = 0.94f;
        [Tooltip("Najmanji razmak izmedju dve navijacke zone sa bacanjem pet (m)")]
        public float fansSpacing = 260f;
        [Tooltip("Koliko unapred se zona najavljuje (m)")]
        public float announceDistance = 160f;
        [Tooltip("Brzina igre tokom skill check-a")]
        [Range(0.05f, 1f)] public float slowMotion = 0.2f;

        public enum ZoneKind { Water, Fans }

        /// <summary>Podrazumevani pocetak finis oluje (udeo staze) i koliko pre nje ne sme biti zona (m).</summary>
        public const float StormStartDefault = 0.94f;
        public const float ZoneStormMargin = 220f;
        [Tooltip("Zid ne krece ako je zona (voda/navijaci) blize od ovoga (m)")]
        public float wallZoneGap = 140f;

        /// <summary>Zona za skill check na stazi: pocinje na Start (z), trazi traku Lane.</summary>
        public class Zone
        {
            public ZoneKind kind;
            public float start;
            public int lane;
            public bool done;
            public GameObject marker;
        }

        public event Action<SkillCheck> CheckStarted;
        /// <summary>Trkac nije bio u pravoj traci kad je naisao na zonu.</summary>
        public event Action<Zone> ZoneMissed;
        public SkillCheck Active { get; private set; }
        /// <summary>Sledeca zona ispred trkaca (ili null) i udaljenost do nje - za HUD najavu.</summary>
        public Zone ZoneAhead { get; private set; }
        public float ZoneAheadDistance { get; private set; }

        private RaceSession session;
        private readonly List<Zone> zones = new();
        private bool wallDone, finishDone;
        private float throwAt = -1f;
        private float fixedDt;

        private void Start()
        {
            session = RaceSession.Current;
            fixedDt = Time.fixedDeltaTime;
            BuildZones();
            water.Completed += ok => { if (ok && runner.Animator != null) { runner.Animator.PlayDrink(); throwAt = 1.7f; } };
            // promasaj u finis oluji: trzaj tela (trake i dalje mogu da se menjaju), usporenje daje sam check
            finishStorm.Completed += ok => { if (!ok && runner.StateMachine.Current is RunningState) runner.StateMachine.ChangeState(new StumbleState(runner, 1f, 0.5f, true)); };

            // VFX za ishode: Savrseno = zlatne iskre oko trkaca, zid = prasina "probijanja", cilj = konfete
            foreach (var c in new SkillCheck[] { water, highFive, wall, finishStorm })
            {
                var check = c;
                if (check == null) continue;
                check.Completed += ok =>
                {
                    var p = runner.transform.position + Vector3.up * 1.1f;
                    if (check.LastResult == SkillResult.Perfect) Vfx.Burst(p, VfxKind.Sparkle, 1.3f);
                    if (ok && check == wall) Vfx.Burst(p + Vector3.forward * 1.2f, VfxKind.Dust, 1.6f);
                    if (ok && check == finishStorm) Vfx.Burst(p + Vector3.forward * 1.5f, VfxKind.Clap, 0.6f);
                };
            }
            session.OnRaceFinished += () =>
            {
                var p = runner.transform.position;
                foreach (var x in new[] { -4f, 4f })
                    Vfx.Burst(new Vector3(x, p.y + 0.5f, p.z + 3f), VfxKind.Confetti, 1.8f);
                Vfx.Burst(p + new Vector3(0f, 4.5f, 2f), VfxKind.Confetti, 2f);
            };
        }

        private void BuildZones() => zones.AddRange(ZonesFor(track.Route, fansSpacing));

        /// <summary>
        /// Zone iz rute: pocetak svakog niza Seg_Water (sto je desno -> desna traka) i Seg_Fans
        /// (tribina je levo -> leva traka; ne cesce od fansSpacing). Koristi i ObstacleSpawner (cista traka pred zonom).
        /// </summary>
        public static List<Zone> ZonesFor(RouteData r, float fansSpacing = 260f)
        {
            var list = new List<Zone>();
            float lastFans = -9999f;
            // poslednjih ~6% (+ rezerva za uvodni kadar) pripada finis oluji - tu nema vode ni bacanja pet
            float lastAllowed = r.lengthMeters * StormStartDefault - ZoneStormMargin;
            for (int i = 0; i < r.segments.Length; i++)
            {
                var s = r.segments[i];
                bool first = i == 0 || r.segments[i - 1].segment != s.segment;
                if (!first || s.y > lastAllowed) continue;
                if (s.segment == "Seg_Water")
                    list.Add(new Zone { kind = ZoneKind.Water, start = s.y + 4f, lane = 1 });
                else if (s.segment == "Seg_Fans" && s.y - lastFans >= fansSpacing)
                {
                    list.Add(new Zone { kind = ZoneKind.Fans, start = s.y + 4f, lane = -1 });
                    lastFans = s.y;
                }
            }
            return list;
        }

        private void Update()
        {
            // pauza: vreme stoji (i usporenje i nerealni tajmeri cekaju)
            if (GamePause.IsPaused) { Time.timeScale = 0f; return; }
            UpdateSlowMotion();
            if (session == null || !session.IsRunning) { ZoneAhead = null; return; }

            if (runner.Animator != null) runner.Animator.Tired = energy != null && energy.IsExhausted;
            if (Active != null && !Active.IsActive) EndCheck();
            // tokom check-a A/D/E sluze check-u, ne menjaju traku; u finis oluji (Space) igrac i dalje vozi trake
            runner.SteerLocked = (Active != null && Active != finishStorm) || hfPending || IntroPlaying;

            if (throwAt > 0f && (throwAt -= Time.deltaTime) <= 0f && runner.Animator != null) runner.Animator.PlayThrow();

            UpdateZones();
            UpdateHighFive();

            // dogadjaji se ne preklapaju: zid samo kad nema zone u blizini i ne traje bacanje pet
            bool zoneNear = ZoneAhead != null && ZoneAheadDistance < wallZoneGap;
            if (!wallDone && Active == null && !hfPending && linger <= 0f && !zoneNear && TryBegin(wall)) wallDone = true;
            UpdateFinishStorm();
        }

        [Tooltip("Pauza izmedju dva brojcanika finis oluje (s)")]
        public float stormGap = 0.45f;
        private float stormWait;

        /// <summary>
        /// Finis oluja: od finishStormStart do cilja krugovi brzih pritisaka (Space) idu jedan za drugim,
        /// bez usporenja i bez cutscene kadra - igrac istovremeno izbegava prepreke.
        /// </summary>
        private void UpdateFinishStorm()
        {
            if (session.Progress < finishStormStart || finishStorm == null) return;
            if (!finishDone)
            {
                // uvodni kadar (srce i adrenalin) tek kad se zavrsi sve ostalo - dogadjaji se ne preklapaju
                if (Active != null || hfPending || linger > 0f) return;
                finishDone = true;
                adrenaline ??= gameObject.AddComponent<AdrenalineCutscene>();
                adrenaline.Play(runner, () => { stormReady = true; stormWait = 0.3f; });
                return;
            }
            if (!stormReady) return;
            if (Active != null) { stormWait = stormGap; return; }
            if ((stormWait -= Time.deltaTime) <= 0f) TryBegin(finishStorm);
        }

        private AdrenalineCutscene adrenaline;
        private bool stormReady;
        private bool IntroPlaying => adrenaline != null && adrenaline.Playing;

        private void UpdateZones()
        {
            float d = session.Distance;
            ZoneAhead = null;
            foreach (var z in zones)
            {
                if (z.done) continue;
                float dist = z.start - d;
                if (dist < -1f)
                {
                    // trkac je stigao do zone
                    z.done = true;
                    if (z.marker != null) Destroy(z.marker); // da se natpis ne vidi otpozadi u cutscene kadru
                    bool inLane = runner.Lane == z.lane;
                    bool began = inLane && TryBegin(z.kind == ZoneKind.Water ? water : highFive);
                    if (!began) ZoneMissed?.Invoke(z);
                    else if (z.kind == ZoneKind.Fans) StartHighFive(z);
                    continue;
                }
                if (dist < announceDistance)
                {
                    if (z.marker == null) z.marker = MakeMarker(z);
                    if (ZoneAhead == null) { ZoneAhead = z; ZoneAheadDistance = dist; }
                }
            }
        }

        // ---------- bacanje pet: navijac pruza ruku, trkac prilazi ogradi, ruke se sretnu (ili promase) ----------
        [Tooltip("Prefab navijaca koji pruza ruku (CrowdSetup.BuildHighFiveFan)")]
        public GameObject highFiveFanPrefab;
        [Tooltip("Koliko metara posle pocetka zone stoji navijac")]
        public float fanAhead = 10f;

        private GameObject fan;
        private Vector3 handPoint;      // gde se ruke srecu
        private float fanZ;
        private bool hfPending, hfContact;
        private float hfAfter;          // posle dodira jos malo kadra (nerealno vreme)

        private void StartHighFive(Zone z)
        {
            float ground = track.GroundHeightAt(z.start);
            fanZ = z.start + fanAhead;
            handPoint = new Vector3(-4.45f, ground + 1.35f, fanZ);
            if (highFiveFanPrefab != null)
            {
                if (fan != null) Destroy(fan);
                fan = Instantiate(highFiveFanPrefab, new Vector3(-5.45f, ground + 0.15f, fanZ), Quaternion.Euler(0f, 90f, 0f));
                if (fan.TryGetComponent(out Crowd.FanReach reach)) reach.Reach = handPoint;
            }
            hfPending = true;
            hfContact = false;
            hfAfter = 0f;
            // kadar: ispred-desno od trkaca, gleda dijagonalno nazad ka ogradi - u kadru su i trkac i ruka navijaca
            if (cameraFollow != null) cameraFollow.SetCutscene(new Vector3(0.4f, 1.5f, 3.6f), new Vector3(-1.5f, 1.3f, 0.9f));
        }

        private void UpdateHighFive()
        {
            if (!hfPending) return;
            float rz = runner.transform.position.z;
            float toFan = fanZ - rz;
            bool hit = highFive.LastResult == SkillResult.Perfect || highFive.LastResult == SkillResult.Good;
            bool decided = !highFive.IsActive;

            // trkac se naginje ka ogradi (bez promene trake) i pruza levu ruku
            float approach = Mathf.Clamp01(1f - (toFan - 1f) / 7f);
            runner.VisualOffsetX = Mathf.Lerp(0f, -1.25f, approach);
            if (runner.Animator != null)
            {
                // promasaj: saka prolazi ispod i pored navijaceve
                var target = decided && !hit ? handPoint + new Vector3(0.45f, -0.4f, 0f) : handPoint;
                runner.Animator.HandTarget = target;
                runner.Animator.HandTargetWeight = Mathf.Clamp01(1f - (toFan - 0.5f) / 4f);
            }

            if (!hfContact && toFan <= 0.3f)
            {
                hfContact = true;
                if (hit)
                {
                    Vfx.Burst(handPoint, VfxKind.Clap, 1.2f);
                    Vfx.Burst(handPoint + new Vector3(-1.5f, 0.6f, 1f), VfxKind.Confetti);
                    highFive.GiveBoost();
                }
                else if (highFive.IsActive) highFive.ForceMiss();   // nije stigao da pritisne pre dodira
            }
            if (hfContact && (hfAfter += Time.unscaledDeltaTime) > 0.7f)
            {
                hfPending = false;
                runner.VisualOffsetX = 0f;
                if (runner.Animator != null) runner.Animator.HandTargetWeight = 0f;
                if (fan != null) Destroy(fan, 4f);
                linger = 0.25f;
            }
        }

        private bool TryBegin(SkillCheck check)
        {
            if (check == null || Active != null) return false;
            if (!check.Begin()) return false;
            Active = check;
            // cutscene kadar po vrsti check-a (pomeraj kamere i tacka gledanja u odnosu na trkaca)
            if (cameraFollow != null && check != finishStorm)   // finis oluja: obican kadar, igrac mora da vidi stazu
            {
                if (check == water) cameraFollow.SetCutscene(new Vector3(-2.2f, 1.5f, 3.4f), new Vector3(1.4f, 1.1f, 0f));
                else if (check == highFive) cameraFollow.SetCutscene(new Vector3(2.4f, 1.6f, 3.0f), new Vector3(-1.8f, 1.3f, 0f));
                else if (check == wall) cameraFollow.SetCutscene(new Vector3(0.7f, 0.9f, 3.6f), new Vector3(0f, 1.2f, 0f));
                else cameraFollow.SetCutscene(new Vector3(3.6f, 1.3f, 1.2f), new Vector3(0f, 1.0f, 1.5f));
            }
            CheckStarted?.Invoke(check);
            return true;
        }

        private void EndCheck()
        {
            // kadar i usporenje traju jos malo, da se vidi ishod (finis oluja nema ni jedno ni drugo)
            if (Active != finishStorm) linger = lingerSeconds;
            Active = null;
        }

        [Tooltip("Koliko cutscene kadar i usporenje traju posle zavrsetka check-a (s, nerealno vreme)")]
        public float lingerSeconds = 1.1f;
        private float linger;

        /// <summary>Usporenje (glatko, po nerealnom vremenu) dok traje check i kratko posle njega.</summary>
        private void UpdateSlowMotion()
        {
            if (linger > 0f && (linger -= Time.unscaledDeltaTime) <= 0f && cameraFollow != null && Active == null && !hfPending)
                cameraFollow.ClearCutscene();
            // bacanje pet: usporeno sve dok se ruke ne sretnu (i malo posle)
            bool slowCheck = Active != null && Active.IsActive && Active != finishStorm;
            float target = slowCheck || linger > 0f || hfPending ? slowMotion : 1f;
            if (IntroPlaying) target = 0.03f;   // uvod u finis: vreme skoro stoji
            if (session != null && session.IsFinished) target = 1f;
            Time.timeScale = Mathf.MoveTowards(Time.timeScale, target, Time.unscaledDeltaTime * 3f);
            Time.fixedDeltaTime = fixedDt * Time.timeScale;
        }

        private void OnDisable()
        {
            Time.timeScale = 1f;
            if (fixedDt > 0f) Time.fixedDeltaTime = fixedDt;
        }

        /// <summary>
        /// Oznaka zone: strelice (sevroni) na asfaltu u pravoj traci, pre zone, + uspravni natpis iznad trake.
        /// </summary>
        private GameObject MakeMarker(Zone z)
        {
            var root = new GameObject(z.kind == ZoneKind.Water ? "Marker_Voda" : "Marker_Navijaci");
            float laneX = z.lane * (runner.config != null ? runner.config.laneWidth : 2.5f);
            float y = track.GroundHeightAt(z.start) + 0.02f;
            root.transform.position = new Vector3(laneX, y, z.start);
            var mat = z.kind == ZoneKind.Water ? waterMarkerMaterial : fansMarkerMaterial;
            // 5 strelica u razmaku od 6 m pre zone, vrh strelice ka napred
            var mesh = ChevronMesh();
            for (int i = 1; i <= 5; i++)
            {
                var c = new GameObject("Chevron", typeof(MeshFilter), typeof(MeshRenderer));
                c.transform.SetParent(root.transform, false);
                c.transform.localPosition = new Vector3(0f, 0f, -i * 6f);
                c.GetComponent<MeshFilter>().sharedMesh = mesh;
                c.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            // svetli prsten na asfaltu tacno na mestu gde trkac treba da bude
            var ring = new GameObject("Ring", typeof(MeshFilter), typeof(MeshRenderer));
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            ring.GetComponent<MeshFilter>().sharedMesh = RingMesh();
            ring.GetComponent<MeshRenderer>().sharedMaterial = mat;
            // veliki "!" koji lebdi iznad tog mesta (stubic + tacka)
            var bang = new GameObject("Bang").transform;
            bang.SetParent(root.transform, false);
            bang.localPosition = new Vector3(0f, 3.0f, 0f);
            // boja zone + crni obrub iza (da se "!" jasno vidi i na nebu)
            Block(bang, mat, new Vector3(0f, 1.7f, 0f), new Vector3(0.65f, 2.2f, 0.3f));
            Block(bang, mat, new Vector3(0f, 0f, 0f), new Vector3(0.68f, 0.68f, 0.3f));
            outline ??= MakeOutlineMat(mat);
            Block(bang, outline, new Vector3(0f, 1.7f, 0.12f), new Vector3(0.9f, 2.45f, 0.2f));
            Block(bang, outline, new Vector3(0f, 0f, 0.12f), new Vector3(0.93f, 0.93f, 0.2f));
            var zm = root.AddComponent<ZoneMarker>();
            zm.bang = bang;
            zm.ring = ring.transform;
            zm.runner = runner.transform;
            return root;
        }

        private static Material outline;

        /// <summary>Crni neosvetljen materijal (kopija materijala oznake, isti shader).</summary>
        private static Material MakeOutlineMat(Material src)
        {
            var m = new Material(src);
            m.SetColor("_BaseColor", new Color(0.05f, 0.05f, 0.07f));
            return m;
        }

        /// <summary>Kocka bez kolajdera (deo znaka "!").</summary>
        private static void Block(Transform parent, Material mat, Vector3 pos, Vector3 size)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(c.GetComponent<Collider>());
            c.transform.SetParent(parent, false);
            c.transform.localPosition = pos;
            c.transform.localScale = size;
            c.GetComponent<MeshRenderer>().sharedMaterial = mat;
            c.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Mesh ring;

        /// <summary>Ravan prsten (unutrasnji 0.75 m, spoljni 1.05 m), lezi na tlu.</summary>
        private static Mesh RingMesh()
        {
            if (ring != null) return ring;
            const int n = 32;
            var v = new Vector3[n * 2];
            var tri = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = d * 0.75f;
                v[i * 2 + 1] = d * 1.05f;
                int j = (i + 1) % n;
                // namotaj odozgo u smeru kazaljke (lice nagore)
                tri[i * 6] = i * 2; tri[i * 6 + 1] = j * 2; tri[i * 6 + 2] = i * 2 + 1;
                tri[i * 6 + 3] = i * 2 + 1; tri[i * 6 + 4] = j * 2; tri[i * 6 + 5] = j * 2 + 1;
            }
            ring = new Mesh { name = "ZoneRing", vertices = v, triangles = tri };
            ring.RecalculateNormals();
            ring.RecalculateBounds();
            return ring;
        }

        private static Mesh chevron;

        /// <summary>Strelica "^" od dve trake (sevron), lezi na tlu, siroka ~1.6 m.</summary>
        private static Mesh ChevronMesh()
        {
            if (chevron != null) return chevron;
            float w = 0.8f, h = 1.0f, t = 0.35f;
            var v = new[]
            {
                new Vector3(-w, 0, 0), new Vector3(-w + t, 0, 0), new Vector3(0, 0, h), new Vector3(0, 0, h + t * 1.2f),
                new Vector3(w, 0, 0), new Vector3(w - t, 0, 0),
            };
            var tri = new[] { 0, 3, 1, 1, 3, 2, 2, 3, 5, 5, 3, 4 };
            chevron = new Mesh { name = "Chevron", vertices = v, triangles = tri };
            chevron.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            chevron.RecalculateBounds();
            return chevron;
        }
    }
}
