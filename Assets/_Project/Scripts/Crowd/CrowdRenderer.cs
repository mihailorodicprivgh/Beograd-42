using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Beograd42.Crowd
{
    /// <summary>
    /// Crta celu publiku instancirano: svaki clan je (matrica, animacija, faza); svaki frejm se grupisu po
    /// trenutnom mesh kadru i crtaju jednim pozivom po grupi (Graphics.RenderMeshInstanced).
    /// Animacija ide po nerealnom vremenu, pa publika navija normalno i dok je igra usporena (cutscene).
    /// </summary>
    public class CrowdRenderer : MonoBehaviour
    {
        public CrowdBank bank;
        [Tooltip("Clanovi publike iza ove udaljenosti iza kamere se brisu")]
        public float keepBehind = 30f;

        private struct Member
        {
            public Matrix4x4 matrix;
            public int anim;
            public float phase;
            public float z;
        }

        private readonly List<Member> members = new();
        private readonly Dictionary<Mesh, List<Matrix4x4>> groups = new();
        private readonly Dictionary<Mesh, Material> groupMat = new();
        private float time;

        public int Count => members.Count;

        public void Add(Vector3 pos, float yaw, float scale, int anim, float phase)
        {
            members.Add(new Member
            {
                matrix = Matrix4x4.TRS(pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale),
                anim = anim,
                phase = phase,
                z = pos.z,
            });
        }

        private void Update()
        {
            if (bank == null) return;
            if (!Core.GamePause.IsPaused) time += Time.unscaledDeltaTime;
            var cam = Camera.main;
            float behind = cam != null ? cam.transform.position.z - keepBehind : float.MinValue;
            members.RemoveAll(m => m.z < behind);

            foreach (var g in groups.Values) g.Clear();
            foreach (var m in members)
            {
                var a = bank.anims[m.anim];
                int f = (int)((time + m.phase) * a.fps) % a.frames.Length;
                var mesh = a.frames[f];
                if (!groups.TryGetValue(mesh, out var list))
                {
                    list = new List<Matrix4x4>();
                    groups[mesh] = list;
                    groupMat[mesh] = a.material;
                }
                list.Add(m.matrix);
            }
            foreach (var kv in groups)
            {
                if (kv.Value.Count == 0) continue;
                var rp = new RenderParams(groupMat[kv.Key]) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
                // RenderMeshInstanced prima najvise 1023 instance po pozivu
                for (int i = 0; i < kv.Value.Count; i += 1023)
                    Graphics.RenderMeshInstanced(rp, kv.Key, 0, kv.Value, Mathf.Min(1023, kv.Value.Count - i), i);
            }
        }
    }
}
