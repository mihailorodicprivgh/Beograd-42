using System.Collections.Generic;
using UnityEngine;

namespace Beograd42.Track
{
    /// <summary>
    /// Tlo ispod cele trase (jedan mesh, pravi se iz route JSON-a pri pokretanju): kopno svuda, a ispod mostova
    /// reka do horizonta sa kejom na oba kraja. Tako se izmedju i iza zgrada nikad ne vidi "praznina" (nebo ispod horizonta).
    /// Staza ide pravo po +Z, pa je reka pravougaonik popreko staze.
    /// </summary>
    public class RouteTerrain : MonoBehaviour
    {
        public TrackSpawner track;
        public Material landMaterial;
        public Material waterMaterial;
        public Material quayMaterial;
        [Tooltip("Pola sirine tla levo-desno od staze (m)")]
        public float halfWidth = 1500f;
        [Tooltip("Visina kopna (malo ispod ulica i BG_Ground, da nema treperenja)")]
        public float landY = -0.08f;
        public float waterY = -9.05f;

        /// <summary>Reka = most bez prilaza: na krajevima mosta ostaje kopno ispod (prilazni vijadukt).</summary>
        public const float BridgeApproach = 60f;

        private void Start()
        {
            var route = track.Route;
            var rivers = RiverZones(route);
            var land = new MeshBuilder();
            var water = new MeshBuilder();
            var quay = new MeshBuilder();
            float z = -300f, end = route.lengthMeters + 600f;
            foreach (var (a, b) in rivers)
            {
                land.Quad(z, a, landY);
                water.Quad(a, b, waterY);
                quay.Wall(a, landY, waterY, 1);    // kej na pocetku reke: lice ka reci (+Z)
                quay.Wall(b, landY, waterY, -1);   // kej na kraju reke: lice ka trkacu (-Z)
                z = b;
            }
            land.Quad(z, end, landY);

            Add("Land", land.Build(halfWidth), landMaterial);
            Add("River", water.Build(halfWidth), waterMaterial);
            Add("Quay", quay.Build(halfWidth), quayMaterial);
        }

        private void Add(string name, Mesh mesh, Material mat)
        {
            if (mesh.vertexCount == 0) return;
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Opsezi reke po Z: neprekidni nizovi Seg_Bridge, skraceni za prilaze na oba kraja.</summary>
        public static List<(float a, float b)> RiverZones(RouteData route)
        {
            var list = new List<(float, float)>();
            float seg = route.segmentLength;
            int i = 0, n = route.segments.Length;
            while (i < n)
            {
                if (route.segments[i].segment != "Seg_Bridge") { i++; continue; }
                int j = i;
                while (j + 1 < n && route.segments[j + 1].segment == "Seg_Bridge") j++;
                float a = route.segments[i].y + BridgeApproach, b = route.segments[j].y + seg - BridgeApproach;
                if (b - a > 30f) list.Add((a, b));
                i = j + 1;
            }
            return list;
        }

        /// <summary>Mali pomocnik za pravougaonike preko cele sirine (x = -W..W).</summary>
        private class MeshBuilder
        {
            private readonly List<(float z0, float z1, float y0, float y1, int face)> parts = new();
            public void Quad(float z0, float z1, float y) => parts.Add((z0, z1, y, y, 0));
            public void Wall(float z, float yTop, float yBottom, int face) => parts.Add((z, z, yTop, yBottom, face));

            public Mesh Build(float w)
            {
                var v = new List<Vector3>();
                var nrm = new List<Vector3>();
                var t = new List<int>();
                foreach (var p in parts)
                {
                    int k = v.Count;
                    if (p.face == 0)
                    {
                        v.Add(new Vector3(-w, p.y0, p.z0)); v.Add(new Vector3(w, p.y0, p.z0));
                        v.Add(new Vector3(-w, p.y0, p.z1)); v.Add(new Vector3(w, p.y0, p.z1));
                        for (int i = 0; i < 4; i++) nrm.Add(Vector3.up);
                        t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                    }
                    else
                    {
                        v.Add(new Vector3(-w, p.y0, p.z0)); v.Add(new Vector3(w, p.y0, p.z0));
                        v.Add(new Vector3(-w, p.y1, p.z0)); v.Add(new Vector3(w, p.y1, p.z0));
                        var n = new Vector3(0, 0, p.face);
                        for (int i = 0; i < 4; i++) nrm.Add(n);
                        // namotaj u smeru kazaljke gledano sa strane normale (face = smer normale po Z)
                        if (p.face > 0) t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
                        else t.AddRange(new[] { k, k + 1, k + 2, k + 1, k + 3, k + 2 });
                    }
                }
                var m = new Mesh { name = "RouteTerrain" };
                m.SetVertices(v);
                m.SetNormals(nrm);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
