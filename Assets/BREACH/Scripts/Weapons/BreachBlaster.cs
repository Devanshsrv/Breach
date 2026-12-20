using System.Collections.Generic;
using Breach.Combat;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Weapons
{
    /// <summary>
    /// The Breach Blaster: an energy projection built into the player's own hands, fired with a
    /// two-handed thrust (inspired by a martial-arts energy-blast pose). No weapon is held.
    ///
    /// Gesture (all relative to the head, so it works standing or seated, facing any way):
    ///   GATHER: both hands empty, within ~30 cm of each other, in front of the body
    ///           (≥ 10 cm ahead of the head) between hip and chin height. Held → energy charges
    ///           between the hands (~1 s), with a growing orb, light, rising sound and haptics.
    ///   FIRE:   once charged, thrust both hands forward together (≥ 0.85 m/s, arms ≥ 32 cm out),
    ///           or keep the hands extended and together for half a second, or (fallback) pull
    ///           either trigger while still in the pose. A bolt flies along the arms' direction
    ///           (with aim assist toward registered targets), 3 s cooldown.
    ///   CANCEL: separate or drop the hands; the charge drains away.
    /// Dormant until the encounter <see cref="Arm"/>s it; the gauntlet glow and wrist bar show the
    /// combat energy collected towards it (<see cref="SetEnergy"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public class BreachBlaster : MonoBehaviour
    {
        // ---- target registry (boss, enclosure)
        static readonly List<IBlasterTarget> s_Targets = new List<IBlasterTarget>();
        public static IReadOnlyList<IBlasterTarget> targets => s_Targets;
        public static void Register(IBlasterTarget t) { if (t != null && !s_Targets.Contains(t)) s_Targets.Add(t); }
        public static void Unregister(IBlasterTarget t) => s_Targets.Remove(t);

        [Header("Tracking (existing XR rig)")]
        [SerializeField] Transform m_Head;
        [SerializeField] Transform m_LeftHand;
        [SerializeField] Transform m_RightHand;
        [SerializeField] XRBaseInputInteractor m_LeftInteractor;
        [SerializeField] XRBaseInputInteractor m_RightInteractor;
        [SerializeField] HapticImpulsePlayer m_LeftHaptics;
        [SerializeField] HapticImpulsePlayer m_RightHaptics;

        [Header("Gesture tolerances")]
        [SerializeField] float m_TogetherMax = 0.30f;
        [SerializeField] float m_TogetherRelease = 0.42f;
        [SerializeField] float m_MinForward = 0.10f;
        [SerializeField] float m_MinHeight = -0.9f;
        [SerializeField] float m_MaxHeight = 0.15f;
        [SerializeField] float m_SettleTime = 0.15f;
        [SerializeField] float m_ChargeTime = 1.0f;
        [SerializeField] float m_ThrustSpeed = 0.85f;
        [SerializeField] float m_ThrustForward = 0.32f;
        [SerializeField] float m_HoldExtendedForward = 0.42f;
        [SerializeField] float m_HoldExtendedTime = 0.5f;
        [SerializeField] float m_Cooldown = 3f;
        [SerializeField] float m_AimAssistDegrees = 20f;
        [SerializeField] float m_AimAssistPitch = 35f;

        [Header("Visuals")]
        [SerializeField] Transform m_Orb;
        [SerializeField] Renderer m_OrbCore;
        [SerializeField] Renderer m_OrbShell;
        [SerializeField] Light m_OrbLight;
        [SerializeField] ParticleSystem m_OrbParticles;
        [SerializeField] Renderer[] m_Gauntlets;
        [SerializeField] Image[] m_Segments;
        [SerializeField] Text m_StatusText;
        [SerializeField] BlasterBolt m_BoltTemplate;
        [SerializeField] AudioSource m_Audio;
        [SerializeField] AudioSource m_ChargeAudio;
        [SerializeField] Color m_Energy = new Color(0.35f, 0.85f, 1f);

        static readonly int k_Emission = Shader.PropertyToID("_EmissionColor");
        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");

        MaterialPropertyBlock m_Block;
        float m_EnergyFraction, m_Charge, m_PoseTime, m_PoseLostTime, m_CooldownUntil, m_PrevForward, m_ForwardSpeed, m_ExtendedTime, m_NextHaptic;
        bool m_Armed, m_InPose, m_Charged, m_HasPrev, m_NeedsRelease;
        int m_Kills, m_Required = 1;

        public bool armed => m_Armed;
        public bool charged => m_Charged;
        public float charge => m_Charge;
        public bool inPose => m_InPose;
        public int shotsFired { get; private set; }
        public float cooldownRemaining => Mathf.Max(0f, m_CooldownUntil - Time.time);
        public event System.Action<BlasterBolt> fired;

        void Awake()
        {
            m_Block = new MaterialPropertyBlock();
            if (m_Orb != null) m_Orb.gameObject.SetActive(false);
            if (m_OrbLight != null) m_OrbLight.enabled = false;
            RefreshUi();
        }

        // ================================================================ encounter API
        /// <summary>Combat energy collected towards the Blaster (kills / required).</summary>
        public void SetEnergy(int kills, int required)
        {
            m_Kills = Mathf.Max(0, kills);
            m_Required = Mathf.Max(1, required);
            m_EnergyFraction = Mathf.Clamp01(m_Kills / (float)m_Required);
            RefreshUi();
        }

        public void Arm()
        {
            if (m_Armed) return;
            m_Armed = true;
            m_EnergyFraction = 1f;
            if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.blasterReady, 1f);
            Haptic(0.8f, 0.25f);
            RefreshUi();
        }

        /// <summary>Power spent (after the enclosure): back to dormant, gauntlets dark.</summary>
        public void Deplete()
        {
            m_Armed = false;
            m_EnergyFraction = 0f;
            m_Kills = 0;
            CancelCharge(true);
            RefreshUi();
        }

        // ================================================================ gesture
        void Update()
        {
            if (m_Head == null || m_LeftHand == null || m_RightHand == null) return;

            var head = m_Head.position;
            var fwd = Vector3.ProjectOnPlane(m_Head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(m_Head.up, Vector3.up);
            fwd.Normalize();
            var l = m_LeftHand.position;
            var r = m_RightHand.position;
            var mid = (l + r) * 0.5f;
            var apart = Vector3.Distance(l, r);
            var lf = Vector3.Dot(l - head, fwd);
            var rf = Vector3.Dot(r - head, fwd);
            var forward = Vector3.Dot(mid - head, fwd);
            var lu = l.y - head.y;
            var ru = r.y - head.y;
            var free = !Holding(m_LeftInteractor) && !Holding(m_RightInteractor);

            // Forward speed of the hands (smoothed) for the thrust.
            if (m_HasPrev && Time.deltaTime > 0f)
                m_ForwardSpeed = Mathf.Lerp(m_ForwardSpeed, (forward - m_PrevForward) / Time.deltaTime, 0.5f);
            m_PrevForward = forward;
            m_HasPrev = true;

            var maxApart = m_InPose ? m_TogetherRelease : m_TogetherMax;
            var pose = free && apart <= maxApart && lf >= m_MinForward && rf >= m_MinForward
                && lu >= m_MinHeight && lu <= m_MaxHeight && ru >= m_MinHeight && ru <= m_MaxHeight;

            if (pose) { m_PoseTime += Time.deltaTime; m_PoseLostTime = 0f; }
            else { m_PoseLostTime += Time.deltaTime; if (m_PoseLostTime > 0.12f) { m_PoseTime = 0f; m_NeedsRelease = false; } }
            // After a shot the hands must drop or part before the next charge (no auto-repeat).
            m_InPose = !m_NeedsRelease && (m_PoseTime >= m_SettleTime || (m_InPose && m_PoseLostTime < 0.12f));

            var ready = m_Armed && Time.time >= m_CooldownUntil;
            if (ready && m_InPose)
            {
                if (!m_Charged)
                {
                    if (m_Charge <= 0f && m_ChargeAudio != null) { m_ChargeAudio.clip = BreachSfx.blasterCharge; m_ChargeAudio.Play(); }
                    m_Charge = Mathf.Min(1f, m_Charge + Time.deltaTime / m_ChargeTime);
                    if (m_Charge >= 1f)
                    {
                        m_Charged = true;
                        m_ExtendedTime = 0f;
                        if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.blasterReady, 0.8f);
                        Haptic(0.7f, 0.12f);
                    }
                }
                else
                {
                    var thrust = m_ForwardSpeed >= m_ThrustSpeed && forward >= m_ThrustForward;
                    m_ExtendedTime = forward >= m_HoldExtendedForward ? m_ExtendedTime + Time.deltaTime : 0f;
                    var trigger = Pressed(m_LeftInteractor) || Pressed(m_RightInteractor);
                    if (thrust || m_ExtendedTime >= m_HoldExtendedTime || trigger)
                    {
                        Fire(head, mid, fwd);
                        return;
                    }
                }
                if (Time.time >= m_NextHaptic)
                {
                    m_NextHaptic = Time.time + 0.1f;
                    Haptic(m_Charged ? 0.35f : 0.12f + 0.45f * m_Charge, 0.1f);
                }
            }
            else if (m_Charge > 0f)
            {
                // Hands dropped or separated: the gathered energy bleeds away.
                m_Charge = Mathf.Max(0f, m_Charge - Time.deltaTime * 2.2f);
                if (m_Charge <= 0f) CancelCharge(false);
                else m_Charged = false;
            }

            UpdateOrb(mid, fwd);
            UpdateGauntlets();
        }

        void Fire(Vector3 head, Vector3 mid, Vector3 fwd)
        {
            var chest = head - Vector3.up * 0.3f;
            var armDir = mid - chest;
            var dir = (armDir.normalized + m_Head.forward).normalized;
            var origin = mid + fwd * 0.12f;

            // Aim assist: lock the registered target closest to the aim line within the cone.
            // Left/right must be roughly right; up/down is generous (the boss core is ~3.5 m up,
            // while a natural two-hand thrust is close to level).
            IBlasterTarget lockOn = null;
            var best = float.MaxValue;
            var flatDir = Vector3.ProjectOnPlane(dir, Vector3.up);
            foreach (var t in s_Targets)
            {
                if (t == null || !t.isTargetable) continue;
                var to = t.aimPoint - origin;
                var yaw = Vector3.Angle(flatDir, Vector3.ProjectOnPlane(to, Vector3.up));
                var pitch = Mathf.Abs(Vector3.SignedAngle(flatDir, to, Vector3.Cross(Vector3.up, flatDir)) - Vector3.SignedAngle(flatDir, dir, Vector3.Cross(Vector3.up, flatDir)));
                if (yaw > m_AimAssistDegrees || pitch > m_AimAssistPitch) continue;
                if (yaw < best) { best = yaw; lockOn = t; }
            }
            if (lockOn != null) dir = (lockOn.aimPoint - origin).normalized;

            if (m_BoltTemplate != null)
            {
                var bolt = Instantiate(m_BoltTemplate, origin, Quaternion.LookRotation(dir));
                bolt.gameObject.SetActive(true);
                bolt.Launch(dir, lockOn);
                fired?.Invoke(bolt);
            }
            shotsFired++;
            if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.blasterFire, 1f);
            Haptic(1f, 0.3f);
            m_CooldownUntil = Time.time + m_Cooldown;
            CancelCharge(true);
            m_NeedsRelease = true;
            RefreshUi();
        }

        /// <summary>Test hook: fires as if the gesture completed, along the head's forward.</summary>
        public void DebugFire()
        {
            if (!m_Armed || m_Head == null) return;
            var fwd = Vector3.ProjectOnPlane(m_Head.forward, Vector3.up).normalized;
            Fire(m_Head.position, m_Head.position + fwd * 0.5f - Vector3.up * 0.3f, fwd);
        }

        void CancelCharge(bool hard)
        {
            m_Charge = 0f;
            m_Charged = false;
            m_ExtendedTime = 0f;
            if (hard) { m_PoseTime = 0f; m_InPose = false; }
            if (m_ChargeAudio != null) m_ChargeAudio.Stop();
            if (m_Orb != null) m_Orb.gameObject.SetActive(false);
            if (m_OrbLight != null) m_OrbLight.enabled = false;
            if (m_OrbParticles != null && m_OrbParticles.isPlaying) m_OrbParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        // ================================================================ visuals
        void UpdateOrb(Vector3 mid, Vector3 fwd)
        {
            if (m_Orb == null) return;
            var show = m_Charge > 0f;
            if (m_Orb.gameObject.activeSelf != show) m_Orb.gameObject.SetActive(show);
            if (!show) return;
            m_Orb.position = mid + fwd * 0.06f;
            var pulse = m_Charged ? 1f + 0.08f * Mathf.Sin(Time.time * 22f) : 1f;
            var s = Mathf.Lerp(0.04f, 0.24f, m_Charge) * pulse;
            m_Orb.localScale = Vector3.one * s;
            m_Orb.Rotate(0f, 400f * Time.deltaTime, 0f, Space.Self);
            SetEmission(m_OrbCore, Color.Lerp(m_Energy, Color.white, m_Charge) * (1.5f + 4f * m_Charge));
            if (m_OrbShell != null)
            {
                m_OrbShell.GetPropertyBlock(m_Block);
                m_Block.SetColor(k_BaseColor, new Color(m_Energy.r, m_Energy.g, m_Energy.b, 0.25f + 0.45f * m_Charge));
                m_OrbShell.SetPropertyBlock(m_Block);
            }
            if (m_OrbLight != null)
            {
                m_OrbLight.enabled = true;
                m_OrbLight.intensity = 0.4f + 2.6f * m_Charge * pulse;
            }
            if (m_OrbParticles != null && !m_OrbParticles.isPlaying) m_OrbParticles.Play(true);
        }

        void UpdateGauntlets()
        {
            if (m_Gauntlets == null) return;
            float k;
            if (m_Charge > 0f) k = 1.5f + 3f * m_Charge;
            else if (m_Armed) k = Time.time < m_CooldownUntil ? 0.4f : 1.4f + 0.6f * Mathf.Sin(Time.time * 4f);
            else k = 0.08f + 0.9f * m_EnergyFraction;
            var c = m_Energy * k;
            foreach (var g in m_Gauntlets) SetEmission(g, c);
        }

        void RefreshUi()
        {
            if (m_Segments != null)
            {
                for (var i = 0; i < m_Segments.Length; i++)
                {
                    if (m_Segments[i] == null) continue;
                    var lit = m_Armed || i < Mathf.RoundToInt(m_EnergyFraction * m_Segments.Length);
                    m_Segments[i].color = lit ? new Color(m_Energy.r, m_Energy.g, m_Energy.b, 1f) : new Color(0.15f, 0.2f, 0.25f, 0.9f);
                }
            }
            if (m_StatusText != null)
            {
                if (m_Armed) m_StatusText.text = "BLASTER READY  ·  hands together, push";
                else if (m_Kills > 0) m_StatusText.text = "BLASTER  " + m_Kills + " / " + m_Required + " energy";
                else m_StatusText.text = "BLASTER  DORMANT";
            }
        }

        void LateUpdate()
        {
            if (m_StatusText != null && m_Armed)
            {
                var cd = cooldownRemaining;
                m_StatusText.text = cd > 0f ? "BLASTER  recharging " + cd.ToString("0.0") + " s" : (m_Charged ? "CHARGED  ·  push forward!" : "BLASTER READY  ·  hands together, push");
            }
        }

        void SetEmission(Renderer r, Color c)
        {
            if (r == null) return;
            r.GetPropertyBlock(m_Block);
            m_Block.SetColor(k_Emission, c);
            r.SetPropertyBlock(m_Block);
        }

        static bool Holding(XRBaseInputInteractor i) => i != null && i.hasSelection;

        static bool Pressed(XRBaseInputInteractor i) => i != null && i.activateInput != null && i.activateInput.ReadIsPerformed();

        void Haptic(float amplitude, float duration)
        {
            if (m_LeftHaptics != null) m_LeftHaptics.SendHapticImpulse(amplitude, duration);
            if (m_RightHaptics != null) m_RightHaptics.SendHapticImpulse(amplitude, duration);
        }
    }
}
