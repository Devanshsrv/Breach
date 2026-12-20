#if UNITY_EDITOR
using System.Collections.Generic;
using Breach.Enemy;
using Breach.Mission;
using Breach.Weapons;
using Breach.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using P2 = Breach.EditorTools.Phase2Builder;

namespace Breach.EditorTools
{
    /// <summary>
    /// Phase 4 (containment finale) builder. Idempotent:
    ///   BuildBoss()        → BREACH_Boss.controller + BREACH_SubjectZero.prefab
    ///   BuildBlasterRig()  → Breach Blaster on the XR Origin (orb, gauntlets, wrist bar, audio) — rebuilt each run
    ///   BuildFinale()      → GAMEPLAY/PHASE4: boss, waves, enclosure, lights, bar, director, supplies, signs
    /// </summary>
    public static class Phase4Builder
    {
        const string P = "Assets/BREACH/Prefabs/";
        const string M = "Assets/BREACH/Materials/";
        const string A = "Assets/BREACH/Animations/";
        const string Clips = "Assets/Props/Stylized3DMonster/Monster01/Anim/InPlace_Anim/";
        const int EnemyLayer = 11;

        public static List<string> log = new List<string>();

        static Material s_Energy, s_EnergyAdd, s_ShieldAdd, s_Glass, s_Ring, s_Dark, s_Steel, s_BossSkin, s_CoreMat, s_Beam;

        public static string BuildAll()
        {
            log.Clear();
            Materials();
            BuildBoss();
            BuildBlasterRig();
            BuildFinale();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return string.Join("\n", log);
        }

        // ================================================================ materials
        static void Materials()
        {
            s_Energy = P2.Mat("M_P4_Energy", new Color(0.7f, 0.95f, 1f), new Color(0.6f, 1.6f, 2.2f));
            s_CoreMat = P2.Mat("M_P4_BossCore", new Color(0.8f, 0.95f, 1f), new Color(0.2f, 0.9f, 1.4f));
            s_Dark = P2.Mat("M_P4_DarkMetal", new Color(0.12f, 0.13f, 0.15f), Color.black);
            s_Steel = P2.Mat("M_P4_Steel", new Color(0.55f, 0.58f, 0.62f), new Color(0.02f, 0.05f, 0.08f));
            s_EnergyAdd = PMat("M_P4_EnergyAdditive", new Color(0.4f, 0.85f, 1f, 0.6f), true);
            s_ShieldAdd = PMat("M_P4_ShieldAdditive", new Color(0.35f, 0.75f, 1f, 0.32f), true);
            s_Beam = PMat("M_P4_BeamAdditive", new Color(0.5f, 1f, 0.9f, 0.35f), true);
            s_Glass = PMat("M_P4_Glass", new Color(0.6f, 0.85f, 1f, 0.12f), false);
            s_Ring = PMat("M_P4_SlamRing", new Color(1f, 0.1f, 0.05f, 0.6f), false);

            var path = M + "M_P4_BossSkin.mat";
            s_BossSkin = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (s_BossSkin == null)
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/Props/Stylized3DMonster/Monster01/Shader_Texture/Shader/Monster01_11.mat");
                s_BossSkin = new Material(src);
                AssetDatabase.CreateAsset(s_BossSkin, path);
            }
            s_BossSkin.SetColor("_Color", new Color(0.36f, 0.3f, 0.46f));
            s_BossSkin.SetColor("_RimColor", new Color(0.35f, 1f, 1f));
            s_BossSkin.SetFloat("_RimIntensity", 3.2f);
            s_BossSkin.SetFloat("_RimPower", 3.2f);
            s_BossSkin.SetColor("_EmissionColor", new Color(0.06f, 0.1f, 0.16f));
            s_BossSkin.SetFloat("_OutlineWidth", 0.006f);
            EditorUtility.SetDirty(s_BossSkin);
        }

        static Material PMat(string name, Color c, bool additive)
        {
            var path = M + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(AssetDatabase.LoadAssetAtPath<Material>(M + "M_ImpactSparks.mat"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", 5f);
            m.SetFloat("_DstBlend", additive ? 1f : 10f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================ helpers
        static GameObject Prim(PrimitiveType t, string n, Transform parent, Vector3 lp, Vector3 e, Vector3 s, Material m, int layer = 0) => P2.Prim(t, n, parent, lp, e, s, m, layer);

        static void Set(Object o, System.Action<SerializedObject> edit)
        {
            var so = new SerializedObject(o);
            edit(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Arr(SerializedObject so, string f, params Object[] items) => P2.SetArr(so, f, items);

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        static Light PointLight(string n, Transform parent, Vector3 worldPos, Color c, float i, float range, bool on = true)
        {
            var l = new GameObject(n).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = worldPos;
            l.type = LightType.Point; l.color = c; l.intensity = i; l.range = range; l.shadows = LightShadows.None; l.enabled = on;
            return l;
        }

        static AudioSource Audio(GameObject g, float spatial = 1f, float maxD = 30f)
        {
            var a = g.AddComponent<AudioSource>();
            a.playOnAwake = false; a.spatialBlend = spatial; a.minDistance = 2f; a.maxDistance = maxD; a.rolloffMode = AudioRolloffMode.Linear;
            return a;
        }

        static GameObject ShockwaveFx(string n, Transform parent, Color c, float endScale, float life, bool light)
        {
            var g = new GameObject(n);
            g.transform.SetParent(parent, false);
            var s = Prim(PrimitiveType.Sphere, "Shell", g.transform, Vector3.zero, Vector3.zero, Vector3.one, s_EnergyAdd);
            Light l = null;
            if (light)
            {
                l = new GameObject("Flash").AddComponent<Light>();
                l.transform.SetParent(g.transform, false);
                l.type = LightType.Point; l.color = c; l.intensity = 6f; l.range = 10f; l.shadows = LightShadows.None;
            }
            var fx = g.AddComponent<TimedFx>();
            Set(fx, so =>
            {
                so.FindProperty("m_Life").floatValue = life;
                so.FindProperty("m_StartScale").floatValue = 0.3f;
                so.FindProperty("m_EndScale").floatValue = endScale;
                Arr(so, "m_Renderers", s.GetComponent<Renderer>());
                so.FindProperty("m_Light").objectReferenceValue = l;
                so.FindProperty("m_Color").colorValue = c;
            });
            g.SetActive(false);
            return g;
        }

        // ================================================================ boss
        static AnimationClip Clip(string file) => AssetDatabase.LoadAssetAtPath<AnimationClip>(file);

        static AnimatorController BossController()
        {
            // Update in place (deleting and recreating the asset breaks references to it).
            var path = A + "BREACH_Boss.controller";
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (c == null) c = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = c.layers[0].stateMachine;
            foreach (var existing in sm.states) sm.RemoveState(existing.state);
            void S(string n, AnimationClip clip, float speed = 1f)
            {
                var st = sm.AddState(n);
                st.motion = clip;
                st.speed = speed;
                st.writeDefaultValues = true;
            }
            S("Idle", Clip(A + "Monster01_Idle_Loop.anim"));
            S("Walk", Clip(A + "Monster01_Walk_Loop.anim"), 0.85f);
            S("Slam", Clip(Clips + "Monster01_Attack03_InPlace.anim"), 2.33f / 2.0f);
            S("Shoot", Clip(Clips + "Monster01_Shoot.anim"), 1.4f);
            S("Hit", Clip(Clips + "Monster01_GetHit.anim"));
            S("Stunned", Clip(Clips + "Monster01_Stunned.anim"));
            S("Roar", Clip(Clips + "Monster01_Attack02_InPlace.anim"), 0.9f);
            S("Die", Clip(Clips + "Monster01_Die_InPlace.anim"), 0.6f);
            sm.defaultState = sm.states[0].state;
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            return c;
        }

        static void BuildBoss()
        {
            var ctrl = BossController();
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(P + "Enemies/BREACH_Monster.prefab");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "BREACH_SubjectZero";
            var ai = root.GetComponent<EnemyAI>();
            if (ai != null) Object.DestroyImmediate(ai);
            const float scale = 2.15f;
            var visual = root.transform.Find("Visual");
            visual.localScale = Vector3.one * scale;
            var anim = root.GetComponentInChildren<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>();
            smr.sharedMaterial = s_BossSkin;
            smr.updateWhenOffscreen = false;
            var cap = root.GetComponent<CapsuleCollider>();
            cap.radius = 0.8f; cap.height = 2.9f; cap.center = new Vector3(0f, 1.45f, 0f); // body; the chest core sits just above it
            var agent = root.GetComponent<NavMeshAgent>();
            agent.radius = 0.5f; agent.height = 3.9f; agent.speed = 1.6f; agent.acceleration = 6f; agent.stoppingDistance = 0.5f;
            agent.avoidancePriority = 10; agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            var hp = root.GetComponent<EnemyHealth>();
            Set(hp, so => { so.FindProperty("m_MaxHealth").floatValue = 1400f; so.FindProperty("m_DamageMultiplier").floatValue = 0.4f; });
            var audio = root.GetComponent<AudioSource>();
            if (audio != null) { audio.pitch = 0.7f; audio.maxDistance = 40f; audio.spatialBlend = 0.8f; }

            // Chest core (weak point), shoulder crystals, mouth/muzzle.
            var chest = Find(root.transform, "spine_02.x");
            var coreGo = Prim(PrimitiveType.Sphere, "CoreWeakPoint", chest, Vector3.zero, Vector3.zero, Vector3.one, s_CoreMat, EnemyLayer);
            coreGo.transform.position = root.transform.position + new Vector3(0f, 3.05f, 0.42f);
            coreGo.transform.localScale = Vector3.one * (0.5f / chest.lossyScale.x);
            var coreCol = coreGo.AddComponent<SphereCollider>(); coreCol.radius = 0.62f;
            var zone = coreGo.AddComponent<DamageZone>();
            Set(zone, so => { so.FindProperty("m_Health").objectReferenceValue = hp; so.FindProperty("m_Multiplier").floatValue = 1.5f; });
            var halo = Prim(PrimitiveType.Sphere, "CoreHalo", coreGo.transform, Vector3.zero, Vector3.zero, Vector3.one * 1.7f, s_EnergyAdd, EnemyLayer);
            var coreLight = new GameObject("CoreLight").AddComponent<Light>();
            coreLight.transform.SetParent(coreGo.transform, false);
            coreLight.transform.localPosition = new Vector3(0f, 0f, 1.2f);
            coreLight.type = LightType.Point; coreLight.color = new Color(0.8f, 0.95f, 1f); coreLight.intensity = 2.5f; coreLight.range = 7f; coreLight.shadows = LightShadows.None; coreLight.enabled = false;
            for (var i = 0; i < 4; i++)
            {
                var side = i < 2 ? -1f : 1f;
                var spike = Prim(PrimitiveType.Cube, "Crystal_" + i, chest, Vector3.zero, Vector3.zero, Vector3.one, s_Energy, EnemyLayer);
                spike.transform.position = root.transform.position + new Vector3(side * (0.55f + (i % 2) * 0.25f), 3.35f + (i % 2) * 0.15f, -0.25f - (i % 2) * 0.15f);
                spike.transform.rotation = Quaternion.Euler(-35f - (i % 2) * 15f, 0f, side * (25f + (i % 2) * 15f));
                var w = 0.12f / chest.lossyScale.x;
                spike.transform.localScale = new Vector3(w, w * 4.5f, w);
            }
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(coreGo.transform, false);
            muzzle.localPosition = new Vector3(0f, 0f, 1.3f);

            // Slam warning ring (world-placed while winding up).
            var ring = Prim(PrimitiveType.Cylinder, "SlamRing", root.transform, Vector3.zero, Vector3.zero, new Vector3(1f, 0.002f, 1f), s_Ring);
            ring.SetActive(false);

            // Exposed: a halo of light around the core.
            var exposed = new GameObject("ExposedFx");
            exposed.transform.SetParent(coreGo.transform, false);
            Prim(PrimitiveType.Sphere, "ExposedShell", exposed.transform, Vector3.zero, Vector3.zero, Vector3.one * 3.2f, s_EnergyAdd, EnemyLayer);
            exposed.SetActive(false);

            // Orb projectile template.
            var orb = new GameObject("OrbTemplate");
            orb.layer = EnemyLayer;
            orb.transform.SetParent(root.transform, false);
            Prim(PrimitiveType.Sphere, "Core", orb.transform, Vector3.zero, Vector3.zero, Vector3.one * 0.32f, s_CoreMat, EnemyLayer);
            Prim(PrimitiveType.Sphere, "Glow", orb.transform, Vector3.zero, Vector3.zero, Vector3.one * 0.7f, s_EnergyAdd, EnemyLayer);
            var oc = orb.AddComponent<SphereCollider>(); oc.radius = 0.3f;
            var orb_rb = orb.AddComponent<Rigidbody>(); orb_rb.isKinematic = true; orb_rb.useGravity = false;
            var proj = orb.AddComponent<BossProjectile>();
            var burst = ShockwaveFx("OrbBurst", orb.transform, new Color(0.5f, 0.9f, 1f, 0.8f), 1.6f, 0.3f, false);
            Set(proj, so => { so.FindProperty("m_BurstTemplate").objectReferenceValue = burst; so.FindProperty("m_WorldMask").intValue = 1; });
            orb.SetActive(false);

            var boss = root.AddComponent<BossController>();
            Set(boss, so =>
            {
                so.FindProperty("m_Animator").objectReferenceValue = anim;
                so.FindProperty("m_Audio").objectReferenceValue = audio;
                Arr(so, "m_BodyRenderers", smr);
                so.FindProperty("m_Core").objectReferenceValue = coreGo.transform;
                so.FindProperty("m_CoreRenderer").objectReferenceValue = coreGo.GetComponent<Renderer>();
                so.FindProperty("m_CoreZone").objectReferenceValue = zone;
                so.FindProperty("m_CoreLight").objectReferenceValue = coreLight;
                so.FindProperty("m_Muzzle").objectReferenceValue = muzzle;
                so.FindProperty("m_ProjectileTemplate").objectReferenceValue = proj;
                so.FindProperty("m_SlamRing").objectReferenceValue = ring.transform;
                so.FindProperty("m_SlamRingRenderer").objectReferenceValue = ring.GetComponent<Renderer>();
                so.FindProperty("m_ExposedFx").objectReferenceValue = exposed;
                Arr(so, "m_Colliders", cap, coreCol);
            });
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = EnemyLayer;
            ring.layer = 0;
            PrefabUtility.SaveAsPrefabAsset(root, P + "Enemies/BREACH_SubjectZero.prefab");
            Object.DestroyImmediate(root);
            // Re-import so the prefab resolves the (re-saved) controller instead of a stale cached copy.
            AssetDatabase.ImportAsset(A + "BREACH_Boss.controller", ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(P + "Enemies/BREACH_SubjectZero.prefab", ImportAssetOptions.ForceUpdate);
            log.Add("boss prefab: BREACH_SubjectZero (scale " + scale + ", 1400 HP, armour x0.4, core x1.5 / x3 open, weapons floor 10%)");
        }

        // ================================================================ blaster on the rig
        static void BuildBlasterRig()
        {
            var rig = GameObject.Find("XR Origin (XR Rig)");
            var cam = rig.GetComponentInChildren<Camera>(true).transform;
            var left = rig.transform.Find("Camera Offset/Left Controller");
            var right = rig.transform.Find("Camera Offset/Right Controller");
            foreach (var n in new[] { "BREACH_BLASTER", "BlasterGauntlet", "BlasterPanel", "BlasterAudio" })
                foreach (var t in rig.GetComponentsInChildren<Transform>(true))
                    if (t != null && t.name == n) Object.DestroyImmediate(t.gameObject);
            var old = rig.GetComponent<BreachBlaster>();
            if (old != null) Object.DestroyImmediate(old);

            var group = new GameObject("BREACH_BLASTER").transform;
            group.SetParent(rig.transform, false);

            // Energy orb gathered between the hands.
            var orb = new GameObject("BlasterOrb").transform;
            orb.SetParent(group, false);
            var core = Prim(PrimitiveType.Sphere, "Core", orb, Vector3.zero, Vector3.zero, Vector3.one, s_Energy);
            var shell = Prim(PrimitiveType.Sphere, "Shell", orb, Vector3.zero, Vector3.zero, Vector3.one * 1.7f, s_EnergyAdd);
            var orbLight = new GameObject("OrbLight").AddComponent<Light>();
            orbLight.transform.SetParent(orb, false);
            orbLight.type = LightType.Point; orbLight.color = new Color(0.5f, 0.9f, 1f); orbLight.range = 2.5f; orbLight.intensity = 1f; orbLight.shadows = LightShadows.None; orbLight.enabled = false;
            var psGo = new GameObject("Swirl"); psGo.transform.SetParent(orb, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.playOnAwake = false; main.loop = true; main.startLifetime = 0.35f; main.startSpeed = -2.5f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f); main.maxParticles = 24; main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startColor = new Color(0.7f, 0.95f, 1f);
            var em = ps.emission; em.rateOverTime = 60f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 1.2f;
            var psr = psGo.GetComponent<ParticleSystemRenderer>(); psr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_P3_Arc.mat");
            psr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            orb.gameObject.SetActive(false);

            // Gauntlet bands + emitter nodes on both controllers.
            var gauntlets = new List<Renderer>();
            foreach (var hand in new[] { left, right })
            {
                var g = new GameObject("BlasterGauntlet").transform;
                g.SetParent(hand, false);
                g.localPosition = new Vector3(0f, -0.01f, -0.06f);
                gauntlets.Add(Prim(PrimitiveType.Cylinder, "Band", g, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0.07f, 0.007f, 0.07f), s_Energy).GetComponent<Renderer>());
                gauntlets.Add(Prim(PrimitiveType.Sphere, "Node", g, new Vector3(0f, 0.032f, 0.01f), Vector3.zero, Vector3.one * 0.022f, s_Energy).GetComponent<Renderer>());
            }

            // Bolt template.
            var bolt = new GameObject("BlasterBoltTemplate");
            bolt.transform.SetParent(group, false);
            Prim(PrimitiveType.Sphere, "Core", bolt.transform, Vector3.zero, Vector3.zero, Vector3.one * 0.26f, s_Energy);
            Prim(PrimitiveType.Sphere, "Shell", bolt.transform, Vector3.zero, Vector3.zero, Vector3.one * 0.62f, s_EnergyAdd);
            var tr = bolt.AddComponent<TrailRenderer>();
            tr.time = 0.22f; tr.widthMultiplier = 0.5f; tr.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            tr.sharedMaterial = s_EnergyAdd; tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; tr.minVertexDistance = 0.2f;
            var bl = new GameObject("BoltLight").AddComponent<Light>();
            bl.transform.SetParent(bolt.transform, false);
            bl.type = LightType.Point; bl.color = new Color(0.5f, 0.9f, 1f); bl.intensity = 3f; bl.range = 5f; bl.shadows = LightShadows.None;
            var bb = bolt.AddComponent<BlasterBolt>();
            var impact = ShockwaveFx("BlasterImpact", bolt.transform, new Color(0.55f, 0.9f, 1f, 0.9f), 5f, 0.55f, true);
            Set(bb, so => so.FindProperty("m_ImpactTemplate").objectReferenceValue = impact);
            bolt.SetActive(false);

            // Wrist bar under the existing objective panel.
            var wrist = GameObject.Find("WristHealthDisplay");
            Image[] segs = null; Text status = null;
            if (wrist != null)
            {
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                var panel = new GameObject("BlasterPanel", typeof(RectTransform), typeof(Image));
                var prt = (RectTransform)panel.transform; prt.SetParent(wrist.transform, false);
                var objective = wrist.transform.Find("ObjectivePanel") as RectTransform;
                prt.anchorMin = objective != null ? objective.anchorMin : new Vector2(0.5f, 0f);
                prt.anchorMax = prt.anchorMin; prt.pivot = objective != null ? objective.pivot : new Vector2(0.5f, 1f);
                prt.anchoredPosition = (objective != null ? objective.anchoredPosition : Vector2.zero) + new Vector2(0f, -56f);
                prt.sizeDelta = new Vector2(150f, 30f);
                var bg = panel.GetComponent<Image>(); bg.color = new Color(0.02f, 0.04f, 0.06f, 0.85f); bg.raycastTarget = false;
                var tg = new GameObject("Status", typeof(RectTransform), typeof(Text));
                var trt = (RectTransform)tg.transform; trt.SetParent(prt, false);
                trt.anchorMin = new Vector2(0f, 0.45f); trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(4f, 0f); trt.offsetMax = new Vector2(-4f, 0f);
                status = tg.GetComponent<Text>(); status.font = font; status.fontSize = 9; status.color = new Color(0.6f, 0.9f, 1f); status.alignment = TextAnchor.MiddleLeft;
                status.horizontalOverflow = HorizontalWrapMode.Overflow; status.raycastTarget = false; status.text = "BLASTER  DORMANT";
                segs = new Image[5];
                for (var i = 0; i < 5; i++)
                {
                    var s = new GameObject("Seg_" + i, typeof(RectTransform), typeof(Image));
                    var srt = (RectTransform)s.transform; srt.SetParent(prt, false);
                    srt.anchorMin = new Vector2(i / 5f, 0.08f); srt.anchorMax = new Vector2((i + 1) / 5f, 0.4f);
                    srt.offsetMin = new Vector2(4f, 0f); srt.offsetMax = new Vector2(-2f, 0f);
                    segs[i] = s.GetComponent<Image>(); segs[i].color = new Color(0.15f, 0.2f, 0.25f, 0.9f); segs[i].raycastTarget = false;
                }
            }

            var audioGo = new GameObject("BlasterAudio"); audioGo.transform.SetParent(cam, false);
            var a1 = Audio(audioGo, 0f); var a2 = Audio(audioGo, 0f);

            var blaster = rig.AddComponent<BreachBlaster>();
            Set(blaster, so =>
            {
                so.FindProperty("m_Head").objectReferenceValue = cam;
                so.FindProperty("m_LeftHand").objectReferenceValue = left;
                so.FindProperty("m_RightHand").objectReferenceValue = right;
                so.FindProperty("m_LeftInteractor").objectReferenceValue = left.GetComponentInChildren<NearFarInteractor>(true);
                so.FindProperty("m_RightInteractor").objectReferenceValue = right.GetComponentInChildren<NearFarInteractor>(true);
                so.FindProperty("m_LeftHaptics").objectReferenceValue = left.GetComponentInChildren<HapticImpulsePlayer>(true);
                so.FindProperty("m_RightHaptics").objectReferenceValue = right.GetComponentInChildren<HapticImpulsePlayer>(true);
                so.FindProperty("m_Orb").objectReferenceValue = orb;
                so.FindProperty("m_OrbCore").objectReferenceValue = core.GetComponent<Renderer>();
                so.FindProperty("m_OrbShell").objectReferenceValue = shell.GetComponent<Renderer>();
                so.FindProperty("m_OrbLight").objectReferenceValue = orbLight;
                so.FindProperty("m_OrbParticles").objectReferenceValue = ps;
                Arr(so, "m_Gauntlets", gauntlets.ToArray());
                if (segs != null) Arr(so, "m_Segments", segs);
                so.FindProperty("m_StatusText").objectReferenceValue = status;
                so.FindProperty("m_BoltTemplate").objectReferenceValue = bb;
                so.FindProperty("m_Audio").objectReferenceValue = a1;
                so.FindProperty("m_ChargeAudio").objectReferenceValue = a2;
            });
            log.Add("blaster: on XR Origin, haptics L/R=" + (left.GetComponentInChildren<HapticImpulsePlayer>(true) != null) + "/" + (right.GetComponentInChildren<HapticImpulsePlayer>(true) != null) + ", wrist bar=" + (segs != null));
        }

        // ================================================================ finale scene
        static void BuildFinale()
        {
            var gameplay = GameObject.Find("GAMEPLAY").transform;
            var old = gameplay.Find("PHASE4");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("PHASE4").transform;
            root.SetParent(gameplay, false);

            // Open the front of the chamber into an arena: two loose props move to the back corners.
            MoveScene("CrashedDrone", "CONTAINMENT_CHAMBER", new Vector3(16.4f, 0.7f, 80.7f));
            MoveScene("KnockedContainer", "CONTAINMENT_PROPS", new Vector3(32.4f, 1.0f, 80.6f));
            MoveScene("Box1", "CONTAINMENT_PROPS", new Vector3(30.9f, 0.6f, 80.9f));
            // The shattered tank glass is decoration: shots (rifle, shotgun, Blaster, boss orbs) pass through it.
            var glassProp = P2.FindScene("ShatteredContainmentGlass");
            if (glassProp != null) foreach (var t in glassProp.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;

            // Bigger, open arena: a 12 × 12 m annex opens off the chamber's east side, and the clutter
            // that boxed in the front of the chamber moves out to the annex walls.
            BuildArenaAnnex(root);
            MoveNear("ToppledCryoPod", new Vector3(21.6f, 0.6f, 71.9f), new Vector3(44.6f, 0.6f, 80.6f));
            MoveNear("console", new Vector3(19.5f, 0.2f, 68.7f), new Vector3(45.3f, 0.2f, 73.6f));
            MoveNear("console", new Vector3(28.5f, 0.2f, 68.7f), new Vector3(45.3f, 0.2f, 78.0f));
            MoveScene("KnockedContainer", "CONTAINMENT_PROPS", new Vector3(45.0f, 1.0f, 70.9f));
            // The east twin of the two big generators stood right in the new opening: switched off (the
            // west one still flanks the shield core).
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.name == "generator" && t.gameObject.scene.IsValid() && t.parent != null && t.parent.name == "CONTAINMENT_PROPS" && Vector3.Distance(t.position, new Vector3(32.3f, 0.2f, 76f)) < 0.6f)
                    t.gameObject.SetActive(false);
            Physics.SyncTransforms();

            // ---- Boss in its stasis field (right lane, facing the entrance).
            var bossPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(P + "Enemies/BREACH_SubjectZero.prefab");
            var bossGo = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab, root);
            bossGo.name = "SUBJECT_ZERO (boss)";
            bossGo.transform.SetPositionAndRotation(new Vector3(40f, P2.SurfaceY(40f, 76.4f), 76.4f), Quaternion.Euler(0f, 250f, 0f));
            var boss = bossGo.GetComponent<BossController>();
            var stasis = new GameObject("StasisField");
            stasis.transform.SetParent(bossGo.transform, false);
            Prim(PrimitiveType.Cylinder, "Field", stasis.transform, new Vector3(0f, 2.3f, 0f), Vector3.zero, new Vector3(2.8f, 2.3f, 2.8f), s_ShieldAdd);
            Prim(PrimitiveType.Cylinder, "Base", stasis.transform, new Vector3(0f, 0.03f, 0f), Vector3.zero, new Vector3(3.0f, 0.02f, 3.0f), s_Steel);
            Set(boss, so =>
            {
                so.FindProperty("m_StasisField").objectReferenceValue = stasis;
                var anchors = so.FindProperty("m_Anchors");
                var pts = new[] { new Vector3(17f, 0.2f, 71.6f), new Vector3(40f, 0.2f, 72.2f), new Vector3(40f, 0.2f, 80.4f), new Vector3(30.5f, 0.2f, 79.4f), new Vector3(44f, 0.2f, 76.4f) };
                anchors.arraySize = pts.Length;
                for (var i = 0; i < pts.Length; i++) anchors.GetArrayElementAtIndex(i).vector3Value = pts[i];
            });

            // ---- Boss health bar.
            var bar = BuildBossBar(root, boss, bossGo.GetComponent<EnemyHealth>());

            // ---- Waves (inactive until the director spawns them).
            var wavesRoot = P2.Group(root, "WAVES");
            var crawler = AssetDatabase.LoadAssetAtPath<GameObject>(P + "Enemies/BREACH_Crawler.prefab");
            var monster = AssetDatabase.LoadAssetAtPath<GameObject>(P + "Enemies/BREACH_Monster.prefab");
            GameObject E(GameObject pf, string n, float x, float z, float yaw) => P2.Enemy(pf, wavesRoot, n, x, z, yaw, false);
            var w1 = new[] { E(crawler, "W1_Crawler_L", 16.2f, 80.4f, 150f), E(crawler, "W1_Crawler_R", 41.0f, 81.0f, 230f) };
            var w2 = new[] { E(monster, "W2_Monster_L", 18.8f, 74.6f, 160f), E(crawler, "W2_Crawler_R", 42.0f, 71.8f, 290f) };
            var w3 = new[] { E(crawler, "W3_Crawler_L", 18.8f, 78.6f, 160f), E(monster, "W3_Monster_R", 37.5f, 80.8f, 220f), E(crawler, "W3_Crawler_Back", 24.0f, 80.7f, 180f) };
            var r1 = new[] { E(crawler, "R1_Crawler_L", 16.3f, 80.2f, 150f), E(crawler, "R1_Crawler_R", 44.2f, 76.5f, 270f) };
            var r2 = new[] { E(crawler, "R2_Crawler_L", 18.8f, 74.4f, 150f), E(crawler, "R2_Crawler_R", 37.5f, 71.6f, 300f) };

            // ---- Enclosure around the core.
            var enclosure = BuildEnclosure(root);

            // ---- Atmosphere.
            var alarm = new GameObject("ALARM_LIGHTS"); alarm.transform.SetParent(root, false);
            foreach (var pos in new[] { new Vector3(18f, 5f, 72f), new Vector3(30f, 5f, 72f), new Vector3(40f, 3.4f, 76f) })
            {
                var l = PointLight("AlarmPulse", alarm.transform, pos, new Color(1f, 0.12f, 0.08f), 2.6f, 16f);
                var f = l.gameObject.AddComponent<FlickerLight>();
                Set(f, so => { so.FindProperty("m_Pattern").enumValueIndex = (int)FlickerLight.Pattern.Pulse; so.FindProperty("m_MinFactor").floatValue = 0.25f; so.FindProperty("m_PulseSpeed").floatValue = 0.9f; });
            }
            var calm = new GameObject("CALM_LIGHTS"); calm.transform.SetParent(root, false);
            PointLight("CalmFront", calm.transform, new Vector3(24f, 5.5f, 70f), new Color(0.75f, 0.9f, 1f), 1.6f, 15f);
            PointLight("CalmBack", calm.transform, new Vector3(24f, 6.5f, 79f), new Color(0.75f, 0.9f, 1f), 1.3f, 14f);
            PointLight("CalmAnnex", calm.transform, new Vector3(40f, 3.4f, 76f), new Color(0.75f, 0.9f, 1f), 1.2f, 11f);
            var flicker = new List<Light>();
            foreach (var n in new[] { "Containment_Red", "Core_TopSpot", "Core_Glow" })
                foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                    if (t.name == n && t.gameObject.scene.IsValid() && t.GetComponent<Light>() != null) flicker.Add(t.GetComponent<Light>());

            // ---- Supplies: a resupply point before the chamber, risk/reward caches in its back corners.
            var sup = P2.Group(root, "SUPPLIES");
            P2.Pickup(sup, AmmoPickup.Kind.Health, 40, 21.2f, 64.6f);
            P2.Pickup(sup, AmmoPickup.Kind.RifleMagazines, 1, 26.8f, 64.6f);
            P2.Pickup(sup, AmmoPickup.Kind.ShotgunShells, 6, 27.6f, 64.6f);
            P2.Pickup(sup, AmmoPickup.Kind.Health, 40, 15.3f, 80.9f);
            P2.Pickup(sup, AmmoPickup.Kind.Health, 40, 32.7f, 79.6f);
            P2.Pickup(sup, AmmoPickup.Kind.RifleMagazines, 1, 18.6f, 77.2f);
            P2.Pickup(sup, AmmoPickup.Kind.ShotgunShells, 6, 45.0f, 76.4f);

            // ---- Extraction guidance (shown after the core is taken).
            var guide = new GameObject("EXTRACTION_GUIDE"); guide.transform.SetParent(root, false);
            P2.Sign(guide.transform, new Vector3(24f, 3.3f, 66.45f), 0f, "EXTRACTION  >>>", "Back through security & the lab to the entrance", new Color(0.4f, 1f, 0.6f));
            P2.WallSign(guide.transform, new Vector3(33.55f, 3.2f, 67.0f), 270f, "EVAC ROUTE OPEN", "East door · security · maintenance · storage exit", new Color(0.4f, 1f, 0.6f));
            PointLight("ExitGlow", guide.transform, new Vector3(24f, 2.6f, 66.8f), new Color(0.4f, 1f, 0.6f), 1.2f, 6f);

            // ---- Director.
            var dirGo = new GameObject("BOSS_ENCOUNTER");
            dirGo.transform.SetParent(root, false);
            dirGo.transform.position = new Vector3(24f, 0.2f, 68.7f);
            var director = dirGo.AddComponent<BossEncounter>();
            var dAudio = Audio(dirGo, 0f);
            var doors = new List<Object>();
            foreach (var n in new[] { "EvacDoor_Containment", "ShortcutDoor_EntryStorage" })
            {
                var d = P2.FindScene(n);
                if (d != null && d.GetComponent<MissionDoor>() != null) doors.Add(d.GetComponent<MissionDoor>());
            }
            Set(director, so =>
            {
                so.FindProperty("m_Boss").objectReferenceValue = boss;
                so.FindProperty("m_BossBar").objectReferenceValue = bar;
                so.FindProperty("m_Enclosure").objectReferenceValue = enclosure;
                so.FindProperty("m_Blaster").objectReferenceValue = Object.FindObjectOfType<BreachBlaster>(true);
                so.FindProperty("m_ZoneHalfExtents").vector3Value = new Vector3(9.5f, 1.6f, 1.6f);
                so.FindProperty("m_RequiredKills").intValue = 5;
                var wp = so.FindProperty("m_Waves");
                var waves = new (string n, GameObject[] e, float hp, float t, bool res)[]
                {
                    ("Wave 1: crawlers", w1, 1f, 5f, false), ("Wave 2: monster + crawler", w2, 0.7f, 45f, false),
                    ("Wave 3: mixed", w3, 0.4f, 90f, false), ("Reserve 1", r1, 0f, 9999f, true), ("Reserve 2", r2, 0f, 9999f, true)
                };
                wp.arraySize = waves.Length;
                for (var i = 0; i < waves.Length; i++)
                {
                    var e = wp.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("name").stringValue = waves[i].n;
                    var ep = e.FindPropertyRelative("enemies"); ep.arraySize = waves[i].e.Length;
                    for (var k = 0; k < waves[i].e.Length; k++) ep.GetArrayElementAtIndex(k).objectReferenceValue = waves[i].e[k];
                    e.FindPropertyRelative("bossHealthBelow").floatValue = waves[i].hp;
                    e.FindPropertyRelative("afterSeconds").floatValue = waves[i].t;
                    e.FindPropertyRelative("reserve").boolValue = waves[i].res;
                }
                Arr(so, "m_FlickerOffOnIntro", flicker.ToArray());
                Arr(so, "m_EnableOnIntro", alarm);
                Arr(so, "m_DisableOnBossDown", alarm);
                Arr(so, "m_EnableOnBossDown", calm);
                so.FindProperty("m_Audio").objectReferenceValue = dAudio;
                Arr(so, "m_UnlockOnCore", doors.ToArray());
                Arr(so, "m_EnableOnCore", guide);
            });
            alarm.SetActive(false); calm.SetActive(false); guide.SetActive(false); bar.SetActive(false);
            log.Add("finale: boss at (30.3, 76.4), 7 designed adds in 3 waves + 2 reserve pairs, 5 kills to arm, " + flicker.Count + " chamber lights dim on intro, doors on core: " + doors.Count);
        }

        static void BuildArenaAnnex(Transform root)
        {
            // The chamber's lower east wall (0–4 m) comes out along z 70–82; the upper tier stays, and the
            // annex ceiling sits at 4 m, so the opening is seamless.
            var disabled = 0;
            foreach (var z in new[] { 72f, 76f, 80f }) disabled += LevelKit.DisableExistingAt(34f, z);
            var annex = LevelKit.Room(root, "ARENA_ANNEX", "36,72;36,76;36,80;40,72;40,76;40,80;44,72;44,76;44,80",
                "Floors/floor_2", "decorative_wall_1;decorative_wall_3", "34,72;34,76;34,80;36,70", true, 4f);
            PointLight("AnnexLight_N", annex, new Vector3(40f, 3.5f, 80f), new Color(0.6f, 0.75f, 1f), 0.9f, 9f);
            PointLight("AnnexLight_S", annex, new Vector3(40f, 3.5f, 72.5f), new Color(1f, 0.3f, 0.2f), 0.8f, 9f);
            log.Add("arena: east annex 12 × 12 m (x 34–46, z 70–82), " + disabled + " lower chamber wall pieces opened");
        }

        static void MoveNear(string name, Vector3 near, Vector3 to)
        {
            Transform best = null;
            var bestD = 0.6f;
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t.name != name || !t.gameObject.scene.IsValid()) continue;
                var d = Vector3.Distance(new Vector3(t.position.x, 0f, t.position.z), new Vector3(near.x, 0f, near.z));
                if (Vector3.Distance(new Vector3(t.position.x, 0f, t.position.z), new Vector3(to.x, 0f, to.z)) < 0.2f) return; // already moved
                if (d < bestD) { bestD = d; best = t; }
            }
            if (best == null) { log.Add("not found near " + near + ": " + name); return; }
            best.position = to;
        }

        static void MoveScene(string name, string parentName, Vector3 pos)
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (t.name != name || !t.gameObject.scene.IsValid() || t.parent == null || t.parent.name != parentName) continue;
                t.position = pos;
                return;
            }
            log.Add("not found: " + parentName + "/" + name);
        }

        static GameObject BuildBossBar(Transform root, BossController boss, EnemyHealth hp)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("BossHealthBar", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(root, false);
            go.transform.localScale = Vector3.one * 0.005f;
            ((RectTransform)go.transform).sizeDelta = new Vector2(400f, 70f);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            Image Img(string n, Transform p, Vector2 a0, Vector2 a1, Color c)
            {
                var g = new GameObject(n, typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)g.transform; rt.SetParent(p, false); rt.anchorMin = a0; rt.anchorMax = a1; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                var im = g.GetComponent<Image>(); im.color = c; im.raycastTarget = false; return im;
            }
            Text Txt(string n, string t, Vector2 a0, Vector2 a1, int size, Color c)
            {
                var g = new GameObject(n, typeof(RectTransform), typeof(Text));
                var rt = (RectTransform)g.transform; rt.SetParent(go.transform, false); rt.anchorMin = a0; rt.anchorMax = a1; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                var tx = g.GetComponent<Text>(); tx.text = t; tx.font = font; tx.fontSize = size; tx.color = c; tx.alignment = TextAnchor.MiddleCenter; tx.fontStyle = FontStyle.Bold;
                tx.horizontalOverflow = HorizontalWrapMode.Overflow; tx.raycastTarget = false; return tx;
            }
            Txt("Name", "SUBJECT ZERO", new Vector2(0f, 0.62f), Vector2.one, 30, new Color(1f, 0.85f, 0.85f));
            var back = Img("BarBack", go.transform, new Vector2(0f, 0.32f), new Vector2(1f, 0.6f), new Color(0.05f, 0.03f, 0.04f, 0.9f));
            var fill = Img("Fill", back.transform, Vector2.zero, Vector2.one, new Color(0.9f, 0.15f, 0.2f));
            fill.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.fillOrigin = 0; fill.fillAmount = 1f;
            Img("BlasterOnlyMark", back.transform, Vector2.zero, new Vector2(0.1f, 1f), new Color(0.4f, 0.85f, 1f, 0.35f));
            var status = Txt("Status", "", new Vector2(0f, 0f), new Vector2(1f, 0.3f), 22, new Color(1f, 0.95f, 0.6f));
            var hb = go.AddComponent<BossHealthBar>();
            Set(hb, so =>
            {
                so.FindProperty("m_Boss").objectReferenceValue = boss;
                so.FindProperty("m_Health").objectReferenceValue = hp;
                so.FindProperty("m_Fill").objectReferenceValue = fill;
                so.FindProperty("m_Status").objectReferenceValue = status;
            });
            return go;
        }

        static ContainmentEnclosure BuildEnclosure(Transform root)
        {
            var coreGo = GameObject.Find("GAMEPLAY/MISSION/CONTAINMENT_OBJECTIVE/ContainmentCore");
            var corePos = coreGo.transform.position;
            var baseY = 0.2f;
            var g = new GameObject("CONTAINMENT_CAPSULE");
            g.transform.SetParent(root, false);
            g.transform.position = new Vector3(corePos.x, baseY, corePos.z);
            var t = g.transform;
            var pieces = new List<Rigidbody>();
            Rigidbody Piece(string n, PrimitiveType type, Vector3 lp, Vector3 e, Vector3 s, Material m)
            {
                var p = Prim(type, n, t, lp, e, s, m);
                var c = p.AddComponent<BoxCollider>();
                var rb = p.AddComponent<Rigidbody>(); rb.mass = 8f; rb.isKinematic = true;
                pieces.Add(rb);
                return rb;
            }
            const float r = 0.6f;
            for (var i = 0; i < 6; i++)
            {
                var a = i * Mathf.PI * 2f / 6f + 0.26f;
                var lp = new Vector3(Mathf.Cos(a) * r, 1.35f, Mathf.Sin(a) * r);
                Piece("Bar_" + i, PrimitiveType.Cube, lp, new Vector3(0f, -a * Mathf.Rad2Deg, 0f), new Vector3(0.08f, 1.5f, 0.08f), s_Steel);
            }
            for (var i = 0; i < 4; i++)
            {
                var a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Piece("CapPlate_" + i, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 0.36f, 2.15f, Mathf.Sin(a) * 0.36f), new Vector3(0f, -a * Mathf.Rad2Deg + 45f, 0f), new Vector3(0.62f, 0.1f, 0.42f), s_Dark);
                Piece("Clamp_" + i, PrimitiveType.Cube, new Vector3(Mathf.Cos(a) * 0.5f, 0.66f, Mathf.Sin(a) * 0.5f), new Vector3(0f, -a * Mathf.Rad2Deg, 0f), new Vector3(0.3f, 0.12f, 0.16f), s_Dark);
            }
            var glass = Prim(PrimitiveType.Cylinder, "Glass", t, new Vector3(0f, 1.42f, 0f), Vector3.zero, new Vector3(1.1f, 0.72f, 1.1f), s_Glass);
            var shield = Prim(PrimitiveType.Sphere, "ShieldBubble", t, new Vector3(0f, 1.4f, 0f), Vector3.zero, Vector3.one * 1.9f, s_ShieldAdd);
            var lamps = new List<Renderer>();
            foreach (var x in new[] { -0.55f, 0.55f })
                lamps.Add(Prim(PrimitiveType.Sphere, "StatusLamp", t, new Vector3(x, 0.72f, -0.55f), Vector3.zero, Vector3.one * 0.07f, AssetDatabase.LoadAssetAtPath<Material>(M + "M_Indicator_Locked_Red.mat")).GetComponent<Renderer>());
            var aim = new GameObject("AimPoint").transform; aim.SetParent(t, false); aim.localPosition = new Vector3(0f, corePos.y - baseY + 0.2f, 0f);
            var beam = new GameObject("CoreBeacon"); beam.transform.SetParent(t, false);
            Prim(PrimitiveType.Cylinder, "Beam", beam.transform, new Vector3(0f, 3.2f, 0f), Vector3.zero, new Vector3(0.18f, 2f, 0.18f), s_Beam);
            var coreLight = PointLight("CoreLight", t, corePos + Vector3.up * 0.5f, new Color(1f, 0.6f, 0.25f), 0.8f, 3.5f);
            var fx = ShockwaveFx("BreachFx", t, new Color(0.6f, 0.95f, 1f, 0.9f), 6f, 0.7f, true);
            fx.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            Set(fx.GetComponent<TimedFx>(), so => so.FindProperty("m_DestroyAtEnd").boolValue = false);
            var audio = Audio(g, 1f, 30f);
            var enc = g.AddComponent<ContainmentEnclosure>();
            Set(enc, so =>
            {
                so.FindProperty("m_Core").objectReferenceValue = coreGo.GetComponent<XRGrabInteractable>();
                so.FindProperty("m_AimPoint").objectReferenceValue = aim;
                so.FindProperty("m_Shield").objectReferenceValue = shield.GetComponent<Renderer>();
                Arr(so, "m_Glass", glass.GetComponent<Renderer>());
                Arr(so, "m_Pieces", pieces.ToArray());
                Arr(so, "m_StatusLamps", lamps.ToArray());
                so.FindProperty("m_LampSealed").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Indicator_Locked_Red.mat");
                so.FindProperty("m_LampUnstable").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(M + "M_P3_LampAmber.mat");
                so.FindProperty("m_LampOpen").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Indicator_Unlocked_Green.mat");
                so.FindProperty("m_CoreLight").objectReferenceValue = coreLight;
                so.FindProperty("m_BreachFx").objectReferenceValue = fx;
                so.FindProperty("m_CoreBeacon").objectReferenceValue = beam;
                so.FindProperty("m_Audio").objectReferenceValue = audio;
            });
            beam.SetActive(false);
            // Core: held still inside the capsule until the breach.
            var body = coreGo.GetComponent<Rigidbody>();
            if (body != null) { body.isKinematic = true; body.useGravity = false; }
            log.Add("enclosure: 6 bars + 4 cap plates + 4 clamps (" + pieces.Count + " debris bodies), glass, shield, beacon around core " + corePos.ToString("F2"));
            return enc;
        }
    }
}
#endif
