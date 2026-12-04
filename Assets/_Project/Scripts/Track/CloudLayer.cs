using System.Collections.Generic;
using UnityEngine;

namespace Beograd42.Track
{
    /// <summary>
    /// Nebo sa oblacima: ~30 uglastih oblaka (spojene spljostene kocke, jedan mesh po oblaku) u prstenu
    /// 450-1000 m oko kamere. Prate kameru (deluju beskonacno daleko) i polako plove, pa nebo nije prazno.
    /// </summary>
    public class CloudLayer : MonoBehaviour
    {
        public Material cloudMaterial;
        public int count = 32;
        public float minRadius = 450f, maxRadius = 1000f;
        public float minHeight = 110f, maxHeight = 230f;
        [Tooltip("Brzina plovidbe oblaka (m/s)")]
        public float drift = 2.5f;

        private readonly List<Transform> clouds = new();
        private Transform cam;

        private void Start()
        {
            if (cloudMaterial == null) { enabled = false; return; }
            var rnd = new System.Random(4242);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var cubeMesh = cube.GetComponent<MeshFilter>().sharedMesh;
            Destroy(cube);
            for (int i = 0; i < count; i++)
            {
                // oblak = 4-9 kocki: siroka spljostena baza + nekoliko "grudvi" na vrhu
                var parts = new List<CombineInstance>();
                float len = R(40f, 110f), wid = R(25f, 55f);
                int n = rnd.Next(4, 10);
                for (int k = 0; k < n; k++)
                {
                    bool top = k > 1;
                    var size = top ? new Vector3(R(0.3f, 0.55f) * len, R(10f, 22f), R(0.4f, 0.7f) * wid)
                                   : new Vector3(len * R(0.7f, 1f), R(6f, 10f), wid * R(0.7f, 1f));
                    var pos = new Vector3(R(-0.35f, 0.35f) * len, top ? size.y * 0.5f : 0f, R(-0.3f, 0.3f) * wid);
                    parts.Add(new CombineInstance { mesh = cubeMesh, transform = Matrix4x4.TRS(pos, Quaternion.identity, size) });
                }
                var mesh = new Mesh();
                mesh.CombineMeshes(parts.ToArray(), true, true);
                var go = new GameObject("Cloud", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = cloudMaterial;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                float a = R(0f, Mathf.PI * 2f), r = R(minRadius, maxRadius);
                go.transform.localPosition = new Vector3(Mathf.Cos(a) * r, R(minHeight, maxHeight), Mathf.Sin(a) * r);
                go.transform.localRotation = Quaternion.Euler(0f, R(-25f, 25f), 0f);
                clouds.Add(go.transform);
            }
        }

        private void LateUpdate()
        {
            if (cam == null) { var c = Camera.main; if (c == null) return; cam = c.transform; }
            // sloj prati kameru (samo X/Z), a oblaci polako plove i vracaju se na pocetak kruga
            var p = cam.position;
            transform.position = new Vector3(p.x, 0f, p.z);
            float dx = drift * Time.deltaTime;
            foreach (var c in clouds)
            {
                var lp = c.localPosition;
                lp.x += dx;
                if (lp.x > maxRadius) lp.x -= 2f * maxRadius;
                c.localPosition = lp;
            }
        }
    }
}
