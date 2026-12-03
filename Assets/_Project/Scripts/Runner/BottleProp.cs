using Beograd42.Core;
using UnityEngine;

namespace Beograd42.Runner
{
    /// <summary>
    /// Flasa vode u ruci trkaca: pojavi se u levoj saci kad pije (nagne se ka ustima), pri bacanju predje u desnu
    /// saku i u sredini zamaha odleti (BottleProjectile) na ivicu ulice, gde pljusne i ostane da lezi.
    /// Model flase se pravi u kodu (telo, etiketa, grlic, cep), bez dodatnih asseta.
    /// </summary>
    public class BottleProp : MonoBehaviour
    {
        [Tooltip("Deo klipa bacanja (0..1) u kom flasa napusta saku")]
        public float releaseAt = 0.42f;

        private Animator anim;
        private Transform bottle;
        private enum Phase { Hidden, Drink, Throw }
        private Phase phase;
        private bool splashed;
        private static readonly int ThrowState = Animator.StringToHash("Throw");
        private static readonly int DrinkState = Animator.StringToHash("Drink");

        private void Awake() => anim = GetComponent<Animator>();

        public void OnDrink()
        {
            if (bottle == null) bottle = Build().transform;
            bottle.gameObject.SetActive(true);
            phase = Phase.Drink;
            splashed = false;
        }

        public void OnThrow()
        {
            if (bottle == null || !bottle.gameObject.activeSelf) OnDrink();
            phase = Phase.Throw;
        }

        private void LateUpdate()
        {
            if (bottle == null || phase == Phase.Hidden) return;
            var st = anim.GetCurrentAnimatorStateInfo(1);
            bool throwing = phase == Phase.Throw;
            var hand = anim.GetBoneTransform(throwing ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            if (hand == null) return;

            var fwd = Vector3.forward;   // staza ide pravo po +Z (osa modela moze biti drugacija)
            var up = Vector3.up + fwd * 0.2f;
            if (!throwing && st.shortNameHash == DrinkState)
            {
                // gutljaj: dno flase gore-napred, grlic ka ustima
                float t = st.normalizedTime;
                float w = Mathf.Clamp01(Mathf.Min((t - 0.1f) / 0.2f, (0.9f - t) / 0.2f));
                up = Vector3.Slerp(up.normalized, (-fwd * 0.85f + Vector3.down * 0.4f).normalized, w);
                // par kapi pored usta usred gutljaja
                if (!splashed && t > 0.45f) { splashed = true; Vfx.Burst(hand.position + Vector3.up * 0.1f, VfxKind.Splash, 0.3f); }
            }
            bottle.SetPositionAndRotation(hand.position + up.normalized * 0.04f, Quaternion.FromToRotation(Vector3.up, up.normalized));

            if (throwing && st.shortNameHash == ThrowState && st.normalizedTime >= releaseAt) Release();
        }

        /// <summary>Flasa napusta saku: leti udesno-napred ka ivici ulice.</summary>
        private void Release()
        {
            var s = RaceSession.Current;
            float speed = s != null ? s.CurrentSpeed : 0f;
            var flying = Instantiate(bottle.gameObject, bottle.position, bottle.rotation);
            flying.SetActive(true);
            var p = flying.AddComponent<BottleProjectile>();
            p.velocity = Vector3.right * 3.2f + Vector3.up * 3.5f + Vector3.forward * (speed + 1.5f);
            p.spin = new Vector3(Random.Range(400f, 700f), Random.Range(-200f, 200f), 0f);
            bottle.gameObject.SetActive(false);
            phase = Phase.Hidden;
        }

        /// <summary>Flasa ~0.25 m: providno plavo telo, bela etiketa, grlic i plavi cep.</summary>
        private static GameObject Build()
        {
            var root = new GameObject("Bottle");
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material M(Color c, float smooth)
            {
                var m = new Material(lit);
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", smooth);
                return m;
            }
            Part(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.09f, 0f), new Vector3(0.07f, 0.09f, 0.07f), M(new Color(0.6f, 0.85f, 1f), 0.9f));
            Part(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.09f, 0f), new Vector3(0.074f, 0.03f, 0.074f), M(new Color(0.95f, 0.95f, 0.95f), 0.2f));
            Part(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(0.035f, 0.025f, 0.035f), M(new Color(0.6f, 0.85f, 1f), 0.9f));
            Part(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.235f, 0f), new Vector3(0.04f, 0.012f, 0.04f), M(new Color(0.1f, 0.35f, 0.9f), 0.3f));
            return root;
        }

        private static void Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    /// <summary>Bacena flasa: balisticki let sa okretanjem; na tlu pljusne (Vfx), legne i posle nekoliko sekundi nestane.</summary>
    public class BottleProjectile : MonoBehaviour
    {
        public Vector3 velocity;
        public Vector3 spin;
        private bool landed;

        private void Update()
        {
            if (landed) return;
            float dt = Time.deltaTime;
            velocity += Physics.gravity * dt;
            transform.position += velocity * dt;
            transform.Rotate(spin * dt, Space.Self);
            float ground = (Mathf.Abs(transform.position.x) > 4.5f ? 0.15f : 0f) + 0.04f; // trotoar je visi od asfalta
            if (transform.position.y <= ground && velocity.y < 0f)
            {
                landed = true;
                transform.position = new Vector3(transform.position.x, ground, transform.position.z);
                transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 90f);   // legne na bok
                Vfx.Burst(transform.position, VfxKind.Splash, 0.5f);
                Destroy(gameObject, 5f);
            }
        }
    }
}
