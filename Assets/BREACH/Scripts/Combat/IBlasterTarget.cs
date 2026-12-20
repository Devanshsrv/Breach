using UnityEngine;

namespace Breach.Combat
{
    /// <summary>
    /// Something the Breach Blaster can be aimed at and hit (the boss, the containment enclosure).
    /// Targets register with BreachBlaster.targets so its aim assist can lock onto them.
    /// </summary>
    public interface IBlasterTarget
    {
        /// <summary>World point the blast homes onto.</summary>
        Vector3 aimPoint { get; }
        /// <summary>False when the target should be ignored by the aim assist (dead, destroyed, dormant).</summary>
        bool isTargetable { get; }
        /// <summary>Called when a blast hits. Returns true if the target reacted (absorbed or took it).</summary>
        bool OnBlasterHit(Vector3 point);
    }
}
