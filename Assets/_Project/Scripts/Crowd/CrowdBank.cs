using System;
using System.Collections.Generic;
using UnityEngine;

namespace Beograd42.Crowd
{
    /// <summary>
    /// "Pecene" animacije publike: za svaki lik i klip iz biblioteke (UAL) po nekoliko statickih mesh kadrova.
    /// Publika se onda crta instancirano (GPU instancing) bez skinovanja - jeftino i za WebGL.
    /// Pravi ga Editor alat CrowdBaker (meni Beograd42/Ispeci publiku).
    /// </summary>
    [CreateAssetMenu(fileName = "CrowdBank", menuName = "Beograd42/Crowd Bank")]
    public class CrowdBank : ScriptableObject
    {
        [Serializable]
        public class Anim
        {
            public string character;
            public string clip;
            public float fps = 8f;
            public Material material;
            public Mesh[] frames;
        }

        public List<Anim> anims = new();

        /// <summary>Indeksi animacija za dati klip (bilo koji lik).</summary>
        public List<int> WithClip(string clip)
        {
            var r = new List<int>();
            for (int i = 0; i < anims.Count; i++) if (anims[i].clip == clip) r.Add(i);
            return r;
        }
    }
}
