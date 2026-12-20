using Breach.Combat;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Interaction
{
    /// <summary>
    /// Pull-start cord (e.g. a backup generator): grab the T-handle and yank it away from the machine.
    /// The handle follows the hand along Pull Direction (local space, up to Max Pull); every stroke past
    /// Count At counts as one pull (the handle must come back first). After Pulls Required strokes the
    /// machine starts and <see cref="onCompleted"/> fires. Released, the cord reels the handle back in.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    [DisallowMultipleComponent]
    public class PullCord : MonoBehaviour
    {
        [SerializeField] Transform m_Handle;
        [SerializeField] Transform m_CordAnchor;
        [SerializeField] LineRenderer m_Cord;
        [SerializeField] Vector3 m_PullDirection = Vector3.forward;
        [SerializeField] float m_MaxPull = 0.6f;
        [SerializeField] float m_CountAt = 0.32f;
        [SerializeField] int m_PullsRequired = 2;
        [SerializeField] Renderer[] m_Lamps;
        [SerializeField] Material m_LampOff;
        [SerializeField] Material m_LampOn;
        [SerializeField] AudioSource m_Audio;
        public UnityEvent onCompleted = new UnityEvent();

        XRSimpleInteractable m_Interactable;
        IXRSelectInteractor m_Hand;
        Vector3 m_RestLocal, m_Dir;
        float m_Pull, m_GrabOffset;
        bool m_Armed = true;

        public int pulls { get; private set; }
        public bool completed { get; private set; }
        public float pullDistance => m_Pull;

        void Awake()
        {
            m_Interactable = GetComponent<XRSimpleInteractable>();
            m_Interactable.selectEntered.AddListener(a => { m_Hand = a.interactorObject; m_GrabOffset = HandAlong() - m_Pull; });
            m_Interactable.selectExited.AddListener(a => { if (ReferenceEquals(a.interactorObject, m_Hand)) m_Hand = null; });
            m_RestLocal = m_Handle.localPosition;
            m_Dir = m_PullDirection.normalized;
            InteractionUtil.SetMaterial(m_Lamps, m_LampOff);
            UpdateCord();
        }

        float HandAlong()
        {
            var local = transform.InverseTransformPoint(InteractionUtil.HandPosition(m_Hand, m_Interactable));
            return Vector3.Dot(local - m_RestLocal, m_Dir);
        }

        void Update()
        {
            if (m_Hand != null && !completed)
                SetPull(HandAlong() - m_GrabOffset);
            else if (m_Pull > 0f)
                SetPull(Mathf.MoveTowards(m_Pull, 0f, 2.5f * Time.deltaTime));
        }

        /// <summary>Moves the handle to a pull distance (m) and counts strokes (also used by tests).</summary>
        public void SetPull(float distance)
        {
            m_Pull = Mathf.Clamp(distance, 0f, m_MaxPull);
            m_Handle.localPosition = m_RestLocal + m_Dir * m_Pull;
            UpdateCord();
            if (completed) return;
            if (m_Armed && m_Pull >= m_CountAt)
            {
                m_Armed = false;
                pulls++;
                if (m_Hand != null) InteractionUtil.Haptic(m_Hand, 0.6f, 0.12f);
                if (pulls >= m_PullsRequired) Complete();
                else if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.cordPull, 1f);
            }
            else if (!m_Armed && m_Pull < 0.08f)
            {
                m_Armed = true;
            }
        }

        void Complete()
        {
            completed = true;
            if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.generatorStart, 1f);
            InteractionUtil.SetMaterial(m_Lamps, m_LampOn);
            m_Hand = null;
            m_Interactable.enabled = false;
            onCompleted.Invoke();
        }

        void UpdateCord()
        {
            if (m_Cord == null || m_CordAnchor == null) return;
            m_Cord.SetPosition(0, m_CordAnchor.position);
            m_Cord.SetPosition(1, m_Handle.position);
        }
    }
}
