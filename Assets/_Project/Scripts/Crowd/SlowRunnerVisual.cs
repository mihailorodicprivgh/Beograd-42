using UnityEngine;

namespace Beograd42.Crowd
{
    /// <summary>
    /// Spori trkac (prefab Obs_SlowRunner): pri svakom uzimanju iz pool-a prikaze jednog od likova.
    /// Kad ga igrac zakaci (Bump), trgne se (Hit_Chest) i zatetura u stranu - obojica reaguju na sudar.
    /// </summary>
    public class SlowRunnerVisual : MonoBehaviour
    {
        private static readonly int BumpedId = Animator.StringToHash("Bumped");

        private Animator anim;
        private float bumpTime = -1f;
        private float side;
        private float startX;

        private void OnEnable()
        {
            int n = transform.childCount;
            if (n == 0) return;
            int pick = Random.Range(0, n);
            for (int i = 0; i < n; i++) transform.GetChild(i).gameObject.SetActive(i == pick);
            anim = transform.GetChild(pick).GetComponent<Animator>();
            bumpTime = -1f;
            transform.rotation = Quaternion.identity;
        }

        /// <summary>Igrac je udario u ovog trkaca; dir = strana na koju ga odgurne (-1 levo, +1 desno).</summary>
        public void Bump(float dir)
        {
            if (bumpTime >= 0f) return;
            bumpTime = 0f;
            side = dir;
            startX = transform.position.x;
            if (anim != null) anim.SetTrigger(BumpedId);
            // vise nije prepreka (igrac je vec "kroz" njega), ali se i dalje vidi i trci
            if (TryGetComponent(out Track.Obstacle o)) o.enabled = false;
        }

        private void Update()
        {
            if (bumpTime < 0f) return;
            bumpTime += Time.deltaTime;
            // teturanje u stranu (~0,9 m za 0,5 s) i okret tela od udarca, pa nazad u trcanje napred
            float k = Mathf.Clamp01(bumpTime / 0.5f);
            var p = transform.position;
            p.x = startX + side * 0.9f * Mathf.Sin(k * Mathf.PI * 0.5f);
            p.z += 1.2f * Time.deltaTime;   // nastavlja sporo da trci
            transform.position = p;
            float yaw = side * 25f * Mathf.Sin(Mathf.Clamp01(bumpTime / 0.9f) * Mathf.PI);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        }
    }
}
