#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Breach.EditorTools
{
    /// <summary>
    /// Editor-only helper for laying out rooms with the Sci-Fi Styled Modular Pack on its 4 m grid.
    /// Cells are centred on multiples of 4 (x, z). Walls sit on cell edges, pivot at the bottom centre,
    /// facing into the room: south edge rot 0, north 180, west 90, east 270. Ceilings are floor_4
    /// flipped at y = 4. Used to build the Phase 1 world expansion; not part of the game build.
    /// </summary>
    public static class LevelKit
    {
        public const string Kit = "Assets/Props/Sci-Fi Styled Modular Pack/Prefabs/";
        public const string LowPoly = "Assets/Props/LowPolySciFiPropsPack_v1.0/FBX/";

        const StaticEditorFlags k_Static = StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic |
            StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;

        static readonly Dictionary<string, GameObject> s_Cache = new Dictionary<string, GameObject>();

        public static GameObject Load(string path)
        {
            if (!path.EndsWith(".prefab") && !path.EndsWith(".fbx"))
                path = path.StartsWith("Assets/") ? path + ".prefab" : Kit + path + ".prefab";
            GameObject go;
            if (!s_Cache.TryGetValue(path, out go) || go == null)
            {
                go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null)
                    throw new Exception("LevelKit: prefab not found: " + path);
                s_Cache[path] = go;
            }
            return go;
        }

        /// <summary>Instantiates a prefab/model as a scene prefab instance.</summary>
        public static GameObject Place(string path, Transform parent, Vector3 pos, Vector3 euler, float scale = 1f, bool isStatic = true, string name = null)
        {
            var src = Load(path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
            if (Math.Abs(scale - 1f) > 1e-4f)
                go.transform.localScale = Vector3.one * scale;
            if (name != null)
                go.name = name;
            SetStatic(go, isStatic);
            FixLods(go);
            return go;
        }

        public static GameObject Place(string path, Transform parent, float x, float y, float z, float yaw, float scale = 1f, bool isStatic = true)
            => Place(path, parent, new Vector3(x, y, z), new Vector3(0f, yaw, 0f), scale, isStatic);

        public static void SetStatic(GameObject go, bool isStatic)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, isStatic ? k_Static : StaticEditorFlags.ContributeGI);
        }

        /// <summary>Same LOD policy as the rest of the level: never cull, keep LOD0 until small on screen.</summary>
        public static void FixLods(GameObject go)
        {
            foreach (var g in go.GetComponentsInChildren<LODGroup>(true))
            {
                var lods = g.GetLODs();
                if (lods.Length >= 2 && lods[0].screenRelativeTransitionHeight > 0.03f)
                    lods[0].screenRelativeTransitionHeight = 0.03f;
                for (var i = 1; i < lods.Length - 1; i++)
                    if (lods[i].screenRelativeTransitionHeight >= lods[i - 1].screenRelativeTransitionHeight)
                        lods[i].screenRelativeTransitionHeight = lods[i - 1].screenRelativeTransitionHeight * 0.5f;
                lods[lods.Length - 1].screenRelativeTransitionHeight = 0f;
                g.SetLODs(lods);
            }
        }

        public static string EdgeKey(float x, float z) => Mathf.RoundToInt(x) + "," + Mathf.RoundToInt(z);

        /// <summary>
        /// Builds one room: floor + ceiling per cell, walls on every outer edge except the listed openings.
        /// cells: "x,z;x,z;..." (metres, multiples of 4). openings: "x,z;..." edge midpoints left without a wall.
        /// walls: wall prefab names (relative to the kit) cycled deterministically along the perimeter.
        /// </summary>
        public static Transform Room(Transform parent, string name, string cells, string floor, string walls, string openings, bool ceiling = true, float ceilingY = 4f)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var structure = new GameObject("Structure").transform;
            structure.SetParent(root, false);

            var set = new HashSet<string>();
            var list = new List<Vector2Int>();
            foreach (var c in Split(cells))
            {
                var p = c.Split(',');
                var v = new Vector2Int(int.Parse(p[0].Trim()), int.Parse(p[1].Trim()));
                list.Add(v);
                set.Add(v.x + "," + v.y);
            }
            var open = new HashSet<string>(Split(openings));
            var wallNames = Split(walls);
            var wi = 0;

            foreach (var v in list)
            {
                Place(floor, structure, v.x, 0f, v.y, 0f);
                if (ceiling)
                    Place("Floors/floor_4", structure, new Vector3(v.x, ceilingY, v.y), new Vector3(0f, 180f, 180f));

                // S, N, W, E
                TryWall(structure, set, open, wallNames, ref wi, v, 0, -4, v.x, v.y - 2, 0f);
                TryWall(structure, set, open, wallNames, ref wi, v, 0, 4, v.x, v.y + 2, 180f);
                TryWall(structure, set, open, wallNames, ref wi, v, -4, 0, v.x - 2, v.y, 90f);
                TryWall(structure, set, open, wallNames, ref wi, v, 4, 0, v.x + 2, v.y, 270f);
            }
            return root;
        }

        static void TryWall(Transform parent, HashSet<string> set, HashSet<string> open, string[] wallNames, ref int wi,
            Vector2Int v, int dx, int dz, float ex, float ez, float yaw)
        {
            if (set.Contains((v.x + dx) + "," + (v.y + dz)))
                return; // interior edge
            if (open.Contains(EdgeKey(ex, ez)))
                return;
            if (wallNames.Length == 0)
                return;
            var w = wallNames[wi % wallNames.Length];
            wi++;
            Place("Walls/" + w, parent, ex, 0f, ez, yaw);
        }

        /// <summary>A doorway frame on an edge. open = panels removed (always passable).</summary>
        public static GameObject Door(Transform parent, string doorPrefab, float ex, float ez, float yaw, bool open, string name)
        {
            var go = Place("Doors/" + doorPrefab, parent, new Vector3(ex, 0f, ez), new Vector3(0f, yaw, 0f), 1f, open, name);
            var anim = go.GetComponent<Animator>();
            if (open)
            {
                if (anim != null) anim.enabled = false;
                foreach (Transform c in go.transform)
                    c.gameObject.SetActive(false);
            }
            else
            {
                // Animated panels: keep only lightmap-static so the door can move.
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.ContributeGI);
            }
            return go;
        }

        /// <summary>Disables (not deletes) the existing environment piece standing on an edge at floor level.</summary>
        public static int DisableExistingAt(float ex, float ez, string nameFilter = null)
        {
            var env = GameObject.Find("BREACH_ENVIRONMENT");
            var n = 0;
            foreach (var t in env.GetComponentsInChildren<Transform>(true))
            {
                if (t.parent == null || t.parent.name != "Structure" || !t.gameObject.activeSelf)
                    continue;
                if (t.name.StartsWith("floor"))
                    continue;
                if (nameFilter != null && !t.name.Contains(nameFilter))
                    continue;
                var p = t.position;
                if (Mathf.Abs(p.y) > 0.3f || Mathf.Abs(p.x - ex) > 0.3f || Mathf.Abs(p.z - ez) > 0.3f)
                    continue;
                t.gameObject.SetActive(false);
                n++;
            }
            return n;
        }

        public static GameObject AddLight(Transform parent, string name, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Mixed; // same as the rest of the level (no lightmaps baked: renders realtime)
            return go;
        }

        static string[] Split(string s)
        {
            if (string.IsNullOrEmpty(s))
                return new string[0];
            var parts = s.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < parts.Length; i++)
                parts[i] = parts[i].Trim();
            return parts;
        }
    }
}
#endif
