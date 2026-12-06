using Beograd42.Config;
using Beograd42.Core;
using Beograd42.Runner.States;
using Beograd42.Track;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Beograd42.Runner
{
    /// <summary>
    /// Trkac: 3 trake (A/D ili strelice), skok (W ili strelica gore), sudari sa preprekama.
    /// Napred se krece automatski; Z pozicija je predjena distanca iz RaceSession.
    /// </summary>
    public class RunnerController : MonoBehaviour
    {
        public RunnerConfig config;
        public TrackSpawner track;
        public ObstacleSpawner obstacles;
        [Tooltip("Vizuelni model (dete), animira se proceduralno dok ne stignu prave animacije")]
        public Transform visual;

        public RunnerStateMachine StateMachine { get; } = new();
        /// <summary>Traka: -1 leva, 0 srednja, 1 desna.</summary>
        public int Lane { get; private set; }
        public bool IsAirborne => jumpTime >= 0f;
        public float JumpHeightNow { get; private set; }
        /// <summary>Broj skokova u trci (statistika i testovi).</summary>
        public int JumpCount { get; private set; }
        /// <summary>Animacije lika (ako model ima Animator); bez njega ostaje proceduralno poskakivanje.</summary>
        public RunnerAnimator Animator { get; private set; }
        /// <summary>Poslednja prepreka u koju je trkac udario (HUD prikazuje njenu "pouku").</summary>
        public Obstacle LastHit { get; private set; }
        /// <summary>A/D ne menjaju traku (npr. dok traje zid, gde se A/D koriste za probijanje).</summary>
        public bool SteerLocked { get; set; }
        /// <summary>Snimanje promotivnog snimka: nema sudara (trkac prolazi kroz prepreke).</summary>
        public static bool Cinematic;
        /// <summary>Bocni pomeraj modela (bez promene trake) - trkac pridje ogradi za bacanje pet.</summary>
        public float VisualOffsetX { get; set; }

        private RaceSession session;
        private float laneX;            // trenutni X (glatki prelaz)
        private float laneVelocity;
        private float jumpTime = -1f;   // < 0 = na zemlji
        private float invulnerable;
        private float runCycle;
        private Renderer[] renderers;

        private void Start()
        {
            session = RaceSession.Current;
            renderers = GetComponentsInChildren<Renderer>();
            Animator = GetComponentInChildren<RunnerAnimator>();
            StateMachine.ChangeState(new RunningState(this));
            // brzina trkaca zavisi od trenutnog stanja (posrtanje, cilj...)
            session.AddSpeedSource(() => StateMachine.Current.SpeedMultiplier);
            session.OnRaceFinished += () => StateMachine.ChangeState(new FinishedState(this));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            ReadInput();
            StateMachine.Tick(dt);

            // bocno: glatko ka centru trake (oko laneChangeTime sekundi)
            float targetX = Lane * config.laneWidth;
            laneX = Mathf.SmoothDamp(laneX, targetX, ref laneVelocity, config.laneChangeTime * 0.5f);

            // skok: parabola visine jumpHeight u trajanju jumpDuration
            JumpHeightNow = 0f;
            if (jumpTime >= 0f)
            {
                jumpTime += dt;
                float t = jumpTime / config.jumpDuration;
                if (t >= 1f)
                {
                    jumpTime = -1f;
                    Vfx.Burst(new Vector3(laneX, transform.position.y, transform.position.z), VfxKind.Dust, 0.45f); // doskok
                }
                else JumpHeightNow = 4f * config.jumpHeight * t * (1f - t);
            }

            float z = session.Distance;
            float ground = track != null ? track.GroundHeightAt(z) : 0f;
            transform.position = new Vector3(laneX, ground + JumpHeightNow, z);

            CheckObstacles();
            UpdateInvulnerability(dt);
            AnimateVisual(dt);
        }

        private void ReadInput()
        {
            if (!session.IsRunning || GamePause.IsPaused) return;
            var state = StateMachine.Current;
            if (state.CanSteer && !SteerLocked)
            {
                if (GameInput.WasPressed(Key.A) || GameInput.WasPressed(Key.LeftArrow)) Lane = Mathf.Max(-1, Lane - 1);
                if (GameInput.WasPressed(Key.D) || GameInput.WasPressed(Key.RightArrow)) Lane = Mathf.Min(1, Lane + 1);
            }
            if (state.CanJump && !IsAirborne && (GameInput.WasPressed(Key.W) || GameInput.WasPressed(Key.UpArrow)))
            {
                jumpTime = 0f;
                JumpCount++;
                Core.AudioManager.Play(Core.Sfx.Jump, 0.7f);
            }
        }

        /// <summary>Sudar: ista traka (po X), preklapanje po Z i trkac nije dovoljno visoko za preskok.</summary>
        private void CheckObstacles()
        {
            if (obstacles == null || invulnerable > 0f || !session.IsRunning || Cinematic) return;
            foreach (var o in obstacles.Active)
            {
                if (!o.enabled) continue; // npr. razmazan trag posle okliznuca
                if (Mathf.Abs(o.transform.position.z - transform.position.z) > config.hitDepth + o.depth) continue;
                if (Mathf.Abs(o.transform.position.x - laneX) > config.laneWidth * 0.45f) continue;
                if (o.jumpable && JumpHeightNow > config.clearHeight) continue;
                Hit(o);
                break;
            }
        }

        private void Hit(Obstacle o)
        {
            invulnerable = config.invulnerableTime;
            LastHit = o;
            Core.AudioManager.PlayObstacleHit(o.kind);
            if (o.kind == ObstacleKind.SlowRunner)
            {
                // obojica reaguju: igrac se trgne i uspori, spori trkac zatetura u stranu
                StateMachine.ChangeState(new StumbleState(this, config.slowRunnerMultiplier, config.slowRunnerDuration, true));
                if (o.TryGetComponent(out Crowd.SlowRunnerVisual sr))
                    sr.Bump(o.transform.position.x >= laneX ? 1f : -1f);
            }
            else if (o.kind == ObstacleKind.TrashBags)
                // kese: saplitanje (trzaj) i usporavanje, trkac moze i dalje da menja traku
                StateMachine.ChangeState(new StumbleState(this, config.stumbleMultiplier, config.stumbleDuration, true));
            else if (Animator != null && (o.kind == ObstacleKind.SpilledWater || o.kind == ObstacleKind.DogPoop))
            {
                // bara / izmet: okliznuce (noge odlete napred, pad na ledja, ustajanje); trkac stoji dok ne ustane
                invulnerable = config.tripDuration + config.invulnerableTime * 0.5f;
                StateMachine.ChangeState(new StumbleState(this, config.tripMultiplier, config.tripDuration, false, StumbleKind.Trip));
            }
            else if (Animator != null)
            {
                // pad i ustajanje (Hit_Knockback -> LayToIdle): trkac stoji dok ne ustane
                invulnerable = config.knockdownDuration + config.invulnerableTime;
                StateMachine.ChangeState(new StumbleState(this, 0f, config.knockdownDuration, false));
            }
            else
                StateMachine.ChangeState(new StumbleState(this, config.stumbleMultiplier, config.stumbleDuration, false));
            HitVfx(o);
            obstacles.NotifyHit(o);
        }

        /// <summary>Efekat sudara po vrsti prepreke: voda prsne, izmet se razleti, ostalo podigne prasinu.</summary>
        private void HitVfx(Obstacle o)
        {
            var p = new Vector3(laneX, transform.position.y + 0.1f, transform.position.z + 0.4f);
            switch (o.kind)
            {
                case ObstacleKind.SpilledWater: Vfx.Burst(p, VfxKind.Splash, 1.2f); break;
                case ObstacleKind.DogPoop: Vfx.Burst(p, VfxKind.Splat, 1f); break;
                case ObstacleKind.SlowRunner: break;
                case ObstacleKind.TrashBags: Vfx.Burst(p, VfxKind.Dust, 0.6f); break;
                default: Vfx.Burst(p, VfxKind.Dust, 1f); break;
            }
        }

        /// <summary>Treperenje modela dok je trkac neranjiv posle sudara.</summary>
        private void UpdateInvulnerability(float dt)
        {
            if (invulnerable <= 0f) return;
            invulnerable -= dt;
            bool visible = invulnerable <= 0f || Mathf.Repeat(invulnerable, 0.16f) > 0.08f;
            foreach (var r in renderers) r.enabled = visible;
        }

        /// <summary>Proceduralna animacija: poskakivanje u ritmu koraka i nagib unapred.</summary>
        private void AnimateVisual(float dt)
        {
            if (visual == null) return;
            if (Animator != null)
            {
                // telo animira Animator; ovde ostaje samo nagib u stranu pri promeni trake
                visual.localPosition = new Vector3(VisualOffsetX, 0f, 0f);   // npr. naginjanje ka ogradi za bacanje pet
                visual.localRotation = Quaternion.Euler(0f, 0f, -laneVelocity * 1.5f);
                return;
            }
            float speed01 = session.CurrentSpeed / Mathf.Max(1f, session.Difficulty.baseSpeed);
            runCycle += dt * 11f * Mathf.Clamp(speed01, 0.3f, 1.5f);
            float bob = IsAirborne || session.IsFinished ? 0f : Mathf.Abs(Mathf.Sin(runCycle)) * 0.12f;
            float lean = session.IsFinished ? 0f : 8f * speed01;
            float tilt = -laneVelocity * 2.5f; // nagib u stranu pri promeni trake
            visual.localPosition = new Vector3(0f, bob, 0f);
            visual.localRotation = Quaternion.Euler(lean, 0f, tilt);
        }

        public void PlayStumble(StumbleKind kind)
        {
            if (Animator != null)
            {
                switch (kind)
                {
                    case StumbleKind.Knockdown: Animator.PlayDown(); break;   // pad na ledja pa ustajanje
                    case StumbleKind.Trip: Animator.PlayTrip(); break;        // saplitanje i kolut napred
                    default: Animator.PlayFlinch(); break;                    // trzaj gornjeg dela tela
                }
                return;
            }
            if (visual != null) visual.localPosition += Vector3.down * (kind == StumbleKind.Bump ? 0.1f : 0.25f);
        }

        /// <summary>Slavlje na cilju: Animator sam prelazi u Finish kad je trka zavrsena.</summary>
        public void PlayCelebrate() { }
    }
}
