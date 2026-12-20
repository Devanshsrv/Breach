using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Weapons
{
    /// <summary>
    /// A physical rifle magazine. Ammunition lives on the magazine instance, so removing and
    /// re-inserting a magazine never creates rounds (no duplicate-ammo exploit).
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    [DisallowMultipleComponent]
    public class Magazine : MonoBehaviour
    {
        /// <summary>All enabled magazines (small list; used by magazine wells to find held magazines).</summary>
        public static readonly List<Magazine> active = new List<Magazine>();

        [SerializeField] int m_Capacity = 30;
        [SerializeField] int m_Rounds = 30;

        [Tooltip("Empty magazines left lying around are removed after this many seconds (0 = never).")]
        [SerializeField] float m_EmptyDespawnDelay = 60f;

        float m_LooseSince = -1f;

        public XRGrabInteractable grab { get; private set; }
        public int capacity => m_Capacity;
        public int rounds => m_Rounds;
        public bool isEmpty => m_Rounds <= 0;

        void Awake() => grab = GetComponent<XRGrabInteractable>();
        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);

        public bool TryConsumeRound()
        {
            if (m_Rounds <= 0)
                return false;
            m_Rounds--;
            return true;
        }

        /// <summary>The hand currently holding this magazine, or null.</summary>
        public IXRSelectInteractor heldByHand
        {
            get
            {
                foreach (var i in grab.interactorsSelecting)
                {
                    if (!(i is XRSocketInteractor))
                        return i;
                }
                return null;
            }
        }

        void Update()
        {
            if (grab.isSelected)
            {
                m_LooseSince = -1f;
                return;
            }
            if (m_LooseSince < 0f)
                m_LooseSince = Time.time;
            else if (isEmpty && m_EmptyDespawnDelay > 0f && Time.time - m_LooseSince > m_EmptyDespawnDelay)
                Destroy(gameObject);
        }
    }
}
