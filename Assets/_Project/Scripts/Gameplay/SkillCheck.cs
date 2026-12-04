using System;
using Beograd42.Config;
using Beograd42.Core;
using UnityEngine;

namespace Beograd42.Gameplay
{
    /// <summary>Ishod skill check-a (HUD prikazuje "Savrseno!", "Dobro!" ili "Promasaj").</summary>
    public enum SkillResult { None, Perfect, Good, Miss }

    /// <summary>
    /// TEMPLATE METHOD obrazac: Begin() uvek prolazi isti fiksni tok, a podklase popunjavaju korake.
    /// 1) OnPrepare()  - priprema stanja podklase
    /// 2) PromptShown(textSr) - HUD prikazuje tekst (srpski)
    /// 3) prozor tajminga (WindowSeconds), svaki frejm EvaluateInput()
    /// 4) OnSuccess() ili OnFail()
    /// 5) Completed(success) - HUD/sesija reaguju
    /// Podklase NE zovu Completed same i ne diraju tajming - samo EvaluateInput/OnSuccess/OnFail
    /// (i FailNow() kad igrac promasi pre isteka prozora).
    /// </summary>
    public abstract class SkillCheck : MonoBehaviour
    {
        [Tooltip("Ako je prazno, koristi se RaceSession.Current")]
        public RaceSession session;
        [Tooltip("Ako je prazno, trazi se EnergySystem u sceni")]
        public EnergySystem energy;

        public event Action<string> PromptShown;
        public event Action<bool> Completed;

        public bool IsActive { get; private set; }
        public float WindowRemaining { get; private set; }
        /// <summary>0..1 napredak unutar prozora (za crtanje skale).</summary>
        public float WindowProgress => WindowSeconds > 0f ? Mathf.Clamp01(1f - WindowRemaining / WindowSeconds) : 0f;
        /// <summary>Ishod poslednjeg pokretanja.</summary>
        public SkillResult LastResult { get; protected set; }
        /// <summary>Tekst prompta (za HUD koji se ukljuci kasnije).</summary>
        public string Prompt => PromptText;

        /// <summary>Skala sa pokazivacem (voda, bacanje pet) - HUD crta zone i pokazivac.</summary>
        public virtual bool IsTimingBar => false;
        /// <summary>Napredak brzih pritisaka 0..1 (zid, finis) - HUD crta traku koja se puni.</summary>
        public virtual float MashProgress => 0f;

        protected DifficultyConfig Difficulty => session != null ? session.Difficulty : null;

        /// <summary>Tekst prompta na srpskom (latinica) - definise ga podklasa.</summary>
        protected abstract string PromptText { get; }
        /// <summary>Koliko traje prozor za unos; podklase koje traze ritam pritisaka ga produzavaju.</summary>
        protected virtual float WindowSeconds => Difficulty != null ? Difficulty.skillCheckWindowSeconds : 1.2f;
        /// <summary>Da li igrac trenutno sme da dobije ovaj check (npr. zid samo posle 30 km).</summary>
        protected virtual bool IsAvailable => true;

        private bool failedEarly;

        protected virtual void Awake()
        {
            if (session == null) session = RaceSession.Current;
            if (session == null) session = FindFirstObjectByType<RaceSession>();
            if (energy == null) energy = FindFirstObjectByType<EnergySystem>();
        }

        /// <summary>Ulazna tacka - jedini nacin da se check pokrene. Tok je fiksan (Template Method).</summary>
        public bool Begin()
        {
            if (IsActive || !IsAvailable) return false;
            IsActive = true;
            failedEarly = false;
            LastResult = SkillResult.None;
            OnPrepare();
            PromptShown?.Invoke(PromptText);
            WindowRemaining = WindowSeconds;
            return true;
        }

        /// <summary>Podklasa javlja promasaj pre isteka prozora (npr. pritisak van zone).</summary>
        protected void FailNow() => failedEarly = true;

        /// <summary>Spolja: check je propusten (npr. trkac je vec prosao pored navijaca).</summary>
        public void ForceMiss() { if (IsActive) failedEarly = true; }

        private void Update()
        {
            if (!IsActive || GamePause.IsPaused) return;
            // nerealno vreme: igra je tokom check-a usporena (cutscene), a skala/punjenje idu normalnom brzinom
            WindowRemaining -= Time.unscaledDeltaTime;

            if (EvaluateInput())
            {
                IsActive = false;
                if (LastResult == SkillResult.None) LastResult = SkillResult.Good;
                OnSuccess();
                Completed?.Invoke(true);
            }
            else if (failedEarly || WindowRemaining <= 0f)
            {
                IsActive = false;
                LastResult = SkillResult.Miss;
                OnFail();
                Completed?.Invoke(false);
            }
        }

        protected virtual void OnPrepare() { }
        /// <summary>Proverava unos; true = uspeh i check se zavrsava odmah.</summary>
        protected abstract bool EvaluateInput();
        protected virtual void OnSuccess() { }
        protected virtual void OnFail() { }
    }
}
