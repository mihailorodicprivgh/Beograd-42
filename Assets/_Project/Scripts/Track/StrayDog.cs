using Beograd42.Runner;
using UnityEngine;

namespace Beograd42.Track
{
    /// <summary>
    /// Pas lutalica: ceka skriven iza ivice zgrada (|x| ~ 11 m) i istrci popreko preko ulice.
    /// Putanja je vezana za trkaca: X psa se svaki frejm racuna iz udaljenosti do trkaca, tako da
    /// pas stigne u trkacevu traku tacno kad trkac stigne do njega (i ako promeni traku ili uspori).
    /// Zato udarac nije slucajan: ili preskocis psa, ili te obori.
    /// Kretanje i poskakivanje su proceduralni (pomeranje celog modela), bez animacije kostiju.
    /// </summary>
    public class StrayDog : MonoBehaviour
    {
        public float speed = 7f;
        [Tooltip("Strana sa koje izlazi: -1 levo, +1 desno")]
        public int fromSide = 1;
        public float startX = 11f;

        private static readonly int RunHash = Animator.StringToHash("Run");
        private Animator anim;
        private RunnerController rc;
        private Obstacle obstacle;
        private Transform runner;
        private bool passed;
        private float bobPhase;
        private float baseY;

        public void Init(int side)
        {
            fromSide = side;
            passed = false;
            bobPhase = 0f;
            var p = transform.position;
            baseY = p.y;
            transform.position = new Vector3(side * startX, p.y, p.z);
            // model trci u +X, pa se okrece ka suprotnoj strani ulice
            transform.rotation = Quaternion.Euler(0f, side > 0 ? 180f : 0f, 0f);
            obstacle = GetComponent<Obstacle>();
            anim = GetComponentInChildren<Animator>();
            if (rc == null) rc = FindFirstObjectByType<RunnerController>();
            if (rc != null) runner = rc.transform;
        }

        private void Update()
        {
            var session = Core.RaceSession.Current;
            if (session == null || runner == null) return;
            var p = transform.position;
            float dz = p.z - runner.position.z;
            float before = p.x;

            if (!passed && dz > 0f)
            {
                // tacka na putanji koja pogadja trkacevu traku u trenutku susreta
                float runnerSpeed = Mathf.Max(session.CurrentSpeed, 0.5f);
                float target = runner.position.x + fromSide * speed * dz / runnerSpeed;
                // pas ne ide unazad: samo napreduje ka suprotnoj strani, i ne izlazi iz zaklona pre vremena
                float want = fromSide > 0 ? Mathf.Min(p.x, Mathf.Min(startX, target)) : Mathf.Max(p.x, Mathf.Max(-startX, target));
                // kad trkac promeni traku, cilj skoci za sirinu trake: pas ga sustize brzim trkom, bez teleportovanja
                p.x = Mathf.MoveTowards(p.x, want, speed * 2.5f * Time.deltaTime);
                if (rc != null && rc.LastHit == obstacle) passed = true; // oborio je trkaca: ne udara ga ponovo
            }
            else
            {
                passed = true; // trkac je prosao (preskocio ili pao): pas nastavlja dalje i bezi sa ulice
                if (Mathf.Abs(p.x) < startX + 2f) p.x -= fromSide * speed * Time.deltaTime;
            }

            bool moving = !Mathf.Approximately(before, p.x);
            if (anim != null) anim.SetBool(RunHash, moving); // Idle u zaklonu, Gallop dok pretrcava
            else if (moving)
            {
                bobPhase += Time.deltaTime * 18f;
                p.y = baseY + Mathf.Abs(Mathf.Sin(bobPhase)) * 0.12f; // rezerva bez Animatora: poskakivanje
            }
            transform.position = p;
        }
    }
}
