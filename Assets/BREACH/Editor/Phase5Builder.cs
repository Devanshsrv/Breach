#if UNITY_EDITOR
using System.Collections.Generic;
using Breach.Interaction;
using Breach.Mission;
using Breach.Player;
using Breach.Weapons;
using Breach.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using P2 = Breach.EditorTools.Phase2Builder;

namespace Breach.EditorTools
{
    /// <summary>
    /// Phase 5 (play-test fixes) builder, idempotent:
    ///   BuildHud()        → head-following room task panel (GAMEPLAY/UI/RoomTaskHud), drawn over geometry
    ///   BuildRooms()      → GAMEPLAY/ROOMS: named room volumes with per-room tasks tied to puzzle outcomes
    ///   ClearTunnelPipes()→ hides the two low gallery pipe sections lying across the electrical doorway
    ///   AddControls()     → GameControls on the XR Origin (X = infinite health, Y = restart)
    ///   ShotgunGuide()    → loading-port marker on BREACH_Shotgun.prefab
    ///   EndScreens()      → "Press Y to restart" on the death and mission-complete panels
    /// </summary>
    public static class Phase5Builder
    {
        public static List<string> log = new List<string>();

        public static string BuildAll()
        {
            log.Clear();
            BuildHud();
            BuildRooms();
            ClearTunnelPipes();
            AddControls();
            ShotgunGuide();
            EndScreens();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return string.Join("\n", log);
        }

        // ================================================================ HUD
        static Material OverlayUiMaterial()
        {
            const string path = "Assets/BREACH/Materials/M_P5_UiOverlay.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("UI/Default"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always); // never hidden by a nearby wall
            m.renderQueue = 4000;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void BuildHud()
        {
            var ui = GameObject.Find("GAMEPLAY/UI").transform;
            var old = ui.Find("RoomTaskHud");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var mat = OverlayUiMaterial();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var go = new GameObject("RoomTaskHud", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(ui, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 50;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(300f, 132f);
            go.transform.localScale = Vector3.one * 0.001f; // 30 cm wide at 80 cm: small, out of the way

            Image Img(string n, Vector2 a0, Vector2 a1, Vector2 o0, Vector2 o1, Color c)
            {
                var g = new GameObject(n, typeof(RectTransform), typeof(Image));
                var r = (RectTransform)g.transform; r.SetParent(go.transform, false);
                r.anchorMin = a0; r.anchorMax = a1; r.offsetMin = o0; r.offsetMax = o1;
                var im = g.GetComponent<Image>(); im.color = c; im.raycastTarget = false; im.material = mat;
                return im;
            }
            Text Txt(string n, Vector2 a0, Vector2 a1, Vector2 o0, Vector2 o1, int size, FontStyle st, Color c, TextAnchor align)
            {
                var g = new GameObject(n, typeof(RectTransform), typeof(Text));
                var r = (RectTransform)g.transform; r.SetParent(go.transform, false);
                r.anchorMin = a0; r.anchorMax = a1; r.offsetMin = o0; r.offsetMax = o1;
                var t = g.GetComponent<Text>(); t.font = font; t.fontSize = size; t.fontStyle = st; t.color = c; t.alignment = align;
                t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate; t.raycastTarget = false; t.material = mat;
                return t;
            }
            Img("Panel", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.04f, 0.78f));
            var accent = Img("Accent", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f), new Color(0.35f, 0.8f, 1f, 1f));
            var room = Txt("Room", new Vector2(0f, 0.76f), Vector2.one, new Vector2(12f, 0f), new Vector2(-8f, -4f), 19, FontStyle.Bold, new Color(0.55f, 0.85f, 1f), TextAnchor.MiddleLeft);
            var task = Txt("Task", new Vector2(0f, 0.17f), new Vector2(1f, 0.76f), new Vector2(12f, 0f), new Vector2(-8f, 0f), 14, FontStyle.Normal, new Color(0.92f, 0.94f, 0.96f), TextAnchor.UpperLeft);
            var footer = Txt("Footer", Vector2.zero, new Vector2(1f, 0.17f), new Vector2(12f, 2f), new Vector2(-8f, 0f), 11, FontStyle.Bold, new Color(1f, 0.75f, 0.3f), TextAnchor.MiddleLeft);
            room.text = "BREACH FACILITY"; task.text = "";

            var hud = go.AddComponent<RoomTaskHud>();
            var so = new SerializedObject(hud);
            so.FindProperty("m_Head").objectReferenceValue = Camera.main != null ? Camera.main.transform : null;
            so.FindProperty("m_Room").objectReferenceValue = room;
            so.FindProperty("m_Task").objectReferenceValue = task;
            so.FindProperty("m_Footer").objectReferenceValue = footer;
            so.FindProperty("m_Accent").objectReferenceValue = accent;
            so.ApplyModifiedPropertiesWithoutUndo();
            log.Add("room task HUD: top-left, 30 cm at 0.8 m, overlay material (never hidden by walls)");
        }

        // ================================================================ rooms
        static PuzzleOutcome Outcome(string name)
        {
            foreach (var o in Object.FindObjectsOfType<PuzzleOutcome>(true)) if (o.name == name) return o;
            log.Add("outcome not found: " + name);
            return null;
        }

        static void Room(Transform parent, string title, float cx, float cz, float sx, float sz, int priority, string task,
            (PuzzleOutcome after, string text)[] steps = null, MonoBehaviour source = null, float height = 4.6f)
        {
            var g = new GameObject("Room_" + title.Replace(" ", ""));
            g.transform.SetParent(parent, false);
            g.transform.position = new Vector3(cx, 0f, cz);
            var a = g.AddComponent<RoomArea>();
            var so = new SerializedObject(a);
            so.FindProperty("m_Title").stringValue = title;
            so.FindProperty("m_Task").stringValue = task ?? "";
            so.FindProperty("m_Size").vector3Value = new Vector3(sx, height, sz);
            so.FindProperty("m_Priority").intValue = priority;
            so.FindProperty("m_Source").objectReferenceValue = source;
            var sp = so.FindProperty("m_Steps");
            sp.arraySize = steps == null ? 0 : steps.Length;
            for (var i = 0; i < sp.arraySize; i++)
            {
                sp.GetArrayElementAtIndex(i).FindPropertyRelative("after").objectReferenceValue = steps[i].after;
                sp.GetArrayElementAtIndex(i).FindPropertyRelative("task").stringValue = steps[i].text;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void BuildRooms()
        {
            var gameplay = GameObject.Find("GAMEPLAY").transform;
            var old = gameplay.Find("ROOMS");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var r = new GameObject("ROOMS").transform;
            r.SetParent(gameplay, false);

            var fuse = Outcome("Outcome_FuseSeated");
            var aux = Outcome("Outcome_AuxPower");
            var armory = Outcome("Outcome_ArmoryOverride");
            var vent = Outcome("Outcome_VentPurge");
            var crew = Outcome("Outcome_CrewGenerator");
            var boss = Object.FindObjectOfType<BossEncounter>(true);

            // Main route (no room task: the panel shows the mission objective).
            Room(r, "Facility Entrance", 0f, 3f, 10f, 12f, 1, null);
            Room(r, "Main Corridor", 0f, 18f, 4f, 16f, 1, null);
            Room(r, "Central Hub", 0f, 32f, 12f, 12f, 1, null, height: 8.5f);
            Room(r, "Progression Corridor", 13f, 32f, 14f, 4.4f, 1, null);
            Room(r, "Progression Corridor", 20f, 38f, 4.4f, 8f, 1, null);
            Room(r, "Laboratory", 22f, 50f, 16f, 16f, 2, null);
            Room(r, "Security Control", 22f, 62f, 16f, 8f, 2, null);
            Room(r, "Containment Chamber", 30f, 74f, 32f, 16f, 3, null, null, boss, 9f); // chamber + east annex

            // Maintenance wing.
            Room(r, "Service Access", 12f, 26f, 4.4f, 8f, 2, null);
            Room(r, "Generator Hall", 14f, 14f, 16f, 16f, 2,
                "Breaker F-2 (left wall) needs a fuse. Spare fuses are in Equipment Storage, through the south door.",
                new[] { (fuse, "Fuse seated. Grab the breaker lever beside the panels and pull it all the way down."),
                        (aux, "Auxiliary power restored. The electrical room and the steam gallery are safe now.") });
            Room(r, "Equipment Storage", 12f, 2f, 12f, 8f, 3,
                "Take the spare fuse (crate by the door, amber light) to fuse box F-2 on the Generator Hall's left wall. The lever by the west door opens a shortcut to the entrance.",
                new[] { (fuse, "Fuse delivered. The lever by the west door opens a shortcut to the entrance.") });
            Room(r, "Electrical Room", 26f, 16f, 8f, 12f, 3,
                "LIVE CURRENT! Cross only on the rubber walkway along the walls, or restore auxiliary power at the Generator Hall breaker.",
                new[] { (aux, "Power isolated: the whole room is safe. Shells on the floor in the middle.") });
            Room(r, "Pipe Gallery", 32f, 28f, 4.4f, 20f, 3,
                "Ruptured steam lines: vents burst right after their amber lamps blink. Cross while the lamps are dark. Aux power (Generator Hall) shuts them off.",
                new[] { (aux, "Pressure stabilised: the gallery is safe.") });

            // Security wing.
            Room(r, "Security Checkpoint", 36f, 42f, 12f, 8f, 2, null);
            Room(r, "Security Office", 36f, 52f, 12f, 12f, 3,
                "Shotgun on the lit table. Armory locked down: set the 3 switches by the monitoring desk so their lamps match the OVERRIDE KEY beside the armory door.",
                new[] { (armory, "Armory open: response supplies inside (east door). Shotgun on the lit table.") });
            Room(r, "Armory", 44f, 50f, 4.4f, 8f, 4, "Response weapons cache: take the supplies on the table, crate and floor.");
            Room(r, "Evac Corridor", 36f, 64f, 4.4f, 12f, 3, null);
            Room(r, "Decontamination", 32f, 62f, 4.4f, 8f, 4, null);

            // Medical / research wing.
            Room(r, "Medical Corridor", -6f, 20f, 8f, 4.4f, 2, null);
            Room(r, "Infirmary", -16f, 20f, 12f, 12f, 2, null);
            Room(r, "Specimen Cold Storage", -24f, 18f, 4.4f, 8f, 3, null);
            Room(r, "Research Lab", -20f, 32f, 12f, 12f, 3,
                "TOXIC GAS (slow damage). Turn the VENT PURGE wheel on the west wall a full turn to start the extract fans.",
                new[] { (vent, "Air cleared. Supplies by the lab tables and in the far corner.") });

            // Crew quarters (optional).
            Room(r, "Crew Corridor", -20f, 42f, 4.4f, 8f, 2, null);
            Room(r, "Crew Quarters", -20f, 54f, 12f, 16f, 2,
                "Power failure. Start the backup generator by the east wall (small lamp): yank its starter cord twice.",
                new[] { (crew, "Power back on. The crew supply locker on the south wall is open. Something woke up in the dark...") });
            Room(r, "Crew Connector", -12f, 56f, 4.4f, 4.4f, 3, null);

            // Optional route.
            Room(r, "Optional Route", 0f, 46f, 6f, 16f, 1, null);
            Room(r, "Combat Room", 0f, 59f, 20f, 10f, 1, "Optional fight: kill what's in here to unlock the supply crate in the room behind it.");
            Room(r, "Reward Room", 0f, 69f, 8f, 6f, 2, "Supply crate: lamp green = open it (touch + grip) for magazines and full health.");
            log.Add("rooms: " + r.childCount + " named volumes");
        }

        // ================================================================ tunnel pipes
        static void ClearTunnelPipes()
        {
            var n = 0;
            foreach (var t in Object.FindObjectsOfType<Transform>(true))
            {
                if (t.name != "pipe_straight" || t.parent == null || t.parent.name != "PipeGallery") continue;
                var p = t.position;
                if (p.y < 1.5f && Mathf.Abs(p.x - 30.6f) < 0.3f && p.z > 18f && p.z < 22.5f) { t.gameObject.SetActive(false); n++; }
            }
            log.Add("tunnel: hid " + n + " low pipe sections across the electrical doorway");
        }

        // ================================================================ controls
        static void AddControls()
        {
            var rig = GameObject.Find("XR Origin (XR Rig)");
            if (rig.GetComponent<GameControls>() == null) rig.AddComponent<GameControls>();
            log.Add("controls: GameControls on XR Origin (left X = infinite health, hold left Y = restart)");
        }

        // ================================================================ shotgun guide
        static void ShotgunGuide()
        {
            const string path = "Assets/BREACH/Prefabs/Weapons/BREACH_Shotgun.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var old = root.transform.Find("LoadGuide");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var gun = root.GetComponent<ShotgunController>();
                var port = gun.loadingPort;
                var add = AssetDatabase.LoadAssetAtPath<Material>("Assets/BREACH/Materials/M_P5_GuideAmber.mat");
                if (add == null)
                {
                    add = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/BREACH/Materials/M_ImpactSparks.mat"));
                    AssetDatabase.CreateAsset(add, "Assets/BREACH/Materials/M_P5_GuideAmber.mat");
                }
                add.SetColor("_BaseColor", new Color(1f, 0.7f, 0.2f, 0.85f));
                add.SetFloat("_Blend", 2f); add.SetFloat("_SrcBlend", 5f); add.SetFloat("_DstBlend", 1f);
                EditorUtility.SetDirty(add);

                var guide = new GameObject("LoadGuide").transform;
                guide.SetParent(root.transform, false);
                var marker = new GameObject("Marker").transform;
                marker.SetParent(port, false);
                var ghost = P2.Prim(PrimitiveType.Cylinder, "GhostShell", marker, Vector3.zero, new Vector3(90f, 0f, 0f), new Vector3(0.024f, 0.032f, 0.024f), add, 9);
                var ring = P2.Prim(PrimitiveType.Cylinder, "Ring", marker, new Vector3(0f, -0.018f, 0f), Vector3.zero, new Vector3(0.075f, 0.0015f, 0.075f), add, 9);
                var line = guide.gameObject.AddComponent<LineRenderer>();
                line.positionCount = 2; line.useWorldSpace = true; line.widthMultiplier = 0.005f;
                line.sharedMaterial = add; line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false; line.enabled = false;
                var lg = root.AddComponent<ShotgunLoadGuide>();
                var so = new SerializedObject(lg);
                so.FindProperty("m_Gun").objectReferenceValue = gun;
                so.FindProperty("m_Port").objectReferenceValue = port;
                so.FindProperty("m_Marker").objectReferenceValue = marker.gameObject;
                so.FindProperty("m_Ring").objectReferenceValue = ring.transform;
                so.FindProperty("m_Line").objectReferenceValue = line;
                so.ApplyModifiedPropertiesWithoutUndo();
                foreach (var existing in root.GetComponents<ShotgunLoadGuide>()) if (existing != lg) Object.DestroyImmediate(existing);
                marker.gameObject.SetActive(false);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                log.Add("shotgun: loading-port guide (ghost shell + ring + guide line) on the prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // ================================================================ end screens
        static void EndScreens()
        {
            foreach (var n in new[] { "GAMEPLAY/UI/GameOverPanel", "GAMEPLAY/UI/MissionCompletePanel" })
            {
                var p = GameObject.Find(n);
                if (p == null) foreach (var t in Resources.FindObjectsOfTypeAll<Transform>()) if (t.gameObject.scene.IsValid() && n.EndsWith("/" + t.name)) p = t.gameObject;
                if (p == null) { log.Add("panel not found: " + n); continue; }
                Text last = null;
                foreach (var t in p.GetComponentsInChildren<Text>(true)) if (!string.IsNullOrEmpty(t.text)) last = t;
                if (last == null) continue;
                const string line = "Press Y (left controller) to restart";
                if (!last.text.Contains(line)) last.text = last.text.TrimEnd() + "\n\n" + line;
                last.verticalOverflow = VerticalWrapMode.Overflow;
                EditorUtility.SetDirty(last);
                log.Add(n + ": restart hint added");
            }
        }
    }
}
#endif
