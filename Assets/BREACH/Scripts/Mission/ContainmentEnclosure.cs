using System.Collections;
using Breach.Combat;
using Breach.Interaction;
using Breach.Weapons;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Breach.Mission
{
    /// <summary>
    /// The reinforced capsule around the containment core. The core can't be grabbed while it stands.
    ///   Sealed     — powered by Subject Zero: Blaster hits are absorbed (flash + message).
    ///   Unstable   — boss dead (<see cref="SetVulnerable"/>): the shield flickers; the next Blaster hit
    ///   Breached   — shatters it: the frame pieces blow outward, the shield and glass vanish, and the
    ///                core rises slightly, glows and becomes grabbable with the normal VR grab.
    /// </summary>
    [DisallowMultipleComponent]
    public class ContainmentEnclosure : MonoBehaviour, IBlasterTarget
    {
        [SerializeField] XRGrabInteractable m_Core;
        [SerializeField] Transform m_AimPoint;
        [SerializeField] Renderer m_Shield;
        [SerializeField] Renderer[] m_Glass;
        [SerializeField] Rigidbody[] m_Pieces;
        [SerializeField] Renderer[] m_StatusLamps;
        [SerializeField] Material m_LampSealed;
        [SerializeField] Material m_LampUnstable;
        [SerializeField] Material m_LampOpen;
        [SerializeField] Light m_CoreLight;
        [SerializeField] GameObject m_BreachFx;
        [SerializeField] GameObject m_CoreBeacon;
        [SerializeField] Collider m_BlockCollider;
        [SerializeField] AudioSource m_Audio;
        [SerializeField] Color m_ShieldColor = new Color(0.35f, 0.75f, 1f, 0.32f);

        public enum State { Sealed, Unstable, Breached }

        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock m_Block;
        float m_FlashUntil, m_NextMessage;

        public State state { get; private set; } = State.Sealed;
        public bool isBreached => state == State.Breached;
        public event System.Action breached;

        public Vector3 aimPoint => m_AimPoint != null ? m_AimPoint.position : transform.position + Vector3.up;
        public bool isTargetable => state == State.Unstable;

        void Awake()
        {
            m_Block = new MaterialPropertyBlock();
            if (m_Core != null)
            {
                m_Core.enabled = false;
                // Held still inside the capsule (no physics against the cage).
                var body = m_Core.GetComponent<Rigidbody>();
                if (body != null) { body.isKinematic = true; body.useGravity = false; }
            }
            if (m_CoreBeacon != null) m_CoreBeacon.SetActive(false);
            if (m_BreachFx != null) m_BreachFx.SetActive(false);
            foreach (var p in m_Pieces) if (p != null) p.isKinematic = true;
            InteractionUtil.SetMaterial(m_StatusLamps, m_LampSealed);
        }

        void OnEnable() => BreachBlaster.Register(this);
        void OnDisable() => BreachBlaster.Unregister(this);

        public void SetVulnerable()
        {
            if (state != State.Sealed) return;
            state = State.Unstable;
            InteractionUtil.SetMaterial(m_StatusLamps, m_LampUnstable);
            if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.sparkCrackle, 1f);
        }

        public bool OnBlasterHit(Vector3 point)
        {
            if (state == State.Breached) return false;
            if (state == State.Sealed)
            {
                m_FlashUntil = Time.time + 0.4f;
                if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.clang, 0.9f);
                if (Time.time >= m_NextMessage)
                {
                    m_NextMessage = Time.time + 4f;
                    InteractionUtil.Message("SHIELD HOLDING", "Subject Zero is feeding the containment shield. Bring it down first.", 3.5f);
                }
                return true;
            }
            StartCoroutine(Breach());
            return true;
        }

        void Update()
        {
            if (m_Shield == null || !m_Shield.enabled) return;
            var c = m_ShieldColor;
            if (Time.time < m_FlashUntil) c = new Color(1f, 1f, 1f, 0.7f);
            else if (state == State.Unstable) c.a *= Random.value < 0.25f ? 0.15f : 0.8f + 0.4f * Mathf.Sin(Time.time * 18f);
            else c.a *= 0.85f + 0.15f * Mathf.Sin(Time.time * 2.5f);
            m_Shield.GetPropertyBlock(m_Block);
            m_Block.SetColor(k_BaseColor, c);
            m_Shield.SetPropertyBlock(m_Block);
        }

        IEnumerator Breach()
        {
            state = State.Breached;
            if (m_Audio != null) { m_Audio.PlayOneShot(BreachSfx.glassShatter, 1f); m_Audio.PlayOneShot(BreachSfx.blasterImpact, 0.8f); }
            if (m_BreachFx != null) m_BreachFx.SetActive(true);
            if (m_Shield != null) m_Shield.enabled = false;
            foreach (var g in m_Glass) if (g != null) g.enabled = false;
            if (m_BlockCollider != null) m_BlockCollider.enabled = false;
            var centre = transform.position + Vector3.up * 1.1f;
            foreach (var p in m_Pieces)
            {
                if (p == null) continue;
                p.isKinematic = false;
                p.AddExplosionForce(9f, centre, 3f, 0.6f, ForceMode.VelocityChange);
                p.AddTorque(Random.insideUnitSphere * 6f, ForceMode.VelocityChange);
            }
            InteractionUtil.SetMaterial(m_StatusLamps, m_LampOpen);
            BreachBlaster.Unregister(this);
            breached?.Invoke();
            yield return new WaitForSeconds(0.35f);

            // The core is free: it lifts a little off its cradle, glows and can be taken.
            if (m_Core != null)
            {
                var body = m_Core.GetComponent<Rigidbody>();
                if (body != null) { body.isKinematic = true; body.useGravity = false; }
                var start = m_Core.transform.position;
                var t = 0f;
                while (t < 0.8f)
                {
                    m_Core.transform.position = start + Vector3.up * (0.12f * Mathf.SmoothStep(0f, 1f, t / 0.8f));
                    t += Time.deltaTime;
                    yield return null;
                }
                // Normal physics again so it behaves like any carried object once picked up.
                if (body != null) { body.isKinematic = false; body.useGravity = true; body.velocity = Vector3.zero; }
                m_Core.enabled = true;
            }
            if (m_CoreBeacon != null) m_CoreBeacon.SetActive(true);
            if (m_CoreLight != null) { m_CoreLight.enabled = true; m_CoreLight.intensity *= 1.6f; }

            // Settle the debris, then freeze it so it costs nothing and can't shove the core around.
            yield return new WaitForSeconds(3f);
            foreach (var p in m_Pieces)
            {
                if (p == null) continue;
                p.isKinematic = true;
                foreach (var c in p.GetComponentsInChildren<Collider>()) c.enabled = false;
            }
        }
    }
}
