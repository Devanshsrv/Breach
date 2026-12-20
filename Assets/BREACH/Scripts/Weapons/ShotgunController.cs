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
    /// Pump-action shotgun. Shares the rifle's handling stack (XRGrabInteractable + XRGeneralGrabTransformer
    /// + <see cref="WeaponGrabRules"/>): first hand = pistol grip (trigger hand), second hand = pump.
    /// - Fire: trigger on the grip hand. Needs a chambered shell. 8 pellets in a cone, damage per pellet
    ///   falls off with distance (devastating up close, weak past ~15 m).
    /// - Pump: with the support hand on the fore-end, pull it back toward you then push it forward.
    ///   That chambers the next shell from the tube. Firing is blocked while the pump is back.
    /// - Load: take a shell from the chest holder and push it into the loading port under the receiver.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    [DisallowMultipleComponent]
    public class ShotgunController : MonoBehaviour
    {
        [Header("Firing")]
        [SerializeField] Transform m_Muzzle;
        [SerializeField] int m_Pellets = 8;
        [Tooltip("Half-angle of the pellet cone (degrees).")]
        [SerializeField] float m_SpreadAngle = 5.5f;
        [SerializeField] float m_DamageNear = 15f;
        [SerializeField] float m_DamageFar = 3f;
        [SerializeField] float m_FalloffStart = 4f;
        [SerializeField] float m_FalloffEnd = 18f;
        [SerializeField] float m_Range = 30f;
        [SerializeField] float m_MinShotInterval = 0.25f;
        [SerializeField] LayerMask m_HitMask = ~0;

        [Header("Ammunition")]
        [SerializeField] int m_TubeCapacity = 6;
        [SerializeField] int m_StartTube = 4;
        [SerializeField] bool m_StartChambered = false;
        [Tooltip("Shells added to the chest holder the first time the shotgun is picked up.")]
        [SerializeField] int m_ShellsOnFirstPickup = 8;
        [SerializeField] ShellPouch m_Pouch;

        [Header("Pump")]
        [SerializeField] Transform m_Pump;
        [Tooltip("Pump travel in metres (weapon space).")]
        [SerializeField] float m_PumpTravel = 0.09f;

        [Header("Loading port")]
        [SerializeField] Transform m_LoadingPort;
        [SerializeField] float m_InsertDistance = 0.08f;

        [Header("Feedback")]
        [SerializeField] Transform m_Visuals;
        [SerializeField] float m_RecoilKickDegrees = 7f;
        [SerializeField] ParticleSystem m_MuzzleFlash;
        [SerializeField] Light m_MuzzleLight;
        [SerializeField] ParticleSystem m_ImpactParticles;
        [SerializeField] AudioSource m_Audio;

        [Header("Ammo display")]
        [SerializeField] Text m_TubeText;
        [SerializeField] Image m_ChamberLamp;
        [SerializeField] Text m_ReserveText;

        static readonly Color k_ImpactWorld = new Color(1f, 0.85f, 0.5f);
        static readonly Color k_ImpactEnemy = new Color(0.55f, 0.05f, 0.05f);
        static readonly Color k_LampOn = new Color(0.3f, 1f, 0.4f);
        static readonly Color k_LampOff = new Color(0.25f, 0.08f, 0.08f);
        static string[] s_Numbers;

        XRGrabInteractable m_Grab;
        int m_Tube;
        bool m_Chambered;
        bool m_PumpBack;
        bool m_FirstPickupDone;
        float m_NextShot;
        float m_LightOff;
        float m_Recoil;
        IXRSelectInteractor m_PumpHand;
        float m_PumpGrabZ;
        float m_PumpBackMinZ;
        float m_PumpOffset;
        Vector3 m_PumpRest;
        Quaternion m_VisualsRest;
        ParticleSystem.EmitParams m_Emit;

        public int tubeShells => m_Tube;
        public int tubeCapacity => m_TubeCapacity;
        BulletTracers m_Tracers;
        public Transform loadingPort => m_LoadingPort;
        public bool chambered => m_Chambered;
        public bool pumpIsBack => m_PumpBack;
        public float pumpOffset => m_PumpOffset;
        public int reserveShells => m_Pouch != null ? m_Pouch.reserveShells : 0;

        void Awake()
        {
            m_Grab = GetComponent<XRGrabInteractable>();
            if (s_Numbers == null)
            {
                s_Numbers = new string[100];
                for (var i = 0; i < s_Numbers.Length; ++i) s_Numbers[i] = i.ToString();
            }
            m_Tube = Mathf.Clamp(m_StartTube, 0, m_TubeCapacity);
            m_Chambered = m_StartChambered;
            if (m_Pump != null) m_PumpRest = transform.InverseTransformPoint(m_Pump.position);
            if (m_Visuals != null) m_VisualsRest = m_Visuals.localRotation;
            if (m_MuzzleLight != null) m_MuzzleLight.enabled = false;
            if (m_ImpactParticles != null) m_ImpactParticles.transform.SetParent(null, true);
        }

        void OnEnable()
        {
            m_Grab.activated.AddListener(OnActivated);
            m_Grab.selectEntered.AddListener(OnSelectEntered);
        }

        void OnDisable()
        {
            m_Grab.activated.RemoveListener(OnActivated);
            m_Grab.selectEntered.RemoveListener(OnSelectEntered);
        }

        void Start()
        {
            if (m_Pouch == null) m_Pouch = FindObjectOfType<ShellPouch>();
            if (m_Pouch != null) m_Pouch.changed += RefreshDisplay;
            RefreshDisplay();
        }

        void OnDestroy()
        {
            if (m_Pouch != null) m_Pouch.changed -= RefreshDisplay;
            if (m_ImpactParticles != null) Destroy(m_ImpactParticles.gameObject);
        }

        void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (m_FirstPickupDone || args.interactorObject is XRSocketInteractor)
                return;
            m_FirstPickupDone = true;
            if (m_Pouch == null) m_Pouch = FindObjectOfType<ShellPouch>();
            if (m_Pouch != null) m_Pouch.AddShells(m_ShellsOnFirstPickup);
        }

        void OnActivated(ActivateEventArgs args)
        {
            if (!(args.interactorObject is IXRSelectInteractor hand) || hand != PrimaryHand())
                return;
            TryFire();
        }

        void Update()
        {
            UpdatePump();
            UpdateLoading();
            if (m_MuzzleLight != null && m_MuzzleLight.enabled && Time.time >= m_LightOff)
                m_MuzzleLight.enabled = false;
            if (m_Visuals != null && m_Recoil > 0f)
            {
                m_Recoil = Mathf.MoveTowards(m_Recoil, 0f, Time.deltaTime * m_RecoilKickDegrees * 8f);
                m_Visuals.localRotation = m_VisualsRest * Quaternion.Euler(-m_Recoil, 0f, 0f);
            }
        }

        // ---------------------------------------------------------------- pump
        void UpdatePump()
        {
            var support = SupportHand();
            if (support != m_PumpHand)
            {
                m_PumpHand = support;
                if (support != null)
                    m_PumpGrabZ = HandZ(support);
            }

            // Strokes are measured relative to where the hand actually is, so natural drift of the
            // support hand while aiming can't leave the pump stuck half-way:
            //   back    = hand moved >= 65% of travel behind its most-forward position
            //   forward = hand then moved >= 60% of travel forward from the furthest-back point.
            var completed = false;
            if (support != null)
            {
                var z = HandZ(support);
                if (!m_PumpBack)
                {
                    if (z > m_PumpGrabZ) m_PumpGrabZ = z;
                    if (m_PumpGrabZ - z >= m_PumpTravel * 0.65f)
                    {
                        m_PumpBack = true;
                        m_PumpBackMinZ = z;
                        PlayOneShot(BreachSfx.pumpBack, 0.9f, 1f);
                        Pulse(support, 0.35f, 0.04f);
                    }
                }
                else
                {
                    if (z < m_PumpBackMinZ) m_PumpBackMinZ = z;
                    if (z - m_PumpBackMinZ >= m_PumpTravel * 0.6f)
                    {
                        m_PumpGrabZ = z; // new rest
                        completed = true;
                    }
                }
                m_PumpOffset = Mathf.Clamp(m_PumpGrabZ - z, 0f, m_PumpTravel);
            }
            else
            {
                m_PumpOffset = Mathf.MoveTowards(m_PumpOffset, 0f, Time.deltaTime * 1.5f);
                if (m_PumpBack && m_PumpOffset <= 0f) completed = true; // let go mid-stroke: spring closes it
            }

            if (completed)
            {
                m_PumpBack = false;
                if (!m_Chambered && m_Tube > 0)
                {
                    m_Tube--;
                    m_Chambered = true;
                }
                PlayOneShot(BreachSfx.pumpForward, 1f, 1f);
                Pulse(support, 0.5f, 0.05f);
                Pulse(PrimaryHand(), 0.25f, 0.04f);
                RefreshDisplay();
            }

            if (m_Pump != null)
                m_Pump.position = transform.TransformPoint(m_PumpRest - Vector3.forward * m_PumpOffset);
        }

        float HandZ(IXRSelectInteractor hand) => transform.InverseTransformPoint(hand.GetAttachTransform(m_Grab).position).z;

        /// <summary>Simulates a full pump stroke (used by tests and as a fallback).</summary>
        public void CyclePump()
        {
            m_PumpBack = true;
            m_PumpOffset = 0f;
            m_PumpBack = false;
            if (!m_Chambered && m_Tube > 0) { m_Tube--; m_Chambered = true; }
            PlayOneShot(BreachSfx.pumpForward, 1f, 1f);
            RefreshDisplay();
        }

        // ---------------------------------------------------------------- loading
        void UpdateLoading()
        {
            if (m_LoadingPort == null || m_Tube >= m_TubeCapacity)
                return;
            var list = ShotgunShell.active;
            var maxSqr = m_InsertDistance * m_InsertDistance;
            for (var i = 0; i < list.Count; ++i)
            {
                var shell = list[i];
                var hand = shell.heldByHand;
                if (hand == null)
                    continue;
                if ((shell.transform.position - m_LoadingPort.position).sqrMagnitude > maxSqr)
                    continue;
                InsertShell(shell, hand);
                return;
            }
        }

        void InsertShell(ShotgunShell shell, IXRSelectInteractor hand)
        {
            var manager = shell.grab.interactionManager;
            if (manager != null)
                manager.SelectExit(hand, (IXRSelectInteractable)shell.grab);
            Destroy(shell.gameObject);
            m_Tube++;
            PlayOneShot(BreachSfx.shellInsert, 1f, Random.Range(0.95f, 1.05f));
            Pulse(hand, 0.3f, 0.03f);
            RefreshDisplay();
        }

        /// <summary>Adds a shell straight to the tube (tests / scripted use). Returns false when full.</summary>
        public bool LoadShell()
        {
            if (m_Tube >= m_TubeCapacity) return false;
            m_Tube++;
            RefreshDisplay();
            return true;
        }

        // ---------------------------------------------------------------- firing
        public bool TryFire()
        {
            if (Time.time < m_NextShot)
                return false;
            var primary = PrimaryHand();
            if (primary == null)
                return false;
            m_NextShot = Time.time + m_MinShotInterval;
            if (!m_Chambered || m_PumpBack)
            {
                PlayOneShot(BreachSfx.dryFire, 0.8f, 0.85f);
                Pulse(primary, 0.15f, 0.02f);
                return false;
            }
            m_Chambered = false;
            Fire(primary);
            RefreshDisplay();
            return true;
        }

        void Fire(IXRSelectInteractor primary)
        {
            var origin = m_Muzzle.position;
            var fwd = m_Muzzle.forward;
            var right = m_Muzzle.right;
            var up = m_Muzzle.up;
            var tan = Mathf.Tan(m_SpreadAngle * Mathf.Deg2Rad);
            var phase = Random.value * Mathf.PI * 2f;

            for (var p = 0; p < m_Pellets; ++p)
            {
                // Stratified cone: one pellet near the centre, the rest spread evenly around a ring with jitter.
                float r, a;
                if (p == 0) { r = tan * 0.15f * Random.value; a = Random.value * Mathf.PI * 2f; }
                else { r = tan * (0.45f + 0.55f * Random.value); a = phase + (p - 1) * (Mathf.PI * 2f / (m_Pellets - 1)) + Random.Range(-0.25f, 0.25f); }
                var dir = (fwd + right * (Mathf.Cos(a) * r) + up * (Mathf.Sin(a) * r)).normalized;

                if (m_Tracers == null) m_Tracers = GetComponent<BulletTracers>();
                var landed = Physics.Raycast(origin, dir, out var hit, m_Range, m_HitMask, QueryTriggerInteraction.Ignore);
                if (m_Tracers != null) m_Tracers.Emit(origin, landed ? hit.point : origin + dir * m_Range);
                if (!landed)
                    continue;
                var t = Mathf.InverseLerp(m_FalloffStart, m_FalloffEnd, hit.distance);
                var damage = Mathf.Lerp(m_DamageNear, m_DamageFar, t);
                var target = hit.collider.GetComponentInParent<IDamageable>();
                var isEnemy = target != null && !target.isDead;
                if (isEnemy)
                    target.TakeDamage(damage, hit.point, dir);
                EmitImpact(hit.point, hit.normal, isEnemy ? k_ImpactEnemy : k_ImpactWorld, isEnemy ? 5 : 3);
            }

            if (m_MuzzleFlash != null) m_MuzzleFlash.Emit(2);
            if (m_MuzzleLight != null) { m_MuzzleLight.enabled = true; m_LightOff = Time.time + 0.06f; }
            m_Recoil = m_RecoilKickDegrees;
            PlayOneShot(BreachSfx.shotgunBlast, 1f, Random.Range(0.95f, 1.03f));
            Pulse(primary, 1f, 0.12f);
            var support = SupportHand();
            if (support != null) Pulse(support, 0.7f, 0.1f);
        }

        void EmitImpact(Vector3 point, Vector3 normal, Color color, int count)
        {
            if (m_ImpactParticles == null) return;
            m_ImpactParticles.transform.SetPositionAndRotation(point + normal * 0.01f, Quaternion.LookRotation(normal));
            m_Emit.startColor = color;
            m_Emit.applyShapeToPosition = true;
            m_ImpactParticles.Emit(m_Emit, count);
        }

        // ---------------------------------------------------------------- helpers
        IXRSelectInteractor PrimaryHand()
        {
            foreach (var i in m_Grab.interactorsSelecting)
                if (!(i is XRSocketInteractor)) return i;
            return null;
        }

        IXRSelectInteractor SupportHand()
        {
            var seen = false;
            foreach (var i in m_Grab.interactorsSelecting)
            {
                if (i is XRSocketInteractor) continue;
                if (seen) return i;
                seen = true;
            }
            return null;
        }

        void RefreshDisplay()
        {
            if (m_TubeText != null) m_TubeText.text = s_Numbers[Mathf.Clamp(m_Tube, 0, 99)];
            if (m_ChamberLamp != null) m_ChamberLamp.color = m_Chambered ? k_LampOn : k_LampOff;
            if (m_ReserveText != null) m_ReserveText.text = s_Numbers[Mathf.Clamp(reserveShells, 0, 99)];
        }

        void PlayOneShot(AudioClip clip, float volume, float pitch)
        {
            if (m_Audio == null || clip == null) return;
            m_Audio.pitch = pitch;
            m_Audio.PlayOneShot(clip, volume);
        }

        static void Pulse(IXRSelectInteractor hand, float amplitude, float duration)
        {
            if (hand is Component c)
            {
                var h = c.GetComponentInParent<HapticImpulsePlayer>();
                if (h != null) h.SendHapticImpulse(amplitude, duration);
            }
        }
    }
}
