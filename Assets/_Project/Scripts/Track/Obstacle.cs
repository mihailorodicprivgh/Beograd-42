using UnityEngine;

namespace Beograd42.Track
{
    public enum ObstacleKind
    {
        SlowRunner,   // spori trkac u traci: usporavanje 50% na 1,5 s, ne moze se preskociti
        SpilledWater, // prosuta voda / bacene case: posrtanje, moze se preskociti
        Cone,         // saobracajni cunj: posrtanje, moze se preskociti
        Barrier,      // ivicnjak / barijera: posrtanje, moze se preskociti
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

        private void Update()
        {
            if (forwardSpeed <= 0f) return;
            var session = Core.RaceSession.Current;
            if (session == null || transform.position.z - session.Distance > wakeDistance) return;
            transform.position += Vector3.forward * (forwardSpeed * Time.deltaTime);
        }
    }
}
