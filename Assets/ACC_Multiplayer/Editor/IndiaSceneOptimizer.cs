using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.Rendering;

/// <summary>
/// India Open-World Scene Optimizer — one-click "Balanced" mobile optimization.
/// Menu: Tools > India Scene Optimizer
///
/// What it does (all toggleable, all undoable with Ctrl+Z):
///   1. Disables realtime shadow CASTING on STATIC environment renderers
///      (buildings/props/foliage). Dynamic objects (cars/traffic/player) keep
///      their shadows so gameplay still looks right.
///   2. Switches the directional light's Soft shadows -> Hard (cheaper filtering).
///   3. Tunes every Terrain for mobile: higher pixel error (fewer triangles),
///      shorter tree-billboard + detail distances, terrain shadow casting off.
///
/// Run it with the India scene open. Changes apply to the OPEN scene only and
/// must be saved (Ctrl+S) to persist.
/// </summary>
public class IndiaSceneOptimizer : EditorWindow
{
    // ── Options (Balanced defaults) ──────────────────────────────────
    private bool optStaticShadows   = true;
    private bool optLightHardShadow = true;
    private bool optTerrain         = true;

    // Terrain target values
    private float terrainPixelError       = 5f;    // was usually 1 (very dense)
    private float terrainBillboardDist    = 100f;  // was 200
    private float terrainDetailDist       = 120f;  // was 200

    // ── Scan results ─────────────────────────────────────────────────
    private bool   scanned;
    private int    staticCasters, dynamicCasters, terrainCount, softLights;

    private Vector2 scroll;

    [MenuItem("Tools/India Scene Optimizer")]
    public static void Open() => GetWindow<IndiaSceneOptimizer>("India Optimizer");

    private void OnGUI()
    {
        scroll = GUILayout.BeginScrollView(scroll);

        GUILayout.Label("India Scene Optimizer (Balanced)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Open the India scene first, then Scan and Apply.\n" +
            "All changes are undoable with Ctrl+Z. Save the scene (Ctrl+S) to keep them.",
            MessageType.Info);

        GUILayout.Space(6);
        if (GUILayout.Button("Scan Open Scene", GUILayout.Height(30)))
            Scan();

        if (scanned)
        {
            GUILayout.Space(4);
            EditorGUILayout.LabelField("Static shadow-casters (will turn OFF):", staticCasters.ToString());
            EditorGUILayout.LabelField("Dynamic shadow-casters (kept ON):", dynamicCasters.ToString());
            EditorGUILayout.LabelField("Soft directional lights (-> Hard):", softLights.ToString());
            EditorGUILayout.LabelField("Terrains found:", terrainCount.ToString());
        }

        GUILayout.Space(10);
        GUILayout.Label("Options", EditorStyles.boldLabel);
        optStaticShadows   = EditorGUILayout.ToggleLeft(
            "Disable shadow casting on STATIC props (keep dynamic objects)", optStaticShadows);
        optLightHardShadow = EditorGUILayout.ToggleLeft(
            "Directional light: Soft -> Hard shadows", optLightHardShadow);
        optTerrain         = EditorGUILayout.ToggleLeft(
            "Optimize terrains (pixel error / billboard / detail / shadow)", optTerrain);

        if (optTerrain)
        {
            EditorGUI.indentLevel++;
            terrainPixelError    = EditorGUILayout.Slider("Heightmap Pixel Error", terrainPixelError, 1f, 12f);
            terrainBillboardDist = EditorGUILayout.Slider("Tree Billboard Distance", terrainBillboardDist, 40f, 250f);
            terrainDetailDist    = EditorGUILayout.Slider("Detail Object Distance", terrainDetailDist, 40f, 250f);
            EditorGUI.indentLevel--;
        }

        GUILayout.Space(12);
        GUI.backgroundColor = new Color(0.6f, 1f, 0.6f);
        if (GUILayout.Button("APPLY OPTIMIZATION", GUILayout.Height(38)))
            Apply();
        GUI.backgroundColor = Color.white;

        EditorGUILayout.HelpBox("Made a mistake? Press Ctrl+Z to undo everything this applied.", MessageType.None);

        GUILayout.EndScrollView();
    }

    // ─────────────────────────────────────────────────────────────────
    private void Scan()
    {
        staticCasters = dynamicCasters = terrainCount = softLights = 0;

        foreach (var r in GetSceneRenderers())
        {
            if (r is ParticleSystemRenderer) continue;
            if (r.shadowCastingMode == ShadowCastingMode.On ||
                r.shadowCastingMode == ShadowCastingMode.TwoSided)
            {
                if (GameObjectUtility.GetStaticEditorFlags(r.gameObject) != 0) staticCasters++;
                else dynamicCasters++;
            }
        }

        foreach (var l in GetSceneObjects<Light>())
            if (l.type == LightType.Directional && l.shadows == LightShadows.Soft) softLights++;

        terrainCount = GetSceneObjects<Terrain>().Count();
        scanned = true;
    }

    private void Apply()
    {
        int rChanged = 0, lChanged = 0, tChanged = 0;

        if (optStaticShadows)
        {
            foreach (var r in GetSceneRenderers())
            {
                if (r is ParticleSystemRenderer) continue;
                bool casts = r.shadowCastingMode == ShadowCastingMode.On ||
                             r.shadowCastingMode == ShadowCastingMode.TwoSided;
                if (!casts) continue;
                if (GameObjectUtility.GetStaticEditorFlags(r.gameObject) == 0) continue; // keep dynamic

                Undo.RecordObject(r, "India Optimize Shadows");
                r.shadowCastingMode = ShadowCastingMode.Off;
                EditorUtility.SetDirty(r);
                rChanged++;
            }
        }

        if (optLightHardShadow)
        {
            foreach (var l in GetSceneObjects<Light>())
            {
                if (l.type == LightType.Directional && l.shadows == LightShadows.Soft)
                {
                    Undo.RecordObject(l, "India Optimize Light");
                    l.shadows = LightShadows.Hard;
                    EditorUtility.SetDirty(l);
                    lChanged++;
                }
            }
        }

        if (optTerrain)
        {
            foreach (var t in GetSceneObjects<Terrain>())
            {
                Undo.RecordObject(t, "India Optimize Terrain");
                t.heightmapPixelError  = terrainPixelError;
                t.treeBillboardDistance = terrainBillboardDist;
                t.detailObjectDistance  = terrainDetailDist;
                t.shadowCastingMode     = ShadowCastingMode.Off;
                EditorUtility.SetDirty(t);
                tChanged++;
            }
        }

        if (!Application.isPlaying)
            EditorSceneManager.MarkAllScenesDirty();

        Scan(); // refresh numbers
        EditorUtility.DisplayDialog(
            "India Scene Optimized",
            $"Static props shadow OFF: {rChanged}\n" +
            $"Lights Soft->Hard: {lChanged}\n" +
            $"Terrains tuned: {tChanged}\n\n" +
            "Press Ctrl+S to save the scene. Ctrl+Z undoes everything.",
            "OK");
    }

    // ── Helpers ──────────────────────────────────────────────────────
    private static IEnumerable<Renderer> GetSceneRenderers() =>
        GetSceneObjects<Renderer>();

    private static IEnumerable<T> GetSceneObjects<T>() where T : Component
    {
#if UNITY_2023_1_OR_NEWER
        return Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        return Resources.FindObjectsOfTypeAll<T>()
            .Where(c => c.gameObject.scene.IsValid() &&
                        !EditorUtility.IsPersistent(c) &&
                        (c.hideFlags & HideFlags.NotEditable) == 0 &&
                        (c.hideFlags & HideFlags.HideAndDontSave) == 0);
#endif
    }
}
