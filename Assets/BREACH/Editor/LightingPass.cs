#if UNITY_EDITOR
using System.Collections.Generic;
using Breach.Mission;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Breach.EditorTools
{
    /// <summary>
    /// Mood lighting pass (idempotent). The facility was lit by a leftover directional "sun" (1.3,
    /// no shadows on Quest, so it shone through every wall and ceiling) plus a grey ambient: everything
    /// looked evenly bright and blacked-out rooms stayed lit. This pass turns the sun off, darkens the
    /// ambient, and adds dim fill lamps only where the sun was the sole light source. Fill lamps in
    /// the infirmary are handed to the Phase 2 ambush so they still go out when it springs.
    /// </summary>
    public static class LightingPass
    {
        public static List<string> log = new List<string>();

        public static string Apply()
        {
            log.Clear();
            var sun = GameObject.Find("L");
            if (sun != null && sun.GetComponent<Light>() != null && sun.GetComponent<Light>().type == LightType.Directional)
            {
                sun.GetComponent<Light>().enabled = false;
                log.Add("directional 'L' disabled (was intensity " + sun.GetComponent<Light>().intensity + ")");
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.075f, 0.08f, 0.095f);
            log.Add("ambient flat 0.2 -> 0.08");

            var env = GameObject.Find("BREACH_ENVIRONMENT").transform;
            var old = env.Find("LIGHTING_FILL");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("LIGHTING_FILL").transform;
            root.SetParent(env, false);

            var cool = new Color(0.72f, 0.86f, 1f);
            var warm = new Color(1f, 0.78f, 0.55f);
            var infA = Fill(root, "Infirmary_Fill_A", new Vector3(-17f, 3.3f, 19f), cool, 1.0f, 8f);
            var infB = Fill(root, "Infirmary_Fill_B", new Vector3(-13.5f, 3.3f, 22.5f), cool, 0.9f, 7f);
            Fill(root, "OptionalCorridor_Fill", new Vector3(5f, 3.3f, 54f), warm, 0.9f, 8f);
            Fill(root, "CombatRoom_Fill", new Vector3(-6f, 3.3f, 61f), warm, 1.0f, 9f);
            Fill(root, "Storage_Fill_A", new Vector3(10f, 3.3f, 2f), cool, 0.9f, 7f);
            Fill(root, "Storage_Fill_B", new Vector3(14.5f, 3.3f, 2f), cool, 0.8f, 7f);
            Fill(root, "GeneratorHall_Emergency", new Vector3(16f, 3.4f, 10f), new Color(1f, 0.35f, 0.15f), 0.7f, 10f);
            Fill(root, "SecurityOffice_Fill", new Vector3(34f, 3.4f, 52f), cool, 0.8f, 9f);
            Fill(root, "Lab_East_Fill", new Vector3(27f, 3.4f, 54.5f), cool, 0.8f, 8f);
            // Blacked-out crew quarters: a small battery lamp marks the backup generator.
            Fill(root, "CrewGenerator_BatteryLamp", new Vector3(-15.5f, 1.9f, 52.6f), new Color(1f, 0.7f, 0.35f), 0.6f, 3.5f);

            // The infirmary ambush (E6) switches the room's lights off: include the new fill lamps.
            foreach (var a in Object.FindObjectsOfType<EncounterActivator>(true))
            {
                if (a.name != "Trigger_InfirmaryZone") continue;
                var so = new SerializedObject(a);
                var p = so.FindProperty("m_LightsOff");
                var list = new List<Object>();
                for (var i = 0; i < p.arraySize; i++) { var o = p.GetArrayElementAtIndex(i).objectReferenceValue; if (o != null && o != infA && o != infB) list.Add(o); }
                list.Add(infA); list.Add(infB);
                Phase2Builder.SetArr(so, "m_LightsOff", list.ToArray());
                so.ApplyModifiedPropertiesWithoutUndo();
                log.Add("E6 ambush now turns off " + list.Count + " lights");
            }
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return string.Join("\n", log);
        }

        static Light Fill(Transform parent, string name, Vector3 pos, Color c, float intensity, float range)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = pos;
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            log.Add("fill " + name);
            return l;
        }
    }
}
#endif
