#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Breach.Hazards;
using Breach.Interaction;
using Breach.Mission;
using Breach.World;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using Object = UnityEngine.Object;
using P2 = Breach.EditorTools.Phase2Builder;

namespace Breach.EditorTools
{
    /// <summary>
    /// Phase 3 (exploration, puzzles, hazards) builder. Rebuilds GAMEPLAY/PHASE3 from scratch each run and
    /// re-applies its few edits to existing lights (absolute values, so it is idempotent):
    ///   P1 Auxiliary power (generator hall): fuse from storage → fuse box → pull breaker lever.
    ///      Kills H1 (electrical room live current) and H2 (pipe gallery steam vents), lights the hall.
    ///   P2 Armory override (security office): three toggles matched to the key lamps by the armory door.
    ///   P3 Ventilation purge (research lab): turn the valve wheel inside the H3 toxic leak to start the fans.
    ///   P4 Crew backup generator (crew quarters): pull-start cord → lights, supply locker opens, a Crawler wakes.
    /// Plus rewards, storytelling props, flickering lights and a falling-panel event.
    /// </summary>
    public static class Phase3Builder
    {
        const string M = "Assets/BREACH/Materials/";
        const string LP = "Assets/Props/LowPolySciFiPropsPack_v1.0/FBX/";
        const string Kit = "Assets/Props/Sci-Fi Styled Modular Pack/Prefabs/";
        const int GrabbableLayer = 10, IgnoreRaycast = 2;

        public static List<string> log = new List<string>();

        static Material s_Metal, s_MetalLight, s_LampOff, s_LampAmber, s_Red, s_Green, s_Amber, s_Blood, s_Cable, s_Puddle,
            s_Fuse, s_FuseBand, s_Hazard, s_Steam, s_Gas, s_Arc, s_Sparks;

        static Transform s_Root;

        public static string BuildAll()
        {
            log.Clear();
            Materials();
            var gameplay = GameObject.Find("GAMEPLAY").transform;
            var old = gameplay.Find("PHASE3");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            s_Root = new GameObject("PHASE3").transform;
            s_Root.SetParent(gameplay, false);
            Physics.SyncTransforms();

            var electrical = BuildElectricalHazard();
            var steam = BuildSteamHazard();
            BuildAuxPower(electrical, steam);
            BuildArmoryOverride();
            BuildVentilation();
            BuildCrewGenerator();
            BuildRewards();
            BuildStory();

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return string.Join("\n", log);
        }

        // ================================================================ materials
        static void Materials()
        {
            s_Metal = P2.Mat("M_P3_MetalDark", new Color(0.16f, 0.17f, 0.19f), Color.black);
            s_MetalLight = P2.Mat("M_P3_MetalLight", new Color(0.46f, 0.48f, 0.5f), Color.black);
            s_LampOff = P2.Mat("M_P3_LampOff", new Color(0.08f, 0.08f, 0.08f), Color.black);
            s_LampAmber = P2.Mat("M_P3_LampAmber", new Color(1f, 0.6f, 0.1f), new Color(2.2f, 1.1f, 0.15f));
            s_Red = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Indicator_Locked_Red.mat");
            s_Green = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Indicator_Unlocked_Green.mat");
            s_Amber = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Guide_Optional_Amber.mat");
            s_Hazard = AssetDatabase.LoadAssetAtPath<Material>(M + "M_Hazard_Yellow.mat");
            s_Blood = P2.Mat("M_P3_Blood", new Color(0.22f, 0.01f, 0.01f), Color.black);
            s_Blood.SetFloat("_Smoothness", 0.8f);
            s_Cable = P2.Mat("M_P3_Cable", new Color(0.04f, 0.04f, 0.04f), Color.black);
            s_Puddle = P2.Mat("M_P3_Puddle", new Color(0.05f, 0.07f, 0.1f), new Color(0.02f, 0.05f, 0.12f));
            s_Puddle.SetFloat("_Smoothness", 0.95f);
            s_Fuse = P2.Mat("M_P3_FuseCeramic", new Color(0.86f, 0.84f, 0.78f), Color.black);
            s_FuseBand = P2.Mat("M_P3_FuseBand", new Color(1f, 0.55f, 0.1f), new Color(1.6f, 0.7f, 0.08f));
            s_Sparks = AssetDatabase.LoadAssetAtPath<Material>(M + "M_ImpactSparks.mat");
            s_Steam = ParticleMat("M_P3_Steam", new Color(0.92f, 0.94f, 0.96f, 0.55f), false);
            s_Gas = ParticleMat("M_P3_ToxicGas", new Color(0.45f, 0.9f, 0.22f, 0.5f), false);
            s_Arc = ParticleMat("M_P3_Arc", new Color(0.65f, 0.82f, 1f, 1f), true);
        }

        static Material ParticleMat(string name, Color color, bool additive)
        {
            var path = M + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(AssetDatabase.LoadAssetAtPath<Material>(M + "M_ImpactSparks.mat"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", 5f);
            m.SetFloat("_DstBlend", additive ? 1f : 10f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================ small helpers
        static Transform Group(Transform parent, string name) => P2.Group(parent, name);

        static GameObject Box(string name, Transform parent, Vector3 lp, Vector3 scale, Material m, Vector3 euler = default)
            => P2.Prim(PrimitiveType.Cube, name, parent, lp, euler, scale, m, 0);

        static GameObject Cyl(string name, Transform parent, Vector3 lp, Vector3 scale, Material m, Vector3 euler = default)
            => P2.Prim(PrimitiveType.Cylinder, name, parent, lp, euler, scale, m, 0);

        static Transform Node(string name, Transform parent, Vector3 worldPos, Quaternion worldRot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(worldPos, worldRot);
            return t;
        }

        static Transform LocalNode(string name, Transform parent, Vector3 lp, Vector3 euler = default)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = lp;
            t.localEulerAngles = euler;
            return t;
        }

        static AudioSource Audio(GameObject g, float maxDistance = 14f)
        {
            var a = g.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.minDistance = 1.2f;
            a.maxDistance = maxDistance;
            a.rolloffMode = AudioRolloffMode.Linear;
            return a;
        }

        static Light PointLight(string name, Transform parent, Vector3 pos, Color c, float intensity, float range, bool on = true)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = pos;
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            l.enabled = on;
            return l;
        }

        static void SetObj(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Set(Object target, Action<SerializedObject> edit)
        {
            var so = new SerializedObject(target);
            edit(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Arr(SerializedObject so, string field, params Object[] items) => P2.SetArr(so, field, items);

        static BoxCollider GrabCollider(Transform parent, Vector3 lp, Vector3 size, bool trigger = false)
        {
            var g = new GameObject("GrabVolume");
            g.layer = GrabbableLayer;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = lp;
            var c = g.AddComponent<BoxCollider>();
            c.size = size;
            c.isTrigger = trigger;
            return c;
        }

        static Light FindLight(string name)
        {
            var g = P2.FindScene(name);
            return g != null ? g.GetComponent<Light>() : null;
        }

        static GameObject Label(Transform parent, string text, Vector3 lp, Vector3 euler, float worldHeight, Color color, int fontSize = 40, float width = 400f)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Label_" + text.Split(' ')[0], typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            // A world-space canvas reads correctly when viewed looking along its +Z, so it must face away
            // from the viewer: turned 180° from the parent's front (+Z points at the player).
            go.transform.localRotation = Quaternion.Euler(euler) * Quaternion.Euler(0f, 180f, 0f);
            var h = 100f;
            go.transform.localScale = Vector3.one * (worldHeight / h);
            ((RectTransform)go.transform).sizeDelta = new Vector2(width, h);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var tg = new GameObject("Text", typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)tg.transform; rt.SetParent(go.transform, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var tx = tg.GetComponent<Text>(); tx.text = text; tx.font = font; tx.fontSize = fontSize; tx.color = color; tx.fontStyle = FontStyle.Bold;
            tx.alignment = TextAnchor.MiddleCenter; tx.horizontalOverflow = HorizontalWrapMode.Overflow; tx.verticalOverflow = VerticalWrapMode.Overflow; tx.raycastTarget = false;
            return go;
        }

        static ParticleSystem Particles(string name, Transform parent, Vector3 pos, Quaternion rot, Material mat, Action<ParticleSystem, ParticleSystemRenderer> cfg)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(pos, rot);
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            cfg(ps, r);
            return ps;
        }

        static ParticleSystem Sparks(string name, Transform parent, Vector3 pos, Vector3 dir, float interval = 0.7f, bool loop = true)
        {
            return Particles(name, parent, pos, Quaternion.LookRotation(dir), s_Sparks, (ps, r) =>
            {
                var main = ps.main;
                main.loop = loop; main.duration = 1f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.6f), new Color(0.65f, 0.85f, 1f));
                main.gravityModifier = 1.2f;
                main.maxParticles = 40;
                var em = ps.emission;
                em.rateOverTime = 0f;
                em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)8, (short)14, loop ? 0 : 1, interval) { probability = loop ? 0.55f : 1f } });
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 40f; sh.radius = 0.02f;
                r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1.5f;
            });
        }

        static void Fade(ParticleSystem ps, float a0, float aMid, float a1)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(a0, 0f), new GradientAlphaKey(aMid, 0.25f), new GradientAlphaKey(a1, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
        }

        static void Grow(ParticleSystem ps, float from, float to)
        {
            var s = ps.sizeOverLifetime; s.enabled = true;
            s.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, from, 1f, to));
        }

        static ElectricArc Arc(string name, Transform parent, Vector3 from, Vector3 to, Light flash = null)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            var a = Node("From", g.transform, from, Quaternion.identity);
            var b = Node("To", g.transform, to, Quaternion.identity);
            var lr = g.AddComponent<LineRenderer>();
            lr.positionCount = 7;
            lr.widthMultiplier = 0.022f;
            lr.sharedMaterial = s_Arc;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            for (var i = 0; i < 7; i++) lr.SetPosition(i, Vector3.Lerp(from, to, i / 6f));
            var arc = g.AddComponent<ElectricArc>();
            Set(arc, so =>
            {
                so.FindProperty("m_From").objectReferenceValue = a;
                so.FindProperty("m_To").objectReferenceValue = b;
                so.FindProperty("m_Flash").objectReferenceValue = flash;
            });
            return arc;
        }

        static GameObject Blood(Transform parent, string name, float x, float z, float sx, float sz, float yaw)
        {
            var y = P2.SurfaceY(x, z) + 0.004f;
            var g = Cyl(name, parent, Vector3.zero, new Vector3(sx, 0.0015f, sz), s_Blood);
            g.transform.SetPositionAndRotation(new Vector3(x, y, z), Quaternion.Euler(0f, yaw, 0f));
            return g;
        }

        static GameObject Smear(Transform parent, Vector3 a, Vector3 b, float width)
        {
            a.y = b.y = P2.SurfaceY((a.x + b.x) * 0.5f, (a.z + b.z) * 0.5f) + 0.003f;
            var g = Box("BloodSmear", parent, Vector3.zero, new Vector3(width, 0.002f, Vector3.Distance(a, b)), s_Blood);
            g.transform.SetPositionAndRotation((a + b) * 0.5f, Quaternion.LookRotation(b - a));
            return g;
        }

        static GameObject Prop(string path, Transform parent, Vector3 pos, Vector3 euler, float scale = 1f, bool collider = true)
        {
            var g = LevelKit.Place(path, parent, pos, euler, scale, true);
            if (!collider) foreach (var c in g.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            return g;
        }

        static GameObject PickupAt(Transform parent, AmmoPickup.Kind kind, int amount, Vector3 pos)
        {
            var g = P2.Pickup(parent, kind, amount, pos.x, pos.z);
            g.transform.position = pos;
            return g;
        }

        static void Wire(UnityEvent e, UnityAction call) => UnityEventTools.AddPersistentListener(e, call);

        static PuzzleOutcome Outcome(Transform parent, string name, string title, string body)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            var o = g.AddComponent<PuzzleOutcome>();
            var a = Audio(g, 30f);
            a.spatialBlend = 0.3f;
            Set(o, so =>
            {
                so.FindProperty("m_Title").stringValue = title;
                so.FindProperty("m_Body").stringValue = body;
                so.FindProperty("m_Audio").objectReferenceValue = a;
            });
            return o;
        }

        static void OutcomeLights(PuzzleOutcome o, params (Light light, bool on, Color c, float i)[] lights)
        {
            Set(o, so =>
            {
                var p = so.FindProperty("m_Lights");
                p.arraySize = lights.Length;
                for (var k = 0; k < lights.Length; k++)
                {
                    var e = p.GetArrayElementAtIndex(k);
                    e.FindPropertyRelative("light").objectReferenceValue = lights[k].light;
                    e.FindPropertyRelative("enabled").boolValue = lights[k].on;
                    e.FindPropertyRelative("color").colorValue = lights[k].c;
                    e.FindPropertyRelative("intensity").floatValue = lights[k].i;
                }
            });
        }

        static HintZone Hint(Transform parent, string name, Vector3 pos, Vector3 half, string title, string body, PuzzleOutcome unless)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var h = g.AddComponent<HintZone>();
            Set(h, so =>
            {
                so.FindProperty("m_ZoneHalfExtents").vector3Value = half;
                so.FindProperty("m_Title").stringValue = title;
                so.FindProperty("m_Body").stringValue = body;
                so.FindProperty("m_UnlessDone").objectReferenceValue = unless;
            });
            return h;
        }

        static GameObject Lamp(string name, Transform parent, Vector3 lp, float size, Material m)
            => P2.Prim(PrimitiveType.Sphere, name, parent, lp, Vector3.zero, Vector3.one * size, m, 0);

        // ================================================================ H1 electrical room
        static HazardZone BuildElectricalHazard()
        {
            var g = Group(s_Root, "H1_ELECTRICAL_ROOM_LiveCurrent");
            // The live area is the flooded middle/south of the room; an insulated walkway runs round its
            // north and west edges (gallery door → generator-hall door), so the room can be crossed
            // carefully without the breaker. Restoring aux power makes the whole room safe.
            var zoneGo = Node("HazardZone_LiveCurrent", g, new Vector3(26.55f, 0.2f, 15.3f), Quaternion.identity);
            var hz = zoneGo.gameObject.AddComponent<HazardZone>();
            var audio = Audio(zoneGo.gameObject, 18f);
            audio.volume = 0.8f;

            // Flooded floor + torn cable bundle from the electrical panels + a cable hanging from the ceiling.
            var vis = Group(g, "Visuals");
            var floorY = P2.SurfaceY(25.6f, 15.6f);
            var puddle = Cyl("ElectrifiedWater", vis, Vector3.zero, new Vector3(3.6f, 0.0015f, 3.4f), s_Puddle);
            puddle.transform.position = new Vector3(26.4f, floorY + 0.006f, 15.3f);
            var cableEnd = new Vector3(25.2f, floorY + 0.06f, 14.6f);
            Smear(vis, new Vector3(24.15f, 0f, 11.1f), new Vector3(25.2f, 0f, 14.6f), 0.12f).GetComponent<Renderer>().sharedMaterial = s_Cable;
            var c2 = Cyl("CableBundle", vis, Vector3.zero, new Vector3(0.07f, 1.85f, 0.07f), s_Cable);
            c2.transform.SetPositionAndRotation(new Vector3(24.7f, floorY + 0.05f, 12.9f), Quaternion.LookRotation(cableEnd - new Vector3(24.15f, floorY + 0.05f, 11.1f)) * Quaternion.Euler(90f, 0f, 0f));
            var hangTop = new Vector3(26.9f, 3.84f, 17.4f);
            var hangEnd = new Vector3(26.9f, 2.45f, 17.4f);
            Cyl("HangingCable", vis, Vector3.zero, new Vector3(0.05f, 0.7f, 0.05f), s_Cable).transform.position = (hangTop + hangEnd) * 0.5f;
            // Yellow lines mark where the live floor starts.
            Box("HazardEdge_N", vis, Vector3.zero, new Vector3(4.9f, 0.005f, 0.1f), s_Hazard).transform.position = new Vector3(26.55f, floorY + 0.006f, 19.4f);
            Box("HazardEdge_W", vis, Vector3.zero, new Vector3(0.1f, 0.005f, 4.0f), s_Hazard).transform.position = new Vector3(24.15f, floorY + 0.006f, 17.4f);
            // Insulated rubber walkway: gallery door → along the north wall → down the west wall → hall door.
            var rubber = P2.Mat("M_P3_RubberMat", new Color(0.1f, 0.1f, 0.09f), Color.black);
            var walk = Group(vis, "InsulatedWalkway");
            foreach (var (n, c, s) in new[] {
                ("Mat_North", new Vector3(26.8f, 0f, 20.1f), new Vector3(6.6f, 0.008f, 1.0f)),
                ("Mat_West", new Vector3(23.75f, 0f, 17.9f), new Vector3(0.65f, 0.008f, 4.4f)),
                ("Mat_Door", new Vector3(22.9f, 0f, 16.1f), new Vector3(1.5f, 0.008f, 1.0f)) })
            {
                var m = Box(n, walk, Vector3.zero, s, rubber);
                m.transform.position = new Vector3(c.x, floorY + 0.004f, c.z);
            }
            Box("MatStripe_N", walk, Vector3.zero, new Vector3(6.6f, 0.01f, 0.05f), s_Hazard).transform.position = new Vector3(26.8f, floorY + 0.006f, 20.6f);
            Box("MatStripe_W", walk, Vector3.zero, new Vector3(0.05f, 0.01f, 4.4f), s_Hazard).transform.position = new Vector3(23.42f, floorY + 0.006f, 17.9f);

            var live = Group(g, "LiveOnly");
            var flash = PointLight("ArcFlash", live, new Vector3(25.6f, 0.9f, 15.4f), new Color(0.6f, 0.78f, 1f), 2.4f, 6f, false);
            var glow = PointLight("ShortCircuitGlow", live, new Vector3(26f, 2.6f, 15.5f), new Color(0.55f, 0.7f, 1f), 0.9f, 7.5f);
            glow.gameObject.AddComponent<FlickerLight>();
            Arc("Arc_CableToWater", live, cableEnd, new Vector3(26.2f, floorY + 0.02f, 15.9f), flash);
            Arc("Arc_Panel", live, new Vector3(24.15f, 0.95f, 11.05f), new Vector3(24.4f, floorY + 0.02f, 12.0f));
            Arc("Arc_Hanging", live, hangEnd, new Vector3(27.1f, floorY + 0.02f, 17.0f));
            Arc("Arc_Battery", live, new Vector3(28.15f, 1.15f, 14.0f), new Vector3(27.2f, floorY + 0.02f, 14.6f));

            var sparks = new[]
            {
                Sparks("Sparks_Panel", vis, new Vector3(24.15f, 1.0f, 11.1f), new Vector3(0.2f, 0.6f, 1f)),
                Sparks("Sparks_CableEnd", vis, cableEnd, Vector3.up, 0.55f),
                Sparks("Sparks_Hanging", vis, hangEnd, Vector3.down, 0.8f),
                Sparks("Sparks_Battery", vis, new Vector3(28.2f, 1.1f, 14.0f), new Vector3(-1f, 0.4f, 0f), 0.9f),
            };

            Set(hz, so =>
            {
                so.FindProperty("m_Mode").enumValueIndex = (int)HazardZone.Mode.Constant;
                so.FindProperty("m_Kind").enumValueIndex = (int)HazardZone.Kind.Electrical;
                so.FindProperty("m_ZoneHalfExtents").vector3Value = new Vector3(2.45f, 1.6f, 4.0f); // x 24.1–29, z 11.3–19.3
                so.FindProperty("m_Damage").floatValue = 10f;
                so.FindProperty("m_DamageInterval").floatValue = 0.5f;
                Arr(so, "m_ActiveParticles", sparks);
                so.FindProperty("m_Audio").objectReferenceValue = audio;
                Arr(so, "m_LiveOnly", live.gameObject);
                so.FindProperty("m_WarnMargin").floatValue = 1.6f;
                so.FindProperty("m_HintTitle").stringValue = "DANGER: LIVE CURRENT";
                so.FindProperty("m_HintBody").stringValue = "The flooded electrical room is live. Restore auxiliary power at the Generator Hall breaker to isolate it.";
            });

            P2.WallSign(g, new Vector3(21.8f, 2.4f, 12.6f), 270f, "DANGER  LIVE CURRENT", "Stay on the rubber walkway · breaker F-2 isolates", new Color(0.55f, 0.75f, 1f));
            P2.WallSign(g, new Vector3(30.32f, 2.75f, 23.7f), 90f, "DANGER  LIVE CURRENT", "Stay on the rubber walkway · breaker F-2 isolates", new Color(0.55f, 0.75f, 1f));
            log.Add("H1 electrical room: zone x 23-29 z 11.3-21, 10 dmg / 0.5 s, 4 arcs, 4 spark emitters");
            return hz;
        }

        // ================================================================ H2 pipe gallery steam
        static HazardZone[] BuildSteamHazard()
        {
            var g = Group(s_Root, "H2_PIPE_GALLERY_Steam");
            var zs = new[] { 24.0f, 30.4f, 35.0f };
            var result = new HazardZone[zs.Length];
            for (var i = 0; i < zs.Length; i++)
            {
                var z = zs[i];
                var vent = Group(g, "SteamVent_" + (i + 1));
                var zone = Node("HazardZone_Steam", vent, new Vector3(32f, 0.2f, z), Quaternion.identity);
                var hz = zone.gameObject.AddComponent<HazardZone>();
                var nozzlePos = new Vector3(33.35f, 2.7f, z);
                var nozzle = Cyl("RupturedPipe", vent, Vector3.zero, new Vector3(0.22f, 0.18f, 0.22f), s_MetalLight);
                nozzle.transform.SetPositionAndRotation(nozzlePos, Quaternion.Euler(0f, 0f, 60f));
                var a = Audio(nozzle, 16f);
                var dir = new Vector3(-0.55f, -0.83f, 0f);
                var burst = Particles("SteamBurst", vent, nozzlePos, Quaternion.LookRotation(dir), s_Steam, (ps, r) =>
                {
                    var main = ps.main; main.loop = true; main.duration = 1f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 1.3f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 4.2f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
                    main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                    main.gravityModifier = -0.05f;
                    main.maxParticles = 70;
                    var em = ps.emission; em.rateOverTime = 50f;
                    var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 18f; sh.radius = 0.08f;
                    var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.limit = 1.2f; lv.dampen = 0.25f;
                });
                Fade(burst, 0.0f, 0.55f, 0f);
                Grow(burst, 0.6f, 2.6f);
                var wisp = Particles("SteamWarnWisps", vent, nozzlePos, Quaternion.LookRotation(dir), s_Steam, (ps, r) =>
                {
                    var main = ps.main; main.loop = true;
                    main.startLifetime = 0.8f;
                    main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
                    main.maxParticles = 12;
                    var em = ps.emission; em.rateOverTime = 12f;
                    var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 25f; sh.radius = 0.05f;
                });
                Fade(wisp, 0f, 0.4f, 0f);
                var floorY = P2.SurfaceY(31.5f, z);
                Box("HazardStripe_S", vent, Vector3.zero, new Vector3(3.3f, 0.005f, 0.12f), s_Hazard).transform.position = new Vector3(32f, floorY + 0.005f, z - 1.1f);
                Box("HazardStripe_N", vent, Vector3.zero, new Vector3(3.3f, 0.005f, 0.12f), s_Hazard).transform.position = new Vector3(32f, floorY + 0.005f, z + 1.1f);
                var lampE = Box("WarnLamp_E", vent, Vector3.zero, new Vector3(0.06f, 0.16f, 0.16f), s_LampOff); lampE.transform.position = new Vector3(33.66f, 2.15f, z + 1.25f);
                var lampW = Box("WarnLamp_W", vent, Vector3.zero, new Vector3(0.06f, 0.16f, 0.16f), s_LampOff); lampW.transform.position = new Vector3(30.34f, 2.15f, z - 1.25f);
                var hintTitle = i != 1 ? "STEAM LINE RUPTURE" : "";
                Set(hz, so =>
                {
                    so.FindProperty("m_Mode").enumValueIndex = (int)HazardZone.Mode.Cycle;
                    so.FindProperty("m_Kind").enumValueIndex = (int)HazardZone.Kind.Steam;
                    so.FindProperty("m_ZoneHalfExtents").vector3Value = new Vector3(1.75f, 1.6f, 1.05f);
                    so.FindProperty("m_Damage").floatValue = 8f;
                    so.FindProperty("m_DamageInterval").floatValue = 0.45f;
                    so.FindProperty("m_Period").floatValue = 5.2f;
                    so.FindProperty("m_WarnTime").floatValue = 1.3f;
                    so.FindProperty("m_ActiveTime").floatValue = 1.5f;
                    so.FindProperty("m_Offset").floatValue = i * 1.75f;
                    Arr(so, "m_ActiveParticles", burst);
                    Arr(so, "m_WarnParticles", wisp);
                    Arr(so, "m_WarnLamps", lampE.GetComponent<Renderer>(), lampW.GetComponent<Renderer>());
                    so.FindProperty("m_LampIdle").objectReferenceValue = s_LampOff;
                    so.FindProperty("m_LampWarn").objectReferenceValue = s_LampAmber;
                    so.FindProperty("m_LampSafe").objectReferenceValue = s_Green;
                    so.FindProperty("m_Audio").objectReferenceValue = a;
                    so.FindProperty("m_WarnMargin").floatValue = 2.5f;
                    so.FindProperty("m_HintTitle").stringValue = hintTitle;
                    so.FindProperty("m_HintBody").stringValue = "Vents burst after the amber lamps blink. Cross while they are dark. Auxiliary power restores the regulators.";
                });
                result[i] = hz;
            }
            P2.WallSign(g, new Vector3(33.68f, 1.95f, 21.0f), 270f, "CAUTION  STEAM", "Ruptured line · watch the amber lamps", new Color(1f, 0.7f, 0.25f));
            P2.WallSign(g, new Vector3(30.32f, 1.95f, 36.6f), 90f, "CAUTION  STEAM", "Ruptured line · watch the amber lamps", new Color(1f, 0.7f, 0.25f));
            log.Add("H2 pipe gallery: 3 steam vents (z 24, 30.4, 35), 5.2 s cycle, 1.3 s warning, 1.5 s burst, staggered 1.75 s");
            return result;
        }

        // ================================================================ P1 auxiliary power
        static void BuildAuxPower(HazardZone electrical, HazardZone[] steam)
        {
            var g = Group(s_Root, "P1_AUX_POWER_GeneratorHall");

            // Hall starts on dim emergency light; three work lights come on when power returns.
            var work = FindLight("HallWorkLight");
            if (work != null) { work.color = new Color(1f, 0.32f, 0.14f); work.intensity = 0.6f; work.enabled = true; }
            var la = PointLight("HallLight_A", g, new Vector3(12f, 3.5f, 11f), new Color(0.85f, 0.92f, 1f), 1.1f, 9f, false);
            var lb = PointLight("HallLight_B", g, new Vector3(12f, 3.5f, 18f), new Color(0.85f, 0.92f, 1f), 1.1f, 9f, false);
            var lc = PointLight("HallLight_C", g, new Vector3(18f, 3.5f, 14f), new Color(0.85f, 0.92f, 1f), 1.1f, 9f, false);

            // ---- Fuse box on the west wall (x 6.3), south of the breaker panels, at chest height.
            var box = Node("FuseBox_F2", g, new Vector3(6.32f, 1.4f, 12.35f), Quaternion.Euler(0f, 90f, 0f)); // local +Z points into the hall
            Box("Housing", box, new Vector3(0f, 0f, 0.05f), new Vector3(0.44f, 0.56f, 0.1f), s_Metal);
            Box("Door_Open", box, new Vector3(-0.42f, 0f, 0.2f), new Vector3(0.02f, 0.54f, 0.4f), s_Metal, new Vector3(0f, 20f, 0f));
            Box("Clip_Top", box, new Vector3(0f, 0.12f, 0.12f), new Vector3(0.09f, 0.03f, 0.05f), s_MetalLight);
            Box("Clip_Bottom", box, new Vector3(0f, -0.12f, 0.12f), new Vector3(0.09f, 0.03f, 0.05f), s_MetalLight);
            var fuseLamp = Lamp("StatusLamp", box, new Vector3(0.15f, 0.22f, 0.11f), 0.05f, s_Red);
            Label(box, "F-2", new Vector3(-0.13f, 0.22f, 0.105f), Vector3.zero, 0.05f, new Color(1f, 0.8f, 0.3f));
            var socketGo = new GameObject("FuseSocket");
            socketGo.layer = IgnoreRaycast;
            socketGo.transform.SetParent(box, false);
            socketGo.transform.localPosition = new Vector3(0f, 0f, 0.13f);
            var sc = socketGo.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 0.18f;
            var socket = socketGo.AddComponent<XRSocketInteractor>();
            socket.interactionLayers = 8;
            socket.showInteractableHoverMeshes = false;
            var attach = new GameObject("Attach").transform; attach.SetParent(socketGo.transform, false);
            attach.rotation = Quaternion.identity; // fuse long axis (local Y) stands vertical between the clips
            socket.attachTransform = attach;
            var zone = Cyl("SocketZoneGlow", socketGo.transform, new Vector3(0f, 0f, -0.06f), new Vector3(0.26f, 0.002f, 0.26f), s_Amber, new Vector3(90f, 0f, 0f));
            var sAudio = Audio(socketGo);

            // ---- The spare fuse: Equipment Storage, on the crate by the door, under a work light.
            var fuseSpot = new Vector3(15.9f, P2.SurfaceY(15.9f, 5.0f) + 0.045f, 5.0f);
            var fuse = new GameObject("AuxFuse_F2");
            fuse.layer = GrabbableLayer;
            fuse.transform.SetParent(g, false);
            fuse.transform.SetPositionAndRotation(fuseSpot, Quaternion.Euler(0f, 30f, 90f)); // lying on its side
            Cyl("Ceramic", fuse.transform, Vector3.zero, new Vector3(0.07f, 0.075f, 0.07f), s_Fuse).layer = GrabbableLayer;
            Cyl("CapTop", fuse.transform, new Vector3(0f, 0.085f, 0f), new Vector3(0.078f, 0.012f, 0.078f), s_MetalLight).layer = GrabbableLayer;
            Cyl("CapBottom", fuse.transform, new Vector3(0f, -0.085f, 0f), new Vector3(0.078f, 0.012f, 0.078f), s_MetalLight).layer = GrabbableLayer;
            Cyl("Band", fuse.transform, Vector3.zero, new Vector3(0.074f, 0.014f, 0.074f), s_FuseBand).layer = GrabbableLayer;
            var fc = fuse.AddComponent<CapsuleCollider>(); fc.direction = 1; fc.radius = 0.04f; fc.height = 0.2f;
            var rb = fuse.AddComponent<Rigidbody>(); rb.mass = 0.4f; rb.interpolation = RigidbodyInterpolation.Interpolate;
            var grab = fuse.AddComponent<XRGrabInteractable>();
            grab.interactionLayers = 8;
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.useDynamicAttach = true;
            grab.throwOnDetach = true;
            fuse.AddComponent<MissionItem>();
            var spot = PointLight("FuseSpotLight", g, fuseSpot + new Vector3(0f, 1.3f, 0f), new Color(1f, 0.75f, 0.4f), 1.3f, 3f);
            var disc = Cyl("FuseGlow", g, Vector3.zero, new Vector3(0.36f, 0.002f, 0.36f), s_Amber);
            disc.transform.position = new Vector3(15.9f, fuseSpot.y - 0.04f, 5.0f);
            P2.WallSign(g, new Vector3(15.6f, 3.2f, 5.82f), 180f, "SPARE FUSES", "Aux breaker F-2 · Generator Hall", new Color(1f, 0.7f, 0.25f));

            var item = socketGo.AddComponent<ItemSocket>();
            Set(item, so =>
            {
                so.FindProperty("m_AcceptedItem").objectReferenceValue = grab;
                so.FindProperty("m_SnapDistance").floatValue = 0.22f;
                so.FindProperty("m_ZoneIndicator").objectReferenceValue = zone;
                so.FindProperty("m_Audio").objectReferenceValue = sAudio;
            });

            // ---- Breaker lever on the same wall, north of the panels.
            var leverRoot = Node("AuxBreakerLever", g, new Vector3(6.32f, 1.35f, 16.45f), Quaternion.Euler(0f, 90f, 0f));
            Box("BackPlate", leverRoot, new Vector3(0f, 0f, 0.02f), new Vector3(0.22f, 0.62f, 0.04f), s_Metal);
            Box("Stripe", leverRoot, new Vector3(0f, -0.24f, 0.045f), new Vector3(0.2f, 0.06f, 0.01f), s_Hazard);
            var pivot = LocalNode("Pivot", leverRoot, new Vector3(0f, 0.05f, 0.1f));
            Cyl("Hub", pivot, Vector3.zero, new Vector3(0.07f, 0.05f, 0.07f), s_MetalLight, new Vector3(0f, 0f, 90f));
            Box("Arm", pivot, new Vector3(0f, 0.17f, 0f), new Vector3(0.035f, 0.34f, 0.035f), s_MetalLight);
            Cyl("Grip", pivot, new Vector3(0f, 0.36f, 0f), new Vector3(0.05f, 0.08f, 0.05f), s_Hazard, new Vector3(0f, 0f, 90f));
            GrabCollider(pivot, new Vector3(0f, 0.33f, 0f), new Vector3(0.2f, 0.16f, 0.12f));
            var leverLamp = Lamp("StatusLamp", leverRoot, new Vector3(0f, 0.38f, 0.05f), 0.06f, s_Red);
            Label(leverRoot, "PULL", new Vector3(0f, -0.38f, 0.045f), Vector3.zero, 0.06f, new Color(1f, 0.8f, 0.3f));
            var lAudio = Audio(leverRoot.gameObject);
            var si = leverRoot.gameObject.AddComponent<XRSimpleInteractable>();
            si.interactionLayers = 1;
            var lever = leverRoot.gameObject.AddComponent<PullLever>();
            Set(lever, so =>
            {
                so.FindProperty("m_Pivot").objectReferenceValue = pivot;
                so.FindProperty("m_UpAngle").floatValue = 0f;
                so.FindProperty("m_DownAngle").floatValue = 120f;
                so.FindProperty("m_Powered").boolValue = false;
                Arr(so, "m_Lamps", leverLamp.GetComponent<Renderer>());
                so.FindProperty("m_NoPowerMaterial").objectReferenceValue = s_Red;
                so.FindProperty("m_ReadyMaterial").objectReferenceValue = s_LampAmber;
                so.FindProperty("m_DoneMaterial").objectReferenceValue = s_Green;
                so.FindProperty("m_NoPowerTitle").stringValue = "NO CONTROL POWER";
                so.FindProperty("m_NoPowerBody").stringValue = "Fuse F-2 is missing. Spare fuses are kept in Equipment Storage.";
                so.FindProperty("m_Audio").objectReferenceValue = lAudio;
            });
            P2.WallSign(g, new Vector3(6.34f, 2.6f, 14.4f), 90f, "AUX BREAKER F-2", "1  Insert fuse      2  Pull lever", new Color(1f, 0.7f, 0.25f));

            var hum = new GameObject("BreakerHum");
            hum.transform.SetParent(g, false); hum.transform.position = new Vector3(6.6f, 1.2f, 14.4f);
            var ha = Audio(hum, 10f); hum.AddComponent<LoopingSfx>(); hum.SetActive(false);

            // ---- Consequences.
            var fuseOut = Outcome(g, "Outcome_FuseSeated", "FUSE F-2 SEATED", "Breaker armed. Pull the lever beside the panels to restore auxiliary power.");
            Set(fuseOut, so =>
            {
                Arr(so, "m_PowerLevers", lever);
                Arr(so, "m_Lamps", fuseLamp.GetComponent<Renderer>());
                so.FindProperty("m_LampMaterial").objectReferenceValue = s_Green;
                so.FindProperty("m_PowerUpSound").boolValue = false;
            });
            Wire(item.onInserted, fuseOut.Trigger);

            var aux = Outcome(g, "Outcome_AuxPower", "AUXILIARY POWER RESTORED", "Electrical room isolated. Pipe gallery pressure stabilised.");
            var hazards = new List<Object> { electrical };
            hazards.AddRange(steam);
            Set(aux, so =>
            {
                Arr(so, "m_NeutralizeHazards", hazards.ToArray());
                Arr(so, "m_Enable", hum);
            });
            OutcomeLights(aux, (work, true, new Color(1f, 0.92f, 0.78f), 1.2f), (la, true, la.color, 1.1f), (lb, true, lb.color, 1.1f), (lc, true, lc.color, 1.1f));
            Wire(lever.onPulled, aux.Trigger);

            Hint(g, "Hint_AuxPower", new Vector3(8.4f, 0.2f, 14.4f), new Vector3(2.0f, 1.6f, 3.2f), "AUXILIARY POWER OFFLINE",
                "Breaker F-2 needs a fuse. Spare fuses are kept in Equipment Storage (south door).", fuseOut);
            log.Add("P1 aux power: fuse at storage crate " + fuseSpot.ToString("F2") + ", fuse box (6.3,1.4,12.35), lever (6.3,1.35,16.45)");
        }

        // ================================================================ P2 armory override
        static void BuildArmoryOverride()
        {
            var g = Group(s_Root, "P2_ARMORY_OVERRIDE_SecurityOffice");
            bool[] solution = { true, false, true };

            // ---- Override panel on a pedestal beside the monitoring consoles, facing the chairs (south).
            var ped = Node("OverridePedestal", g, new Vector3(34.75f, 0.2f, 54.72f), Quaternion.Euler(0f, 180f, 0f)); // local +Z faces south
            Box("Stand", ped, new Vector3(0f, 0.45f, 0f), new Vector3(0.62f, 0.9f, 0.38f), s_Metal);
            var col = ped.gameObject.AddComponent<BoxCollider>(); col.center = new Vector3(0f, 0.45f, 0f); col.size = new Vector3(0.62f, 0.9f, 0.38f);
            var panel = LocalNode("Panel", ped, new Vector3(0f, 1.05f, 0.06f), new Vector3(-35f, 0f, 0f));
            Box("Face", panel, Vector3.zero, new Vector3(0.66f, 0.34f, 0.05f), s_MetalLight);
            Label(panel, "ARMORY LOCKDOWN OVERRIDE", new Vector3(0f, 0.135f, 0.028f), Vector3.zero, 0.04f, new Color(0.6f, 0.8f, 1f), 40, 900f);
            Label(panel, "match the key at the armory door", new Vector3(0f, -0.145f, 0.028f), Vector3.zero, 0.03f, new Color(0.85f, 0.88f, 0.9f), 40, 1100f);
            var status = Lamp("StatusLamp", panel, new Vector3(0.29f, 0.135f, 0.03f), 0.045f, s_Red);
            var switches = new ToggleSwitch[3];
            for (var i = 0; i < 3; i++)
            {
                var x = (1 - i) * 0.18f; // switch 1 on the viewer's left
                var t = LocalNode("Toggle_" + (i + 1), panel, new Vector3(x, -0.02f, 0.03f));
                Box("Base", t, Vector3.zero, new Vector3(0.07f, 0.11f, 0.02f), s_Metal);
                var handle = LocalNode("Handle", t, new Vector3(0f, 0f, 0.01f));
                Cyl("Stick", handle, new Vector3(0f, 0f, 0.045f), new Vector3(0.022f, 0.045f, 0.022f), s_MetalLight, new Vector3(90f, 0f, 0f));
                P2.Prim(PrimitiveType.Sphere, "Tip", handle, new Vector3(0f, 0f, 0.09f), Vector3.zero, Vector3.one * 0.032f, s_Hazard, 0);
                var lamp = Lamp("Lamp", t, new Vector3(0f, 0.085f, 0.005f), 0.035f, s_LampOff);
                Label(t, (i + 1).ToString(), new Vector3(0f, -0.075f, 0.012f), Vector3.zero, 0.035f, Color.white);
                GrabCollider(t, new Vector3(0f, 0f, 0.05f), new Vector3(0.12f, 0.14f, 0.12f));
                var tsi = t.gameObject.AddComponent<XRSimpleInteractable>(); tsi.interactionLayers = 1;
                var ta = Audio(t.gameObject, 8f);
                var ts = t.gameObject.AddComponent<ToggleSwitch>();
                var startUp = i == 1; // start as the exact opposite of the key: all three must be flipped
                Set(ts, so =>
                {
                    so.FindProperty("m_Handle").objectReferenceValue = handle;
                    so.FindProperty("m_StartUp").boolValue = startUp;
                    so.FindProperty("m_Lamp").objectReferenceValue = lamp.GetComponent<Renderer>();
                    so.FindProperty("m_UpMaterial").objectReferenceValue = s_LampAmber;
                    so.FindProperty("m_DownMaterial").objectReferenceValue = s_LampOff;
                    so.FindProperty("m_Audio").objectReferenceValue = ta;
                });
                handle.localRotation = Quaternion.Euler(startUp ? -35f : 35f, 0f, 0f);
                lamp.GetComponent<Renderer>().sharedMaterial = startUp ? s_LampAmber : s_LampOff;
                switches[i] = ts;
            }
            var puzzle = ped.gameObject.AddComponent<SwitchPanelPuzzle>();
            var pa = Audio(ped.gameObject);
            Set(puzzle, so =>
            {
                Arr(so, "m_Switches", switches);
                var sp = so.FindProperty("m_Solution"); sp.arraySize = 3;
                for (var i = 0; i < 3; i++) sp.GetArrayElementAtIndex(i).boolValue = solution[i];
                Arr(so, "m_StatusLamps", status.GetComponent<Renderer>());
                so.FindProperty("m_SolvedMaterial").objectReferenceValue = s_Green;
                so.FindProperty("m_Audio").objectReferenceValue = pa;
            });

            // ---- The key: three lamps beside the armory door (office side, north of the frame).
            // Mounted flush on the office's east wall (found by raycast, so it is never sunk into it).
            var keyX = 41.8f;
            if (Physics.Raycast(new Vector3(40.6f, 1.65f, 54.85f), Vector3.right, out var wallHit, 2.5f, ~((1 << 2) | (1 << 5) | (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11)), QueryTriggerInteraction.Ignore))
                keyX = wallHit.point.x - 0.045f;
            var key = Node("OverrideKey_ArmoryDoor", g, new Vector3(keyX, 1.65f, 54.85f), Quaternion.Euler(0f, 270f, 0f)); // faces into the office (-x)
            Box("Plate", key, new Vector3(0f, 0f, -0.02f), new Vector3(0.62f, 0.34f, 0.04f), s_Metal);
            Label(key, "OVERRIDE KEY", new Vector3(0f, 0.12f, 0.002f), Vector3.zero, 0.05f, new Color(0.6f, 0.8f, 1f), 40, 600f);
            for (var i = 0; i < 3; i++)
            {
                var x = (1 - i) * 0.18f; // switch 1 on the viewer's left
                Lamp("KeyLamp_" + (i + 1), key, new Vector3(x, -0.01f, 0.01f), 0.06f, solution[i] ? s_LampAmber : s_LampOff);
                Label(key, (i + 1).ToString(), new Vector3(x, -0.11f, 0.002f), Vector3.zero, 0.045f, Color.white);
            }
            var keyLight = PointLight("KeyLight", g, new Vector3(41.2f, 2.3f, 54.85f), new Color(0.75f, 0.85f, 1f), 0.6f, 2.5f);

            // A lockdown notice on the office screen reinforces where the override is.
            P2.WallSign(g, new Vector3(30.52f, 2.25f, 48f), 90f, "FACILITY LOCKDOWN", "Armory sealed · override at monitoring desk", new Color(1f, 0.35f, 0.3f));

            var o = Outcome(g, "Outcome_ArmoryOverride", "ARMORY UNLOCKED", "Lockdown override accepted. The response weapons locker is open.");
            var door = P2.FindScene("ArmoryDoor (locked: future keycard)");
            Set(o, so => Arr(so, "m_UnlockDoors", door != null ? door.GetComponent<MissionDoor>() : null));
            OutcomeLights(o, (FindLight("ArmoryLight"), true, new Color(1f, 0.93f, 0.82f), 1.1f), (FindLight("OfficeAlarm"), true, new Color(0.8f, 0.88f, 1f), 0.7f));
            Wire(puzzle.onSolved, o.Trigger);
            Hint(g, "Hint_ArmoryOverride", new Vector3(34.4f, 0.2f, 52.6f), new Vector3(2.6f, 1.6f, 2.2f), "ARMORY LOCKDOWN",
                "Set the override switches so their lamps match the key beside the armory door.", o);
            log.Add("P2 armory override: panel (34.75, 54.72), key (41.8, 54.85), solution UP-DOWN-UP, starts DOWN-UP-DOWN");
        }

        // ================================================================ P3 ventilation / H3 contamination
        static void BuildVentilation()
        {
            var g = Group(s_Root, "P3_VENTILATION_ResearchLab");
            var zoneT = Node("HazardZone_ToxicGas", g, new Vector3(-20f, 0.2f, 32f), Quaternion.identity);
            var hz = zoneT.gameObject.AddComponent<HazardZone>();
            var gasLight = PointLight("GasGlow", g, new Vector3(-20f, 2.6f, 32f), new Color(0.5f, 1f, 0.3f), 0.9f, 10f);
            var haze = Particles("ToxicHaze", g, new Vector3(-20f, 1.0f, 32f), Quaternion.Euler(-90f, 0f, 0f), s_Gas, (ps, r) =>
            {
                var main = ps.main; main.loop = true; main.prewarm = true; main.duration = 8f;
                main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 9f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.15f);
                main.startSize = new ParticleSystem.MinMaxCurve(2f, 3.2f);
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                main.startColor = new Color(0.5f, 0.9f, 0.25f, 0.16f);
                main.maxParticles = 30;
                var em = ps.emission; em.rateOverTime = 3.5f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(10f, 10f, 1.2f);
            });
            Fade(haze, 0f, 1f, 0f);
            var leakPos = new Vector3(-24.4f, 0.55f, 36.4f);
            Cyl("CrackedCanister", g, Vector3.zero, new Vector3(0.35f, 0.4f, 0.35f), s_MetalLight).transform.position = leakPos;
            var jet = Particles("LeakJet", g, leakPos + Vector3.up * 0.4f, Quaternion.LookRotation(Vector3.up), s_Gas, (ps, r) =>
            {
                var main = ps.main; main.loop = true; main.prewarm = true;
                main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.2f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
                main.startColor = new Color(0.55f, 1f, 0.3f, 0.3f);
                main.maxParticles = 36;
                var em = ps.emission; em.rateOverTime = 16f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12f; sh.radius = 0.06f;
            });
            Fade(jet, 0f, 1f, 0f);
            Grow(jet, 0.6f, 2.2f);
            var gasAudio = Audio(jet.gameObject, 14f);

            Set(hz, so =>
            {
                so.FindProperty("m_Mode").enumValueIndex = (int)HazardZone.Mode.Constant;
                so.FindProperty("m_Kind").enumValueIndex = (int)HazardZone.Kind.Contamination;
                so.FindProperty("m_ZoneHalfExtents").vector3Value = new Vector3(5.6f, 1.6f, 5.7f);
                so.FindProperty("m_Damage").floatValue = 4f;
                so.FindProperty("m_DamageInterval").floatValue = 1f;
                Arr(so, "m_ActiveParticles", haze, jet);
                so.FindProperty("m_Light").objectReferenceValue = gasLight;
                so.FindProperty("m_Audio").objectReferenceValue = gasAudio;
                so.FindProperty("m_FadeSeconds").floatValue = 4f;
                so.FindProperty("m_WarnMargin").floatValue = 1.8f;
                so.FindProperty("m_HintTitle").stringValue = "TOXIC LEAK";
                so.FindProperty("m_HintBody").stringValue = "The research lab air is contaminated (slow damage). Turn the vent valve on the west wall to purge it.";
            });

            // ---- Valve wheel on the west wall (x -25.7), facing into the lab.
            var root = Node("VentValve", g, new Vector3(-25.62f, 1.3f, 32.6f), Quaternion.Euler(0f, 90f, 0f));
            Box("WallPlate", root, new Vector3(0f, 0.12f, 0.02f), new Vector3(0.62f, 0.86f, 0.04f), s_Metal);
            Cyl("Stem", root, new Vector3(0f, 0f, 0.07f), new Vector3(0.06f, 0.05f, 0.06f), s_MetalLight, new Vector3(90f, 0f, 0f));
            var wheel = LocalNode("Wheel", root, new Vector3(0f, 0f, 0.13f));
            Cyl("Hub", wheel, Vector3.zero, new Vector3(0.07f, 0.02f, 0.07f), s_Hazard, new Vector3(90f, 0f, 0f));
            const int seg = 10; const float radius = 0.17f;
            for (var i = 0; i < seg; i++)
            {
                var a = i * Mathf.PI * 2f / seg;
                var p = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radius;
                Cyl("Rim_" + i, wheel, p, new Vector3(0.028f, radius * Mathf.PI / seg * 1.05f, 0.028f), s_Hazard, new Vector3(0f, 0f, a * Mathf.Rad2Deg));
                if (i % (seg / 4) == 0 && i < seg) // 4 spokes (i = 0, 2, 5, 7 approximately)
                    Cyl("Spoke_" + i, wheel, p * 0.5f, new Vector3(0.018f, radius * 0.5f, 0.018f), s_MetalLight, new Vector3(0f, 0f, a * Mathf.Rad2Deg + 90f));
            }
            GrabCollider(root, new Vector3(0f, 0f, 0.13f), new Vector3(0.46f, 0.46f, 0.14f));
            var lamps = new Renderer[4];
            for (var i = 0; i < 4; i++)
                lamps[i] = Lamp("Progress_" + (i + 1), root, new Vector3((i - 1.5f) * 0.11f, 0.42f, 0.045f), 0.05f, s_LampOff).GetComponent<Renderer>();
            Label(root, "VENT PURGE", new Vector3(0f, 0.3f, 0.042f), Vector3.zero, 0.06f, new Color(0.6f, 1f, 0.5f));
            var va = Audio(root.gameObject);
            var vsi = root.gameObject.AddComponent<XRSimpleInteractable>(); vsi.interactionLayers = 1;
            var valve = root.gameObject.AddComponent<ValveWheel>();
            Set(valve, so =>
            {
                so.FindProperty("m_Wheel").objectReferenceValue = wheel;
                so.FindProperty("m_RequiredDegrees").floatValue = 300f;
                Arr(so, "m_ProgressLamps", lamps);
                so.FindProperty("m_LampOff").objectReferenceValue = s_LampOff;
                so.FindProperty("m_LampOn").objectReferenceValue = s_Green;
                so.FindProperty("m_Audio").objectReferenceValue = va;
            });
            P2.WallSign(g, new Vector3(-25.62f, 2.55f, 32.6f), 90f, "VENT CONTROL", "Turn the wheel to start the extract fans", new Color(0.55f, 1f, 0.45f));

            // ---- Two extract fans high on the walls (start spinning on purge).
            var spinners = new List<Spinner>();
            var fanAudio = new List<Object>();
            foreach (var (pos, yaw) in new[] { (new Vector3(-25.6f, 3.0f, 29.6f), 90f), (new Vector3(-14.42f, 3.0f, 35.4f), 270f) })
            {
                var fan = Node("ExtractFan", g, pos, Quaternion.Euler(0f, yaw, 0f));
                Cyl("Housing", fan, new Vector3(0f, 0f, 0.05f), new Vector3(0.95f, 0.05f, 0.95f), s_Metal, new Vector3(90f, 0f, 0f));
                var blades = LocalNode("Blades", fan, new Vector3(0f, 0f, 0.1f));
                for (var b = 0; b < 4; b++)
                    Box("Blade_" + b, blades, Quaternion.Euler(0f, 0f, b * 90f) * new Vector3(0f, 0.2f, 0f), new Vector3(0.13f, 0.36f, 0.015f), s_MetalLight, new Vector3(18f, 0f, b * 90f));
                var sp = blades.gameObject.AddComponent<Spinner>();
                Set(sp, so => { so.FindProperty("m_Axis").vector3Value = Vector3.forward; so.FindProperty("m_DegreesPerSecond").floatValue = 600f; });
                spinners.Add(sp);
                var fa = new GameObject("FanAudio"); fa.transform.SetParent(fan, false);
                Audio(fa, 12f); var ls = fa.AddComponent<LoopingSfx>();
                Set(ls, so => { so.FindProperty("m_Sound").enumValueIndex = (int)LoopingSfx.Sound.FanLoop; so.FindProperty("m_Volume").floatValue = 0.45f; });
                fa.SetActive(false);
                fanAudio.Add(fa);
            }

            var o = Outcome(g, "Outcome_VentPurge", "VENTILATION RESTORED", "Extract fans running. The research lab air is clearing.");
            Set(o, so =>
            {
                Arr(so, "m_NeutralizeHazards", hz);
                Arr(so, "m_StartSpinners", spinners.ToArray());
                Arr(so, "m_Enable", fanAudio.ToArray());
            });
            Wire(valve.onCompleted, o.Trigger);
            P2.WallSign(g, new Vector3(-20.0f, 2.5f, 25.75f), 180f, "QUARANTINE  TOXIC LEAK", "Vent control inside, west wall", new Color(0.55f, 1f, 0.45f));
            P2.WallSign(g, new Vector3(-21.8f, 2.5f, 38.25f), 0f, "QUARANTINE  TOXIC LEAK", "Vent control inside, west wall", new Color(0.55f, 1f, 0.45f));
            log.Add("P3/H3 research lab: gas zone x -25.6..-14.4 z 26.3..37.7 (4 dmg/s), valve (-25.6,1.3,32.6) 300 deg, 2 fans");
        }

        // ================================================================ P4 crew quarters generator
        static void BuildCrewGenerator()
        {
            var g = Group(s_Root, "P4_CREW_GENERATOR_CrewQuarters");
            var ls = FindLight("QuartersLight_S");
            var ln = FindLight("QuartersLight_N");
            if (ls != null) ls.enabled = false;
            if (ln != null) ln.enabled = false;
            var emergency = PointLight("CrewEmergencyLight", g, new Vector3(-20f, 3.2f, 54f), new Color(1f, 0.16f, 0.1f), 0.55f, 11f);
            var pulse = emergency.gameObject.AddComponent<FlickerLight>();
            Set(pulse, so => { so.FindProperty("m_Pattern").enumValueIndex = (int)FlickerLight.Pattern.Pulse; so.FindProperty("m_MinFactor").floatValue = 0.35f; so.FindProperty("m_PulseSpeed").floatValue = 0.5f; });

            // ---- Backup generator against the east wall, starter cord on its room side.
            var genPos = new Vector3(-15.05f, 0.2f, 52.55f);
            var gen = Node("BackupGenerator", g, genPos, Quaternion.identity);
            Box("Frame", gen, new Vector3(0f, 0.36f, 0f), new Vector3(0.8f, 0.72f, 1.15f), s_Metal);
            Cyl("Engine", gen, new Vector3(-0.05f, 0.4f, -0.15f), new Vector3(0.42f, 0.3f, 0.42f), s_MetalLight, new Vector3(0f, 0f, 90f));
            Box("FuelTank", gen, new Vector3(0f, 0.8f, 0.2f), new Vector3(0.6f, 0.16f, 0.5f), s_Hazard);
            Cyl("Exhaust", gen, new Vector3(0.25f, 0.95f, -0.4f), new Vector3(0.06f, 0.25f, 0.06f), s_MetalLight);
            var gc = gen.gameObject.AddComponent<BoxCollider>(); gc.center = new Vector3(0f, 0.45f, 0f); gc.size = new Vector3(0.8f, 0.9f, 1.15f);
            var genLamp = Lamp("RunLamp", gen, new Vector3(-0.41f, 0.62f, 0.35f), 0.05f, s_Red);
            Label(gen, "BACKUP GENERATOR", new Vector3(-0.405f, 0.55f, 0f), new Vector3(0f, -90f, 0f), 0.06f, new Color(1f, 0.75f, 0.3f), 40, 700f);
            Label(gen, "pull the starter cord", new Vector3(-0.405f, 0.47f, 0f), new Vector3(0f, -90f, 0f), 0.045f, Color.white, 40, 800f);

            var cordRoot = LocalNode("StarterCord", gen, new Vector3(-0.42f, 0.78f, -0.15f));
            var anchor = LocalNode("CordAnchor", cordRoot, Vector3.zero);
            Cyl("Grommet", cordRoot, Vector3.zero, new Vector3(0.05f, 0.015f, 0.05f), s_MetalLight, new Vector3(0f, 0f, 90f));
            var handle = LocalNode("Handle", cordRoot, new Vector3(-0.05f, 0f, 0f));
            Cyl("TGrip", handle, Vector3.zero, new Vector3(0.035f, 0.065f, 0.035f), s_Hazard, new Vector3(90f, 0f, 0f));
            GrabCollider(handle, Vector3.zero, new Vector3(0.12f, 0.1f, 0.18f));
            var cordGo = new GameObject("Cord"); cordGo.transform.SetParent(cordRoot, false);
            var lr = cordGo.AddComponent<LineRenderer>();
            lr.positionCount = 2; lr.widthMultiplier = 0.008f; lr.sharedMaterial = s_Cable; lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var csi = cordRoot.gameObject.AddComponent<XRSimpleInteractable>(); csi.interactionLayers = 1;
            var ca = Audio(cordRoot.gameObject);
            var cord = cordRoot.gameObject.AddComponent<PullCord>();
            Set(cord, so =>
            {
                so.FindProperty("m_Handle").objectReferenceValue = handle;
                so.FindProperty("m_CordAnchor").objectReferenceValue = anchor;
                so.FindProperty("m_Cord").objectReferenceValue = lr;
                so.FindProperty("m_PullDirection").vector3Value = new Vector3(-0.85f, 0.45f, 0f);
                so.FindProperty("m_MaxPull").floatValue = 0.6f;
                so.FindProperty("m_CountAt").floatValue = 0.32f;
                so.FindProperty("m_PullsRequired").intValue = 2;
                Arr(so, "m_Lamps", genLamp.GetComponent<Renderer>());
                so.FindProperty("m_LampOff").objectReferenceValue = s_Red;
                so.FindProperty("m_LampOn").objectReferenceValue = s_Green;
                so.FindProperty("m_Audio").objectReferenceValue = ca;
            });
            var hum = new GameObject("GeneratorHum"); hum.transform.SetParent(gen, false); hum.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            Audio(hum, 12f); hum.AddComponent<LoopingSfx>(); hum.SetActive(false);

            // ---- Crew supply locker on the south wall, opens on generator power.
            var lockerPos = new Vector3(-16.1f, 0.2f, 46.42f);
            var locker = Node("CrewSupplyLocker", g, lockerPos, Quaternion.identity); // opening faces +z (into the room)
            Box("Back", locker, new Vector3(0f, 1.0f, -0.24f), new Vector3(1.0f, 2.0f, 0.03f), s_Metal);
            Box("Side_L", locker, new Vector3(-0.49f, 1.0f, 0f), new Vector3(0.03f, 2.0f, 0.5f), s_Metal);
            Box("Side_R", locker, new Vector3(0.49f, 1.0f, 0f), new Vector3(0.03f, 2.0f, 0.5f), s_Metal);
            Box("Top", locker, new Vector3(0f, 1.99f, 0f), new Vector3(1.0f, 0.03f, 0.5f), s_Metal);
            Box("Shelf_Low", locker, new Vector3(0f, 0.72f, 0f), new Vector3(0.95f, 0.025f, 0.46f), s_MetalLight);
            Box("Shelf_High", locker, new Vector3(0f, 1.28f, 0f), new Vector3(0.95f, 0.025f, 0.46f), s_MetalLight);
            foreach (var (n, c, s) in new[] { ("Col_Back", new Vector3(0f, 1f, -0.24f), new Vector3(1f, 2f, 0.03f)), ("Col_L", new Vector3(-0.49f, 1f, 0f), new Vector3(0.03f, 2f, 0.5f)),
                ("Col_R", new Vector3(0.49f, 1f, 0f), new Vector3(0.03f, 2f, 0.5f)), ("Col_ShelfLow", new Vector3(0f, 0.72f, 0f), new Vector3(0.95f, 0.025f, 0.46f)), ("Col_ShelfHigh", new Vector3(0f, 1.28f, 0f), new Vector3(0.95f, 0.025f, 0.46f)) })
            {
                var cg = new GameObject(n); cg.transform.SetParent(locker, false); cg.transform.localPosition = c;
                cg.AddComponent<BoxCollider>().size = s;
            }
            var hinge = LocalNode("DoorHinge", locker, new Vector3(0.5f, 1.0f, 0.26f));
            Box("DoorPanel", hinge, new Vector3(-0.5f, 0f, 0f), new Vector3(0.98f, 1.96f, 0.025f), s_MetalLight);
            var dcol = new GameObject("DoorCollider"); dcol.transform.SetParent(hinge, false); dcol.transform.localPosition = new Vector3(-0.5f, 0f, 0f);
            dcol.AddComponent<BoxCollider>().size = new Vector3(0.98f, 1.96f, 0.025f);
            var lockLamp = Lamp("LockLamp", hinge, new Vector3(-0.85f, 0.25f, 0.02f), 0.045f, s_Red);
            Label(hinge, "CREW SUPPLIES", new Vector3(-0.5f, 0.55f, 0.015f), Vector3.zero, 0.07f, new Color(1f, 0.75f, 0.3f), 40, 600f);
            Label(hinge, "locked: no power", new Vector3(-0.5f, 0.42f, 0.015f), Vector3.zero, 0.045f, Color.white, 40, 600f);
            var swing = hinge.gameObject.AddComponent<SwingDoor>();

            // Supplies inside, hidden until the door opens (hands can't reach through the closed door).
            var supplies = Group(locker, "Supplies");
            supplies.position = lockerPos;
            var w = lockerPos;
            PickupAt(supplies, AmmoPickup.Kind.RifleMagazines, 1, new Vector3(w.x - 0.24f, w.y + 0.735f, w.z + 0.02f));
            PickupAt(supplies, AmmoPickup.Kind.ShotgunShells, 6, new Vector3(w.x + 0.24f, w.y + 0.735f, w.z + 0.02f));
            PickupAt(supplies, AmmoPickup.Kind.Health, 40, new Vector3(w.x, w.y + 1.295f, w.z + 0.02f));
            supplies.gameObject.SetActive(false);

            // ---- A Crawler sleeping in the dark wakes when the lights come on.
            var crawler = P2.Enemy(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BREACH/Prefabs/Enemies/BREACH_Crawler.prefab"), g, "Quarters_Crawler", -24.2f, 61.0f, 160f, false);
            var actGo = new GameObject("Trigger_GeneratorLights"); actGo.transform.SetParent(g, false); actGo.transform.position = new Vector3(-24.2f, 0.2f, 61f);
            var act = actGo.AddComponent<EncounterActivator>();
            Set(act, so =>
            {
                so.FindProperty("m_Trigger").enumValueIndex = (int)EncounterActivator.Trigger.PlayerZone;
                so.FindProperty("m_ZoneHalfExtents").vector3Value = Vector3.zero; // only woken by the generator
                Arr(so, "m_Activate", crawler);
                so.FindProperty("m_AlertImmediately").boolValue = true;
                so.FindProperty("m_AlertHold").floatValue = 0.9f;
                so.FindProperty("m_PlaySting").boolValue = true;
                Arr(so, "m_LightsOff"); Arr(so, "m_EnableObjects");
            });

            var o = Outcome(g, "Outcome_CrewGenerator", "BACKUP POWER ONLINE", "Crew quarters lights restored. The supply locker by the south door is open.");
            Set(o, so =>
            {
                Arr(so, "m_Disable", emergency.gameObject);
                Arr(so, "m_Enable", hum, supplies.gameObject);
                Arr(so, "m_Lamps", lockLamp.GetComponent<Renderer>(), genLamp.GetComponent<Renderer>());
                so.FindProperty("m_LampMaterial").objectReferenceValue = s_Green;
                Arr(so, "m_Encounters", act);
                so.FindProperty("m_EncounterDelay").floatValue = 2.0f;
            });
            OutcomeLights(o, (ls, true, new Color(1f, 0.8f, 0.6f), 0.7f), (ln, true, new Color(1f, 0.8f, 0.6f), 0.6f));
            Wire(cord.onCompleted, o.Trigger);
            Wire(o.onTriggered, swing.Open);
            Hint(g, "Hint_CrewGenerator", new Vector3(-20f, 0.2f, 48.2f), new Vector3(2.8f, 1.6f, 1.8f), "POWER FAILURE",
                "Crew quarters are dark. The backup generator is by the east wall: pull its starter cord.", o);

            // Clearance check (logged): generator and locker must not overlap existing props.
            foreach (var (n, c, h) in new[] { ("generator", genPos + new Vector3(0f, 0.6f, 0f), new Vector3(0.42f, 0.4f, 0.6f)), ("locker", lockerPos + new Vector3(0f, 1f, 0f), new Vector3(0.5f, 0.9f, 0.25f)) })
            {
                var hits = Physics.OverlapBox(c, h, Quaternion.identity, ~((1 << 8) | (1 << 2)), QueryTriggerInteraction.Ignore);
                var names = new List<string>();
                foreach (var hit in hits) if (!hit.transform.IsChildOf(s_Root)) names.Add(hit.name);
                log.Add("P4 " + n + " overlaps: " + (names.Count == 0 ? "none" : string.Join(", ", names)));
            }
            log.Add("P4 crew generator (-15.05, 52.55), locker (-16.1, 46.42), crawler wakes 2 s after power");
        }

        // ================================================================ rewards
        static void BuildRewards()
        {
            var g = Group(s_Root, "REWARDS");
            // Armory (P2 reward): a table with two magazines, a shell box on the crate, shells + med kit by the shelves.
            var table = Prop(Kit + "Decorative elements/Tables/decorative_table_small_no_glass.prefab", g, new Vector3(43.4f, 0.2f, 52.1f), Vector3.zero);
            table.isStatic = false;
            Physics.SyncTransforms();
            var top = P2.SurfaceY(43.4f, 52.1f);
            PickupAt(g, AmmoPickup.Kind.RifleMagazines, 1, new Vector3(43.15f, top, 52.1f));
            PickupAt(g, AmmoPickup.Kind.RifleMagazines, 1, new Vector3(43.65f, top, 52.1f));
            P2.Pickup(g, AmmoPickup.Kind.ShotgunShells, 6, 43.5f, 49.6f);
            P2.Pickup(g, AmmoPickup.Kind.ShotgunShells, 6, 44.6f, 47.7f);
            P2.Pickup(g, AmmoPickup.Kind.Health, 40, 44.6f, 50.3f);
            // Electrical room (behind the live current until aux power): shells by the terminal.
            P2.Pickup(g, AmmoPickup.Kind.ShotgunShells, 6, 26.6f, 13.2f); // on the live floor: needs the breaker
            // Pipe gallery: magazine in the safe gap between vents 1 and 2.
            P2.Pickup(g, AmmoPickup.Kind.RifleMagazines, 1, 31.0f, 27.4f);
            // Research lab (P3): med kit in the corner past the leak.
            P2.Pickup(g, AmmoPickup.Kind.Health, 40, -15.4f, 28.0f);
            log.Add("rewards: armory 2 mag + 2 shells + 1 med; electrical shells; gallery mag; research med (+ crew locker 1/1/1)");
        }

        // ================================================================ storytelling
        static void BuildStory()
        {
            var g = Group(s_Root, "STORY");
            var crate = LP + "crate.fbx";
            var crateSmall = LP + "crate_small.fbx";
            var chair = LP + "console_chair.fbx";

            // Security checkpoint: guards barricaded the south door, then fell back.
            var bar = Group(g, "Checkpoint_Barricade");
            Prop(crate, bar, new Vector3(30.95f, 0.2f, 39.0f), new Vector3(0f, 12f, 0f));
            Prop(crate, bar, new Vector3(30.95f, 1.2f, 39.05f), new Vector3(0f, -8f, 0f));
            Prop(crateSmall, bar, new Vector3(31.0f, 0.2f, 40.05f), new Vector3(0f, 35f, 0f));
            Prop(chair, bar, new Vector3(33.9f, 0.45f, 39.6f), new Vector3(85f, 40f, 0f));
            Blood(bar, "BloodPool", 31.9f, 40.6f, 0.9f, 0.6f, 20f);
            Smear(bar, new Vector3(32.1f, 0f, 40.8f), new Vector3(33.2f, 0f, 43.0f), 0.28f);

            // Evac corridor: the evacuation was called off mid-way.
            var evac = Group(g, "Evac_FailedEvacuation");
            Prop(crate, evac, new Vector3(35.0f, 0.2f, 60.6f), new Vector3(0f, 25f, 0f));
            Prop(crateSmall, evac, new Vector3(37.3f, 0.2f, 60.2f), new Vector3(0f, 70f, 0f));
            Prop(chair, evac, new Vector3(37.4f, 0.45f, 66.6f), new Vector3(0f, 0f, 88f));
            Smear(evac, new Vector3(35.6f, 0f, 61.8f), new Vector3(34.7f, 0f, 66.9f), 0.3f);
            Blood(evac, "BloodPool", 35.6f, 61.6f, 0.8f, 0.7f, 0f);
            P2.WallSign(evac, new Vector3(37.72f, 2.6f, 63.2f), 270f, "EVACUATION SUSPENDED", "Containment breach · shelter in place", new Color(1f, 0.35f, 0.3f));

            // Lab (main route): something was dragged towards the progression door.
            var lab = Group(g, "Lab_Traces");
            Blood(lab, "BloodPool", 18.7f, 45.2f, 0.7f, 0.55f, 35f);
            Smear(lab, new Vector3(18.8f, 0f, 45.4f), new Vector3(19.9f, 0f, 43.1f), 0.22f);

            // Infirmary: a patient never made it out.
            var inf = Group(g, "Infirmary_Traces");
            Blood(inf, "BloodPool", -19.1f, 17.9f, 0.85f, 0.7f, 10f);
            Smear(inf, new Vector3(-19.0f, 0f, 18.2f), new Vector3(-21.0f, 0f, 19.9f), 0.25f);

            // Research lab incident note.
            P2.WallSign(g, new Vector3(-19.2f, 2.5f, 26.35f), 0f, "INCIDENT 03:12", "Specimen breach · vent fans failed · lab sealed", new Color(1f, 0.35f, 0.3f));

            // Medical corridor event: a loose ceiling panel drops ahead of the player.
            var ev = Group(g, "MedCorridor_FallingPanel");
            var panel = Box("CeilingPanel", ev, Vector3.zero, new Vector3(1.1f, 0.05f, 1.1f), s_MetalLight);
            panel.transform.position = new Vector3(-6.6f, 3.72f, 20.1f);
            panel.AddComponent<BoxCollider>();
            var prb = panel.AddComponent<Rigidbody>(); prb.mass = 6f; prb.isKinematic = true;
            panel.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
            Box("CeilingHole", ev, Vector3.zero, new Vector3(1.1f, 0.01f, 1.1f), s_Cable).transform.position = new Vector3(-6.6f, 3.83f, 20.1f);
            var sp = Sparks("HoleSparks", ev, new Vector3(-6.6f, 3.75f, 20.1f), Vector3.down, 0.5f, false);
            var fp = ev.gameObject.AddComponent<FallingProp>();
            ev.position = Vector3.zero;
            Set(fp, so =>
            {
                so.FindProperty("m_ZoneCenter").vector3Value = new Vector3(-3.7f, 1.4f, 20f);
                so.FindProperty("m_ZoneHalfExtents").vector3Value = new Vector3(1.0f, 1.6f, 2.0f);
                so.FindProperty("m_Body").objectReferenceValue = prb;
                so.FindProperty("m_Sparks").objectReferenceValue = sp;
            });

            // Damaged lighting.
            foreach (var n in new[] { "GalleryLight_N", "CrewCorridorLight" })
            {
                var l = FindLight(n);
                if (l != null && l.GetComponent<FlickerLight>() == null) l.gameObject.AddComponent<FlickerLight>();
            }
            var evacAlarm = FindLight("EvacAlarm_S");
            if (evacAlarm != null && evacAlarm.GetComponent<FlickerLight>() == null)
            {
                var f = evacAlarm.gameObject.AddComponent<FlickerLight>();
                Set(f, so => { so.FindProperty("m_Pattern").enumValueIndex = (int)FlickerLight.Pattern.Pulse; so.FindProperty("m_MinFactor").floatValue = 0.2f; so.FindProperty("m_PulseSpeed").floatValue = 0.8f; });
            }
            log.Add("story: checkpoint barricade, failed evacuation, blood traces (lab, infirmary, checkpoint, evac), incident note, falling panel, 3 damaged lights");
        }
    }
}
#endif
