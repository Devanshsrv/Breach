#if UNITY_EDITOR
using System.Collections.Generic;
using Breach.Mission;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static Breach.EditorTools.LevelKit;

namespace Breach.EditorTools
{
    /// <summary>
    /// Phase 1 world expansion of BREACH_Environment. Builds every new wing under
    /// BREACH_ENVIRONMENT/EXPANSION (rebuilt from scratch on each run) and opens doorways in the
    /// existing walls by disabling single wall pieces (never deleting them).
    /// Grid: 4 m cells centred on multiples of 4. Existing layout (cell centres):
    /// entry x-4..4 z0..8 · main corridor x0 z12..24 · hub x-4..4 z28..36 · progression x8..20 z32(+x20 z36..40)
    /// lab x16..28 z44..56 · security x20..28 z60..64 · containment x16..32 z68..84 · optional corridor x0 z40..48
    /// combat room x-8..8 z52..64 · reward x-4..4 z68 · blocked route x-12..-8 z32 (sealed blast door at x-14).
    /// </summary>
    public static class Phase1Expansion
    {
        const string LP = "Assets/Props/LowPolySciFiPropsPack_v1.0/FBX/";
        const string Deco = "Decorative elements/";
        const string Mach = "Machines/";

        static readonly Color Amber = new Color(1f, 0.62f, 0.28f);
        static readonly Color SecBlue = new Color(0.55f, 0.72f, 1f);
        static readonly Color MedTeal = new Color(0.72f, 1f, 0.95f);
        static readonly Color Warm = new Color(1f, 0.78f, 0.55f);
        static readonly Color Alarm = new Color(1f, 0.18f, 0.12f);
        static readonly Color HubCyan = new Color(0.6f, 0.9f, 1f);
        static readonly Color Cold = new Color(0.45f, 0.8f, 1f);

        static Material s_Red, s_Green, s_Hazard, s_Steel;
        static Font s_Font;
        static Transform s_Gameplay;
        public static List<string> log = new List<string>();

        public static string Build()
        {
            log.Clear();
            s_Red = AssetDatabase.LoadAssetAtPath<Material>("Assets/BREACH/Materials/M_Indicator_Locked_Red.mat");
            s_Green = AssetDatabase.LoadAssetAtPath<Material>("Assets/BREACH/Materials/M_Indicator_Unlocked_Green.mat");
            s_Hazard = AssetDatabase.LoadAssetAtPath<Material>("Assets/BREACH/Materials/M_Hazard_Yellow.mat");
            s_Font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var cell = GameObject.Find("GAMEPLAY/MISSION/POWER_PUZZLE/PowerCell");
            s_Steel = cell != null ? cell.GetComponent<Renderer>().sharedMaterials[2] : s_Hazard;

            var env = GameObject.Find("BREACH_ENVIRONMENT").transform;
            var old = env.Find("EXPANSION");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var mission = GameObject.Find("GAMEPLAY/MISSION").transform;
            var oldS = mission.Find("SHORTCUTS");
            if (oldS != null) Object.DestroyImmediate(oldS.gameObject);
            s_Gameplay = new GameObject("SHORTCUTS").transform;
            s_Gameplay.SetParent(mission, false);

            var root = new GameObject("EXPANSION").transform;
            root.SetParent(env, false);

            Hub(Group(root, "HUB_UPGRADE"));
            Maintenance(Group(root, "MAINTENANCE_WING"));
            Security(Group(root, "SECURITY_WING"));
            Approach(Group(root, "CONTAINMENT_APPROACH"));
            Medical(Group(root, "MEDICAL_RESEARCH_WING"));
            CrewQuarters(Group(root, "CREW_QUARTERS_OPTIONAL"));
            Entry(Group(root, "ENTRY_UPGRADE"));
            Markers();

            EditorSceneManager.MarkSceneDirty(env.gameObject.scene);
            return string.Join("\n", log);
        }

        static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        // ------------------------------------------------------------------ HUB
        static void Hub(Transform g)
        {
            // Double-height landmark: lift the 9 ceiling tiles from 4 m to 8 m and close the walls above 4 m.
            var hub = GameObject.Find("BREACH_ENVIRONMENT/CENTRAL_JUNCTION/Structure").transform;
            var lifted = 0;
            foreach (Transform t in hub)
            {
                if (t.name.StartsWith("floor_4") && t.position.y > 3f && t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(false);
                    lifted++;
                }
            }
            var s = Group(g, "Structure");
            for (var x = -4; x <= 4; x += 4)
                for (var z = 28; z <= 36; z += 4)
                    Place("Floors/floor_4", s, new Vector3(x, 8f, z), new Vector3(0f, 180f, 180f));
            for (var x = -4; x <= 4; x += 4)
            {
                Place("Walls/Simple/decorative_wall_F", s, x, 4f, 26f, 0f);
                Place("Walls/Simple/decorative_wall_F", s, x, 4f, 38f, 180f);
            }
            for (var z = 28; z <= 36; z += 4)
            {
                Place("Walls/Simple/decorative_wall_F", s, -6f, 4f, z, 90f);
                Place("Walls/Simple/decorative_wall_F", s, 6f, 4f, z, 270f);
            }
            log.Add("hub: ceiling tiles lifted " + lifted);

            // Four 8 m pillars around a central facility display.
            var p = Group(g, "Landmark");
            foreach (var c in new[] { new Vector2(-2.2f, 29.8f), new Vector2(2.2f, 29.8f), new Vector2(-2.2f, 34.2f), new Vector2(2.2f, 34.2f) })
            {
                Place(Deco + "Column/column_middle", p, c.x, 0.2f, c.y, 0f);
                Place(Deco + "Column/column_middle", p, c.x, 4.2f, c.y, 0f);
            }
            // (the existing Junction_HoloMap projector stays the centrepiece)
            Place(Deco + "big_screen", p, new Vector3(0f, 6.1f, 37.62f), new Vector3(0f, 180f, 0f));
            AddLight(p, "HubHighLight_S", new Vector3(0f, 7.2f, 29f), HubCyan, 1.4f, 11f);
            AddLight(p, "HubHighLight_N", new Vector3(0f, 7.2f, 35f), HubCyan, 1.4f, 11f);

            var signs = Group(g, "Signage");
            Sign(signs, new Vector3(0f, 4.7f, 37.55f), 180f, "OPTIONAL ROUTE", "Combat area · Crew quarters", Amber);
            Sign(signs, new Vector3(5.55f, 4.7f, 32f), 270f, "LABS  ·  SECURITY", "Maintenance via east corridor", HubCyan);
            Sign(signs, new Vector3(-5.55f, 4.7f, 32f), 90f, "QUARANTINE — SEALED", "Research wing: use main corridor", Alarm);
            Sign(signs, new Vector3(0f, 4.7f, 26.45f), 0f, "DEPLOYMENT", "Extraction point", new Color(0.4f, 1f, 0.5f));
        }

        // ------------------------------------------------------------------ MAINTENANCE (amber)
        static void Maintenance(Transform g)
        {
            const string W = "decorative_wall_5;decorative_wall_6;decorative_wall_5;decorative_wall_2";

            // Service access from the east progression corridor (cell 12,32 south wall).
            var acc = Room(g, "ServiceAccess", "12,28;12,24", "Floors/floor_2", "decorative_wall_2;decorative_wall_6", "12,30;12,22");
            log.Add("maint: opened progression wall (12,30): " + DisableExistingAt(12f, 30f));
            Door(acc, "door_2", 12f, 30f, 0f, true, "Doorway_MAINT_N");
            Door(acc, "door_2", 12f, 22f, 0f, true, "Doorway_MAINT_HALL");
            for (var z = 23; z <= 29; z += 2) Prop(LP + "pipe_straight", acc, 13.4f, z, 90f, 3.25f, scale: 1.2f, collider: false);
            Prop(LP + "barrel", acc, 10.8f, 24.2f, 0f);
            Prop(LP + "barrel", acc, 10.9f, 24.9f, 30f);
            Fixture(acc, "Lights/light_wall_2", 13.7f, 26f, 270f, Amber, 1.1f);
            Sign(acc, new Vector3(12f, 3.35f, 31.1f), 0f, "MAINTENANCE", "Generator hall · Electrical · Storage", Amber);

            // Generator hall 16 x 16 m. Keep the cross paths x 10.5..13.5 and z 14.5..17.5 clear.
            var hall = Room(g, "GeneratorHall", Cells(8, 20, 8, 20), "Floors/floor_6", W, "12,22;22,16;12,6");
            Place(Mach + "Battery_big", hall, 17.6f, 0.2f, 9.6f, 0f);
            Place(Mach + "generator", hall, 18.4f, 0.2f, 20.1f, 90f);
            Place(Mach + "storage_container_big", hall, 8.3f, 0.2f, 10f, 0f);
            var rotor = Place(Mach + "rotor", hall, new Vector3(8.6f, 1.05f, 19.6f), new Vector3(0f, 0f, 14f)); // fallen off its mount
            rotor.name = "rotor (damaged)";
            Prop(LP + "control_panel", hall, 6.9f, 13.6f, 90f, name: "BreakerPanel_A (future puzzle)");
            Prop(LP + "control_panel", hall, 6.9f, 15.2f, 90f, name: "BreakerPanel_B (future puzzle)");
            Prop(LP + "server_rack", hall, 21.2f, 8.0f, 270f);
            Prop(LP + "server_rack", hall, 21.2f, 8.75f, 270f);
            Place(Mach + "container_small", hall, 19.8f, 0.2f, 13.2f, 35f);
            Prop(LP + "drone", hall, 14.4f, 8.2f, 0f, 0.42f, new Vector3(0f, 25f, 160f));
            Prop(LP + "robot_arm", hall, 10.6f, 18.0f, 130f, 0.2f, new Vector3(0f, 130f, 80f), collider: false);
            Prop(LP + "barrel", hall, 7.0f, 7.0f, 0f);
            Prop(LP + "barrel", hall, 7.65f, 7.2f, 40f);
            Prop(LP + "barrel", hall, 7.2f, 7.75f, 80f);
            Prop(LP + "barrel", hall, 14.9f, 19.8f, 0f, 0.52f, new Vector3(90f, 20f, 0f));
            Prop(LP + "floor_panel", hall, 14.6f, 11.2f, 0f, 0.27f, new Vector3(4f, 25f, 0f), collider: false);
            Prop(LP + "crate_small", hall, 10.3f, 7.2f, 15f, collider: false);
            for (var x = 8; x <= 20; x += 2) Prop(LP + "pipe_straight", hall, x, 20.9f, 0f, 3.3f, scale: 1.2f, collider: false);
            Fixture(hall, "Lights/light_wall_2", 6.3f, 11f, 90f, Amber, 1.2f);
            Fixture(hall, "Lights/light_wall_2", 21.7f, 18f, 270f, Amber, 1.2f);
            AddLight(hall, "HallWorkLight", new Vector3(12f, 3.4f, 15f), new Color(1f, 0.85f, 0.6f), 1.0f, 9f);

            // Electrical room.
            var elec = Room(g, "ElectricalRoom", Cells(24, 28, 12, 20), "Floors/floor_3", W, "22,16;30,20");
            Door(elec, "door_2", 22f, 16f, 90f, true, "Doorway_ELEC_W");
            Door(elec, "door_2", 30f, 20f, 90f, true, "Doorway_ELEC_E");
            foreach (var x in new[] { 23.4f, 24.1f, 24.8f, 27.2f, 27.9f }) Prop(LP + "server_rack", elec, x, 21.3f, 180f);
            Place(Mach + "Battery_medium", elec, 28.6f, 0.2f, 12.6f, 0f);
            Place(Mach + "Battery_medium", elec, 28.6f, 0.2f, 15.4f, 0f);
            foreach (var x in new[] { 23.4f, 24.9f }) Prop(LP + "control_panel", elec, x, 10.7f, 0f, name: "ElectricalPanel (future puzzle)");
            Prop(LP + "computer_terminal", elec, 22.75f, 18.6f, 90f);
            Prop(LP + "server_rack", elec, 26.6f, 11.0f, 0f, 0.32f, new Vector3(0f, 10f, 90f)); // toppled rack
            Fixture(elec, "Lights/light_wall_1", 26f, 10.3f, 0f, Amber, 1.0f);
            Fixture(elec, "Lights/light_wall_1", 25.5f, 21.7f, 180f, Amber, 0.9f);

            // Equipment storage + locked shortcut into the entry (opened from this side).
            var sto = Room(g, "EquipmentStorage", Cells(8, 16, 0, 4), "Floors/floor_3", W, "12,6;6,4");
            Door(sto, "door_2", 12f, 6f, 0f, true, "Doorway_STORAGE");
            foreach (var x in new[] { 8.6f, 10.5f, 14.4f, 16.3f }) Place(Deco + "shelf", sto, x, 0.2f, -1.66f, 0f);
            Place(Mach + "container_small", sto, 13.1f, 0.2f, 1.1f, 10f);
            Place(Mach + "container_small", sto, 14.75f, 0.2f, 1.25f, -15f);
            Prop(LP + "crate", sto, 17.0f, 4.8f, 5f);
            Prop(LP + "crate_small", sto, 17.0f, 4.8f, 30f, 1.22f, collider: false);
            Prop(LP + "crate", sto, 15.9f, 5.0f, -12f);
            Prop(LP + "med_kit", sto, 11.0f, 2.6f, 60f, 0.2f, new Vector3(90f, 60f, 0f), collider: false);
            Prop(LP + "ammo_box", sto, 10.1f, 3.4f, 20f, collider: false);
            Fixture(sto, "Lights/light_wall_1", 16f, 5.7f, 180f, new Color(1f, 0.85f, 0.65f), 0.9f);
            log.Add("entry: opened east wall (6,4): " + DisableExistingAt(6f, 4f));
            var shortcut = LockedDoor(sto, 6f, 4f, 90f, "ShortcutDoor_EntryStorage");
            SwitchConsole(new Vector3(7.15f, 0.2f, 1.35f), 90f, shortcut, "ShortcutSwitch_EntryStorage");
            Sign(sto, new Vector3(8.6f, 3.3f, 4f), 90f, "EXIT TO DEPLOYMENT", "Release lock: panel beside door", new Color(0.4f, 1f, 0.5f));

            // Pipe gallery up to the security wing.
            var gal = Room(g, "PipeGallery", "32,20;32,24;32,28;32,32;32,36", "Floors/floor_2", "decorative_wall_6;decorative_wall_5", "30,20;32,38");
            for (var z = 19; z <= 37; z += 2) Prop(LP + "pipe_straight", gal, 33.45f, z, 90f, 2.7f, scale: 1.2f, collider: false);
            for (var z = 19; z <= 37; z += 2) Prop(LP + "pipe_straight", gal, 30.55f, z, 90f, 0.45f, scale: 1.2f, collider: false);
            Prop(LP + "fuel_tank", gal, 33.25f, 28f, 90f);
            AddLight(gal, "GalleryLight_S", new Vector3(32f, 3.3f, 23.5f), Amber, 0.9f, 8f);
            AddLight(gal, "GalleryLight_N", new Vector3(32f, 3.3f, 33f), Amber, 0.7f, 8f);
        }

        // ------------------------------------------------------------------ SECURITY (blue)
        static void Security(Transform g)
        {
            const string W = "decorative_wall_4_no_computer;decorative_wall_2;decorative_wall_4_computer;decorative_wall_2";

            var s1 = Room(g, "SecurityCheckpoint", Cells(32, 40, 40, 44), "Floors/floor_3", W, "32,38;36,46");
            Door(s1, "door_2", 32f, 38f, 0f, true, "Doorway_SEC_S");
            Door(s1, "door_2", 36f, 46f, 0f, true, "Doorway_SEC_INNER");
            Prop(LP + "computer_terminal", s1, 40.9f, 41.5f, 270f);
            Prop(LP + "computer_terminal", s1, 40.9f, 42.4f, 270f);
            Prop(LP + "console_chair", s1, 39.6f, 42.6f, 0f, 0.53f, new Vector3(0f, 40f, 90f), collider: false);
            Prop(LP + "crate", s1, 34.2f, 41.3f, 12f);   // improvised barricade facing the gallery
            Prop(LP + "crate", s1, 35.25f, 41.0f, -8f);
            Prop(LP + "crate_small", s1, 34.4f, 41.3f, 25f, 1.22f, collider: false);
            Place(Deco + "shelf", s1, 30.6f, 0.2f, 43.6f, 90f);
            Place(Deco + "shelf", s1, 30.6f, 0.2f, 45.3f, 90f);
            Prop(LP + "ammo_box", s1, 35.6f, 44.1f, 40f, collider: false);
            Prop(LP + "ammo_box", s1, 35.9f, 43.7f, 70f, 0.2f, new Vector3(0f, 70f, 90f), collider: false);
            Fixture(s1, "Lights/light_wall_1", 41.7f, 44f, 270f, SecBlue, 1.0f);
            AddLight(s1, "AlarmLight", new Vector3(32.5f, 3.3f, 40f), Alarm, 0.8f, 6f);
            Sign(s1, new Vector3(32f, 3.35f, 36.9f), 180f, "SECURITY", "Checkpoint · Monitoring · Armory", SecBlue);

            var s2 = Room(g, "SecurityOffice", Cells(32, 40, 48, 56), "Floors/floor_3", W, "36,46;30,52;42,52;36,58");
            log.Add("security: opened lab east wall (30,52): " + DisableExistingAt(30f, 52f));
            Door(s2, "door_2", 30f, 52f, 90f, true, "Doorway_SEC_LAB");
            Door(s2, "door_2", 36f, 58f, 0f, true, "Doorway_SEC_EVAC");
            Place(Deco + "big_screen", s2, new Vector3(30.36f, 2.2f, 48f), new Vector3(0f, 90f, 0f));
            Place(Deco + "computer_station", s2, 31.7f, 0.2f, 57.4f, 180f);
            Place(Deco + "computer_station", s2, 40.3f, 0.2f, 57.4f, 180f);
            Place(Deco + "console", s2, 32.3f, 0.2f, 54.8f, 180f).name = "MonitoringConsole_A (future puzzle)";
            Place(Deco + "console", s2, 33.4f, 0.2f, 54.8f, 180f).name = "MonitoringConsole_B (future puzzle)";
            Prop(LP + "console_chair", s2, 32.8f, 53.7f, 10f, collider: false);
            Prop(LP + "console_chair", s2, 34.3f, 53.2f, 0f, 0.53f, new Vector3(0f, 110f, 90f), collider: false);
            Place(Deco + "bulletin_board_big", s2, 41.7f, 0.2f, 48f, 270f);
            Prop(LP + "crate", s2, 38.6f, 56.7f, 8f);
            Prop(LP + "crate", s2, 39.6f, 56.9f, -20f);
            Prop(LP + "med_kit", s2, 37.8f, 55.5f, 0f, 0.2f, new Vector3(90f, 30f, 0f), collider: false);
            Fixture(s2, "Lights/light_wall_1", 41.7f, 56f, 270f, SecBlue, 1.0f);
            AddLight(s2, "OfficeAlarm", new Vector3(36f, 3.4f, 51f), Alarm, 0.6f, 7f);

            var arm = Room(g, "Armory", "44,48;44,52", "Floors/floor_3", "decorative_wall_2;decorative_wall_4_no_computer", "42,52");
            var armDoor = LockedDoor(arm, 42f, 52f, 90f, "ArmoryDoor (locked: future keycard)");
            foreach (var z in new[] { 47.4f, 49.2f, 51f }) Place(Deco + "shelf", arm, 45.4f, 0.2f, z, 270f);
            Prop(LP + "ammo_box", arm, 43.6f, 47.2f, 10f, collider: false);
            Prop(LP + "crate", arm, 43.5f, 49.6f, 0f);
            AddLight(arm, "ArmoryLight", new Vector3(44f, 3.2f, 50f), Alarm, 0.6f, 5f);
            Sign(arm, new Vector3(41.45f, 3.3f, 52f), 270f, "ARMORY", "Security clearance required", Alarm);

            // Evacuation corridor; its door into containment opens only from inside the chamber.
            var evac = Room(g, "EvacCorridor", "36,60;36,64;36,68", "Floors/floor_2", "decorative_wall_2;decorative_wall_3", "36,58;34,68");
            log.Add("evac: opened containment east wall (34,68): " + DisableExistingAt(34f, 68f));
            var cDoor = LockedDoor(evac, 34f, 68f, 90f, "EvacDoor_Containment");
            SwitchConsole(new Vector3(32.6f, 0.2f, 66.95f), 270f, cDoor, "EvacSwitch_Containment");
            AddLight(evac, "EvacAlarm_S", new Vector3(36f, 3.3f, 61f), Alarm, 0.9f, 7f);
            AddLight(evac, "EvacAlarm_N", new Vector3(36f, 3.3f, 67f), Alarm, 0.9f, 7f);
            Prop(LP + "med_kit", evac, 37.2f, 62.4f, 0f, 0.2f, new Vector3(90f, 80f, 0f), collider: false);
            Prop(LP + "crate", evac, 37.4f, 65.2f, 30f);
            Sign(evac, new Vector3(36f, 3.3f, 69.55f), 180f, "CONTAINMENT — SEALED", "Opens from inside the chamber", Alarm);
            Sign(evac, new Vector3(36f, 3.3f, 58.45f), 0f, "EVAC ROUTE", "Security · Maintenance · Deployment", new Color(0.4f, 1f, 0.5f));
        }

        // ------------------------------------------------------------------ CONTAINMENT APPROACH (red)
        static void Approach(Transform g)
        {
            // Retint the existing security room lights toward emergency red.
            var lights = GameObject.Find("BREACH_ENVIRONMENT/LIGHTING/SECURITY_AREA_LIGHTS");
            if (lights != null)
                foreach (var l in lights.GetComponentsInChildren<Light>(true))
                {
                    Undo.RecordObject(l, "tint");
                    l.color = new Color(1f, 0.38f, 0.32f); // absolute, so re-running the build doesn't compound
                }

            var chk = Room(g, "DeconCheckpoint", "32,60;32,64", "Floors/floor_5", "Simple/decorative_wall_E;Simple/decorative_wall_G", "30,64");
            log.Add("approach: opened security east wall (30,64): " + DisableExistingAt(30f, 64f));
            Door(chk, "door_2", 30f, 64f, 90f, true, "Doorway_DECON");
            Prop(LP + "cryo_pod", chk, 33.3f, 59.0f, 270f);
            Prop(LP + "cryo_pod", chk, 33.3f, 60.1f, 270f);
            Prop(LP + "cryo_pod", chk, 33.2f, 62.6f, 0f, 0.48f, new Vector3(88f, 180f, 0f)); // knocked-over decon pod, lying along the east wall (keeps the room passable)
            Prop(LP + "console_chair", chk, 30.9f, 59.2f, 0f, 0.53f, new Vector3(0f, 60f, 90f), collider: false);
            Prop(LP + "med_kit", chk, 31.6f, 61.1f, 0f, 0.2f, new Vector3(90f, 10f, 0f), collider: false);
            foreach (var z in new[] { 63.2f, 64.0f, 64.8f })
                Strip(chk, new Vector3(31.2f, 0.205f, z), new Vector3(1.4f, 0.01f, 0.22f), 25f);
            AddLight(chk, "DeconRed", new Vector3(32f, 3.3f, 62f), Alarm, 1.0f, 6f);
            Sign(chk, new Vector3(30.55f, 3.35f, 61f), 90f, "DECONTAMINATION", "Quarantine checkpoint", Alarm);

            var signs = Group(g, "Signage");
            Sign(signs, new Vector3(24f, 3.78f, 65.35f), 180f, "CONTAINMENT", "Restricted · Biohazard", Alarm, 0.75f);
        }

        // ------------------------------------------------------------------ MEDICAL / RESEARCH (white / teal)
        static void Medical(Transform g)
        {
            const string W = "decorative_wall_1;Simple/blank_wall_A;decorative_wall_3;Simple/blank_wall_B";

            var cor = Room(g, "MedicalCorridor", "-4,20;-8,20", "Floors/floor_1", "decorative_wall_1;Simple/blank_wall_A", "-2,20;-10,20");
            log.Add("medical: opened main corridor west wall (-2,20): " + DisableExistingAt(-2f, 20f));
            Door(cor, "door_2", -2f, 20f, 90f, true, "Doorway_MED_E");
            Door(cor, "door_2", -10f, 20f, 90f, true, "Doorway_MED_W");
            Prop(LP + "console_chair", cor, -6.4f, 21.3f, 0f, 0.53f, new Vector3(0f, 200f, 90f), collider: false);
            Prop(LP + "med_kit", cor, -5.1f, 18.9f, 0f, 0.2f, new Vector3(90f, 40f, 0f), collider: false);
            Fixture(cor, "Lights/light_wall_3", -6f, 18.3f, 0f, MedTeal, 0.9f);
            Sign(cor, new Vector3(-1.15f, 3.35f, 20f), 90f, "MEDICAL  ·  RESEARCH", "Infirmary · Labs · Cold storage", MedTeal);

            var d1 = Room(g, "Infirmary", Cells(-20, -12, 16, 24), "Floors/floor_1", W, "-10,20;-16,26;-22,20");
            Door(d1, "door_2", -16f, 26f, 0f, true, "Doorway_INFIRMARY_N");
            Door(d1, "door_2", -22f, 20f, 90f, true, "Doorway_COLDSTORE");
            Place(Deco + "bed", d1, -20.4f, 0.2f, 16.5f, 0f);
            Place(Deco + "bed", d1, -13.6f, 0.2f, 16.6f, 12f);  // shoved aside during the evacuation
            Prop(LP + "computer_terminal", d1, -18.6f, 14.8f, 0f);
            Place(Deco + "Tables/decorative_table_glass", d1, -12.4f, 0.2f, 24.9f, 0f);
            Prop(LP + "med_kit", d1, -12.6f, 25.0f, 20f, 0.75f, collider: false);
            Prop(LP + "med_kit", d1, -11.9f, 24.8f, -30f, 0.75f, collider: false);
            Prop(LP + "cryo_pod", d1, -21.2f, 25.1f, 180f);
            Prop(LP + "console_chair", d1, -16.9f, 18.1f, 0f, 0.53f, new Vector3(0f, 300f, 90f), collider: false);
            Prop(LP + "med_kit", d1, -15.2f, 21.4f, 0f, 0.2f, new Vector3(90f, 120f, 0f), collider: false);
            Fixture(d1, "Lights/light_wall_3", -10.3f, 16f, 270f, MedTeal, 1.0f);
            Fixture(d1, "Lights/light_wall_3", -21.7f, 24f, 90f, MedTeal, 0.9f);

            var d3 = Room(g, "SpecimenColdStorage", "-24,16;-24,20", "Floors/floor_5", "Simple/blank_wall_C;decorative_wall_1", "-22,20");
            foreach (var z in new[] { 14.9f, 15.9f, 16.9f, 21.3f }) Prop(LP + "cryo_pod", d3, -25.55f, z, 90f);
            Prop(LP + "cryo_pod", d3, -23.6f, 16.4f, 0f, 0.48f, new Vector3(90f, 30f, 0f)); // empty pod on the floor
            AddLight(d3, "ColdLight", new Vector3(-24f, 3.2f, 18f), Cold, 0.8f, 6f);

            var d2 = Room(g, "ResearchLab", Cells(-24, -16, 28, 36), "Floors/floor_1", W, "-16,26;-20,38;-14,32");
            Place(Deco + "Tables/table_2", d2, -23.0f, 0.2f, 31f, 90f);
            Prop(LP + "robot_arm", d2, -23.2f, 30.4f, 40f, 1.42f, collider: false);
            foreach (var x in new[] { -25.0f, -24.0f, -15.4f }) Prop(LP + "cryo_pod", d2, x, 37.25f, 180f);
            Prop(LP + "cryo_pod", d2, -21.6f, 34.4f, 0f, 0.48f, new Vector3(88f, 140f, 0f)); // shattered specimen tank
            Prop(LP + "computer_terminal", d2, -25.6f, 28.4f, 90f);
            Prop(LP + "computer_terminal", d2, -25.6f, 29.3f, 90f);
            Prop(LP + "hologram_table", d2, -18.0f, 30.4f, 0f);
            Prop(LP + "console_chair", d2, -19.2f, 29.6f, 0f, 0.53f, new Vector3(0f, 20f, 90f), collider: false);
            Fixture(d2, "Lights/light_wall_1", -25.7f, 34f, 90f, Color.white, 1.0f);
            AddLight(d2, "LabTeal", new Vector3(-20f, 3.3f, 31f), MedTeal, 0.8f, 8f);
            Sign(d2, new Vector3(-15.5f, 3.35f, 32f), 270f, "DO NOT OPEN", "Hub side quarantined", Alarm);
        }

        // ------------------------------------------------------------------ CREW QUARTERS (optional, warm)
        static void CrewQuarters(Transform g)
        {
            const string W = "decorative_wall_3;Simple/decorative_wall_E;Simple/decorative_wall_H;Simple/decorative_wall_G";

            var cor = Room(g, "CrewCorridor", "-20,40;-20,44", "Floors/floor_2", "decorative_wall_3;decorative_wall_2", "-20,38;-20,46");
            Door(cor, "door_2", -20f, 38f, 0f, true, "Doorway_CREW_S");
            Door(cor, "door_2", -20f, 46f, 0f, true, "Doorway_CREW_N");
            Prop(LP + "crate", cor, -21.35f, 41.0f, 15f);
            Prop(LP + "crate_small", cor, -21.3f, 41.1f, -10f, 1.22f, collider: false);
            AddLight(cor, "CrewCorridorLight", new Vector3(-20f, 3.3f, 42f), Warm, 0.6f, 6f);
            Sign(cor, new Vector3(-20f, 3.35f, 37.45f), 180f, "CREW QUARTERS", "Hydroponics · Mess", Warm);

            var q = Room(g, "CrewQuarters", Cells(-24, -16, 48, 60), "Floors/floor_6", W, "-20,46;-14,56");
            Place(Deco + "bunk_bed", q, -25.7f, 0.2f, 50f, 0f);
            Place(Deco + "bunk_bed", q, -25.7f, 0.2f, 54.4f, 0f);
            Place(Deco + "bunk_bed", q, -25.7f, 0.2f, 59.4f, 0f);
            Place(Deco + "Tables/decorative_table_glass", q, -18.6f, 0.2f, 51.6f, 0f);
            Place(Deco + "decorative_chair", q, new Vector3(-20.4f, 0.75f, 51.9f), new Vector3(0f, 70f, 90f)); // knocked over
            Place(Deco + "decorative_chair", q, -16.9f, 0.2f, 51.0f, 250f);
            Place(Deco + "decorative_sofa", q, -18.6f, 0.2f, 61.0f, 180f);
            Place(Deco + "hydroponic", q, -14.6f, 0.2f, 49.6f, 270f);
            Place(Deco + "hydroponic", q, -14.6f, 0.2f, 60.4f, 270f);
            Place(Deco + "decorative_plant", q, -21.8f, 0.2f, 47.3f, 0f);
            Prop(LP + "crate_small", q, -22.7f, 53.0f, 40f, collider: false);
            Prop(LP + "med_kit", q, -19.5f, 56.4f, 0f, 0.2f, new Vector3(90f, 75f, 0f), collider: false);
            Prop(LP + "ammo_box", q, -23.0f, 57.8f, 15f, collider: false);
            AddLight(q, "QuartersLight_S", new Vector3(-20f, 3.3f, 51f), Warm, 0.7f, 8f);
            AddLight(q, "QuartersLight_N", new Vector3(-20f, 3.3f, 58f), Warm, 0.55f, 8f);

            var con = Room(g, "CrewConnector", "-12,56", "Floors/floor_2", "decorative_wall_2", "-14,56;-10,56");
            log.Add("crew: opened combat room west wall (-10,56): " + DisableExistingAt(-10f, 56f));
            Door(con, "door_2", -14f, 56f, 90f, true, "Doorway_CREW_E");
            Door(con, "door_2", -10f, 56f, 90f, true, "Doorway_COMBAT_W");
            Sign(con, new Vector3(-9.45f, 3.35f, 56f), 90f, "CREW QUARTERS", "Research wing beyond", Warm); // read from the combat room side
        }

        // ------------------------------------------------------------------ ENTRY
        static void Entry(Transform g)
        {
            var signs = Group(g, "Signage");
            Sign(signs, new Vector3(0f, 3.4f, 9.5f), 180f, "SECTOR 7 — CENTRAL HUB", "Main corridor", HubCyan);
            Sign(signs, new Vector3(5.45f, 3.3f, 4f), 270f, "MAINTENANCE ACCESS", "Locked from the other side", Amber);
        }

        // ------------------------------------------------------------------ MARKERS
        static void Markers()
        {
            var nav = GameObject.Find("BREACH_ENVIRONMENT/NAVIGATION_REFERENCE").transform;
            var old = nav.Find("EXPANSION_REFERENCES");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var m = Group(nav, "EXPANSION_REFERENCES");
            void M(string n, float x, float z) { var t = new GameObject(n).transform; t.SetParent(m, false); t.position = new Vector3(x, 0.2f, z); }
            M("MAINTENANCE_HALL_REFERENCE", 12f, 14f);
            M("ELECTRICAL_ROOM_REFERENCE", 26f, 16f);
            M("EQUIPMENT_STORAGE_REFERENCE", 12f, 2f);
            M("PIPE_GALLERY_REFERENCE", 32f, 28f);
            M("SECURITY_CHECKPOINT_REFERENCE", 36f, 42f);
            M("SECURITY_OFFICE_REFERENCE", 36f, 52f);
            M("ARMORY_REFERENCE", 44f, 50f);
            M("EVAC_CORRIDOR_REFERENCE", 36f, 64f);
            M("DECON_CHECKPOINT_REFERENCE", 32f, 62f);
            M("MEDICAL_INFIRMARY_REFERENCE", -16f, 20f);
            M("RESEARCH_LAB_REFERENCE", -20f, 32f);
            M("COLD_STORAGE_REFERENCE", -24f, 18f);
            M("CREW_QUARTERS_REFERENCE", -20f, 54f);
            M("FUTURE_PUZZLE_BREAKERS", 7.5f, 14.4f);
            M("FUTURE_PUZZLE_SECURITY_CONSOLES", 32.8f, 54f);
            M("FUTURE_ENCOUNTER_GENERATOR_HALL", 14f, 15f);
            M("FUTURE_ENCOUNTER_CREW_QUARTERS", -20f, 55f);
            M("FUTURE_ENCOUNTER_RESEARCH_LAB", -20f, 33f);
            M("FUTURE_REWARD_ARMORY", 44f, 50f);
        }

        // ------------------------------------------------------------------ helpers
        static string Cells(int x0, int x1, int z0, int z1)
        {
            var parts = new List<string>();
            for (var x = x0; x <= x1; x += 4)
                for (var z = z0; z <= z1; z += 4)
                    parts.Add(x + "," + z);
            return string.Join(";", parts);
        }

        static GameObject Prop(string path, Transform parent, float x, float z, float yaw, float y = 0.2f, Vector3? euler = null,
            float scale = 1f, bool collider = true, string name = null, bool kit = false)
        {
            if (string.IsNullOrEmpty(path)) return null;
            var full = kit ? Kit + path + ".prefab" : (path.EndsWith(".fbx") || path.EndsWith(".prefab") ? path : path + ".fbx");
            var go = Place(full, parent, new Vector3(x, y, z), euler ?? new Vector3(0f, yaw, 0f), scale, true, name);
            if (collider && go.GetComponentInChildren<Collider>() == null)
            {
                var mf = go.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    var bc = go.AddComponent<BoxCollider>();
                    bc.center = mf.sharedMesh.bounds.center;
                    bc.size = mf.sharedMesh.bounds.size;
                }
            }
            return go;
        }

        static void Fixture(Transform parent, string prefab, float x, float z, float yaw, Color color, float intensity)
        {
            var go = Place(prefab, parent, x, 0.2f, z, yaw);
            foreach (var l in go.GetComponentsInChildren<Light>(true))
            {
                l.color = color;
                l.intensity = intensity;
                l.range = Mathf.Min(l.range, 8.5f);
                l.shadows = LightShadows.None;
            }
        }

        static void Strip(Transform parent, Vector3 pos, Vector3 size, float yaw)
        {
            var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            s.name = "HazardStripe";
            Object.DestroyImmediate(s.GetComponent<Collider>());
            s.transform.SetParent(parent, false);
            s.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            s.transform.localScale = size;
            s.GetComponent<Renderer>().sharedMaterial = s_Hazard;
            s.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            SetStatic(s, true);
        }

        /// <summary>A closed door_2 with status lamps on both faces and a MissionDoor (unlocked by a switch or later systems).</summary>
        static MissionDoor LockedDoor(Transform parent, float ex, float ez, float yaw, string name)
        {
            var go = Door(parent, "door_2", ex, ez, yaw, false, name);
            var anim = go.GetComponent<Animator>();
            if (anim != null) anim.enabled = true;
            var lamps = new List<Renderer>();
            foreach (var side in new[] { -1f, 1f })
            {
                var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                lamp.name = side < 0 ? "StatusLamp_A" : "StatusLamp_B";
                Object.DestroyImmediate(lamp.GetComponent<Collider>());
                lamp.transform.SetParent(go.transform, false);
                lamp.transform.localPosition = new Vector3(0f, 3.75f, 0.55f * side);
                lamp.transform.localScale = new Vector3(2f, 0.14f, 0.1f);
                lamp.GetComponent<Renderer>().sharedMaterial = s_Red;
                lamps.Add(lamp.GetComponent<Renderer>());
            }
            var audio = go.AddComponent<AudioSource>();
            audio.playOnAwake = false; audio.spatialBlend = 1f; audio.minDistance = 2f; audio.maxDistance = 25f;
            var md = go.AddComponent<MissionDoor>();
            var so = new SerializedObject(md);
            so.FindProperty("m_Animator").objectReferenceValue = anim;
            so.FindProperty("m_LockedMaterial").objectReferenceValue = s_Red;
            so.FindProperty("m_UnlockedMaterial").objectReferenceValue = s_Green;
            so.FindProperty("m_Audio").objectReferenceValue = audio;
            var arr = so.FindProperty("m_StatusLamps");
            arr.arraySize = lamps.Count;
            for (var i = 0; i < lamps.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = lamps[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return md;
        }

        /// <summary>A control panel with the same lever as the security switches; pulling it unlocks the door.</summary>
        static void SwitchConsole(Vector3 pos, float yaw, MissionDoor door, string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(s_Gameplay, false);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            var panel = (GameObject)PrefabUtility.InstantiatePrefab(Load(LP + "control_panel.fbx"), root);
            panel.transform.localPosition = Vector3.zero;
            panel.transform.localRotation = Quaternion.identity;
            var pbc = panel.AddComponent<BoxCollider>();
            var mesh = panel.GetComponent<MeshFilter>().sharedMesh;
            pbc.center = mesh.bounds.center; pbc.size = mesh.bounds.size;

            var sw = new GameObject("Switch").transform;
            sw.SetParent(root, false);
            sw.localPosition = new Vector3(0f, 0.89f, 0f);
            sw.gameObject.layer = 10;
            Cube(sw, "Base", new Vector3(0f, 0.03f, 0f), new Vector3(0.22f, 0.06f, 0.16f), s_Hazard, false);
            var handle = new GameObject("Handle").transform;
            handle.SetParent(sw, false);
            handle.localPosition = new Vector3(0f, 0.06f, 0f);
            handle.localRotation = Quaternion.Euler(35f, 0f, 0f);
            Cube(handle, "Lever", new Vector3(0f, 0.09f, 0f), new Vector3(0.025f, 0.18f, 0.025f), s_Steel, true);
            var knob = Cube(handle, "Knob", new Vector3(0f, 0.18f, 0f), new Vector3(0.065f, 0.065f, 0.065f), s_Red, true, PrimitiveType.Sphere);
            var bc = sw.gameObject.AddComponent<BoxCollider>();
            bc.size = new Vector3(0.32f, 0.34f, 0.32f); bc.center = new Vector3(0f, 0.16f, 0f);
            var si = sw.gameObject.AddComponent<XRSimpleInteractable>();
            si.interactionLayers = 1;
            var audio = sw.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake = false; audio.spatialBlend = 1f; audio.minDistance = 1.5f; audio.maxDistance = 20f;
            var ps = sw.gameObject.AddComponent<PressSwitch>();
            var so = new SerializedObject(ps);
            so.FindProperty("m_Handle").objectReferenceValue = handle;
            so.FindProperty("m_PressedLocalEuler").vector3Value = new Vector3(-35f, 0f, 0f);
            so.FindProperty("m_OffMaterial").objectReferenceValue = s_Red;
            so.FindProperty("m_OnMaterial").objectReferenceValue = s_Green;
            so.FindProperty("m_Audio").objectReferenceValue = audio;
            var lamps = so.FindProperty("m_Lamps");
            lamps.arraySize = 1;
            lamps.GetArrayElementAtIndex(0).objectReferenceValue = knob.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
            UnityEventTools.AddPersistentListener(ps.onPressed, door.Unlock);
        }

        static GameObject Cube(Transform parent, string name, Vector3 lp, Vector3 scale, Material m, bool cylinderOrSphere, PrimitiveType type = PrimitiveType.Cube)
        {
            var t = cylinderOrSphere && type == PrimitiveType.Cube ? PrimitiveType.Cylinder : type;
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = lp;
            go.transform.localScale = t == PrimitiveType.Cylinder ? new Vector3(scale.x, scale.y * 0.5f, scale.z) : scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>World-space text sign (dark panel, coloured accent bar, title + subtitle). ~1.8 x 0.45 m.</summary>
        static void Sign(Transform parent, Vector3 pos, float yaw, string title, string subtitle, Color accent, float scale = 1f)
        {
            var go = new GameObject("Sign_" + title.Split(' ')[0], typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw + 180f, 0f)); // canvas faces -Z; turn it to face +Z of yaw
            go.transform.localScale = Vector3.one * 0.0045f * scale;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(400f, 100f);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;

            Img(go.transform, "Panel", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.03f, 0.04f, 0.05f, 0.92f));
            Img(go.transform, "Accent", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(12f, 0f), accent);
            Txt(go.transform, "Title", title, 40, accent, new Vector2(24f, 38f), new Vector2(-10f, -6f), FontStyle.Bold);
            Txt(go.transform, "Subtitle", subtitle, 22, new Color(0.85f, 0.88f, 0.9f), new Vector2(24f, 6f), new Vector2(-10f, -62f), FontStyle.Normal);
        }

        static void Img(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color c)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = oMin; rt.offsetMax = oMax;
            var img = go.GetComponent<Image>();
            img.color = c; img.raycastTarget = false;
        }

        static void Txt(Transform parent, string name, string text, int size, Color c, Vector2 oMin, Vector2 oMax, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = oMin; rt.offsetMax = oMax;
            var t = go.GetComponent<Text>();
            t.text = text; t.font = s_Font; t.fontSize = size; t.color = c; t.fontStyle = style;
            t.alignment = TextAnchor.MiddleLeft; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.raycastTarget = false;
        }
    }
}
#endif
