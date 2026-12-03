using System;
using Beograd42.Core;
using Beograd42.Runner;
using Beograd42.Track;
using UnityEngine;

namespace Beograd42.Gameplay
{
    /// <summary>
    /// Pokrece skill check-ove na pravim mestima staze i povezuje ih sa trkacem:
    /// - voda: na ulasku u deonicu sa punktom (Seg_Water) -> pijenje, pa bacanje flase
    /// - petak: na ulasku u navijacku zonu (Seg_Fans)
    /// - zid: jednom, kad se stigne do km za zid (A/D tada ne menjaju traku)
    /// - finis oluja: jednom, na poslednjih ~6% staze (tu nema prepreka)
    /// Takodje: iscrpljen trkac (energija 0) hoda (Animator Tired).
    /// Aktivan je najvise jedan check; HUD slusa dogadjaj CheckStarted (Observer).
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
        [Tooltip("Od ovog udela staze pocinje finis oluja (isto kao u ObstacleSpawner)")]
        public float finishStormStart = 0.94f;

        /// <summary>Pokrenut je check (HUD ga prikazuje).</summary>
        public event Action<SkillCheck> CheckStarted;
        public SkillCheck Active { get; private set; }

        private RaceSession session;
        private int lastSegment = -1;
        private string lastSegmentName;
        private bool wallDone, finishDone;
        private float throwAt = -1f;
        private float nextHighFive;
        [Tooltip("Najmanji razmak izmedju dva petaka (s)")]
        public float highFiveCooldown = 20f;

        private void Start()
        {
            session = RaceSession.Current;
            water.Completed += ok => { if (ok && runner.Animator != null) { runner.Animator.PlayDrink(); throwAt = 1.7f; } };
        }

        private void Update()
        {
            if (session == null || !session.IsRunning) return;

            if (runner.Animator != null) runner.Animator.Tired = energy != null && energy.IsExhausted;
            if (Active != null && !Active.IsActive) Active = null;
            runner.SteerLocked = Active == wall && wall.IsActive;

            // flasa se baci posle pijenja
            if (throwAt > 0f && (throwAt -= Time.deltaTime) <= 0f && runner.Animator != null) runner.Animator.PlayThrow();

            // ulazak u novi segment staze
            int idx = Mathf.FloorToInt(session.Distance / track.Route.segmentLength);
            if (idx != lastSegment)
            {
                var seg = track.SegmentAt(session.Distance).segment;
                if (seg != lastSegmentName)   // pocetak nove deonice istog tipa, ne svaki segment
                {
                    if (seg == "Seg_Water") TryBegin(water);
                    else if (seg == "Seg_Fans" && Time.time >= nextHighFive && TryBegin(highFive))
                        nextHighFive = Time.time + highFiveCooldown; // navijacke zone su guste pred cilj
                }
                lastSegment = idx;
                lastSegmentName = seg;
            }

            if (!wallDone && Active == null && TryBegin(wall)) wallDone = true;
            if (!finishDone && session.Progress >= finishStormStart)
            {
                if (Active != null && Active != finishStorm) return; // finis ceka da se zavrsi prethodni check
                if (TryBegin(finishStorm)) finishDone = true;
            }
        }

        private bool TryBegin(SkillCheck check)
        {
            if (check == null || Active != null) return false;
            if (!check.Begin()) return false;
            Active = check;
            CheckStarted?.Invoke(check);
            return true;
        }
    }
}
