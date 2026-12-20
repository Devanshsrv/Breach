using Breach.Combat;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Interaction
{
    /// <summary>
    /// A hand wheel (valve / crank): grab the rim and turn it in a circle. The wheel follows the hand's
    /// angle around the wheel centre (this object's local Z axis is the wheel axis). Either direction
    /// counts; once the net rotation reaches Required Degrees the progress lamps are all lit and
    /// <see cref="onCompleted"/> fires. Progress is kept if the player lets go and re-grabs.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    [DisallowMultipleComponent]
    public class ValveWheel : MonoBehaviour
    {
        [Tooltip("Visual wheel; spins about this object's local Z axis.")]
        [SerializeField] Transform m_Wheel;
        [SerializeField] float m_RequiredDegrees = 300f;
        [SerializeField] Renderer[] m_ProgressLamps;
        [SerializeField] Material m_LampOff;
        [SerializeField] Material m_LampOn;
        [SerializeField] AudioSource m_Audio;
        public UnityEvent onCompleted = new UnityEvent();

        XRSimpleInteractable m_Interactable;
        IXRSelectInteractor m_Hand;
        Quaternion m_WheelRest;
        float m_LastAngle, m_Turned, m_NextSqueak;
        bool m_HasAngle;

        public bool completed { get; private set; }
        public float progress => Mathf.Clamp01(Mathf.Abs(m_Turned) / m_RequiredDegrees);

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
            m_Interactable.selectEntered.AddListener(a => { m_Hand = a.interactorObject; m_HasAngle = false; });
            m_Interactable.selectExited.AddListener(a => { if (ReferenceEquals(a.interactorObject, m_Hand)) m_Hand = null; });
            m_WheelRest = m_Wheel.localRotation;
            RefreshLamps();
        }

        void Update()
        {
            if (completed || m_Hand == null) return;
            var local = transform.InverseTransformPoint(InteractionUtil.HandPosition(m_Hand, m_Interactable)) - m_Wheel.localPosition;
            local.z = 0f;
            if (local.sqrMagnitude < 0.03f * 0.03f) { m_HasAngle = false; return; } // too close to the hub to read an angle
            var a = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
            if (!m_HasAngle) { m_LastAngle = a; m_HasAngle = true; return; }
            var d = Mathf.Clamp(Mathf.DeltaAngle(m_LastAngle, a), -45f, 45f);
            m_LastAngle = a;
            Turn(d);
        }

        /// <summary>Adds rotation in degrees (positive = counter-clockwise seen from the front).</summary>
        public void Turn(float degrees)
        {
            if (completed) return;
            var before = Mathf.Abs(m_Turned);
            m_Turned += degrees;
            m_Wheel.localRotation = m_WheelRest * Quaternion.Euler(0f, 0f, m_Turned);
            var now = Mathf.Abs(m_Turned);
            if (Mathf.FloorToInt(now / 45f) != Mathf.FloorToInt(before / 45f) && Time.time >= m_NextSqueak)
            {
                m_NextSqueak = Time.time + 0.12f;
                if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.valveSqueak, 0.7f);
                if (m_Hand != null) InteractionUtil.Haptic(m_Hand, 0.25f, 0.04f);
            }
            RefreshLamps();
            if (progress >= 1f) Complete();
        }

        void Complete()
        {
            completed = true;
            if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.switchClunk, 1f);
            if (m_Hand != null) InteractionUtil.Haptic(m_Hand, 0.7f, 0.15f);
            m_Hand = null;
            m_Interactable.enabled = false;
            onCompleted.Invoke();
        }

        void RefreshLamps()
        {
            if (m_ProgressLamps == null) return;
            var lit = Mathf.FloorToInt(progress * m_ProgressLamps.Length + 0.001f);
            for (var i = 0; i < m_ProgressLamps.Length; i++)
            {
                var r = m_ProgressLamps[i];
                if (r == null) continue;
                var m = i < lit ? m_LampOn : m_LampOff;
                if (m != null && r.sharedMaterial != m) r.sharedMaterial = m;
            }
        }
    }
}
