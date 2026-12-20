using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace Breach.Weapons
{
    /// <summary>A single physical shotgun shell. Loaded by pushing it into the shotgun's loading port.</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    [DisallowMultipleComponent]
    public class ShotgunShell : MonoBehaviour
    {
        public static readonly List<ShotgunShell> active = new List<ShotgunShell>();

        public XRGrabInteractable grab { get; private set; }

        void Awake() => grab = GetComponent<XRGrabInteractable>();
        void OnEnable() => active.Add(this);
        void OnDisable() => active.Remove(this);

        /// <summary>The hand currently holding this shell, or null.</summary>
        public IXRSelectInteractor heldByHand
        {
            get
            {
                foreach (var i in grab.interactorsSelecting)
                    if (!(i is XRSocketInteractor))
                        return i;
                return null;
            }
        }
    }
}
