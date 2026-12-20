using Breach.Combat;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace Breach.Player
{
    /// <summary>
    /// Evasive dash on the right (movement) thumbstick: flick the stick fully in a direction, let it
    /// snap back, and flick the same way again within 0.35 s. You burst ~2.6 m that way (relative to
    /// where you're looking, like normal movement) over 0.14 s, with a whoosh and a controller pulse.
    /// Walls stop the dash (it moves through the CharacterController). Holding the stick to walk never
    /// triggers it. 0.9 s cooldown. Camera rotation is never touched.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class ThumbstickDash : MonoBehaviour
    {
        [SerializeField] Transform m_Head;
        [SerializeField] HapticImpulsePlayer m_Haptics;
        [SerializeField] float m_Distance = 2.6f;
        [SerializeField] float m_Duration = 0.14f;
        [SerializeField] float m_Cooldown = 0.9f;
        [SerializeField] float m_FlickThreshold = 0.85f;
        [SerializeField] float m_ReleaseThreshold = 0.3f;
        [SerializeField] float m_DoubleFlickWindow = 0.35f;
        [SerializeField] float m_SameDirectionDegrees = 50f;

        InputAction m_Stick;
        CharacterController m_Controller;
        Vector2 m_FirstFlickDir;
        float m_FirstFlickTime = -10f, m_DashUntil, m_NextDash;
        bool m_Deflected;
        Vector3 m_DashVelocity;
        float m_Remaining;

        public bool dashing => m_Remaining > 0f;
        public int dashes { get; private set; }

        void Awake()
        {
            m_Controller = GetComponent<CharacterController>();
            if (m_Head == null && Camera.main != null) m_Head = Camera.main.transform;
        }

        void OnEnable()
        {
            m_Stick = new InputAction("BreachDashStick", InputActionType.Value, expectedControlType: "Vector2");
            m_Stick.AddBinding("<XRController>{RightHand}/{Primary2DAxis}");
            m_Stick.Enable();
        }

        void OnDisable()
        {
            m_Stick?.Disable();
            m_Stick?.Dispose();
        }

        void Update()
        {
            var v = m_Stick.ReadValue<Vector2>();
            var mag = v.magnitude;
            if (!m_Deflected && mag >= m_FlickThreshold)
            {
                m_Deflected = true;
                var dir = v / mag;
                if (Time.time - m_FirstFlickTime <= m_DoubleFlickWindow && Vector2.Angle(dir, m_FirstFlickDir) <= m_SameDirectionDegrees)
                {
                    m_FirstFlickTime = -10f;
                    Dash((dir + m_FirstFlickDir).normalized);
                }
                else
                {
                    m_FirstFlickDir = dir;
                    m_FirstFlickTime = Time.time;
                }
            }
            else if (m_Deflected && mag <= m_ReleaseThreshold)
            {
                m_Deflected = false;
            }

            // Distance-based (not time-boxed), so a frame hitch never shortens the dash.
            if (m_Remaining > 0f && m_Controller.enabled)
            {
                var step = Mathf.Min(m_Remaining, m_DashVelocity.magnitude * Mathf.Min(Time.deltaTime, 0.05f));
                var before = transform.position;
                m_Controller.Move(m_DashVelocity.normalized * step);
                var moved = Vector3.ProjectOnPlane(transform.position - before, Vector3.up).magnitude;
                m_Remaining = moved < step * 0.2f ? 0f : m_Remaining - step; // blocked by a wall: stop
            }
        }

        /// <summary>Dash in a stick direction (x = right, y = forward relative to the head).</summary>
        public bool Dash(Vector2 stickDirection)
        {
            if (Time.time < m_NextDash || m_Head == null || stickDirection.sqrMagnitude < 0.01f) return false;
            var fwd = Vector3.ProjectOnPlane(m_Head.forward, Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up, fwd);
            var world = (fwd * stickDirection.y + right * stickDirection.x).normalized;
            m_DashVelocity = world * (m_Distance / m_Duration);
            m_DashUntil = Time.time + m_Duration;
            m_Remaining = m_Distance;
            m_NextDash = Time.time + m_Cooldown;
            dashes++;
            AudioSource.PlayClipAtPoint(BreachSfx.dash, m_Head.position, 0.8f);
            if (m_Haptics != null) m_Haptics.SendHapticImpulse(0.5f, 0.1f);
            return true;
        }
    }
}
