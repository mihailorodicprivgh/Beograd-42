namespace Beograd42.Runner
{
    /// <summary>
    /// State patern: trkac je uvek u tacno jednom stanju, a stanje odredjuje brzinu i sta igrac sme da radi.
    /// </summary>
    public abstract class RunnerState
    {
        protected readonly RunnerController runner;
        protected RunnerState(RunnerController runner) => this.runner = runner;

        public virtual string Name => GetType().Name;
        /// <summary>Mnozilac brzine dok je trkac u ovom stanju.</summary>
        public virtual float SpeedMultiplier => 1f;
        /// <summary>Da li igrac sme da menja traku.</summary>
        public virtual bool CanSteer => true;
        /// <summary>Da li igrac sme da skace.</summary>
        public virtual bool CanJump => true;

        public virtual void Enter() { }
        public virtual void Exit() { }
        public virtual void Tick(float dt) { }
    }

    /// <summary>Upravlja prelazima izmedju stanja trkaca.</summary>
    public class RunnerStateMachine
    {
        public RunnerState Current { get; private set; }

        public void ChangeState(RunnerState next)
        {
            Current?.Exit();
            Current = next;
            Current.Enter();
        }

        public void Tick(float dt) => Current?.Tick(dt);
    }
}
