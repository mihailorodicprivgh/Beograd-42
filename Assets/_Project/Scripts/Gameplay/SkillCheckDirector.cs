using System;
using System.Collections.Generic;
using Beograd42.Core;
using Beograd42.Runner;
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
        [Tooltip("Najmanji razmak izmedju dve navijacke zone sa petakom (m)")]
        public float fansSpacing = 260f;
        [Tooltip("Koliko unapred se zona najavljuje (m)")]
        public float announceDistance = 160f;
        [Tooltip("Brzina igre tokom skill check-a")]
        [Range(0.05f, 1f)] public float slowMotion = 0.2f;

        public enum ZoneKind { Water, Fans }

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
            for (int i = 0; i < r.segments.Length; i++)
            {
                var s = r.segments[i];
                bool first = i == 0 || r.segments[i - 1].segment != s.segment;
                if (!first) continue;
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
            UpdateSlowMotion();
            if (session == null || !session.IsRunning) { ZoneAhead = null; return; }

            if (runner.Animator != null) runner.Animator.Tired = energy != null && energy.IsExhausted;
            if (Active != null && !Active.IsActive) EndCheck();
            runner.SteerLocked = Active != null; // tokom check-a A/D/E sluze check-u, ne menjaju traku

            if (throwAt > 0f && (throwAt -= Time.deltaTime) <= 0f && runner.Animator != null) runner.Animator.PlayThrow();

            UpdateZones();

            if (!wallDone && Active == null && TryBegin(wall)) wallDone = true;
            if (!finishDone && session.Progress >= finishStormStart && Active == null && TryBegin(finishStorm)) finishDone = true;
        }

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
                    continue;
                }
                if (dist < announceDistance)
                {
                    if (z.marker == null) z.marker = MakeMarker(z);
                    // natpis iznad trake se sklanja kad je trkac blizu (inace preko celog ekrana)
                    var label = z.marker.transform.Find("Label");
                    if (label != null) label.gameObject.SetActive(dist > 18f);
                    if (ZoneAhead == null) { ZoneAhead = z; ZoneAheadDistance = dist; }
                }
            }
        }

        private bool TryBegin(SkillCheck check)
        {
            if (check == null || Active != null) return false;
            if (!check.Begin()) return false;
            Active = check;
            // cutscene kadar po vrsti check-a (pomeraj kamere i tacka gledanja u odnosu na trkaca)
            if (cameraFollow != null)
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
            Active = null;
            linger = lingerSeconds; // kadar i usporenje traju jos malo, da se vidi ishod
        }

        [Tooltip("Koliko cutscene kadar i usporenje traju posle zavrsetka check-a (s, nerealno vreme)")]
        public float lingerSeconds = 1.1f;
        private float linger;

        /// <summary>Usporenje (glatko, po nerealnom vremenu) dok traje check i kratko posle njega.</summary>
        private void UpdateSlowMotion()
        {
            if (linger > 0f && (linger -= Time.unscaledDeltaTime) <= 0f && cameraFollow != null && Active == null)
                cameraFollow.ClearCutscene();
            float target = (Active != null && Active.IsActive) || linger > 0f ? slowMotion : 1f;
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
            // natpis iznad trake (svetski Canvas, uvek okrenut ka kameri - kamera je iza trkaca, gleda u +Z)
            var label = new GameObject("Label", typeof(Canvas));
            label.transform.SetParent(root.transform, false);
            label.transform.localPosition = new Vector3(0f, 3.2f, -2f);
            label.transform.localScale = Vector3.one * 0.012f;
            var canvas = label.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            ((RectTransform)label.transform).sizeDelta = new Vector2(420, 160);
            var txt = new GameObject("Text", typeof(RectTransform), typeof(UnityEngine.UI.Text), typeof(UnityEngine.UI.Outline));
            txt.transform.SetParent(label.transform, false);
            var rt = (RectTransform)txt.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var t = txt.GetComponent<UnityEngine.UI.Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = 72;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.text = z.kind == ZoneKind.Water ? "VODA\n▼" : "PETAK\n▼";
            t.color = mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
            txt.GetComponent<UnityEngine.UI.Outline>().effectColor = Color.black;
            return root;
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
