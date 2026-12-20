using Breach.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace Breach.Mission
{
    /// <summary>
    /// A locked sci-fi door from the environment pack. Its Animator's "character_nearby" bool drives the
    /// open/close animation; this component keeps it closed until <see cref="Unlock"/> is called, then
    /// opens it and turns its status lamps green. One-way: once unlocked it stays open.
    /// </summary>
    [DisallowMultipleComponent]
    public class MissionDoor : MonoBehaviour
    {
        [SerializeField] Animator m_Animator;
        [SerializeField] string m_OpenParameter = "character_nearby";
        [Tooltip("Lamps that show red while locked and green when unlocked.")]
        [SerializeField] Renderer[] m_StatusLamps;
        [SerializeField] Material m_LockedMaterial;
        [SerializeField] Material m_UnlockedMaterial;
        [SerializeField] AudioSource m_Audio;
        [Tooltip("Carves the NavMesh while locked so enemies don't path through the closed door.")]
        [SerializeField] NavMeshObstacle m_Obstacle;

        public bool isUnlocked { get; private set; }

        void Awake()
        {
            if (m_Animator == null)
                m_Animator = GetComponent<Animator>();
            SetLamps(m_LockedMaterial);
            if (m_Animator != null)
                m_Animator.SetBool(m_OpenParameter, false);
        }

        public void Unlock()
        {
            if (isUnlocked)
                return;
            isUnlocked = true;
            SetLamps(m_UnlockedMaterial);
            if (m_Obstacle != null)
                m_Obstacle.enabled = false;
            if (m_Animator != null)
                m_Animator.SetBool(m_OpenParameter, true);
            if (m_Audio != null)
                m_Audio.PlayOneShot(BreachSfx.confirm, 0.9f);
        }

        void SetLamps(Material m)
        {
            if (m == null || m_StatusLamps == null)
                return;
            foreach (var r in m_StatusLamps)
            {
                if (r != null)
                    r.sharedMaterial = m;
            }
        }
    }
}
