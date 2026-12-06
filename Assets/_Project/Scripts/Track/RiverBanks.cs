using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Beograd42.Track
{
    /// <summary>
    /// Pogled sa mostova (Brankov, Most na Adi): obale Save levo i desno umesto praznog kopna.
    /// Na obe obale: setaliste sa drvecem, splavovi na vodi i grad u vise redova (SkylineWindows materijal).
    /// Brankov: Kalemegdan (zidine na rtu, ispod Pobednika) levo, Beograd na vodi (staklene kule) desno.
    /// Most na Adi: Ada Ciganlija (zelena ada) levo, soliteri Novog Beograda/Cukarice desno.
    /// Sve se pravi jednom na startu i spaja u nekoliko mesheva (po materijalu), da bude jeftino za WebGL.
    /// </summary>
    public class RiverBanks : MonoBehaviour
    {
        public TrackSpawner track;
        public Material buildingMaterial;   // SkylineWindows (boje fasada i prozori iz world pozicije)
        public float landY = -0.08f, waterY = -9.05f;
        [Tooltip("Najmanji |x| zgrada iza obale (blize su moduli ulice i prilaz mostu)")]
        public float minX = 70f;
        public float maxX = 1300f;

        private readonly Dictionary<string, Batch> batches = new();

        private void Start()
        {
            var route = track.Route;
            var rivers = RouteTerrain.RiverZones(route);
            for (int r = 0; r < rivers.Count; r++)
            {
                var (a, b) = rivers[r];
                string section = SectionAt(route, a);
                bool ada = section.Contains("Adi");
                var rnd = new System.Random(1000 + r);
                // grad na obe obale: blizja (z < a) i dalja (z > b)
                // Brankov, blizja obala: levo je Kalemegdan, desno do 650 m Beograd na vodi - tu nema obicnih blokova
                System.Func<int, int, float, bool> nearSkip = ada ? null : (s, row, x) => s < 0 || (row < 2 && x < 650f);
                City(rnd, a, -1, ada ? 18f : 12f, ada ? 70f : 30f, ada, nearSkip);
                City(rnd, b, +1, 22f, ada ? 75f : 80f, ada, null);
                Promenade(rnd, a, -1, skipLeft: !ada);
                Promenade(rnd, b, +1, skipLeft: false);
                Splavs(rnd, a, b, skipNearLeft: !ada);
                if (ada) AdaIsland(rnd, a, b);
                else { Kalemegdan(rnd, a); BelgradeWaterfront(rnd, a); }
            }
            foreach (var kv in batches) kv.Value.Emit(transform, kv.Key, kv.Key == "Building" ? buildingMaterial : null);
        }

        private static string SectionAt(RouteData route, float z)
        {
            foreach (var s in route.segments)
                if (z >= s.y && z < s.y + route.segmentLength) return s.section ?? "";
            return "";
        }

        private Batch B(string name, Color c)
        {
            if (!batches.TryGetValue(name, out var b)) batches[name] = b = new Batch(c);
            return b;
        }

        // ---------------- delovi panorame ----------------

        /// <summary>Grad iza obale: 4 reda blokova, sve dublje i vise ka horizontu. dir -1 = obala iza (z manje).</summary>
        private void City(System.Random rnd, float bank, int dir, float hMin, float hMax, bool towers, System.Func<int, int, float, bool> skip)
        {
            var bld = B("Building", Color.white);
            for (int row = 0; row < 4; row++)
            {
                float zc = bank + dir * (40f + row * 55f);
                foreach (int s in new[] { -1, 1 })
                {
                    float x = minX + (float)rnd.NextDouble() * 20f + (row == 0 ? 0f : 30f);
                    while (x < maxX)
                    {
                        float w = Lerp(rnd, 14f, 34f), d = Lerp(rnd, 12f, 26f);
                        float h = Lerp(rnd, hMin, hMax) * (1f + row * 0.25f);
                        if (towers && rnd.NextDouble() < 0.25) { w = Lerp(rnd, 14f, 20f); h *= 1.6f; }   // solitri
                        if (skip == null || !skip(s, row, x))
                            bld.Cube(new Vector3(s * (x + w / 2), landY + h / 2, zc), new Vector3(w, h, d));
                        x += w + Lerp(rnd, 4f, 16f);
                    }
                }
            }
        }

        /// <summary>Kej: setaliste i drvored duz obale.</summary>
        private void Promenade(System.Random rnd, float bank, int dir, bool skipLeft)
        {
            var path = B("Path", new Color(0.62f, 0.58f, 0.50f));
            var grass = B("Grass", new Color(0.24f, 0.42f, 0.16f));
            foreach (int s in new[] { -1, 1 })
            {
                if (s < 0 && skipLeft) continue;
                path.Cube(new Vector3(s * (25f + maxX) / 2, landY + 0.05f, bank + dir * 5f), new Vector3(maxX - 25f, 0.1f, 8f));
                grass.Cube(new Vector3(s * (25f + maxX) / 2, landY + 0.04f, bank + dir * 22f), new Vector3(maxX - 25f, 0.1f, 26f));
                for (float x = 26f; x < 900f; x += Lerp(rnd, 12f, 20f))
                    Tree(rnd, new Vector3(s * x, landY, bank + dir * Lerp(rnd, 12f, 30f)));
            }
        }

        /// <summary>Splavovi (plutajuci klubovi/restorani) uz obe obale i poneki camac na sredini reke.</summary>
        private void Splavs(System.Random rnd, float a, float b, bool skipNearLeft)
        {
            var hull = B("SplavHull", new Color(0.25f, 0.24f, 0.24f));
            var wood = B("SplavWood", new Color(0.55f, 0.38f, 0.22f));
            var white = B("SplavWhite", new Color(0.90f, 0.90f, 0.88f));
            var roof = B("SplavRoof", new Color(0.15f, 0.35f, 0.55f));
            foreach (var (bank, dir) in new[] { (a, 1), (b, -1) })
                foreach (int s in new[] { -1, 1 })
                    for (float x = 45f + Lerp(rnd, 0f, 30f); x < 900f; x += Lerp(rnd, 45f, 90f))
                    {
                        if (skipNearLeft && s < 0 && dir > 0 && x > 150f) continue;   // tu je rt Kalemegdana
                        float L = Lerp(rnd, 14f, 26f), W = Lerp(rnd, 6f, 9f);
                        var c = new Vector3(s * x, waterY + 0.6f, bank + dir * (W / 2 + 2f));
                        hull.Cube(c, new Vector3(L, 1.2f, W));
                        (rnd.NextDouble() < 0.5 ? wood : white).Cube(c + new Vector3(0f, 2.1f, 0f), new Vector3(L * 0.8f, 2.8f, W * 0.75f));
                        roof.Cube(c + new Vector3(0f, 3.65f, 0f), new Vector3(L * 0.9f, 0.3f, W * 0.9f));
                        wood.Cube(new Vector3(s * x, waterY + 0.9f, bank + dir * 1f), new Vector3(2f, 0.3f, 2f)); // mostic do keja
                    }
            for (int i = 0; i < 4; i++)   // camci
            {
                float x = (rnd.NextDouble() < 0.5 ? -1 : 1) * Lerp(rnd, 120f, 700f);
                var c = new Vector3(x, waterY + 0.4f, Lerp(rnd, a + 25f, b - 25f));
                white.Cube(c, new Vector3(9f, 0.8f, 3f));
                roof.Cube(c + new Vector3(-1f, 1f, 0f), new Vector3(3f, 1.2f, 2.2f));
            }
        }

        /// <summary>Kalemegdan: rt sa zidinama i kulama iznad uca, ispod spomenika Pobedniku (levo od Brankovog mosta).</summary>
        private void Kalemegdan(System.Random rnd, float a)
        {
            var stone = B("Stone", new Color(0.62f, 0.56f, 0.46f));
            var grass = B("Grass", new Color(0.24f, 0.42f, 0.16f));
            var roof = B("Roof", new Color(0.30f, 0.32f, 0.30f));
            float z0 = a - 260f, z1 = a + 110f, x0 = -1150f, x1 = -150f;
            // podnozje rta: kej od vode do nivoa ulice (Donji grad)
            stone.Cube(new Vector3((x0 + x1) / 2, (waterY + landY) / 2, (z0 + z1) / 2), new Vector3(x1 - x0, landY - waterY, z1 - z0));
            grass.Cube(new Vector3((x0 + x1) / 2, landY + 0.06f, (z0 + z1) / 2), new Vector3(x1 - x0 - 4f, 0.1f, z1 - z0 - 4f));
            // brdo: blage zelene padine ka reci i ka mostu, ravan vrh na KalemegdanTop (Pobednik je na vrhu, a + 12)
            float tx = -245f, tz = a + 27f;        // ivica ravnog vrha (prema mostu / prema reci)
            float Hill(float x, float z)
            {
                float u = Mathf.Clamp01((-150f - x) / 95f);
                float v = Mathf.Clamp01((a + 105f - z) / 78f);
                float s = Mathf.Min(u, v);
                float h = KalemegdanTop * (s * s * (3f - 2f * s));
                // blago talasanje padine (da ne izgleda kao glatka rampa); ne na vrhu i u podnozju
                return h + Mathf.Sin(x * 0.11f) * Mathf.Sin(z * 0.09f) * 1.6f * Mathf.Sin(s * Mathf.PI);
            }
            grass.Grid(x0 + 2f, x1 - 2f, z0 + 2f, z1 - 2f, 10f, (x, z) => landY + 0.08f + Hill(x, z));
            float y = landY + KalemegdanTop;
            // bedem samo uz ivicu ravnog vrha (ne kao stepenice niz brdo), kule na svakih ~90 m
            stone.Cube(new Vector3((x0 + tx) / 2, y + 3f, tz), new Vector3(tx - x0, 6f, 2.6f));
            stone.Cube(new Vector3(tx, y + 3f, (z0 + tz) / 2), new Vector3(2.6f, 6f, tz - z0));
            for (float x = tx; x > x0 + 20f; x -= 90f) Tower(stone, roof, new Vector3(x, y, tz));
            for (float z = tz - 90f; z > z0 + 20f; z -= 90f) Tower(stone, roof, new Vector3(tx, y, z));
            for (float x = tx - 3f; x > x0; x -= 3f)   // zupci
                stone.Cube(new Vector3(x, y + 6.5f, tz), new Vector3(1.4f, 1.1f, 2.6f));
            // Sahat kula i crkva Ruzica sa zvonikom na vrhu
            stone.Cube(new Vector3(tx - 120f, y + 14f, tz - 90f), new Vector3(10f, 28f, 10f));
            roof.Cube(new Vector3(tx - 120f, y + 30f, tz - 90f), new Vector3(7f, 4f, 7f));
            roof.Cube(new Vector3(tx - 120f, y + 33.5f, tz - 90f), new Vector3(2.5f, 3f, 2.5f));
            var wall = B("ChurchWall", new Color(0.86f, 0.82f, 0.72f));
            wall.Cube(new Vector3(tx - 60f, y + 5f, tz - 40f), new Vector3(16f, 10f, 11f));
            roof.Cube(new Vector3(tx - 60f, y + 11f, tz - 40f), new Vector3(17f, 2.4f, 12f));
            wall.Cube(new Vector3(tx - 60f, y + 10f, tz - 33f), new Vector3(5f, 18f, 5f));
            roof.Cube(new Vector3(tx - 60f, y + 20.5f, tz - 33f), new Vector3(5.6f, 2.5f, 5.6f));
            for (int i = 0; i < 200; i++)   // drvece po padinama i parku
            {
                float px = Lerp(rnd, x0 + 20f, x1 - 25f), pz = Lerp(rnd, z0 + 15f, z1 - 15f);
                if (px < tx + 5f && px > tx - 35f && Mathf.Abs(pz - (a + 12f)) < 22f) continue;   // mesto za Pobednika
                if (px < tx + 5f && px > tx - 80f && pz < tz - 20f && pz > tz - 60f) continue;     // crkva
                Tree(rnd, new Vector3(px, landY + Hill(px, pz), pz));
            }
        }

        /// <summary>Visina vrha Kalemegdana iznad ulice (Pobednik se postavlja na vrh, vidi TrackSpawner).</summary>
        public const float KalemegdanTop = 32f;

        /// <summary>Uglasta kula bedema sa zupcima i krovom.</summary>
        private static void Tower(Batch stone, Batch roof, Vector3 p)
        {
            stone.Cube(p + new Vector3(0f, 6f, 0f), new Vector3(13f, 12f, 13f));
            for (float k = -5f; k <= 5f; k += 3.3f)
            {
                stone.Cube(p + new Vector3(k, 12.6f, -6f), new Vector3(1.5f, 1.2f, 1.2f));
                stone.Cube(p + new Vector3(k, 12.6f, 6f), new Vector3(1.5f, 1.2f, 1.2f));
            }
        }

        /// <summary>Beograd na vodi: niz staklenih kula uz desnu obalu i jedna visoka, uvijena kula.</summary>
        private void BelgradeWaterfront(System.Random rnd, float a)
        {
            var glass = B("Glass", new Color(0.36f, 0.50f, 0.62f));
            var whiteB = B("TowerWhite", new Color(0.88f, 0.88f, 0.86f));
            for (int i = 0; i < 9; i++)
            {
                float x = 160f + i * 55f + Lerp(rnd, -8f, 8f);
                float h = Lerp(rnd, 55f, 85f);
                var c = new Vector3(x, landY + h / 2, a - Lerp(rnd, 70f, 110f));
                whiteB.Cube(c, new Vector3(24f, h, 18f));
                glass.Cube(c + new Vector3(0f, 0f, 9.1f), new Vector3(18f, h - 6f, 0.4f));   // staklena fasada ka reci
            }
            // Kula: slagani spratovi, svaki malo zaokrenut (uvijena silueta), ~170 m
            var basePos = new Vector3(420f, landY, a - 190f);
            for (int k = 0; k < 34; k++)
            {
                float y = k * 5f;
                float shrink = 1f - k * 0.008f;
                glass.Cube(basePos + new Vector3(0f, y + 2.5f, 0f), new Vector3(30f * shrink, 5.02f, 22f * shrink), k * 1.6f);
            }
        }

        /// <summary>Ada Ciganlija: zelena ada levo od mosta, gusto drvece i plaza.</summary>
        private void AdaIsland(System.Random rnd, float a, float b)
        {
            var grass = B("Grass", new Color(0.24f, 0.42f, 0.16f));
            var sand = B("Path", new Color(0.62f, 0.58f, 0.50f));
            float z0 = a + 55f, z1 = b - 45f, x0 = -1250f, x1 = -140f;
            float top = waterY + 2.2f;
            grass.Cube(new Vector3((x0 + x1) / 2, (waterY + top) / 2 - 0.5f, (z0 + z1) / 2), new Vector3(x1 - x0, top - waterY + 1f, z1 - z0));
            sand.Cube(new Vector3((x0 + x1) / 2, top - 0.9f, z0 - 4f), new Vector3(x1 - x0, 0.6f, 10f));   // plaza (sljunak)
            for (int i = 0; i < 160; i++)
                Tree(rnd, new Vector3(Lerp(rnd, x0 + 10f, x1 - 10f), top, Lerp(rnd, z0 + 10f, z1 - 8f)), 1.4f);
        }

        private void Tree(System.Random rnd, Vector3 p, float scale = 1f)
        {
            float h = Lerp(rnd, 3f, 5f) * scale, r = Lerp(rnd, 3f, 4.5f) * scale;
            B("Bark", new Color(0.30f, 0.20f, 0.12f)).Cube(p + new Vector3(0f, h / 2, 0f), new Vector3(0.6f * scale, h, 0.6f * scale));
            B(rnd.NextDouble() < 0.5 ? "Leaf" : "Leaf2", rnd.NextDouble() < 0.5 ? new Color(0.22f, 0.46f, 0.18f) : new Color(0.30f, 0.55f, 0.20f))
                .Cube(p + new Vector3(0f, h + r * 0.45f, 0f), new Vector3(r, r * 0.9f, r), (float)rnd.NextDouble() * 90f);
        }

        private static float Lerp(System.Random rnd, float a, float b) => a + (b - a) * (float)rnd.NextDouble();

        /// <summary>Skupljanje kocki istog materijala u jedan mesh (malo draw call-ova).</summary>
        private class Batch
        {
            private readonly Color color;
            private readonly List<Vector3> v = new(), n = new();
            private readonly List<int> t = new();
            public Batch(Color c) => color = c;

            private static readonly Vector3[] Normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

            public void Cube(Vector3 c, Vector3 size, float yaw = 0f)
            {
                var q = Quaternion.Euler(0f, yaw, 0f);
                var h = size * 0.5f;
                foreach (var nrm in Normals)
                {
                    // dve ose u ravni lica
                    Vector3 u = Mathf.Abs(nrm.y) > 0.5f ? Vector3.right : Vector3.up;
                    Vector3 w = Vector3.Cross(nrm, u);
                    int k = v.Count;
                    foreach (var (su, sw) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                    {
                        var local = Vector3.Scale(nrm + u * su + w * sw, h);
                        v.Add(c + q * local);
                        n.Add(q * nrm);
                    }
                    // namotaj: w = nrm x u, pa je redosled 0-1-2 u smeru kazaljke gledano spolja (Unity front face)
                    t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 });
                }
            }

            /// <summary>Teren iz funkcije visine (mreza ćelija cell m); normale iz razlike visina, lice gore.</summary>
            public void Grid(float xa, float xb, float za, float zb, float cell, System.Func<float, float, float> h)
            {
                int nx = Mathf.Max(1, Mathf.CeilToInt((xb - xa) / cell)), nz = Mathf.Max(1, Mathf.CeilToInt((zb - za) / cell));
                int k0 = v.Count;
                for (int j = 0; j <= nz; j++)
                    for (int i = 0; i <= nx; i++)
                    {
                        float x = Mathf.Lerp(xa, xb, i / (float)nx), z = Mathf.Lerp(za, zb, j / (float)nz);
                        v.Add(new Vector3(x, h(x, z), z));
                        float dx = h(x + 1f, z) - h(x - 1f, z), dz = h(x, z + 1f) - h(x, z - 1f);
                        n.Add(new Vector3(-dx, 2f, -dz).normalized);
                    }
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int a = k0 + j * (nx + 1) + i, b = a + 1, d = a + nx + 1, c = d + 1;
                        t.AddRange(new[] { a, d, c, a, c, b });   // u smeru kazaljke gledano odozgo
                    }
            }

            public void Emit(Transform parent, string name, Material mat)
            {
                if (v.Count == 0) return;
                var m = new Mesh { name = "River_" + name, indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                var go = new GameObject("River_" + name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                go.GetComponent<MeshFilter>().sharedMesh = m;
                var r = go.GetComponent<MeshRenderer>();
                if (mat == null)
                {
                    mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
                    mat.SetFloat("_Smoothness", name == "Glass" ? 0.6f : 0.1f);
                }
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
    }
}
