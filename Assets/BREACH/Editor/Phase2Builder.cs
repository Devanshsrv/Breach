#if UNITY_EDITOR
using System.Collections.Generic;
using Breach.Enemy;
using Breach.Mission;
using Breach.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace Breach.EditorTools
{
    /// <summary>
    /// Phase 2 (weapons and enemies) builder. Each step is idempotent:
    /// BuildShell / BuildShotgun / BuildEnemies write prefabs; ConfigurePlayer edits the XR rig;
    /// PlaceContent rebuilds GAMEPLAY/PHASE2 (shotgun, supplies, encounters); DoorObstaclesAndNavMesh
    /// adds carving obstacles to locked doors and re-bakes the NavMesh with door panels open.
    /// </summary>
    public static class Phase2Builder
    {
        const string P = "Assets/BREACH/Prefabs/";
        const string M = "Assets/BREACH/Materials/";
        const string A = "Assets/BREACH/Animations/";
        const string LP = "Assets/Props/LowPolySciFiPropsPack_v1.0/FBX/";
        const string Kit = "Assets/Props/Sci-Fi Styled Modular Pack/Prefabs/";
        const int WeaponLayer = 9, GrabbableLayer = 10, EnemyLayer = 11;

        public static List<string> log = new List<string>();

        public static string BuildAll()
        {
            log.Clear();
            BuildShell();
            BuildShotgun();
            BuildEnemies();
            ConfigurePlayer();
            PlaceContent();
            DoorObstaclesAndNavMesh();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return string.Join("\n", log);
        }

        // ================================================================ materials
        internal static Material Mat(string name, Color baseColor, Color emission)
        {
            var path = M + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", baseColor);
            m.SetFloat("_Smoothness", 0.35f);
            if (emission.maxColorComponent > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        internal static GameObject Prim(PrimitiveType t, string name, Transform parent, Vector3 lp, Vector3 euler, Vector3 scale, Material m, int layer)
        {
            var g = GameObject.CreatePrimitive(t);
            g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = lp;
            g.transform.localEulerAngles = euler;
            g.transform.localScale = scale;
            g.layer = layer;
            var r = g.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }

        internal static Transform Child(Transform parent, string name, Vector3 lp, int layer)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = lp;
            t.gameObject.layer = layer;
            return t;
        }

        internal static void SetLayerRecursive(GameObject g, int layer)
        {
            foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        // ================================================================ shell
        static void BuildShell()
        {
            var root = new GameObject("BREACH_ShotgunShell");
            root.layer = WeaponLayer;
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 0.05f; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var cap = root.AddComponent<CapsuleCollider>();
            cap.direction = 2; cap.radius = 0.022f; cap.height = 0.09f;
            var red = Mat("M_ShotgunShell", new Color(0.72f, 0.06f, 0.05f), Color.black);
            var brass = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Hazard_Yellow.mat");
            Prim(PrimitiveType.Cylinder, "Hull", root.transform, new Vector3(0f, 0f, 0.006f), new Vector3(90f, 0f, 0f), new Vector3(0.023f, 0.03f, 0.023f), red, WeaponLayer);
            Prim(PrimitiveType.Cylinder, "Brass", root.transform, new Vector3(0f, 0f, -0.03f), new Vector3(90f, 0f, 0f), new Vector3(0.0245f, 0.008f, 0.0245f), brass, WeaponLayer);
            var grab = root.AddComponent<XRGrabInteractable>();
            grab.interactionLayers = 4; // Magazine layer: hands grab it; the rifle well and magazine pouch filter it out
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.useDynamicAttach = false;
            grab.throwOnDetach = true;
            root.AddComponent<ShotgunShell>();
            PrefabUtility.SaveAsPrefabAsset(root, P + "Weapons/BREACH_ShotgunShell.prefab");
            Object.DestroyImmediate(root);
            log.Add("shell prefab saved");
        }

        // ================================================================ shotgun
        static void BuildShotgun()
        {
            const float S = 0.55f; // model scale (≈0.95 m long, like the rifle)
            var rifle = PrefabUtility.LoadPrefabContents(P + "Weapons/BREACH_Rifle.prefab");

            var root = new GameObject("BREACH_Shotgun");
            root.layer = WeaponLayer;
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 3.2f; rb.angularDrag = 0.5f; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var visuals = Child(root.transform, "Visuals", Vector3.zero, WeaponLayer);
            visuals.localScale = Vector3.one * S;
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Props/Weapons_FREE/Prefabs/shotgun_001.prefab"), visuals);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var mc in model.GetComponentsInChildren<MeshCollider>(true)) Object.DestroyImmediate(mc);
            SetLayerRecursive(model, WeaponLayer);
            var pump = FindDeep(visuals, "shotgun_handguard_001");

            var cols = Child(root.transform, "Colliders", Vector3.zero, WeaponLayer);
            BoxCollider Box(string n, Vector3 c, Vector3 sz)
            {
                var t = Child(cols, n, Vector3.zero, WeaponLayer);
                var b = t.gameObject.AddComponent<BoxCollider>();
                b.center = c; b.size = sz;
                return b;
            }
            var cBarrel = Box("Collider_ReceiverBarrel", new Vector3(0.011f, 0.09f, 0.35f), new Vector3(0.06f, 0.09f, 0.75f));
            var cStock = Box("Collider_Stock", new Vector3(0.011f, 0.05f, -0.15f), new Vector3(0.05f, 0.12f, 0.2f));
            var cGrip = Box("Collider_PistolGrip", new Vector3(0.011f, -0.01f, -0.005f), new Vector3(0.035f, 0.07f, 0.05f));

            var grips = Child(root.transform, "Grips", Vector3.zero, WeaponLayer);
            var primary = Child(grips, "PrimaryGrip_Attach", new Vector3(0.011f, -0.011f, -0.011f), WeaponLayer);
            var secondary = Child(grips, "SecondaryGrip_Attach", new Vector3(0f, 0.08f, 0.34f), WeaponLayer);
            var zone = Child(grips, "SecondaryGrip_Zone (pump)", new Vector3(0f, 0.08f, 0.34f), WeaponLayer);

            var refs = Child(root.transform, "References", Vector3.zero, WeaponLayer);
            var muzzle = Child(refs, "Muzzle", new Vector3(0.011f, 0.116f, 0.715f), WeaponLayer);
            var port = Child(refs, "LoadingPort", new Vector3(0.011f, 0.005f, 0.14f), WeaponLayer);
            var rMuzzle = rifle.transform.Find("References/Muzzle");
            var flash = Object.Instantiate(rMuzzle.Find("MuzzleFlash").gameObject, muzzle).GetComponent<ParticleSystem>();
            flash.name = "MuzzleFlash"; flash.transform.localPosition = Vector3.zero; flash.transform.localRotation = Quaternion.identity;
            var main = flash.main; main.startSizeMultiplier *= 1.8f;
            var light = Object.Instantiate(rMuzzle.Find("MuzzleLight").gameObject, muzzle).GetComponent<Light>();
            light.name = "MuzzleLight"; light.transform.localPosition = new Vector3(0f, 0f, 0.05f); light.range *= 1.4f; light.intensity *= 1.3f;
            var impact = Object.Instantiate(rifle.transform.Find("ImpactFX").gameObject, root.transform).GetComponent<ParticleSystem>();
            impact.name = "ImpactFX";

            var audio = root.AddComponent<AudioSource>();
            EditorUtility.CopySerialized(rifle.GetComponent<AudioSource>(), audio);

            // Grab stack: same components and settings as the rifle, re-pointed at the shotgun's parts.
            var grab = root.AddComponent<XRGrabInteractable>();
            EditorUtility.CopySerialized(rifle.GetComponent<XRGrabInteractable>(), grab);
            var gso = new SerializedObject(grab);
            gso.FindProperty("m_AttachTransform").objectReferenceValue = primary;
            gso.FindProperty("m_SecondaryAttachTransform").objectReferenceValue = secondary;
            var cl = gso.FindProperty("m_Colliders");
            cl.arraySize = 3;
            cl.GetArrayElementAtIndex(0).objectReferenceValue = cBarrel;
            cl.GetArrayElementAtIndex(1).objectReferenceValue = cStock;
            cl.GetArrayElementAtIndex(2).objectReferenceValue = cGrip;
            gso.ApplyModifiedPropertiesWithoutUndo();
            var gt = root.AddComponent<XRGeneralGrabTransformer>();
            EditorUtility.CopySerialized(rifle.GetComponent<XRGeneralGrabTransformer>(), gt);
            var rules = root.AddComponent<WeaponGrabRules>();
            var rso = new SerializedObject(rules);
            rso.FindProperty("m_SecondaryGripZone").objectReferenceValue = zone;
            rso.FindProperty("m_SecondaryZoneHalfExtents").vector3Value = new Vector3(0.07f, 0.08f, 0.14f);
            rso.ApplyModifiedPropertiesWithoutUndo();

            // Ammo display: rifle's panel re-labelled, plus a chamber lamp.
            var disp = Object.Instantiate(rifle.transform.Find("AmmoDisplay").gameObject, root.transform);
            disp.name = "AmmoDisplay";
            disp.transform.localPosition = new Vector3(-0.045f, 0.12f, 0.17f);
            disp.transform.localEulerAngles = new Vector3(15f, 345f, 0f);
            disp.transform.Find("Label").GetComponent<Text>().text = "SHELLS";
            var tubeText = disp.transform.Find("AmmoText").GetComponent<Text>();
            var reserveText = disp.transform.Find("ReserveText").GetComponent<Text>();
            var lampGo = new GameObject("ChamberLamp", typeof(RectTransform), typeof(Image));
            var lrt = (RectTransform)lampGo.transform;
            lrt.SetParent(disp.transform, false);
            lrt.sizeDelta = new Vector2(10f, 10f);
            lrt.anchoredPosition = new Vector3(4f, -6.4f);
            lampGo.layer = disp.layer;
            var lamp = lampGo.GetComponent<Image>();
            lamp.raycastTarget = false;

            var sc = root.AddComponent<ShotgunController>();
            var so = new SerializedObject(sc);
            so.FindProperty("m_Muzzle").objectReferenceValue = muzzle;
            so.FindProperty("m_HitMask").intValue = new SerializedObject(rifle.GetComponent<RifleController>()).FindProperty("m_HitMask").intValue;
            so.FindProperty("m_Pump").objectReferenceValue = pump;
            so.FindProperty("m_LoadingPort").objectReferenceValue = port;
            so.FindProperty("m_Visuals").objectReferenceValue = visuals;
            so.FindProperty("m_MuzzleFlash").objectReferenceValue = flash;
            so.FindProperty("m_MuzzleLight").objectReferenceValue = light;
            so.FindProperty("m_ImpactParticles").objectReferenceValue = impact;
            so.FindProperty("m_Audio").objectReferenceValue = audio;
            so.FindProperty("m_TubeText").objectReferenceValue = tubeText;
            so.FindProperty("m_ChamberLamp").objectReferenceValue = lamp;
            so.FindProperty("m_ReserveText").objectReferenceValue = reserveText;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, P + "Weapons/BREACH_Shotgun.prefab");
            Object.DestroyImmediate(root);
            PrefabUtility.UnloadPrefabContents(rifle);
            log.Add("shotgun prefab saved (pump=" + (pump != null) + ")");
        }

        // ================================================================ enemies
        class EnemySpec
        {
            public string name, skin, attackClip;
            public float scale, capH, capR, speed, accel, angular, stop, hp, armor = 1f;
            public EnemyAI.Voice voice;
            public float detect, eye, turn, moveAnim, atkRange, dmg, cd, hitDelay, atkAnim, hitStun, flinch;
            public bool weakPoint;
        }

        static void BuildEnemies()
        {
            var specs = new[]
            {
                new EnemySpec { name = "BREACH_Crawler", skin = "Monster01_02c", attackClip = "Monster01_Attack02_InPlace", scale = 0.62f, capH = 1.15f, capR = 0.3f,
                    speed = 3.6f, accel = 22f, angular = 720f, stop = 1.1f, hp = 45f, voice = EnemyAI.Voice.Crawler, detect = 15f, eye = 0.8f, turn = 720f,
                    moveAnim = 1.35f, atkRange = 1.4f, dmg = 9f, cd = 1.1f, hitDelay = 0.32f, atkAnim = 1.5f, hitStun = 0.3f, flinch = 0f },
                new EnemySpec { name = "BREACH_Brute", skin = "Monster01_11", attackClip = "Monster01_Attack03_InPlace", scale = 1.45f, capH = 2.7f, capR = 0.6f,
                    speed = 1.25f, accel = 6f, angular = 240f, stop = 2.0f, hp = 320f, armor = 0.6f, voice = EnemyAI.Voice.Brute, detect = 13f, eye = 2.2f, turn = 200f,
                    moveAnim = 0.8f, atkRange = 2.6f, dmg = 30f, cd = 3.2f, hitDelay = 1.15f, atkAnim = 0.75f, hitStun = 0.9f, flinch = 30f, weakPoint = true },
                new EnemySpec { name = "BREACH_Ambusher", skin = "Monster01_07", attackClip = "Monster01_Attack02_InPlace", scale = 1.05f, capH = 2.0f, capR = 0.44f,
                    speed = 2.4f, accel = 14f, angular = 600f, stop = 1.5f, hp = 90f, voice = EnemyAI.Voice.Monster, detect = 14f, eye = 1.55f, turn = 520f,
                    moveAnim = 1.1f, atkRange = 1.9f, dmg = 14f, cd = 1.6f, hitDelay = 0.5f, atkAnim = 1.1f, hitStun = 0.3f, flinch = 0f },
            };
            var baseCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(A + "BREACH_Monster.controller");
            foreach (var sp in specs)
            {
                var path = P + "Enemies/" + sp.name + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
                    AssetDatabase.CopyAsset(P + "Enemies/BREACH_Monster.prefab", path);
                var root = PrefabUtility.LoadPrefabContents(path);
                root.name = sp.name;

                var visual = root.transform.Find("Visual");
                visual.localScale = Vector3.one * sp.scale;
                var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
                smr.sharedMaterial = FindAsset<Material>(sp.skin);
                var anim = root.GetComponentInChildren<Animator>(true);
                anim.runtimeAnimatorController = OverrideController(sp.name, baseCtrl, sp.attackClip);
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                var cap = root.GetComponent<CapsuleCollider>();
                // The Brute's body capsule stops at the shoulders so its head weak point isn't hidden inside it.
                var bodyH = sp.weakPoint ? 1.6f : sp.capH;
                cap.height = bodyH; cap.radius = sp.capR; cap.center = new Vector3(0f, bodyH * 0.5f, 0f);
                var agent = root.GetComponent<NavMeshAgent>();
                agent.speed = sp.speed; agent.acceleration = sp.accel; agent.angularSpeed = sp.angular; agent.stoppingDistance = sp.stop;
                agent.radius = Mathf.Min(sp.capR, 0.5f); agent.height = sp.capH;

                var hso = new SerializedObject(root.GetComponent<EnemyHealth>());
                hso.FindProperty("m_MaxHealth").floatValue = sp.hp;
                hso.FindProperty("m_DamageMultiplier").floatValue = sp.armor;
                hso.ApplyModifiedPropertiesWithoutUndo();

                Renderer telegraph = null;
                var old = root.GetComponentInChildren<DamageZone>(true);
                if (old != null) Object.DestroyImmediate(old.gameObject);
                if (sp.weakPoint)
                {
                    var head = FindDeep(root.transform, "head.x");
                    var wp = new GameObject("WeakPoint (head)");
                    wp.layer = EnemyLayer;
                    wp.transform.SetParent(head, false);
                    wp.transform.localPosition = Vector3.zero;
                    var lossy = head.lossyScale.x;
                    var sph = wp.AddComponent<SphereCollider>();
                    sph.radius = 0.22f / lossy;
                    var dz = wp.AddComponent<DamageZone>();
                    var dso = new SerializedObject(dz);
                    dso.FindProperty("m_Health").objectReferenceValue = root.GetComponent<EnemyHealth>();
                    dso.FindProperty("m_Multiplier").floatValue = 2.5f;
                    dso.ApplyModifiedPropertiesWithoutUndo();
                    var glowMat = Mat("M_BruteWeakPoint", new Color(1f, 0.45f, 0.1f), new Color(1f, 0.4f, 0.05f) * 1.5f);
                    var glow = Prim(PrimitiveType.Sphere, "Glow", wp.transform, new Vector3(0f, 0.06f / lossy, 0.05f / lossy), Vector3.zero, Vector3.one * (0.24f / lossy), glowMat, EnemyLayer);
                    telegraph = glow.GetComponent<Renderer>();
                }

                var ai = new SerializedObject(root.GetComponent<EnemyAI>());
                ai.FindProperty("m_Voice").enumValueIndex = (int)sp.voice;
                ai.FindProperty("m_DetectRange").floatValue = sp.detect;
                ai.FindProperty("m_EyeHeight").floatValue = sp.eye;
                ai.FindProperty("m_ChaseSpeed").floatValue = sp.speed;
                ai.FindProperty("m_TurnSpeed").floatValue = sp.turn;
                ai.FindProperty("m_MoveAnimSpeed").floatValue = sp.moveAnim;
                ai.FindProperty("m_AttackRange").floatValue = sp.atkRange;
                ai.FindProperty("m_AttackDamage").floatValue = sp.dmg;
                ai.FindProperty("m_AttackCooldown").floatValue = sp.cd;
                ai.FindProperty("m_AttackHitDelay").floatValue = sp.hitDelay;
                ai.FindProperty("m_AttackAnimSpeed").floatValue = sp.atkAnim;
                ai.FindProperty("m_TelegraphRenderer").objectReferenceValue = telegraph;
                ai.FindProperty("m_HitStun").floatValue = sp.hitStun;
                ai.FindProperty("m_FlinchMinDamage").floatValue = sp.flinch;
                ai.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
                log.Add("enemy prefab saved: " + sp.name);
            }
        }

        static AnimatorOverrideController OverrideController(string name, RuntimeAnimatorController baseCtrl, string attackClip)
        {
            var path = A + name + ".overrideController";
            var oc = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (oc == null)
            {
                oc = new AnimatorOverrideController(baseCtrl);
                AssetDatabase.CreateAsset(oc, path);
            }
            oc.runtimeAnimatorController = baseCtrl;
            var list = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            oc.GetOverrides(list);
            var replacement = FindClip(attackClip);
            for (var i = 0; i < list.Count; i++)
                if (list[i].Key != null && list[i].Key.name.StartsWith("Monster01_Attack01"))
                    list[i] = new KeyValuePair<AnimationClip, AnimationClip>(list[i].Key, replacement);
            oc.ApplyOverrides(list);
            EditorUtility.SetDirty(oc);
            return oc;
        }

        static AnimationClip FindClip(string name)
        {
            foreach (var g in AssetDatabase.FindAssets("t:AnimationClip " + name, new[] { "Assets/Props/Stylized3DMonster" }))
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(g)))
                    if (o is AnimationClip c && c.name == name) return c;
            return null;
        }

        static T FindAsset<T>(string name) where T : Object
        {
            foreach (var g in AssetDatabase.FindAssets(name + " t:" + typeof(T).Name))
            {
                var a = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(g));
                if (a != null && a.name == name) return a;
            }
            return null;
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }

        // ================================================================ player rig
        static void ConfigurePlayer()
        {
            var rig = GameObject.Find("XR Origin (XR Rig)").transform;
            Transform right = null, left = null, magPouch = null;
            foreach (var t in rig.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("RightShoulderSlot")) right = t;
                if (t.name.StartsWith("LeftShoulderSlot")) left = t;
                if (t.name == "MAGAZINE_POUCH") magPouch = t;
            }
            Slot(right, "RightShoulderSlot (rifle)", "RifleController");
            Slot(left, "LeftShoulderSlot (shotgun)", "ShotgunController");

            var old = magPouch.parent.Find("SHELL_HOLDER");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var holder = new GameObject("SHELL_HOLDER").transform;
            holder.SetParent(magPouch.parent, false);
            holder.localPosition = new Vector3(0.14f, -0.36f, 0.16f);
            holder.localEulerAngles = new Vector3(350f, 0f, 0f);
            holder.gameObject.layer = magPouch.gameObject.layer;
            var sph = holder.gameObject.AddComponent<SphereCollider>();
            sph.isTrigger = true; sph.radius = 0.09f;
            var sock = holder.gameObject.AddComponent<XRSocketInteractor>();
            sock.interactionLayers = 4;
            sock.showInteractableHoverMeshes = false;
            var pouch = holder.gameObject.AddComponent<ShellPouch>();
            var pso = new SerializedObject(pouch);
            pso.FindProperty("m_ShellPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ShotgunShell>(P + "Weapons/BREACH_ShotgunShell.prefab");
            pso.ApplyModifiedPropertiesWithoutUndo();
            var steel = AssetDatabase.LoadAssetAtPath<Material>(M + "M_ShotgunShell.mat");
            Prim(PrimitiveType.Cube, "HolderStrap", holder, new Vector3(0f, -0.03f, -0.02f), Vector3.zero, new Vector3(0.07f, 0.03f, 0.02f), AssetDatabase.LoadAssetAtPath<Material>(M + "M_Hazard_Yellow.mat"), holder.gameObject.layer);
            log.Add("player: holsters filtered, shell holder added");
        }

        static void Slot(Transform t, string name, string type)
        {
            t.name = name;
            var ws = t.GetComponent<WeaponSlot>();
            if (ws == null) ws = t.gameObject.AddComponent<WeaponSlot>();
            var so = new SerializedObject(ws);
            so.FindProperty("m_RequiredComponent").stringValue = type;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ================================================================ placement
        static void PlaceContent()
        {
            var gameplay = GameObject.Find("GAMEPLAY").transform;
            var old = gameplay.Find("PHASE2");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("PHASE2").transform;
            root.SetParent(gameplay, false);

            // ---- Shotgun discovery: security office response-weapon table under a work light.
            var disc = Group(root, "SHOTGUN_DISCOVERY");
            var table = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Kit + "Decorative elements/Tables/decorative_table_small_no_glass.prefab"), disc);
            table.transform.position = new Vector3(39.3f, 0.2f, 49.2f);
            Physics.SyncTransforms(); // the table must exist in the physics scene before probing its top
            var top = SurfaceY(39.3f, 49.2f);
            var shotgun = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(P + "Weapons/BREACH_Shotgun.prefab"), disc);
            shotgun.transform.SetPositionAndRotation(new Vector3(39.3f, top + 0.035f, 49.35f), Quaternion.Euler(0f, 90f, 90f));
            var l = new GameObject("ShotgunSpotLight").AddComponent<Light>();
            l.transform.SetParent(disc, false); l.transform.position = new Vector3(39.3f, 2.9f, 49.2f);
            l.type = LightType.Point; l.color = new Color(1f, 0.92f, 0.75f); l.intensity = 1.6f; l.range = 4f; l.shadows = LightShadows.None;
            Pickup(disc, AmmoPickup.Kind.ShotgunShells, 6, 39.1f, 48.85f);
            Sign(disc, new Vector3(41.45f, 2.9f, 49.2f), 270f, "RESPONSE WEAPON", "Pump shotgun · shells on chest", new Color(1f, 0.62f, 0.28f));
            Sign(disc, new Vector3(29.45f, 3.35f, 52f), 270f, "SECURITY  ·  ARMORY", "Response weapons locker", new Color(0.55f, 0.72f, 1f));

            // ---- Supplies (placed for the encounters that precede/follow them).
            var sup = Group(root, "SUPPLIES");
            Pickup(sup, AmmoPickup.Kind.RifleMagazines, 1, 20.95f, 53.0f);   // lab, before the approach fight
            Pickup(sup, AmmoPickup.Kind.RifleMagazines, 1, 40.6f, 44.8f);    // security checkpoint
            Pickup(sup, AmmoPickup.Kind.RifleMagazines, 1, 9.6f, 3.8f);      // storage (Brute reward)
            Pickup(sup, AmmoPickup.Kind.RifleMagazines, 1, 16.2f, 2.8f);     // storage (Brute reward)
            Pickup(sup, AmmoPickup.Kind.RifleMagazines, 1, -18.3f, 51.6f);   // crew quarters
            Pickup(sup, AmmoPickup.Kind.RifleMagazines, 1, -22.2f, 32.2f);   // research lab (ambush reward)
            Pickup(sup, AmmoPickup.Kind.ShotgunShells, 6, 13.0f, 4.6f);      // storage
            Pickup(sup, AmmoPickup.Kind.ShotgunShells, 6, -23.6f, 31.8f);    // research lab
            Pickup(sup, AmmoPickup.Kind.ShotgunShells, 6, 33.2f, 63.5f);     // decon (after the approach fight)
            Pickup(sup, AmmoPickup.Kind.Health, 40, -13.5f, 25.1f);          // infirmary (after the ambush)
            Pickup(sup, AmmoPickup.Kind.Health, 40, -22.8f, 57.0f);          // crew quarters
            Pickup(sup, AmmoPickup.Kind.Health, 40, 33.0f, 49.6f);           // security office
            Pickup(sup, AmmoPickup.Kind.Health, 40, 31.0f, 59.8f);           // decon

            // ---- Encounters.
            var enc = Group(root, "ENCOUNTERS");
            var monster = AssetDatabase.LoadAssetAtPath<GameObject>(P + "Enemies/BREACH_Monster.prefab");
            var crawler = AssetDatabase.LoadAssetAtPath<GameObject>(P + "Enemies/BREACH_Crawler.prefab");
            var brute = AssetDatabase.LoadAssetAtPath<GameObject>(P + "Enemies/BREACH_Brute.prefab");
            var ambusher = AssetDatabase.LoadAssetAtPath<GameObject>(P + "Enemies/BREACH_Ambusher.prefab");

            var e1 = Group(enc, "E1_HUB_FamiliarThreat");
            Enemy(monster, e1, "Hub_Monster", -2.8f, 36.2f, 150f, true);
            var e2 = Group(enc, "E2_PROGRESSION_CrawlerIntro");
            Enemy(crawler, e2, "ServiceAccess_Crawler", 12f, 25.2f, 0f, true);
            var e3 = Group(enc, "E3_COMBAT_ROOM_Optional (+ existing BREACH_Monster, reward crate)");
            Enemy(crawler, e3, "CombatRoom_Crawler", -6.5f, 62.5f, 150f, true);
            var e4 = Group(enc, "E4_GENERATOR_HALL_Brute");
            Enemy(brute, e4, "GeneratorHall_Brute", 15.6f, 15.2f, 270f, true);

            var e5 = Group(enc, "E5_APPROACH_Mixed (on power restored)");
            var a1 = Enemy(monster, e5, "Approach_Monster", 31.2f, 60.6f, 270f, false);
            var a2 = Enemy(crawler, e5, "Approach_Crawler", 31.4f, 64.6f, 270f, false);
            Activator(e5, "Trigger_PowerRestored", EncounterActivator.Trigger.MissionStage, MissionManager.Stage.UnlockContainment,
                Vector3.zero, Vector3.zero, new[] { a1, a2 }, true, 1.0f, null, null);

            var e6 = Group(enc, "E6_MEDICAL_Ambusher");
            var amb = Enemy(ambusher, e6, "ColdStorage_Ambusher", -24.3f, 15.3f, 60f, false);
            var lightsOff = new List<Light>();
            var inf = GameObject.Find("BREACH_ENVIRONMENT/EXPANSION/MEDICAL_RESEARCH_WING/Infirmary");
            if (inf != null) foreach (var li in inf.GetComponentsInChildren<Light>(true)) lightsOff.Add(li);
            var red = new GameObject("AmbushAlarmLight").AddComponent<Light>();
            red.transform.SetParent(e6, false); red.transform.position = new Vector3(-16f, 3.3f, 20f);
            red.type = LightType.Point; red.color = new Color(1f, 0.15f, 0.1f); red.intensity = 1.1f; red.range = 9f; red.shadows = LightShadows.None;
            red.gameObject.SetActive(false);
            Activator(e6, "Trigger_InfirmaryZone", EncounterActivator.Trigger.PlayerZone, MissionManager.Stage.RestorePower,
                new Vector3(-15f, 0.2f, 20f), new Vector3(3f, 1.6f, 3.6f), new[] { amb }, true, 0.8f, lightsOff.ToArray(), new[] { red.gameObject });

            var e7 = Group(enc, "E7_EXTRACTION_Wake (on core collected)");
            var x1 = Enemy(monster, e7, "Hub_Monster_Return", 2.8f, 28.6f, 0f, false);
            var x2 = Enemy(crawler, e7, "Office_Crawler_Return", 40.4f, 54.6f, 180f, false);
            Activator(e7, "Trigger_CoreCollected", EncounterActivator.Trigger.MissionStage, MissionManager.Stage.Extract,
                Vector3.zero, Vector3.zero, new[] { x1, x2 }, false, 0f, null, null);
            log.Add("placed shotgun, 13 supplies, 7 encounters");
        }

        internal static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        internal static float SurfaceY(float x, float z)
        {
            var mask = ~((1 << 8) | (1 << 9) | (1 << 10) | (1 << 2) | (1 << 11));
            if (Physics.Raycast(new Vector3(x, 2.6f, z), Vector3.down, out var hit, 3f, mask, QueryTriggerInteraction.Ignore))
                return hit.point.y;
            return 0.2f;
        }

        internal static GameObject Enemy(GameObject prefab, Transform parent, string name, float x, float z, float yaw, bool active)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            g.name = name;
            g.transform.SetPositionAndRotation(new Vector3(x, SurfaceY(x, z), z), Quaternion.Euler(0f, yaw, 0f));
            g.SetActive(active);
            return g;
        }

        static void Activator(Transform parent, string name, EncounterActivator.Trigger trig, MissionManager.Stage stage, Vector3 pos, Vector3 half,
            GameObject[] targets, bool alert, float hold, Light[] lightsOff, GameObject[] enable)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var a = g.AddComponent<EncounterActivator>();
            var so = new SerializedObject(a);
            so.FindProperty("m_Trigger").enumValueIndex = (int)trig;
            so.FindProperty("m_Stage").enumValueIndex = (int)stage;
            so.FindProperty("m_ZoneCenter").vector3Value = new Vector3(0f, 1.2f, 0f);
            so.FindProperty("m_ZoneHalfExtents").vector3Value = half;
            so.FindProperty("m_AlertImmediately").boolValue = alert;
            so.FindProperty("m_AlertHold").floatValue = hold;
            so.FindProperty("m_PlaySting").boolValue = alert;
            SetArr(so, "m_Activate", targets);
            SetArr(so, "m_LightsOff", lightsOff);
            SetArr(so, "m_EnableObjects", enable);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static void SetArr(SerializedObject so, string field, Object[] items)
        {
            var p = so.FindProperty(field);
            p.arraySize = items == null ? 0 : items.Length;
            for (var i = 0; i < p.arraySize; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        internal static GameObject Pickup(Transform parent, AmmoPickup.Kind kind, int amount, float x, float z)
        {
            var y = SurfaceY(x, z);
            var root = new GameObject("Pickup_" + kind + "_" + amount);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(x, y, z);
            root.layer = GrabbableLayer;
            string model; Material disc; float scale = 1f;
            switch (kind)
            {
                case AmmoPickup.Kind.RifleMagazines: model = "ammo_box"; scale = 1.3f; disc = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Guide_Main_Cyan.mat"); break;
                case AmmoPickup.Kind.ShotgunShells: model = "crate_small"; scale = 0.8f; disc = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Guide_Optional_Amber.mat"); break;
                default: model = "med_kit"; scale = 1.2f; disc = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Guide_Reward_Green.mat"); break;
            }
            var m = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LP + model + ".fbx"), root.transform);
            m.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            m.transform.localScale = Vector3.one * scale;
            if (kind == AmmoPickup.Kind.Health) m.transform.localEulerAngles = new Vector3(0f, 25f, 0f);
            SetLayerRecursive(m, GrabbableLayer);
            Prim(PrimitiveType.Cylinder, "Glow", root.transform, new Vector3(0f, 0.004f, 0f), Vector3.zero, new Vector3(0.42f, 0.003f, 0.42f), disc, GrabbableLayer);
            var bc = root.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.18f, 0f); bc.size = new Vector3(0.42f, 0.36f, 0.42f);
            var si = root.AddComponent<XRSimpleInteractable>();
            si.interactionLayers = 1;
            var p = root.AddComponent<AmmoPickup>();
            var so = new SerializedObject(p);
            so.FindProperty("m_Kind").enumValueIndex = (int)kind;
            so.FindProperty("m_Amount").intValue = amount;
            so.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        /// <summary>
        /// A <see cref="Sign"/> mounted flush on whatever surface is behind it: it is pulled back onto the
        /// wall it faces away from (3 cm proud), so it is never sunk into a wall or floating off it.
        /// </summary>
        internal static GameObject WallSign(Transform parent, Vector3 pos, float yaw, string title, string subtitle, Color accent)
        {
            var g = Sign(parent, pos, yaw, title, subtitle, accent);
            var f = g.transform.forward; // the viewer looks along +forward, so the wall lies ahead of them
            Physics.SyncTransforms();
            var mask = ~((1 << 2) | (1 << 5) | (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11));
            if (Physics.Raycast(pos - f * 0.6f, f, out var hit, 1.6f, mask, QueryTriggerInteraction.Ignore))
                g.transform.position = hit.point - f * 0.03f;
            return g;
        }

        internal static GameObject Sign(Transform parent, Vector3 pos, float yaw, string title, string subtitle, Color accent)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Sign_" + title.Split(' ')[0], typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw + 180f, 0f));
            go.transform.localScale = Vector3.one * 0.0045f;
            ((RectTransform)go.transform).sizeDelta = new Vector2(400f, 100f);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            void Img(string n, Vector2 a0, Vector2 a1, Vector2 o0, Vector2 o1, Color c)
            {
                var g = new GameObject(n, typeof(RectTransform), typeof(Image));
                var rt = (RectTransform)g.transform; rt.SetParent(go.transform, false);
                rt.anchorMin = a0; rt.anchorMax = a1; rt.offsetMin = o0; rt.offsetMax = o1;
                var im = g.GetComponent<Image>(); im.color = c; im.raycastTarget = false;
            }
            void Txt(string n, string t, int size, Color c, Vector2 o0, Vector2 o1, FontStyle st)
            {
                var g = new GameObject(n, typeof(RectTransform), typeof(Text));
                var rt = (RectTransform)g.transform; rt.SetParent(go.transform, false);
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = o0; rt.offsetMax = o1;
                var tx = g.GetComponent<Text>(); tx.text = t; tx.font = font; tx.fontSize = size; tx.color = c; tx.fontStyle = st;
                tx.alignment = TextAnchor.MiddleLeft; tx.horizontalOverflow = HorizontalWrapMode.Overflow; tx.raycastTarget = false;
            }
            Img("Panel", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.04f, 0.05f, 0.92f));
            Img("Accent", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(12f, 0f), accent);
            Txt("Title", title, 40, accent, new Vector2(24f, 38f), new Vector2(-10f, -6f), FontStyle.Bold);
            Txt("Subtitle", subtitle, 22, new Color(0.85f, 0.88f, 0.9f), new Vector2(24f, 6f), new Vector2(-10f, -62f), FontStyle.Normal);
            return go;
        }

        // ================================================================ doors + navmesh
        static readonly string[] k_Doors =
        {
            "PowerLockedDoor (opens when power restored)", "FinalContainmentDoor (locked until both puzzles done)",
            "ShortcutDoor_EntryStorage", "EvacDoor_Containment", "ArmoryDoor (locked: future keycard)", "SealedBlastDoor"
        };

        public static void DoorObstaclesAndNavMesh()
        {
            // The decon doorway (Phase 1) was cut next to Control Point B: one of its decorative server
            // racks stood in the opening and a console chair boxed in the corner behind it. Remove the
            // spare rack (disabled, not deleted) and move the chair to the open middle of the room.
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (!t.gameObject.scene.IsValid() || t.parent == null) continue;
                if (t.name == "server_rack" && t.parent.name == "CONTROL_POINT_B" && (Mathf.Abs(t.position.z - 63.7f) < 0.2f || Mathf.Abs(t.position.z - 65.25f) < 0.2f))
                    t.gameObject.SetActive(false);
                if (t.name == "console_chair" && t.parent.name == "SECURITY_PROPS" && t.position.x > 27f)
                    t.SetPositionAndRotation(new Vector3(26.4f, t.position.y, 59.4f), Quaternion.Euler(0f, 230f, 0f));
            }

            foreach (var n in k_Doors)
            {
                var d = FindScene(n);
                if (d == null) { log.Add("door not found: " + n); continue; }
                var ob = d.GetComponent<NavMeshObstacle>();
                if (ob == null) ob = d.AddComponent<NavMeshObstacle>();
                ob.shape = NavMeshObstacleShape.Box;
                ob.center = new Vector3(0f, 1.5f, 0f);
                ob.size = new Vector3(3.4f, 3f, 0.6f);
                ob.carving = true;
                ob.carveOnlyStationary = true;
                var md = d.GetComponent<MissionDoor>();
                if (md != null)
                {
                    var so = new SerializedObject(md);
                    so.FindProperty("m_Obstacle").objectReferenceValue = ob;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                // Door panels are left out of the NavMesh bake (they open later); the carving
                // obstacle keeps enemies out while the door is still locked.
                foreach (Transform c in d.transform)
                {
                    if (c.GetComponentInChildren<Collider>(true) == null) continue;
                    var mod = c.GetComponent<Unity.AI.Navigation.NavMeshModifier>();
                    if (mod == null) mod = c.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
                    mod.ignoreFromBuild = true;
                }
            }

            // The NavMeshSurface bake collects NavMeshObstacles as geometry, so switch them off while
            // baking (otherwise every locked doorway is permanently missing from the mesh).
            var obstacles = Object.FindObjectsOfType<NavMeshObstacle>();
            foreach (var o in obstacles) o.enabled = false;
            var rig = GameObject.Find("XR Origin (XR Rig)");
            rig.SetActive(false);
            var surf = GameObject.Find("GAMEPLAY/NAVIGATION/NavMeshSurface").GetComponent<Unity.AI.Navigation.NavMeshSurface>();
            var oldData = AssetDatabase.LoadAssetAtPath<NavMeshData>("Assets/Scenes/BREACH_Environment/NavMesh-BREACH.asset");
            if (oldData == null) oldData = surf.navMeshData;
            surf.BuildNavMesh();
            var data = surf.navMeshData;
            rig.SetActive(true);
            foreach (var o in obstacles) o.enabled = true;
            // Save the fresh bake as its own asset (copying into the old asset does not replace the
            // baked data reliably). The surface now references the new asset.
            if (data != null && string.IsNullOrEmpty(AssetDatabase.GetAssetPath(data)))
            {
                var path = AssetDatabase.GenerateUniqueAssetPath("Assets/Scenes/BREACH_Environment/NavMesh-BREACH-Phase2.asset");
                AssetDatabase.CreateAsset(data, path);
                log.Add("navmesh asset: " + path);
            }
            EditorUtility.SetDirty(surf);
            var tri = NavMesh.CalculateTriangulation();
            log.Add("navmesh re-baked through doorways: tris=" + tri.indices.Length / 3 + ", door obstacles=" + k_Doors.Length);
        }

        internal static GameObject FindScene(string name)
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.name == name && t.gameObject.scene.IsValid()) return t.gameObject;
            return null;
        }
    }
}
#endif
