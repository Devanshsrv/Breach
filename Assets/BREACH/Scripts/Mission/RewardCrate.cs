using Breach.Combat;
using Breach.Enemy;
using Breach.Player;
using Breach.Weapons;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Breach.Mission
{
    /// <summary>
    /// Optional-route supply crate (on an <see cref="XRSimpleInteractable"/>). Sealed (red lamp) while the
    /// guarding enemy lives; when it dies the lamp turns green and the player can open it by touching it
    /// and squeezing grip. Opening gives spare magazines and restores health, once.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    [DisallowMultipleComponent]
    public class RewardCrate : MonoBehaviour
    {
        [SerializeField] EnemyHealth[] m_Guards;
        [SerializeField] Transform m_Lid;
        [SerializeField] Vector3 m_OpenLidLocalEuler = new Vector3(-110f, 0f, 0f);
        [SerializeField] Renderer m_Lamp;
        [SerializeField] Material m_LockedMaterial;
        [SerializeField] Material m_UnlockedMaterial;
        [SerializeField] int m_SpareMagazines = 2;
        [SerializeField] float m_Heal = 100f;
        [SerializeField] AudioSource m_Audio;
        [SerializeField] MissionManager m_Mission;

        XRSimpleInteractable m_Interactable;
        bool m_Unlocked;
        float m_NextSealedMessage;

        public bool isOpen { get; private set; }
        public bool isUnlocked => m_Unlocked;

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
            m_Interactable.selectEntered.AddListener(OnSelectEntered);
            m_Interactable.activated.AddListener(OnActivated);
            SetLamp(m_LockedMaterial);
        }

        void OnEnable()
        {
            if (m_Guards == null)
                return;
            foreach (var g in m_Guards)
            {
                if (g != null)
                    g.died += Refresh;
            }
        }

        void OnDisable()
        {
            if (m_Guards == null)
                return;
            foreach (var g in m_Guards)
            {
                if (g != null)
                    g.died -= Refresh;
            }
        }

        void Start() => Refresh();

        void Refresh()
        {
            if (m_Unlocked)
                return;
            if (m_Guards != null)
            {
                foreach (var g in m_Guards)
                {
                    if (g != null && !g.isDead)
                        return;
                }
            }
            m_Unlocked = true;
            SetLamp(m_UnlockedMaterial);
            if (m_Audio != null)
                m_Audio.PlayOneShot(BreachSfx.confirm, 0.6f);
        }

        void OnSelectEntered(SelectEnterEventArgs args) => TryOpen(args.interactorObject as Component);
        void OnActivated(ActivateEventArgs args) => TryOpen(args.interactorObject as Component);

        public bool TryOpen(Component byInteractor = null)
        {
            if (isOpen)
                return false;
            if (!m_Unlocked)
            {
                if (Time.time >= m_NextSealedMessage)
                {
                    m_NextSealedMessage = Time.time + 2f;
                    if (m_Audio != null)
                        m_Audio.PlayOneShot(BreachSfx.dryFire, 0.8f);
                    if (m_Mission != null)
                        m_Mission.ShowMessage("CRATE SEALED", "Clear the area to unlock the supply crate.", false);
                }
                return false;
            }
            isOpen = true;
            if (m_Lid != null)
                m_Lid.localRotation = Quaternion.Euler(m_OpenLidLocalEuler);
            if (m_Audio != null)
                m_Audio.PlayOneShot(BreachSfx.switchClunk, 1f);
            if (byInteractor != null)
            {
                var haptics = byInteractor.GetComponentInParent<HapticImpulsePlayer>();
                if (haptics != null)
                    haptics.SendHapticImpulse(0.5f, 0.1f);
            }
            var pouch = FindObjectOfType<MagazinePouch>();
            if (pouch != null)
                pouch.AddSpares(m_SpareMagazines);
            var player = FindObjectOfType<PlayerHealth>();
            if (player != null)
                player.Heal(m_Heal);
            m_Interactable.enabled = false;
            if (m_Mission != null)
                m_Mission.ShowMessage("SUPPLIES COLLECTED", "+" + m_SpareMagazines + " magazines. Health restored.");
            return true;
        }

        void SetLamp(Material m)
        {
            if (m_Lamp != null && m != null)
                m_Lamp.sharedMaterial = m;
        }
    }
}
