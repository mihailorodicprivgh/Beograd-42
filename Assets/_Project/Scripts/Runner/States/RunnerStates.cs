namespace Beograd42.Runner.States
{
    /// <summary>Normalno trcanje: puna brzina, slobodno menjanje traka i skok.</summary>
    public class RunningState : RunnerState
    {
        public RunningState(RunnerController runner) : base(runner) { }
    }

    /// <summary>
    /// Posrtanje ili usporavanje posle sudara: brzina je smanjena odredjeno vreme, pa se trkac vraca u Running.
    /// Isto stanje sluzi i za sudar sa sporim trkacem (drugi mnozilac i trajanje).
    /// </summary>
    /// <summary>Vrsta sudara (odredjuje animaciju).</summary>
    public enum StumbleKind
    {
        Bump,      // spori trkac: trzaj gornjeg dela tela
        Trip,      // bara/prosuta voda: saplitanje i kotrljanje napred
        Knockdown, // cunj/barijera: pad na ledja pa ustajanje
    }

    public class StumbleState : RunnerState
    {
        private readonly float multiplier;
        private readonly bool canSteer;
        private readonly StumbleKind kind;
        private float remaining;

        public StumbleState(RunnerController runner, float multiplier, float duration, bool canSteer,
            StumbleKind kind = StumbleKind.Knockdown)
            : base(runner)
        {
            this.multiplier = multiplier;
            this.canSteer = canSteer;
            this.kind = canSteer ? StumbleKind.Bump : kind;
            remaining = duration;
        }

        public override float SpeedMultiplier => multiplier;
        public override bool CanSteer => canSteer;
        public override bool CanJump => false;

        public override void Enter() => runner.PlayStumble(kind);

        public override void Tick(float dt)
        {
            remaining -= dt;
            if (remaining <= 0f) runner.StateMachine.ChangeState(new RunningState(runner));
        }
    }

    /// <summary>Trkac je presao cilj: stoji i slavi, kontrole su iskljucene.</summary>
    public class FinishedState : RunnerState
    {
        public FinishedState(RunnerController runner) : base(runner) { }
        public override float SpeedMultiplier => 0f;
        public override bool CanSteer => false;
        public override bool CanJump => false;
        public override void Enter() => runner.PlayCelebrate();
    }
}
