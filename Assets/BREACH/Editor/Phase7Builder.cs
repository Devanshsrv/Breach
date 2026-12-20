#if UNITY_EDITOR
using System.Collections.Generic;
using Breach.Player;
using Breach.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Haptics;

namespace Breach.EditorTools
{
    /// <summary>
    /// Phase 7 builder (idempotent): right-stick double-flick dash on the XR rig, and bright pooled bullet
    /// tracers on the rifle (scene) and the shotgun (prefab).
    /// </summary>
    public static class Phase7Builder
    {
        public static List<string> log = new List<string>();

        public static string BuildAll()
        {
            log.Clear();
            Dash();
            Tracers();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return string.Join("\n", log);
        }

        static void Dash()
        {
            var rig = GameObject.Find("XR Origin (XR Rig)");
            var dash = rig.GetComponent<ThumbstickDash>();
            if (dash == null) dash = rig.AddComponent<ThumbstickDash>();
            var so = new SerializedObject(dash);
            so.FindProperty("m_Head").objectReferenceValue = rig.GetComponentInChildren<Camera>(true).transform;
            so.FindProperty("m_Haptics").objectReferenceValue = rig.transform.Find("Camera Offset/Right Controller").GetComponentInChildren<HapticImpulsePlayer>(true);
            so.ApplyModifiedPropertiesWithoutUndo();
            log.Add("dash: ThumbstickDash on the XR rig (right stick double-flick, 2.6 m in 0.14 s, 0.9 s cooldown)");
        }

        static Material TracerMaterial()
        {
            const string path = "Assets/BREACH/Materials/M_P7_Tracer.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/BREACH/Materials/M_ImpactSparks.mat"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", Color.white); // colour comes from the line's vertex colour
            m.SetFloat("_Blend", 2f); m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 1f); // additive glow
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Configure(BulletTracers t, Material m, Color c, float width, float life, int pool)
        {
            var so = new SerializedObject(t);
            so.FindProperty("m_Material").objectReferenceValue = m;
            so.FindProperty("m_Color").colorValue = c;
            so.FindProperty("m_Width").floatValue = width;
            so.FindProperty("m_Life").floatValue = life;
            so.FindProperty("m_PoolSize").intValue = pool;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Tracers()
        {
            var mat = TracerMaterial();
            var rifle = Object.FindObjectOfType<RifleController>(true);
            if (rifle != null)
            {
                var t = rifle.GetComponent<BulletTracers>(); if (t == null) t = rifle.gameObject.AddComponent<BulletTracers>();
                Configure(t, mat, new Color(1f, 0.82f, 0.38f, 1f), 0.016f, 0.09f, 12);
                log.Add("tracers: rifle (warm yellow, 1.6 cm, 0.09 s)");
            }
            const string sgPath = "Assets/BREACH/Prefabs/Weapons/BREACH_Shotgun.prefab";
            var root = PrefabUtility.LoadPrefabContents(sgPath);
            try
            {
                var t = root.GetComponent<BulletTracers>(); if (t == null) t = root.AddComponent<BulletTracers>();
                Configure(t, mat, new Color(1f, 0.6f, 0.25f, 0.85f), 0.009f, 0.07f, 16);
                PrefabUtility.SaveAsPrefabAsset(root, sgPath);
                log.Add("tracers: shotgun prefab (8 thin orange pellet streaks, 0.07 s)");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }
    }
}
#endif
