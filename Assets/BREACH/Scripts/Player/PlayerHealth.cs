using System;
using Breach.Combat;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace Breach.Player
{
    /// <summary>
    /// Player hit points with lightweight VR-safe feedback: red edge vignette (no camera shake),
    /// haptics on both controllers, a hurt sound, a wrist health readout, and a simple game-over
    /// state (locomotion stops, enemies stand down, "YOU DIED" panel shown in front of the player).
    /// Lives on the XR Origin.
    /// </summary>
    [DisallowMultipleComponent]
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [SerializeField] float m_MaxHealth = 100f;
        [SerializeField] Transform m_Head;
        [Tooltip("Ignore further hits for this long after taking damage.")]
        [SerializeField] float m_InvulnerableAfterHit = 0.25f;

        [Header("Feedback")]
        [SerializeField] Renderer m_DamageVignette;
        [SerializeField] float m_VignettePerHit = 0.55f;
        [SerializeField] float m_VignetteFadePerSecond = 0.9f;
        [SerializeField] AudioSource m_Audio;
        [SerializeField] HapticImpulsePlayer m_LeftHaptics;
        [SerializeField] HapticImpulsePlayer m_RightHaptics;

        [Header("UI")]
        [SerializeField] Text m_HealthText;
        [SerializeField] RectTransform m_HealthBarFill;
        [SerializeField] GameObject m_GameOverPanel;
        [SerializeField] float m_GameOverDistance = 1.6f;

        [Header("Game over")]
        [Tooltip("Components disabled when the player dies (e.g. move and turn providers).")]
        [SerializeField] Behaviour[] m_DisableOnDeath;

        static readonly int k_BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int k_BaseMap = Shader.PropertyToID("_BaseMap");
        static Texture2D s_VignetteTexture;
        static string[] s_Numbers;

        float m_Health;
        float m_VignetteAlpha;
        float m_InvulnerableUntil;
        MaterialPropertyBlock m_Block;

        public float maxHealth => m_MaxHealth;
        public float health => m_Health;
        public bool isDead { get; private set; }
        /// <summary>When true, damage is ignored (set when the mission is complete).</summary>
        public bool invulnerable { get; set; }
        public Transform head => m_Head != null ? m_Head : transform;

        public event Action<float, float> healthChanged; // (current, max)
        public event Action died;

        void Awake()
        {
            m_Health = m_MaxHealth;
            if (s_Numbers == null)
            {
                s_Numbers = new string[1001];
                for (var i = 0; i < s_Numbers.Length; ++i)
                    s_Numbers[i] = i.ToString();
            }
            m_Block = new MaterialPropertyBlock();
            if (m_DamageVignette != null)
            {
                m_DamageVignette.GetPropertyBlock(m_Block);
                m_Block.SetTexture(k_BaseMap, VignetteTexture());
                m_DamageVignette.SetPropertyBlock(m_Block);
                m_DamageVignette.enabled = false;
            }
            if (m_GameOverPanel != null)
                m_GameOverPanel.SetActive(false);
            RefreshUI();
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitDirection)
        {
            if (isDead || invulnerable || amount <= 0f || Time.time < m_InvulnerableUntil)
                return;
            m_InvulnerableUntil = Time.time + m_InvulnerableAfterHit;
            m_Health = Mathf.Max(0f, m_Health - amount);
            m_VignetteAlpha = Mathf.Min(0.85f, m_VignetteAlpha + m_VignettePerHit);
            if (m_LeftHaptics != null) m_LeftHaptics.SendHapticImpulse(0.8f, 0.25f);
            if (m_RightHaptics != null) m_RightHaptics.SendHapticImpulse(0.8f, 0.25f);
            if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.playerHurt, 1f);
            RefreshUI();
            healthChanged?.Invoke(m_Health, m_MaxHealth);
            if (m_Health <= 0f)
                Die();
        }

        /// <summary>Restores health (clamped to max). Ignored once dead.</summary>
        public void Heal(float amount)
        {
            if (isDead || amount <= 0f)
                return;
            m_Health = Mathf.Min(m_MaxHealth, m_Health + amount);
            RefreshUI();
            healthChanged?.Invoke(m_Health, m_MaxHealth);
        }

        void Die()
        {
            isDead = true;
            m_VignetteAlpha = 0.75f;
            if (m_DisableOnDeath != null)
            {
                foreach (var b in m_DisableOnDeath)
                {
                    if (b != null)
                        b.enabled = false;
                }
            }
            if (m_GameOverPanel != null)
            {
                var fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
                if (fwd.sqrMagnitude < 1e-4f)
                    fwd = transform.forward;
                fwd.Normalize();
                m_GameOverPanel.transform.SetPositionAndRotation(head.position + fwd * m_GameOverDistance, Quaternion.LookRotation(fwd, Vector3.up));
                m_GameOverPanel.SetActive(true);
            }
            died?.Invoke();
        }

        void Update()
        {
            if (m_DamageVignette == null)
                return;
            if (!isDead && m_VignetteAlpha > 0f)
                m_VignetteAlpha = Mathf.Max(0f, m_VignetteAlpha - m_VignetteFadePerSecond * Time.deltaTime);
            var visible = m_VignetteAlpha > 0.01f;
            if (m_DamageVignette.enabled != visible)
                m_DamageVignette.enabled = visible;
            if (visible)
            {
                m_Block.SetColor(k_BaseColor, new Color(0.75f, 0f, 0f, m_VignetteAlpha));
                m_DamageVignette.SetPropertyBlock(m_Block);
            }
        }

        void RefreshUI()
        {
            if (m_HealthText != null)
            {
                var hp = Mathf.CeilToInt(m_Health);
                m_HealthText.text = hp >= 0 && hp < s_Numbers.Length ? s_Numbers[hp] : hp.ToString();
            }
            if (m_HealthBarFill != null)
            {
                var s = m_HealthBarFill.localScale;
                s.x = m_MaxHealth > 0f ? m_Health / m_MaxHealth : 0f;
                m_HealthBarFill.localScale = s;
            }
        }

        // Radial edge texture: transparent centre, opaque edges. Generated once.
        static Texture2D VignetteTexture()
        {
            if (s_VignetteTexture != null)
                return s_VignetteTexture;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "DamageVignette" };
            var px = new Color32[size * size];
            for (var y = 0; y < size; ++y)
            {
                for (var x = 0; x < size; ++x)
                {
                    var u = (x + 0.5f) / size * 2f - 1f;
                    var v = (y + 0.5f) / size * 2f - 1f;
                    var d = Mathf.Sqrt(u * u + v * v);
                    var a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.05f, d));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            s_VignetteTexture = tex;
            return tex;
        }
    }
}
