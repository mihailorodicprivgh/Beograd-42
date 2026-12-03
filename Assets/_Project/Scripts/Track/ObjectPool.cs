using System.Collections.Generic;
using UnityEngine;

namespace Beograd42.Track
{
    /// <summary>
    /// Object Pool patern: objekti (segmenti, zgrade, prepreke) se ne prave i ne unistavaju stalno,
    /// vec se gase i ponovo koriste. Manje Instantiate/Destroy poziva = manje zastoja u WebGL-u.
    /// </summary>
    public class ObjectPool
    {
        private readonly Dictionary<GameObject, Stack<GameObject>> free = new();
        private readonly Dictionary<GameObject, GameObject> prefabOf = new();
        private readonly Transform root;

        public ObjectPool(Transform root) => this.root = root;

        /// <summary>Uzmi objekat iz poola (ili napravi novi ako je pool prazan).</summary>
        public GameObject Get(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            if (!free.TryGetValue(prefab, out var stack)) free[prefab] = stack = new Stack<GameObject>();
            GameObject go = stack.Count > 0 ? stack.Pop() : Object.Instantiate(prefab, root);
            prefabOf[go] = prefab;
            go.transform.SetPositionAndRotation(position, rotation);
            go.SetActive(true);
            return go;
        }

        /// <summary>Vrati objekat u pool (ugasi ga).</summary>
        public void Release(GameObject go)
        {
            go.SetActive(false);
            free[prefabOf[go]].Push(go);
        }
    }
}
