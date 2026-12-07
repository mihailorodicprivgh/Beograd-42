using UnityEngine;

namespace Beograd42.Track
{
    public enum ObstacleKind
    {
        SlowRunner,   // spori trkac u traci: usporavanje 50% na 1,5 s, ne moze se preskociti
        SpilledWater, // prosuta voda / bacene case: okliznuce, moze se preskociti
        Cone,         // saobracajni cunj (vise se ne postavlja samostalno)
        Barrier,      // ograda "radovi na putu": pad, moze se preskociti
        DogPoop,      // pseci izmet: okliznuce, posle toga ostaje razmazan trag
        Pothole,      // rupa u asfaltu: pad
        OpenManhole,  // otvoren saht bez poklopca: pad
        TrashBags,    // kese sa smecem: saplitanje (usporavanje)
        Scooter,      // bacen trotinet: pad
        Dog,          // pas lutalica pretrcava ulicu: mora da se preskoci
    }

    /// <summary>Prepreka na stazi. Sudar proverava RunnerController (bez fizike, jeftino za WebGL).</summary>
    public class Obstacle : MonoBehaviour
    {
        public ObstacleKind kind;
        public bool jumpable = true;
        [Tooltip("Polovina duzine prepreke po Z (m)")]
        public float depth = 0.3f;
        [Tooltip("Brzina kretanja napred (m/s), samo za sporog trkaca")]
        public float forwardSpeed;
        [Tooltip("Spori trkac krece tek kad mu igrac pridje na ovoliko metara (da ne odluta u druge prepreke)")]
        public float wakeDistance = 40f;
        /// <summary>Kratka "pouka" za HUD kad igrac naleti na prepreku (prljave ulice Beograda).</summary>
        public string lesson;

        // spori trkac se po potrebi skloni ka ivici staze (umesto da nestane pred igracem)
        private float asideX = float.NaN;
        private const float AsideSpeed = 3.5f;
        public bool SteppingAside => !float.IsNaN(asideX);
        public void StepAside(float x) => asideX = x;
        public void ClearAside() => asideX = float.NaN;

        private void Update()
        {
            if (SteppingAside)
            {
                var q = transform.position;
                q.x = Mathf.MoveTowards(q.x, asideX, AsideSpeed * Time.deltaTime);
                transform.position = q;
            }
            if (forwardSpeed <= 0f) return;
            var session = Core.RaceSession.Current;
            if (session == null) return;   // trci od pojavljivanja (ObstacleSpawner ga postavi unazad)
            var p = transform.position + Vector3.forward * (forwardSpeed * Time.deltaTime);
            // spori trkac prati tlo (uspon/spust), da ne propadne u brdo dok trci
            var track = TrackSpawner.Instance;
            if (track != null) p.y += track.GroundHeightAt(p.z) - track.GroundHeightAt(transform.position.z);
            transform.position = p;
        }
    }
}
