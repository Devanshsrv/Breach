using Breach.Mission;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Interaction
{
    /// <summary>Small helpers shared by the physical interaction components.</summary>
    public static class InteractionUtil
    {
        static MissionManager s_Mission;

        /// <summary>World position of the hand that is holding <paramref name="interactable"/>.</summary>
        public static Vector3 HandPosition(IXRSelectInteractor hand, IXRInteractable interactable)
        {
            var t = hand.GetAttachTransform(interactable);
            return t != null ? t.position : hand.transform.position;
        }

        public static void Haptic(IXRInteractor hand, float amplitude, float duration)
        {
            if (hand is Component c)
            {
                var h = c.GetComponentInParent<HapticImpulsePlayer>();
                if (h != null) h.SendHapticImpulse(amplitude, duration);
            }
        }

        public static void Message(string title, string body, float seconds = 3f, bool sound = false)
        {
            if (string.IsNullOrEmpty(title)) return;
            if (s_Mission == null) s_Mission = Object.FindObjectOfType<MissionManager>();
            if (s_Mission != null) s_Mission.ShowMessage(title, body, sound, seconds);
        }

        public static void SetMaterial(Renderer[] renderers, Material m)
        {
            if (renderers == null || m == null) return;
            foreach (var r in renderers) if (r != null) r.sharedMaterial = m;
        }
    }
}
