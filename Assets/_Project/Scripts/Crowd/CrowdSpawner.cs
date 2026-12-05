using System.Collections.Generic;
using Beograd42.Track;
using UnityEngine;

namespace Beograd42.Crowd
{
    /// <summary>
    /// Postavlja publiku (animirani likovi iz CrowdBank) na segmente kad se pojave:
    /// navijacka zona (gust red levo + tribina + redi navijaci desno), start i cilj (obe strane),
    /// punkt sa vodom (volonteri iza stola desno). Raspored je odredjen semenom segmenta (isti u svakoj trci).
    /// Mere su iste kao u Blenderu (build_track.py): asfalt +-4.5 m, ograda na +-5.05 m.
    /// </summary>
    public class CrowdSpawner : MonoBehaviour
    {
        public TrackSpawner track;
        public CrowdRenderer crowd;

        private static readonly string[] FanClips =
            { "Idle_Rail_Call", "Idle_Rail_Call", "Idle_Rail_Loop", "Dance_Loop", "Idle_TalkingPhone_Loop", "Yes", "Idle_FoldArms_Loop" };
        private static readonly string[] VolunteerClips = { "Interact", "Idle_Loop" };
        private const float RowX = 5.6f;      // red publike iza ograde
        private const float CurbH = 0.15f;

        private void Start() => track.OnSegmentSpawned += HandleSegment;

        private void HandleSegment(RouteSegment seg, GameObject go)
        {
            var rnd = new System.Random(Mathf.RoundToInt(seg.y) * 7919 + 17);
            float z0 = seg.y, h = seg.z;
            switch (seg.segment)
            {
                case "Seg_Fans":
                    Row(rnd, -1, z0, h, RowX, CurbH, 0.95f);
                    for (int i = 0; i < 3; i++)   // tribina (3 reda, sve vise)
                        Row(rnd, -1, z0, h, 4.5f + 0.3f + 1.6f + i * 0.9f + 0.45f, CurbH + 0.45f * (i + 1), 0.7f);
                    Row(rnd, 1, z0, h, RowX, CurbH, 0.35f);
                    break;
                case "Seg_Start":
                case "Seg_Finish":
                    Row(rnd, -1, z0, h, RowX, CurbH, 0.9f);
                    Row(rnd, 1, z0, h, RowX, CurbH, 0.9f);
                    break;
                case "Seg_Water":
                    foreach (var y in new[] { 8f, 15f, 22f })   // volonteri iza stola (sto je na x = 5.25)
                        Place(rnd, new Vector3(6.35f, h + CurbH + track.GroundHeightAt(z0 + y), z0 + y), -90f, Pick(rnd, VolunteerClips), 1f);
                    Row(rnd, -1, z0, h, RowX, CurbH, 0.45f);
                    break;
                // obicne ulice: publika duz ograde sa obe strane (u grupicama), ponegde i drugi red
                case "Seg_Plain":
                case "Seg_Boulevard":
                case "Seg_Uphill":
                case "Seg_Downhill":
                    Row(rnd, -1, z0, h, RowX, CurbH, Clustered(rnd, 0.45f));
                    Row(rnd, 1, z0, h, RowX, CurbH, Clustered(rnd, 0.45f));
                    if (rnd.NextDouble() < 0.5) Row(rnd, rnd.Next(2) == 0 ? -1 : 1, z0, h, RowX + 0.8f, CurbH, 0.3f);
                    break;
                // na mostovima nema publike (kao na pravoj trci) - pogled na reku ostaje cist
            }
        }

        /// <summary>Red publike duz segmenta; side -1 levo (gleda u +X), +1 desno.</summary>
        private void Row(System.Random rnd, int side, float z0, float h, float x, float y, float density)
        {
            float z = 1f;
            while (z < 29f)
            {
                if (rnd.NextDouble() < density)
                {
                    // h + visina tla (uspon/spust), da publika ne stoji utonula u trotoar na brdu
                    var pos = new Vector3(side * (x + (float)(rnd.NextDouble() - 0.5) * 0.3f), h + y + track.GroundHeightAt(z0 + z), z0 + z);
                    float yaw = (side < 0 ? 90f : -90f) + (float)(rnd.NextDouble() - 0.5) * 40f;
                    Place(rnd, pos, yaw, Pick(rnd, FanClips), 0.95f + (float)rnd.NextDouble() * 0.1f);
                }
                z += 0.6f + (float)rnd.NextDouble() * 0.3f;
            }
        }

        /// <summary>Gustina varira po segmentu (negde gomila, negde par ljudi), da publika ne izgleda kao sablon.</summary>
        private static float Clustered(System.Random rnd, float mean) => mean * (0.4f + (float)rnd.NextDouble() * 1.2f);

        private static string Pick(System.Random rnd, string[] a) => a[rnd.Next(a.Length)];

        private void Place(System.Random rnd, Vector3 pos, float yaw, string clip, float scale)
        {
            var options = crowd.bank.WithClip(clip);
            if (options.Count == 0) return;
            int anim = options[rnd.Next(options.Count)];
            if (crowd.bank.anims[anim].character == "CH_FanKlinac") scale *= 0.8f;   // dete
            crowd.Add(pos, yaw, scale, anim, (float)rnd.NextDouble() * 5f);
        }
    }
}
