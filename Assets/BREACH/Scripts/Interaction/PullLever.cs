using Breach.Combat;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Interaction
{
    /// <summary>
    /// A heavy breaker lever: grab the handle (grip) and physically pull it down through its arc.
    /// The handle follows the hand around the pivot's local X axis; past ~95% of travel it latches,
    /// clunks and fires <see cref="onPulled"/> once. Released early, it springs back up.
    /// While unpowered it only rattles and shows a hint (see <see cref="SetPowered"/>).
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    [DisallowMultipleComponent]
    public class PullLever : MonoBehaviour
    {
        [Tooltip("Rotates about its local X axis. At angle 0 the handle points along the pivot's local +Y.")]
        [SerializeField] Transform m_Pivot;
        [SerializeField] float m_UpAngle = 0f;
        [SerializeField] float m_DownAngle = 120f;
        [SerializeField] bool m_Powered = true;
        [SerializeField] Renderer[] m_Lamps;
        [SerializeField] Material m_NoPowerMaterial;
        [SerializeField] Material m_ReadyMaterial;
        [SerializeField] Material m_DoneMaterial;
        [SerializeField] string m_NoPowerTitle = "NO CONTROL POWER";
        [SerializeField] string m_NoPowerBody = "";
        [SerializeField] AudioSource m_Audio;
        public UnityEvent onPulled = new UnityEvent();

        XRSimpleInteractable m_Interactable;
        IXRSelectInteractor m_Hand;
        Quaternion m_RestRotation;
        float m_Angle, m_GrabOffset, m_NextHint, m_NextRattle;

        public bool isPulled { get; private set; }
        public bool powered => m_Powered;
        public float angle => m_Angle;

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
            m_Interactable.selectEntered.AddListener(OnGrab);
            m_Interactable.selectExited.AddListener(OnRelease);
            m_RestRotation = m_Pivot.localRotation;
            m_Angle = m_UpAngle;
            Apply();
            RefreshLamps();
        }

        public void SetPowered(bool on)
        {
            if (m_Powered == on) return;
            m_Powered = on;
            RefreshLamps();
            if (on && m_Audio != null) m_Audio.PlayOneShot(BreachSfx.confirm, 0.5f);
        }

        void OnGrab(SelectEnterEventArgs args)
        {
            if (isPulled) return;
            m_Hand = args.interactorObject;
            m_GrabOffset = HandAngle() - m_Angle;
            if (!m_Powered && Time.time >= m_NextHint)
            {
                m_NextHint = Time.time + 3f;
                if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.dryFire, 0.9f);
                Breach.World.RoomTaskHud.Highlight(); // the room task panel says what is missing
            }
        }

        void OnRelease(SelectExitEventArgs args)
        {
            if (ReferenceEquals(args.interactorObject, m_Hand)) m_Hand = null;
        }

        float HandAngle()
        {
            var parent = m_Pivot.parent;
            var p = InteractionUtil.HandPosition(m_Hand, m_Interactable);
            var v = Quaternion.Inverse(m_RestRotation) * (parent.InverseTransformPoint(p) - m_Pivot.localPosition);
            return Mathf.Atan2(v.z, v.y) * Mathf.Rad2Deg;
        }

        void Update()
        {
            if (isPulled) return;
            if (m_Hand != null)
            {
                var max = m_Powered ? m_DownAngle : m_UpAngle + 8f;
                var target = Mathf.Clamp(Mathf.DeltaAngle(0f, HandAngle() - m_GrabOffset), m_UpAngle, max);
                if (!m_Powered && target >= max - 0.5f && Time.time >= m_NextRattle)
                {
                    m_NextRattle = Time.time + 0.4f;
                    if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.dryFire, 0.5f);
                    InteractionUtil.Haptic(m_Hand, 0.3f, 0.05f);
                }
                m_Angle = target;
                if (m_Powered && m_Angle >= m_DownAngle - (m_DownAngle - m_UpAngle) * 0.05f)
                {
                    Complete();
                    return;
                }
            }
            else
            {
                m_Angle = Mathf.MoveTowards(m_Angle, m_UpAngle, 260f * Time.deltaTime);
            }
            Apply();
        }

        /// <summary>Latches the lever down (also used by tests).</summary>
        public void Complete()
        {
            if (isPulled || !m_Powered) return;
            isPulled = true;
            m_Angle = m_DownAngle;
            Apply();
            InteractionUtil.SetMaterial(m_Lamps, m_DoneMaterial);
            if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.switchClunk, 1f);
            if (m_Hand != null) InteractionUtil.Haptic(m_Hand, 0.8f, 0.15f);
            m_Hand = null;
            m_Interactable.enabled = false;
            onPulled.Invoke();
        }

        void Apply() => m_Pivot.localRotation = m_RestRotation * Quaternion.Euler(m_Angle, 0f, 0f);

        void RefreshLamps()
        {
            if (isPulled) return;
            InteractionUtil.SetMaterial(m_Lamps, m_Powered ? m_ReadyMaterial : m_NoPowerMaterial);
        }
    }
}
