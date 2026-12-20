using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace Breach.Weapons
{
    /// <summary>
    /// Physical recoil for the assault rifle. Runs after the normal grab transformer and rotates the
    /// held rifle's pose about the grip: each shot kicks the muzzle up (with a little random sideways
    /// drift) and back, and sustained fire climbs. The bullet raycast uses the real muzzle, so recoil
    /// genuinely moves your aim. Held with one hand the kick is strong and climbs fast; with the support
    /// hand on the handguard it is small and recovers quickly — two hands are needed for full-auto.
    /// The camera is never moved.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class RifleRecoil : XRBaseGrabTransformer
    {
        [Header("One hand")]
        [SerializeField] float m_PitchOneHand = 5.5f;
        [SerializeField] float m_YawOneHand = 1.8f;
        [SerializeField] float m_KickOneHand = 0.035f;
        [SerializeField] float m_RecoverOneHand = 6f;
        [Header("Two hands")]
        [SerializeField] float m_PitchTwoHands = 1.1f;
        [SerializeField] float m_YawTwoHands = 0.35f;
        [SerializeField] float m_KickTwoHands = 0.012f;
        [SerializeField] float m_RecoverTwoHands = 14f;
        [SerializeField] float m_MaxPitch = 28f;

        XRGrabInteractable m_Grab;
        float m_Pitch, m_Yaw, m_Kick;

        public float pitch => m_Pitch;
        public float kick => m_Kick;
        public bool twoHanded => HandCount() >= 2;

        // Registered by hand, after the existing transformers, so it modifies their result.
        protected override RegistrationMode registrationMode => RegistrationMode.None;

        protected override void Start()
        {
            base.Start();
            m_Grab = GetComponent<XRGrabInteractable>();
            StartCoroutine(RegisterLast());
        }

        IEnumerator RegisterLast()
        {
            yield return null; // let the general grab transformer register first
            m_Grab.AddSingleGrabTransformer(this);
            m_Grab.AddMultipleGrabTransformer(this);
        }

        int HandCount()
        {
            if (m_Grab == null) return 0;
            var n = 0;
            foreach (var i in m_Grab.interactorsSelecting) if (!(i is XRSocketInteractor)) n++;
            return n;
        }

        /// <summary>Called by the rifle for every shot.</summary>
        public void Kick()
        {
            var two = HandCount() >= 2;
            m_Pitch = Mathf.Min(m_MaxPitch, m_Pitch + (two ? m_PitchTwoHands : m_PitchOneHand));
            m_Yaw += Random.Range(-1f, 1f) * (two ? m_YawTwoHands : m_YawOneHand);
            m_Kick = Mathf.Min(0.08f, m_Kick + (two ? m_KickTwoHands : m_KickOneHand));
        }

        void Update()
        {
            var two = HandCount() >= 2;
            var k = 1f - Mathf.Exp(-(two ? m_RecoverTwoHands : m_RecoverOneHand) * Time.deltaTime);
            m_Pitch = Mathf.Lerp(m_Pitch, 0f, k);
            m_Yaw = Mathf.Lerp(m_Yaw, 0f, k);
            m_Kick = Mathf.Lerp(m_Kick, 0f, Mathf.Min(1f, k * 2.5f));
        }

        public override void Process(XRGrabInteractable grabInteractable, XRInteractionUpdateOrder.UpdatePhase updatePhase, ref Pose targetPose, ref Vector3 localScale)
        {
            if (m_Pitch < 0.01f && Mathf.Abs(m_Yaw) < 0.01f && m_Kick < 0.0005f) return;
            if (updatePhase != XRInteractionUpdateOrder.UpdatePhase.Dynamic && updatePhase != XRInteractionUpdateOrder.UpdatePhase.OnBeforeRender) return;
            // Pivot about the primary hand (the grip), so the muzzle rises rather than the whole gun.
            var pivot = targetPose.position;
            foreach (var i in grabInteractable.interactorsSelecting)
            {
                if (i is XRSocketInteractor) continue;
                pivot = i.GetAttachTransform(grabInteractable).position;
                break;
            }
            var right = targetPose.rotation * Vector3.right;
            var up = targetPose.rotation * Vector3.up;
            var delta = Quaternion.AngleAxis(-m_Pitch, right) * Quaternion.AngleAxis(m_Yaw, up);
            targetPose.position = pivot + delta * (targetPose.position - pivot) - (targetPose.rotation * Vector3.forward) * m_Kick;
            targetPose.rotation = delta * targetPose.rotation;
        }
    }
}
