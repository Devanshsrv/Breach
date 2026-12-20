#if UNITY_EDITOR
using System.Collections.Generic;
using Breach.Enemy;
using Breach.Weapons;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Breach.EditorTools
{
    /// <summary>
    /// Phase 6 (post-completion fixes) builder, idempotent:
    ///   OverlayUi()     → every head-placed / wrist / boss UI graphic uses the always-on-top UI material
    ///   DeathFx()       → BREACH_EnemyDeathFx.prefab, assigned to all regular enemy prefabs
    ///   RifleRecoil()   → RifleRecoil transformer on the rifle
    ///   WeaponRanges()  → rifle reaches 250 m with no falloff; shotgun hits harder up close, fades by 14 m
    /// </summary>
    public static class Phase6Builder
    {
        const string M = "Assets/BREACH/Materials/";
        const string P = "Assets/BREACH/Prefabs/";
        public static List<string> log = new List<string>();

        public static string BuildAll()
        {
            log.Clear();
            OverlayUi();
            DeathFx();
            RifleRecoilSetup();
            WeaponRanges();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            return string.Join("\n", log);
        }

        static Material Overlay()
        {
            const string path = M + "M_P5_UiOverlay.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("UI/Default")); AssetDatabase.CreateAsset(m, path); }
            m.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            m.renderQueue = 4000;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void OverlayUi()
        {
            var mat = Overlay();
            var roots = new List<GameObject>();
            var ui = GameObject.Find("GAMEPLAY/UI");
            if (ui != null) roots.Add(ui);
            foreach (var n in new[] { "WristHealthDisplay", "BossHealthBar" })
                foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                    if (t.name == n && t.gameObject.scene.IsValid()) roots.Add(t.gameObject);
            var count = 0;
            foreach (var r in roots)
                foreach (var g in r.GetComponentsInChildren<Graphic>(true))
                {
                    g.material = mat;
                    EditorUtility.SetDirty(g);
                    count++;
                }
            foreach (var r in roots)
                foreach (var c in r.GetComponentsInChildren<Canvas>(true))
                    if (c.isRootCanvas) { c.sortingOrder = Mathf.Max(c.sortingOrder, 40); EditorUtility.SetDirty(c); }
            log.Add("UI: " + count + " graphics in " + roots.Count + " panels now draw over walls and props");
        }

        static void DeathFx()
        {
            var path = P + "Enemies/BREACH_EnemyDeathFx.prefab";
            var go = new GameObject("BREACH_EnemyDeathFx");
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1.2f; main.loop = false; main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 2.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.55f, 0.06f, 0.05f), new Color(1f, 0.45f, 0.12f));
            main.gravityModifier = -0.15f;
            main.maxParticles = 70;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)35, (short)45), new ParticleSystem.Burst(0.35f, (short)15, (short)20) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.45f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.3f, 0.3f, 0.3f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(M + "M_ImpactSparks.mat");
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            var fx = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);

            foreach (var n in new[] { "BREACH_Monster", "BREACH_Crawler", "BREACH_Brute", "BREACH_Ambusher" })
            {
                var pp = P + "Enemies/" + n + ".prefab";
                var root = PrefabUtility.LoadPrefabContents(pp);
                try
                {
                    var ai = root.GetComponent<EnemyAI>();
                    if (ai == null) continue;
                    var so = new SerializedObject(ai);
                    so.FindProperty("m_DeathFx").objectReferenceValue = fx;
                    so.FindProperty("m_CorpseSeconds").floatValue = 3f;
                    so.FindProperty("m_SinkSeconds").floatValue = 1.4f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.SaveAsPrefabAsset(root, pp);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            // Scene instances that override the field (none expected) get it too.
            var scene = 0;
            foreach (var ai in Object.FindObjectsOfType<EnemyAI>(true))
            {
                var so = new SerializedObject(ai);
                if (so.FindProperty("m_DeathFx").objectReferenceValue == null) { so.FindProperty("m_DeathFx").objectReferenceValue = fx; so.ApplyModifiedPropertiesWithoutUndo(); }
                scene++;
            }
            log.Add("death fx: ember burst prefab on 4 enemy prefabs (" + scene + " enemies in the scene)");
        }

        static void RifleRecoilSetup()
        {
            var rifle = Object.FindObjectOfType<RifleController>(true);
            if (rifle == null) { log.Add("rifle not found"); return; }
            if (rifle.GetComponent<RifleRecoil>() == null) rifle.gameObject.AddComponent<RifleRecoil>();
            log.Add("rifle: recoil transformer added (one hand: 5.5° kick, two hands: 1.1°)");
        }

        static void WeaponRanges()
        {
            var rifle = Object.FindObjectOfType<RifleController>(true);
            if (rifle != null)
            {
                var so = new SerializedObject(rifle);
                so.FindProperty("m_Range").floatValue = 250f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            foreach (var target in new Object[] { Object.FindObjectOfType<ShotgunController>(true), AssetDatabase.LoadAssetAtPath<GameObject>(P + "Weapons/BREACH_Shotgun.prefab")?.GetComponent<ShotgunController>() })
            {
                if (target == null) continue;
                var so = new SerializedObject(target);
                so.FindProperty("m_DamageNear").floatValue = 18f;   // 8 pellets: up to 144 at point blank
                so.FindProperty("m_FalloffStart").floatValue = 4f;
                so.FindProperty("m_FalloffEnd").floatValue = 14f;
                so.FindProperty("m_DamageFar").floatValue = 1.5f;
                so.FindProperty("m_Range").floatValue = 22f;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(target);
            }
            log.Add("ranges: rifle 80 → 250 m (no falloff); shotgun 18/pellet to 4 m, fading to 1.5 at 14 m, max 22 m");
        }
    }
}
#endif
