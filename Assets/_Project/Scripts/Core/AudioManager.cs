using System.Collections;
using Beograd42.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Beograd42.Core
{
    // Oof ... Bark: po jedan zvuk za svaku vrstu prepreke (vidi AudioManager.ForObstacle)
    public enum Sfx { Click, Jump, Hit, Drink, HighFive, Success, Fail, Cheer, Finish, Beep,
                      Oof, Splash, Splat, Clang, Manhole, Rustle, ScooterBell, Crash, Bark }

    /// <summary>
    /// Zvuk igre (Singleton, ostaje izmedju scena): muzika menija i trke i kratki efekti.
    /// Pravi se sam pri startu (bez scene), klipovi su u Resources/Audio. M = iskljuci/ukljuci zvuk.
    /// U trci se pretplacuje (Observer) na RaceSession i skill check-ove, pa ostali kod ne mora da zna za zvuk.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        private const float MenuMusicVolume = 0.35f, RaceMusicVolume = 0.28f, AdrenalineMusicVolume = 0.55f, SfxVolume = 0.8f;
        private AudioSource music, sfx;
        private AudioClip menuMusic, raceMusic, adrenalineMusic;
        private Gameplay.EnergySystem raceEnergy;
        private readonly AudioClip[] clips = new AudioClip[System.Enum.GetValues(typeof(Sfx)).Length];
        private bool muted;
        private string currentTrack;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("AudioManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            music = gameObject.AddComponent<AudioSource>();
            music.loop = true;
            music.playOnAwake = false;
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            menuMusic = Resources.Load<AudioClip>("Audio/Music/menu_music");
            raceMusic = Resources.Load<AudioClip>("Audio/Music/race_music");
            adrenalineMusic = Resources.Load<AudioClip>("Audio/Music/adrenaline_music");
            foreach (Sfx s in System.Enum.GetValues(typeof(Sfx)))
                clips[(int)s] = Resources.Load<AudioClip>("Audio/Sfx/" + s.ToString().ToLowerInvariant());
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        /// <summary>Kratak efekat (ne seceka prethodne); pitch varira malo da se isti zvuk ne ponavlja identicno.</summary>
        public static void Play(Sfx s, float volume = 1f)
        {
            if (Instance == null || Instance.muted) return;
            var c = Instance.clips[(int)s];
            if (c == null) return;
            Instance.sfx.pitch = 1f + Random.Range(-0.06f, 0.06f);
            Instance.sfx.PlayOneShot(c, SfxVolume * volume);
        }

        /// <summary>Sudar sa preprekom: zvuk te vrste prepreke + tupi udarac tela ispod (tiho).</summary>
        public static void PlayObstacleHit(Track.ObstacleKind kind)
        {
            Sfx s = kind switch
            {
                Track.ObstacleKind.SlowRunner => Sfx.Oof,
                Track.ObstacleKind.SpilledWater => Sfx.Splash,
                Track.ObstacleKind.DogPoop => Sfx.Splat,
                Track.ObstacleKind.Pothole => Sfx.Clang,
                Track.ObstacleKind.OpenManhole => Sfx.Manhole,
                Track.ObstacleKind.TrashBags => Sfx.Rustle,
                Track.ObstacleKind.Scooter => Sfx.ScooterBell,
                Track.ObstacleKind.Barrier => Sfx.Crash,
                Track.ObstacleKind.Dog => Sfx.Bark,
                _ => Sfx.Hit,
            };
            Play(s);
            if (s != Sfx.Hit && s != Sfx.Oof) Play(Sfx.Hit, 0.45f);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.mKey.wasPressedThisFrame) SetMuted(!muted);
            // usporenje (skill check) spusta i ton muzike: prirodnije od naglog prekida
            if (music.isPlaying && currentTrack != "menu")
                music.pitch = Mathf.Lerp(music.pitch, Mathf.Clamp(Time.timeScale, 0.55f, 1f), 6f * Time.unscaledDeltaTime);
            // adrenalinski finis: brza, zescja pesma do cilja (kratko utisavanje stare, pa nova)
            if (currentTrack == "race" && raceEnergy != null && raceEnergy.Adrenaline && adrenalineMusic != null)
                StartCoroutine(SwitchToAdrenaline());
        }

        private IEnumerator SwitchToAdrenaline()
        {
            currentTrack = "adrenaline";
            float v0 = music.volume;
            for (float t = 0f; t < 0.15f; t += Time.unscaledDeltaTime)   // kratko utisavanje stare pesme
            {
                music.volume = Mathf.Lerp(v0, 0f, t / 0.15f);
                yield return null;
            }
            // nova pesma krece odmah punom jacinom (klip je isecen na najzesci deo, bez tihog uvoda)
            music.clip = adrenalineMusic;
            music.time = 0f;
            music.volume = AdrenalineMusicVolume;
            music.Play();
            Play(Sfx.Cheer, 0.8f);
        }

        private void SetMuted(bool m)
        {
            muted = m;
            music.mute = m;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            bool race = scene.name == Scenes.Race;
            raceEnergy = null;
            if (race) currentTrack = null;   // ponovna trka (posle adrenalina) krece od obicne trkacke pesme
            SetTrack(race ? "race" : "menu");
            if (race) StartCoroutine(HookRace());
        }

        private void SetTrack(string track)
        {
            if (currentTrack == track && music.isPlaying) return;
            currentTrack = track;
            music.clip = track == "race" ? raceMusic : menuMusic;
            music.volume = track == "race" ? RaceMusicVolume : MenuMusicVolume;
            music.pitch = 1f;
            if (music.clip != null) music.Play();
        }

        /// <summary>Ceka da se scena trke podigne (Start-ovi), pa se pretplati na dogadjaje trke.</summary>
        private IEnumerator HookRace()
        {
            yield return null;
            yield return null;
            var session = RaceSession.Current;
            var dir = FindFirstObjectByType<SkillCheckDirector>();
            raceEnergy = FindFirstObjectByType<EnergySystem>();
            if (session == null) yield break;
            session.OnRaceStarted += () => Play(Sfx.Beep);
            session.OnRaceFinished += () => { Play(Sfx.Finish); Play(Sfx.Cheer, 0.9f); };
            session.OnKmPassed += km => { if (km % 5 == 0) Play(Sfx.Success, 0.6f); };
            if (dir == null) yield break;
            dir.ZoneMissed += _ => Play(Sfx.Fail, 0.7f);
            foreach (var c in new SkillCheck[] { dir.water, dir.highFive, dir.wall, dir.finishStorm })
            {
                if (c == null) continue;
                var check = c;
                check.Completed += ok =>
                {
                    if (!ok) { Play(Sfx.Fail); return; }
                    if (check == dir.water) Play(Sfx.Drink);
                    else if (check == dir.highFive) { Play(Sfx.HighFive); Play(Sfx.Cheer, 0.7f); }
                    else Play(Sfx.Success);
                    if (check.LastResult == SkillResult.Perfect) Play(Sfx.Success, 0.7f);
                };
            }
        }
    }
}
