using System;
using System.Collections;
using System.Collections.Generic;
using Breach.Combat;
using Breach.Enemy;
using Breach.Interaction;
using Breach.Player;
using Breach.Weapons;
using Breach.World;
using UnityEngine;

namespace Breach.Mission
{
    /// <summary>
    /// Director for the containment finale. Runs once, in this order:
    ///  1. Arrival: walking into the chamber (after both security switches) kills the lights, sounds the
    ///     alarm and wakes SUBJECT ZERO out of its stasis field.
    ///  2. Fight: the boss attacks; designed waves of escaped specimens join at boss-health or time
    ///     thresholds (never an endless spawn). Each kill feeds the Breach Blaster (gauntlets + wrist bar).
    ///     Bounded reserve waves top up only if every add is dead and the charge is still short.
    ///  3. Blaster online: the boss's next opening becomes EXPOSED; a Blaster hit kills it.
    ///  4. Relief: remaining adds collapse, lights steady; the enclosure becomes unstable.
    ///  5. Second Blaster shot breaks the enclosure; the core can be grabbed (existing MissionItem →
    ///     MissionManager.CoreCollected).
    ///  6. Core taken: lockdown lifts (evac + storage shortcut doors open), extraction is guided.
    /// </summary>
    [DisallowMultipleComponent]
    public class BossEncounter : MonoBehaviour, Breach.World.ITaskSource
    {
        /// <summary>Live task line for the room task HUD while in the containment chamber.</summary>
        public string currentTask
        {
            get
            {
                switch (phase)
                {
                    case Phase.Intro:
                    case Phase.Fight:
                        if (m_Blaster == null || !m_Blaster.armed)
                            return "Survive. Kill escaped specimens to charge the Breach Blaster: " + m_Kills + " / " + m_RequiredKills + ". Shoot Subject Zero's glowing chest core.";
                        if (m_Boss != null && m_Boss.isExposed)
                            return "SUBJECT ZERO IS EXPOSED! Empty hands together in front of your chest, charge, then thrust forward to FIRE.";
                        return "Blaster ready. Dodge its slam (step out of the red ring); when it drops to its knees, fire the Blaster.";
                    case Phase.BossDown:
                        return m_Enclosure != null && m_Enclosure.state == ContainmentEnclosure.State.Unstable
                            ? "Fire the Breach Blaster at the flickering core capsule."
                            : "Subject Zero is down. Catch your breath.";
                    case Phase.EnclosureOpen:
                        return "Take the containment core from its cradle.";
                    case Phase.CoreTaken:
                        return "Get back to the facility entrance (follow the cyan strips). Evac door and storage shortcut are open.";
                    default:
                        return null;
                }
            }
        }
        [Serializable]
        public class Wave
        {
            public string name;
            public GameObject[] enemies;
            [Tooltip("Spawns when boss health fraction drops to this (1 = immediately after the intro)")]
            public float bossHealthBelow = 1f;
            [Tooltip("...or this many seconds into the fight, whichever comes first")]
            public float afterSeconds = 6f;
            [Tooltip("Reserve waves only spawn if every add is dead and the Blaster still isn't charged")]
            public bool reserve;
            [NonSerialized] public bool spawned;
        }

        public enum Phase { Waiting, Intro, Fight, BossDown, EnclosureOpen, CoreTaken }

        [SerializeField] BossController m_Boss;
        [SerializeField] GameObject m_BossBar;
        [SerializeField] ContainmentEnclosure m_Enclosure;
        [SerializeField] BreachBlaster m_Blaster;
        [SerializeField] Vector3 m_ZoneCenter = new Vector3(0f, 1.2f, 0f);
        [SerializeField] Vector3 m_ZoneHalfExtents = new Vector3(8f, 1.6f, 1.6f);
        [SerializeField] int m_RequiredKills = 5;
        [SerializeField] Wave[] m_Waves;

        [Header("Atmosphere")]
        [SerializeField] Light[] m_FlickerOffOnIntro;
        [SerializeField] GameObject[] m_EnableOnIntro;
        [SerializeField] GameObject[] m_DisableOnBossDown;
        [SerializeField] GameObject[] m_EnableOnBossDown;
        [SerializeField] AudioSource m_Audio;

        [Header("Extraction")]
        [SerializeField] MissionDoor[] m_UnlockOnCore;
        [SerializeField] GameObject[] m_EnableOnCore;

        MissionManager m_Mission;
        PlayerHealth m_Player;
        readonly List<EnemyHealth> m_Adds = new List<EnemyHealth>();
        float m_FightStart;
        int m_Kills;

        public Phase phase { get; private set; } = Phase.Waiting;
        public int kills => m_Kills;
        public int requiredKills => m_RequiredKills;
        public int liveAdds { get { var n = 0; foreach (var a in m_Adds) if (a != null && !a.isDead) n++; return n; } }

        void Start()
        {
            m_Mission = FindObjectOfType<MissionManager>();
            m_Player = FindObjectOfType<PlayerHealth>();
            if (m_Blaster == null) m_Blaster = FindObjectOfType<BreachBlaster>();
            foreach (var w in m_Waves) if (w.enemies != null) foreach (var e in w.enemies) if (e != null) e.SetActive(false);
            foreach (var g in m_EnableOnIntro) if (g != null) g.SetActive(false);
            foreach (var g in m_EnableOnBossDown) if (g != null) g.SetActive(false);
            foreach (var g in m_EnableOnCore) if (g != null) g.SetActive(false);
            if (m_BossBar != null) m_BossBar.SetActive(false);
            if (m_Boss != null)
            {
                m_Boss.exposedStarted += OnBossExposed;
                m_Boss.defeated += OnBossDefeated;
            }
            if (m_Enclosure != null) m_Enclosure.breached += OnEnclosureBreached;
            if (m_Blaster != null) m_Blaster.SetEnergy(0, m_RequiredKills);
        }

        void OnDestroy()
        {
            if (m_Boss != null) { m_Boss.exposedStarted -= OnBossExposed; m_Boss.defeated -= OnBossDefeated; }
            if (m_Enclosure != null) m_Enclosure.breached -= OnEnclosureBreached;
        }

        void Update()
        {
            switch (phase)
            {
                case Phase.Waiting:
                    if (m_Mission != null && m_Mission.stage >= MissionManager.Stage.RetrieveCore && m_Player != null && !m_Player.isDead && InZone(m_Player.head.position))
                        StartCoroutine(Intro());
                    break;
                case Phase.Fight:
                    UpdateWaves();
                    break;
                case Phase.EnclosureOpen:
                    if (m_Mission != null && m_Mission.stage >= MissionManager.Stage.Extract) OnCoreTaken();
                    break;
            }
        }

        bool InZone(Vector3 world)
        {
            var l = transform.InverseTransformPoint(world) - m_ZoneCenter;
            return Mathf.Abs(l.x) <= m_ZoneHalfExtents.x && Mathf.Abs(l.y) <= m_ZoneHalfExtents.y && Mathf.Abs(l.z) <= m_ZoneHalfExtents.z;
        }

        // ================================================================ 1. arrival
        /// <summary>Starts the finale immediately (also used by tests).</summary>
        public void BeginNow()
        {
            if (phase == Phase.Waiting) StartCoroutine(Intro());
        }

        IEnumerator Intro()
        {
            phase = Phase.Intro;
            // Power dips: the chamber lights stutter and die...
            var intensities = new float[m_FlickerOffOnIntro.Length];
            for (var i = 0; i < m_FlickerOffOnIntro.Length; i++) if (m_FlickerOffOnIntro[i] != null) intensities[i] = m_FlickerOffOnIntro[i].intensity;
            for (var k = 0; k < 5; k++)
            {
                foreach (var l in m_FlickerOffOnIntro) if (l != null) l.enabled = k % 2 == 1;
                yield return new WaitForSeconds(0.09f + 0.05f * k);
            }
            foreach (var l in m_FlickerOffOnIntro) if (l != null) l.enabled = false;
            if (m_Audio != null) m_Audio.PlayOneShot(BreachSfx.powerUp, 0.6f);
            yield return new WaitForSeconds(0.5f);
            // ...and the emergency alarm takes over.
            foreach (var g in m_EnableOnIntro) if (g != null) g.SetActive(true);
            InteractionUtil.Message("CONTAINMENT FAILURE", "SUBJECT ZERO is awake. Survive. Every specimen you kill charges the BREACH BLASTER.", 5f, true);
            if (m_Boss != null) m_Boss.Wake();
            yield return new WaitForSeconds(1.2f);
            if (m_BossBar != null) m_BossBar.SetActive(true);
            yield return new WaitForSeconds(1.8f);
            m_FightStart = Time.time;
            phase = Phase.Fight;
        }

        // ================================================================ 2. waves and charge
        void UpdateWaves()
        {
            if (m_Boss == null) return;
            var elapsed = Time.time - m_FightStart;
            var hp = m_Boss.healthFraction;
            var allSpawned = true;
            foreach (var w in m_Waves)
            {
                if (w.spawned || w.reserve) continue;
                if (hp <= w.bossHealthBelow || elapsed >= w.afterSeconds) Spawn(w);
                else allSpawned = false;
            }
            // Safety net (bounded): only if the designed waves are spent, nothing is alive and the
            // Blaster is still short — e.g. an add got stuck and despawned. Never more than the reserves.
            if (allSpawned && m_Kills < m_RequiredKills && liveAdds == 0)
            {
                foreach (var w in m_Waves)
                {
                    if (!w.reserve || w.spawned) continue;
                    Spawn(w);
                    break;
                }
            }
        }

        void Spawn(Wave w)
        {
            w.spawned = true;
            if (w.enemies == null) return;
            foreach (var e in w.enemies)
            {
                if (e == null) continue;
                e.SetActive(true);
                var ai = e.GetComponent<EnemyAI>();
                if (ai != null) ai.ForceAlert(0.7f);
                var h = e.GetComponent<EnemyHealth>();
                if (h != null && !m_Adds.Contains(h))
                {
                    m_Adds.Add(h);
                    var captured = h;
                    h.died += () => OnAddDied(captured);
                }
            }
            if (m_Player != null) AudioSource.PlayClipAtPoint(BreachSfx.crawlerShriek, m_Player.head.position + m_Player.head.forward * 3f, 0.5f);
        }

        void OnAddDied(EnemyHealth h)
        {
            if (phase != Phase.Fight || m_Blaster == null || m_Blaster.armed) return;
            m_Kills++;
            m_Blaster.SetEnergy(m_Kills, m_RequiredKills);
            if (m_Kills >= m_RequiredKills)
            {
                m_Blaster.Arm();
                if (m_Boss != null) m_Boss.SetBlasterReady(true);
                InteractionUtil.Message("BREACH BLASTER ONLINE",
                    "When Subject Zero drops, bring both hands together in front of your chest to charge, then thrust them forward.", 6f, true);
            }
            else
            {
                RoomTaskHud.Highlight(1f); // the room task panel shows the k / n count
            }
        }

        /// <summary>Test hook: adds Blaster energy as if a specimen died.</summary>
        public void DebugAddKill() => OnAddDied(null);

        void OnBossExposed()
        {
            InteractionUtil.Message("SUBJECT ZERO EXPOSED", "Its core is open. Hands together, charge, push: FIRE THE BLASTER!", 4.5f, true);
        }

        // ================================================================ 4. relief
        void OnBossDefeated()
        {
            phase = Phase.BossDown;
            StartCoroutine(Relief());
        }

        IEnumerator Relief()
        {
            // The specimens were tied to it: they collapse too. Nothing else attacks now.
            foreach (var a in m_Adds) if (a != null && !a.isDead) a.Kill();
            foreach (var w in m_Waves) w.spawned = true;
            yield return new WaitForSeconds(1.6f);
            foreach (var g in m_DisableOnBossDown) if (g != null) g.SetActive(false);
            foreach (var g in m_EnableOnBossDown) if (g != null) g.SetActive(true);
            if (m_BossBar != null) m_BossBar.SetActive(false);
            InteractionUtil.Message("SUBJECT ZERO NEUTRALISED", "The chamber is quiet. Catch your breath.", 4f, true);
            yield return new WaitForSeconds(5f);
            if (m_Enclosure != null) m_Enclosure.SetVulnerable();
            InteractionUtil.Message("CONTAINMENT SHIELD UNSTABLE", "One more blast. Aim the Breach Blaster at the core capsule.", 6f, true);
            phase = Phase.BossDown;
        }

        // ================================================================ 5. enclosure
        void OnEnclosureBreached()
        {
            phase = Phase.EnclosureOpen;
            StartCoroutine(AfterBreach());
        }

        IEnumerator AfterBreach()
        {
            yield return new WaitForSeconds(1.2f);
            InteractionUtil.Message("CAPSULE BREACHED", "The containment core is free. Take it.", 5f, true);
            yield return new WaitForSeconds(2f);
            if (m_Blaster != null) m_Blaster.Deplete();
        }

        // ================================================================ 6. extraction
        void OnCoreTaken()
        {
            phase = Phase.CoreTaken;
            foreach (var d in m_UnlockOnCore) if (d != null) d.Unlock();
            foreach (var g in m_EnableOnCore) if (g != null) g.SetActive(true);
            StartCoroutine(ExtractionMessage());
        }

        IEnumerator ExtractionMessage()
        {
            yield return new WaitForSeconds(4.5f); // after the mission's own "core collected" message
            InteractionUtil.Message("LOCKDOWN LIFTED", "Get back to the facility entrance. Follow the cyan strips; the evac door and the storage shortcut are open too.", 6f, true);
        }
    }
}
