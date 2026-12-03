using UnityEngine;

namespace Beograd42.Config
{
    /// <summary>Podesavanja kretanja trkaca i kazni za sudare (ista za sve tezine).</summary>
    [CreateAssetMenu(fileName = "RunnerConfig", menuName = "Beograd42/Runner Config")]
    public class RunnerConfig : ScriptableObject
    {
        [Header("Trake")]
        [Tooltip("Razmak izmedju centara traka (m)")]
        public float laneWidth = 2.5f;
        [Tooltip("Trajanje prelaska u susednu traku (s)")]
        public float laneChangeTime = 0.15f;

        [Header("Skok")]
        public float jumpHeight = 1.4f;
        public float jumpDuration = 0.65f;
        [Tooltip("Iznad ove visine trkac preskace niske prepreke")]
        public float clearHeight = 0.55f;

        [Header("Sudari")]
        [Tooltip("Spori trkac: mnozilac brzine i trajanje")]
        public float slowRunnerMultiplier = 0.5f;
        public float slowRunnerDuration = 1.5f;
        [Tooltip("Posrtanje (voda, cunj, ivicnjak): mnozilac brzine i trajanje")]
        public float stumbleMultiplier = 0.45f;
        public float stumbleDuration = 1f;
        [Tooltip("Pad sa animacijom (Hit_Knockback + LayToIdle): koliko trkac stoji dok ne ustane (s)")]
        public float knockdownDuration = 1.9f;
        [Tooltip("Okliznuce u bari (Slip_Fall + LayToIdle): koliko traje (s) i mnozilac brzine (0 = trkac stoji)")]
        public float tripDuration = 1.9f;
        public float tripMultiplier = 0f;
        [Tooltip("Neranjivost posle sudara (s)")]
        public float invulnerableTime = 1f;
        [Tooltip("Polovina duzine zone sudara po Z (m)")]
        public float hitDepth = 0.6f;
    }
}
