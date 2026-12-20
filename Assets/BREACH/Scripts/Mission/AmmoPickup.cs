using Breach.Combat;
using Breach.Player;
using Breach.Weapons;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace Breach.Mission
{
    /// <summary>
    /// A supply pickup (on an XRSimpleInteractable): touch it and squeeze grip. Gives rifle magazines
    /// (to the magazine pouch), shotgun shells (to the shell holder) or health, then disappears.
    /// Health packs are left in place when the player is already at full health.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    [DisallowMultipleComponent]
    public class AmmoPickup : MonoBehaviour
    {
        public enum Kind { RifleMagazines, ShotgunShells, Health }

        [SerializeField] Kind m_Kind = Kind.RifleMagazines;
        [SerializeField] int m_Amount = 1;

        XRSimpleInteractable m_Interactable;
        bool m_Taken;

        public Kind kind => m_Kind;
        public bool taken => m_Taken;

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
            m_Interactable.selectEntered.AddListener(a => TryTake(a.interactorObject as Component));
            m_Interactable.activated.AddListener(a => TryTake(a.interactorObject as Component));
        }

        public bool TryTake(Component byInteractor = null)
        {
            if (m_Taken) return false;
            string title, body;
            switch (m_Kind)
            {
                case Kind.RifleMagazines:
                    var pouch = FindObjectOfType<MagazinePouch>();
                    if (pouch == null) return false;
                    pouch.AddSpares(m_Amount);
                    title = "RIFLE AMMO"; body = "+" + m_Amount + (m_Amount == 1 ? " magazine" : " magazines");
                    break;
                case Kind.ShotgunShells:
                    var shells = FindObjectOfType<ShellPouch>();
                    if (shells == null) return false;
                    shells.AddShells(m_Amount);
                    title = "SHOTGUN SHELLS"; body = "+" + m_Amount + " shells";
                    break;
                default:
                    var player = FindObjectOfType<PlayerHealth>();
                    if (player == null || player.health >= player.maxHealth) return false;
                    player.Heal(m_Amount);
                    title = "MED KIT"; body = "+" + m_Amount + " health";
                    break;
            }
            m_Taken = true;
            AudioSource.PlayClipAtPoint(BreachSfx.confirm, transform.position, 0.7f);
            if (byInteractor != null)
            {
                var h = byInteractor.GetComponentInParent<HapticImpulsePlayer>();
                if (h != null) h.SendHapticImpulse(0.4f, 0.06f);
            }
            // Feedback floats up from the item itself (where the player is looking, even crouched),
            // not as a big panel at standing head height.
            var colour = m_Kind == Kind.RifleMagazines ? new Color(0.45f, 0.9f, 1f) : m_Kind == Kind.ShotgunShells ? new Color(1f, 0.75f, 0.3f) : new Color(0.45f, 1f, 0.5f);
            Breach.World.PickupToast.Show(transform.position, body.ToUpperInvariant(), colour);
            if (title == null) title = "";
            gameObject.SetActive(false);
            return true;
        }
    }
}
