using UnityEngine;

namespace Beograd42.Core
{
    /// <summary>Komponenta u sceni koja daje materijal za efekte (da shader sigurno udje u build).</summary>
    [DefaultExecutionOrder(-200)]
    public class VfxSettings : MonoBehaviour
    {
        public Material particleMaterial;
        private void Awake() => Vfx.Init(particleMaterial);
    }
}
