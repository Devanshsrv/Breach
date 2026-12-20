using Breach.Combat;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Weapons
{
    /// <summary>
    /// Rifle firing: trigger (XRI Activate) on the PRIMARY hand only, automatic fire with a capped
    /// fire rate, ammo from the seated <see cref="Magazine"/>, hitscan raycast damage, muzzle flash,
    /// impact particles, audio and haptics, plus the rifle-mounted ammo counter.
    /// Works alongside <see cref="WeaponGrabRules"/> (two-handed holding) and <see cref="MagazineWell"/>.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    [DisallowMultipleComponent]
    public class RifleController : MonoBehaviour
    {
        [Header("Firing")]
        [SerializeField] Transform m_Muzzle;
        [SerializeField] MagazineWell m_MagazineWell;
        [SerializeField] bool m_Automatic = true;
        [Tooltip("Seconds between shots (0.11 ≈ 545 rounds/min).")]
        [SerializeField] float m_FireInterval = 0.11f;
        [SerializeField] float m_Damage = 20f;
        [SerializeField] float m_Range = 80f;
        [Tooltip("What bullets can hit. Exclude Player, Weapon, Grabbable, Ignore Raycast and UI.")]
        [SerializeField] LayerMask m_HitMask = ~0;

        [Header("Feedback")]
        [SerializeField] ParticleSystem m_MuzzleFlash;
        [SerializeField] Light m_MuzzleLight;
        [SerializeField] float m_MuzzleLightTime = 0.04f;
        [Tooltip("World-space particle system used for impacts (emitted at the hit point).")]
        [SerializeField] ParticleSystem m_ImpactParticles;
        [SerializeField] Color m_ImpactColorWorld = new Color(1f, 0.85f, 0.5f);
        [SerializeField] Color m_ImpactColorEnemy = new Color(0.55f, 0.05f, 0.05f);
        [SerializeField] AudioSource m_Audio;
        [SerializeField] float m_PrimaryHaptic = 0.7f;
        [SerializeField] float m_SupportHaptic = 0.35f;
        [SerializeField] float m_HapticDuration = 0.05f;

        [Header("Ammo display")]
        [SerializeField] Text m_AmmoText;
        [SerializeField] Text m_ReserveText;
        [SerializeField] MagazinePouch m_Pouch;

        static string[] s_Numbers;

        XRGrabInteractable m_Grab;
        IXRSelectInteractor m_TriggerHand;
        bool m_TriggerHeld;
        float m_NextFireTime;
        float m_LightOffTime;
        ParticleSystem.EmitParams m_EmitParams;

        /// <summary>Rounds in the seated magazine (0 when no magazine is seated).</summary>
        public int roundsInMagazine => m_MagazineWell != null && m_MagazineWell.current != null ? m_MagazineWell.current.rounds : 0;
        public bool hasMagazine => m_MagazineWell != null && m_MagazineWell.current != null;

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            if (s_Numbers == null)
            {
                s_Numbers = new string[1000];
                for (var i = 0; i < s_Numbers.Length; ++i)
                    s_Numbers[i] = i.ToString();
            }
            if (m_MuzzleLight != null)
                m_MuzzleLight.enabled = false;
            if (m_ImpactParticles != null)
                m_ImpactParticles.transform.SetParent(null, true); // world-space pool, independent of the rifle
        }

        void OnEnable()
        {
            m_Grab.activated.AddListener(OnActivated);
            m_Grab.deactivated.AddListener(OnDeactivated);
            m_Grab.selectExited.AddListener(OnSelectExited);
            if (m_MagazineWell != null)
                m_MagazineWell.magazineChanged += OnMagazineChanged;
        }

        void Start()
        {
            if (m_Pouch == null)
                m_Pouch = FindObjectOfType<MagazinePouch>();
            if (m_Pouch != null)
                m_Pouch.changed += RefreshAmmoDisplay;
            RefreshAmmoDisplay();
        }

        void OnDisable()
        {
            m_Grab.activated.RemoveListener(OnActivated);
            m_Grab.deactivated.RemoveListener(OnDeactivated);
            m_Grab.selectExited.RemoveListener(OnSelectExited);
            if (m_MagazineWell != null)
                m_MagazineWell.magazineChanged -= OnMagazineChanged;
            m_TriggerHeld = false;
        }

        void OnDestroy()
        {
            if (m_Pouch != null)
                m_Pouch.changed -= RefreshAmmoDisplay;
            if (m_ImpactParticles != null)
                Destroy(m_ImpactParticles.gameObject);
        }

        void OnActivated(ActivateEventArgs args)
        {
            // Only the hand on the primary (pistol) grip pulls the trigger; the support hand's trigger is ignored.
            if (!(args.interactorObject is IXRSelectInteractor hand) || hand != PrimaryHand())
                return;
            m_TriggerHand = hand;
            m_TriggerHeld = true;
            TryFire();
        }

        void OnDeactivated(DeactivateEventArgs args)
        {
            if (args.interactorObject is IXRSelectInteractor hand && hand == m_TriggerHand)
                m_TriggerHeld = false;
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (args.interactorObject == m_TriggerHand)
            {
                m_TriggerHeld = false;
                m_TriggerHand = null;
            }
        }

        void Update()
        {
            if (m_TriggerHeld && m_Automatic && Time.time >= m_NextFireTime)
                TryFire();
            if (m_MuzzleLight != null && m_MuzzleLight.enabled && Time.time >= m_LightOffTime)
                m_MuzzleLight.enabled = false;
        }

        /// <summary>Attempts one shot (respects fire rate, holding state and ammo).</summary>
        public bool TryFire()
        {
            if (Time.time < m_NextFireTime)
                return false;
            m_NextFireTime = Time.time + m_FireInterval;

            if (PrimaryHand() == null)
            {
                m_TriggerHeld = false;
                return false;
            }

            var mag = m_MagazineWell != null ? m_MagazineWell.current : null;
            if (mag == null || !mag.TryConsumeRound())
            {
                // Empty or no magazine: dry click, stop automatic fire until the trigger is pulled again.
                m_TriggerHeld = false;
                PlayOneShot(BreachSfx.dryFire, 0.7f, 1f);
                Pulse(PrimaryHand(), 0.15f, 0.02f);
                return false;
            }

            Fire();
            RefreshAmmoDisplay();
            return true;
        }

        RifleRecoil m_Recoil;
        BulletTracers m_Tracers;

        void Fire()
        {
            var origin = m_Muzzle.position;
            var dir = m_Muzzle.forward;

            if (m_MuzzleFlash != null)
                m_MuzzleFlash.Emit(1);
            if (m_MuzzleLight != null)
            {
                m_MuzzleLight.enabled = true;
                m_LightOffTime = Time.time + m_MuzzleLightTime;
            }
            PlayOneShot(BreachSfx.gunshot, 1f, Random.Range(0.94f, 1.06f));

            var primary = PrimaryHand();
            Pulse(primary, m_PrimaryHaptic, m_HapticDuration);
            foreach (var i in m_Grab.interactorsSelecting)
            {
                if (i != primary && !(i is XRSocketInteractor))
                    Pulse(i, m_SupportHaptic, m_HapticDuration);
            }

            // Physical recoil (moves the held rifle, so the next shots climb if it is held one-handed).
            if (m_Recoil == null) m_Recoil = GetComponent<RifleRecoil>();
            if (m_Recoil != null) m_Recoil.Kick();

            // Hitscan: one raycast per shot, so damage is applied at most once per shot. The range is
            // long enough to cross any room, so a hit on a distant enemy always registers.
            if (m_Tracers == null) m_Tracers = GetComponent<BulletTracers>();
            var hitSomething = Physics.Raycast(origin, dir, out var hit, m_Range, m_HitMask, QueryTriggerInteraction.Ignore);
            if (m_Tracers != null) m_Tracers.Emit(origin, hitSomething ? hit.point : origin + dir * m_Range);
            if (hitSomething)
            {
                var damageable = hit.collider.GetComponentInParent<IDamageable>();
                var isEnemy = damageable != null && !damageable.isDead;
                if (isEnemy)
                    damageable.TakeDamage(m_Damage, hit.point, dir);
                EmitImpact(hit.point, hit.normal, isEnemy ? m_ImpactColorEnemy : m_ImpactColorWorld, isEnemy ? 10 : 6);
            }
        }

        void EmitImpact(Vector3 point, Vector3 normal, Color color, int count)
        {
            if (m_ImpactParticles == null)
                return;
            m_ImpactParticles.transform.SetPositionAndRotation(point + normal * 0.01f, Quaternion.LookRotation(normal));
            m_EmitParams.startColor = color;
            m_EmitParams.applyShapeToPosition = true;
            m_ImpactParticles.Emit(m_EmitParams, count);
        }

        IXRSelectInteractor PrimaryHand()
        {
            foreach (var i in m_Grab.interactorsSelecting)
            {
                if (!(i is XRSocketInteractor))
                    return i; // first hand to grab = primary grip
            }
            return null;
        }

        void OnMagazineChanged(Magazine mag) => RefreshAmmoDisplay();

        void RefreshAmmoDisplay()
        {
            if (m_AmmoText != null)
                m_AmmoText.text = hasMagazine ? Num(roundsInMagazine) : "--";
            if (m_ReserveText != null)
                m_ReserveText.text = m_Pouch != null ? Num(m_Pouch.reserveRounds) : "0";
        }

        static string Num(int n) => n >= 0 && n < s_Numbers.Length ? s_Numbers[n] : n.ToString();

        void PlayOneShot(AudioClip clip, float volume, float pitch)
        {
            if (m_Audio == null || clip == null)
                return;
            m_Audio.pitch = pitch;
            m_Audio.PlayOneShot(clip, volume);
        }

        static void Pulse(IXRSelectInteractor hand, float amplitude, float duration)
        {
            if (hand is Component c)
            {
                var haptics = c.GetComponentInParent<HapticImpulsePlayer>();
                if (haptics != null)
                    haptics.SendHapticImpulse(amplitude, duration);
            }
        }
    }
}
