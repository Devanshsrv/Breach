using UnityEngine;

namespace Breach.Player
{
    /// <summary>
    /// Body-relative anchor for weapon slots and other body-mounted items.
    /// Follows the head position each frame but only follows head yaw (never pitch/roll),
    /// and only once the head turns past a deadzone, so looking around does not swing the slots.
    /// Yaw is tracked relative to the XR Origin, so snap turns rotate the slots instantly.
    /// Place this object as a child of the XR Origin.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class BodyAnchorFollower : MonoBehaviour
    {
        [Tooltip("Head (XR camera) transform.")]
        [SerializeField] Transform m_Head;

        [Tooltip("XR Origin root. Snap/smooth turns of the rig carry the anchor with them.")]
        [SerializeField] Transform m_Origin;

        [Tooltip("Head may turn this far (degrees) before the body starts to follow.")]
        [SerializeField] float m_YawDeadzone = 35f;

        [Tooltip("Degrees per second the body slowly re-centres under the head when inside the deadzone.")]
        [SerializeField] float m_RecenterSpeed = 45f;

        [Tooltip("Vertical offset from the head position (metres). Slots add their own offsets.")]
        [SerializeField] float m_VerticalOffset = 0f;

        float m_LocalYaw;
        bool m_Initialized;

        public Transform head { get => m_Head; set => m_Head = value; }
        public Transform origin { get => m_Origin; set => m_Origin = value; }

        void OnEnable() => m_Initialized = false;

        void LateUpdate()
        {
            if (m_Head == null)
                return;

            var originRot = m_Origin != null ? m_Origin.rotation : Quaternion.identity;
            var up = m_Origin != null ? m_Origin.up : Vector3.up;

            // Head forward flattened onto the origin's horizontal plane, expressed in origin space.
            var flatFwd = Vector3.ProjectOnPlane(m_Head.forward, up);
            if (flatFwd.sqrMagnitude < 1e-4f)
                flatFwd = Vector3.ProjectOnPlane(-m_Head.up, up); // looking straight up/down
            var localFwd = Quaternion.Inverse(originRot) * flatFwd.normalized;
            var headYaw = Mathf.Atan2(localFwd.x, localFwd.z) * Mathf.Rad2Deg;

            if (!m_Initialized)
            {
                m_LocalYaw = headYaw;
                m_Initialized = true;
            }

            var delta = Mathf.DeltaAngle(m_LocalYaw, headYaw);
            if (Mathf.Abs(delta) > m_YawDeadzone)
                m_LocalYaw += delta - Mathf.Sign(delta) * m_YawDeadzone;
            else
                m_LocalYaw = Mathf.MoveTowardsAngle(m_LocalYaw, headYaw, m_RecenterSpeed * Time.deltaTime);

            transform.SetPositionAndRotation(
                m_Head.position + up * m_VerticalOffset,
                originRot * Quaternion.Euler(0f, m_LocalYaw, 0f));
        }
    }
}
