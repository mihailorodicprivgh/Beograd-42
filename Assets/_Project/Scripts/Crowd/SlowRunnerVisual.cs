using UnityEngine;

namespace Beograd42.Crowd
{
    /// <summary>Spori trkac (prefab Obs_SlowRunner): pri svakom uzimanju iz pool-a prikaze jednog od likova.</summary>
    public class SlowRunnerVisual : MonoBehaviour
    {
        private void OnEnable()
        {
            int n = transform.childCount;
            if (n == 0) return;
            int pick = Random.Range(0, n);
            for (int i = 0; i < n; i++) transform.GetChild(i).gameObject.SetActive(i == pick);
        }
    }
}
