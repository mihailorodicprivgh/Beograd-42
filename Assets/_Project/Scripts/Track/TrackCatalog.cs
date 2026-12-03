using System;
using System.Collections.Generic;
using UnityEngine;

namespace Beograd42.Track
{
    /// <summary>
    /// Spisak modela po imenu (Seg_*, Obs_*, LM_*, BG_*), da TrackSpawner moze da ih pronadje iz route JSON-a.
    /// Popunjava se automatski iz menija Beograd42/Osvezi katalog modela.
    /// </summary>
    [CreateAssetMenu(fileName = "TrackCatalog", menuName = "Beograd42/Track Catalog")]
    public class TrackCatalog : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string name;
            public GameObject prefab;
        }

        public List<Entry> entries = new();
        private Dictionary<string, GameObject> lookup;

        public GameObject Get(string name)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<string, GameObject>();
                foreach (var e in entries) lookup[e.name] = e.prefab;
            }
            return lookup.TryGetValue(name, out var p) ? p : null;
        }
    }
}
