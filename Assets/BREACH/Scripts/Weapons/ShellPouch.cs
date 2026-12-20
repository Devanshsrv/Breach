using System;
using System.Collections;
using System.Collections.Generic;
using Breach.Combat;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Weapons
{
    /// <summary>
    /// Chest shell holder (an XRSocketInteractor). Shows one shell at a time; pulling it out stocks the
    /// next one quickly while the reserve lasts. A shell let go of next to the holder goes back in.
    /// Same pattern as <see cref="MagazinePouch"/>, kept separate so shells and magazines never mix.
    /// </summary>
    [RequireComponent(typeof(XRSocketInteractor))]
    [DisallowMultipleComponent]
    public class ShellPouch : MonoBehaviour, IXRSelectFilter
    {
        [SerializeField] ShotgunShell m_ShellPrefab;
        [SerializeField] int m_StartShells = 0;
        [SerializeField] float m_RestockDelay = 0.12f;
        [SerializeField] float m_ReturnDistance = 0.25f;

        XRSocketInteractor m_Socket;
        ShotgunShell m_Stocked;
        int m_NotYetStocked;
        bool m_AllowSelect;
        bool m_Restocking;
        readonly List<ShotgunShell> m_HeldLastFrame = new List<ShotgunShell>();

        public bool canProcess => isActiveAndEnabled;
        public event Action changed;

        /// <summary>Shells carried (including the one shown in the holder).</summary>
        public int reserveShells => m_NotYetStocked + (m_Stocked != null ? 1 : 0);

        void Awake()
        {
            m_Socket = GetComponent<XRSocketInteractor>();
            m_Socket.selectFilters.Add(this);
            m_Socket.selectExited.AddListener(OnSelectExited);
            m_NotYetStocked = Mathf.Max(0, m_StartShells);
        }

        void Start() => StartCoroutine(Restock(0f));

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
            => m_AllowSelect || m_Socket.IsSelecting(interactable);

        public void AddShells(int count)
        {
            if (count <= 0)
                return;
            m_NotYetStocked += count;
            changed?.Invoke();
            if (m_Stocked == null && isActiveAndEnabled)
                StartCoroutine(Restock(0f));
        }

        IEnumerator Restock(float delay)
        {
            if (delay > 0f)
                yield return new WaitForSeconds(delay);
            if (m_Stocked != null || m_Restocking || m_NotYetStocked <= 0 || m_ShellPrefab == null)
                yield break;
            m_Restocking = true;
            var attach = m_Socket.attachTransform != null ? m_Socket.attachTransform : transform;
            var shell = Instantiate(m_ShellPrefab, attach.position, attach.rotation);
            m_NotYetStocked--;
            yield return null;
            m_Restocking = false;
            var manager = m_Socket.interactionManager;
            if (manager == null)
                yield break;
            m_AllowSelect = true;
            manager.SelectEnter((IXRSelectInteractor)m_Socket, (IXRSelectInteractable)shell.grab);
            m_AllowSelect = false;
            m_Stocked = shell;
            changed?.Invoke();
        }

        void Update()
        {
            for (var i = m_HeldLastFrame.Count - 1; i >= 0; --i)
            {
                var s = m_HeldLastFrame[i];
                if (s == null) { m_HeldLastFrame.RemoveAt(i); continue; }
                if (s.heldByHand != null) continue;
                m_HeldLastFrame.RemoveAt(i);
                if (s.grab.isSelected) continue;
                var attach = m_Socket.attachTransform != null ? m_Socket.attachTransform : transform;
                if ((s.transform.position - attach.position).sqrMagnitude <= m_ReturnDistance * m_ReturnDistance)
                {
                    m_NotYetStocked++;
                    Destroy(s.gameObject);
                    AudioSource.PlayClipAtPoint(BreachSfx.shellInsert, transform.position, 0.5f);
                    changed?.Invoke();
                    if (m_Stocked == null && isActiveAndEnabled)
                        StartCoroutine(Restock(0f));
                }
            }
            var list = ShotgunShell.active;
            for (var i = 0; i < list.Count; ++i)
                if (list[i].heldByHand != null && !m_HeldLastFrame.Contains(list[i]))
                    m_HeldLastFrame.Add(list[i]);
        }

        void OnSelectExited(SelectExitEventArgs args)
        {
            if (m_Stocked == null || args.interactableObject.transform != m_Stocked.transform)
                return;
            m_Stocked = null;
            changed?.Invoke();
            if (isActiveAndEnabled)
                StartCoroutine(Restock(m_RestockDelay));
        }
    }
}
