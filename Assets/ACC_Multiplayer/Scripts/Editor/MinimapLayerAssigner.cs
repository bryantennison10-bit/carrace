#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Editor tool that assigns road / building meshes in the currently open scene to dedicated
/// layers (default "Road" and "Buildings"), so the minimap can render a stylized map that
/// hides terrain and shows clear roads.
///
/// SAFE BY DESIGN:
///  - Runs only in the editor on the open scene (not at runtime), so it never surprises physics.
///  - Dry Run first: reports what it WOULD change without touching anything.
///  - Full Undo support (Ctrl+Z) and a Revert button.
///  - Can skip objects that have Colliders (so it doesn't change a collider's physics layer and
///    break car ground detection / collision matrix).
///
/// Open your Open-World scene, then: Tools > Minimap > Layer Assigner.
/// </summary>
public class MinimapLayerAssigner : EditorWindow
{
    private string roadLayerName = "Road";
    private string buildingLayerName = "Buildings";

    private string roadTags = "Road, Street, Road Side";
    private string roadNameKeywords = "road, street, highway, lane, asphalt, sidewalk, pavement, footpath, crosswalk, junction, intersection";

    private string buildingTags = "Wall";
    private string buildingNameKeywords = "building, house, wall, tower, shop, store, hospital, garage, mall, apartment, office, skyscraper, hut";

    private bool includeChildren = true;
    private bool matchParentNames = true;
    private int parentDepth = 3;
    private bool skipObjectsWithColliders = true;
    private bool processInactive = true;

    private Vector2 scroll;

    [MenuItem("Tools/Minimap/Layer Assigner")]
    public static void Open()
    {
        GetWindow<MinimapLayerAssigner>("Minimap Layers");
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.HelpBox(
            "Assigns road & building meshes in the OPEN scene to dedicated layers so the minimap " +
            "can show a stylized map (hidden terrain, clear roads).\n\n" +
            "1) Open your Open-World scene.\n" +
            "2) Click 'Dry Run' and check the Console counts.\n" +
            "3) Tune the tags/keywords until roads & buildings are captured.\n" +
            "4) Click 'Assign Layers' (Undo-able).\n\n" +
            "After assigning, update the Physics collision matrix / car ground-raycast masks if your " +
            "roads had colliders (keep 'Skip objects with Colliders' ON to avoid this).",
            MessageType.Info);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Target Layers", EditorStyles.boldLabel);
        roadLayerName = EditorGUILayout.TextField("Road Layer", roadLayerName);
        buildingLayerName = EditorGUILayout.TextField("Building Layer", buildingLayerName);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Road Detection", EditorStyles.boldLabel);
        roadTags = EditorGUILayout.TextField("Road Tags", roadTags);
        roadNameKeywords = EditorGUILayout.TextField("Road Name Keywords", roadNameKeywords);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Building Detection", EditorStyles.boldLabel);
        buildingTags = EditorGUILayout.TextField("Building Tags", buildingTags);
        buildingNameKeywords = EditorGUILayout.TextField("Building Name Keywords", buildingNameKeywords);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Options", EditorStyles.boldLabel);
        includeChildren = EditorGUILayout.Toggle("Include Children", includeChildren);
        matchParentNames = EditorGUILayout.Toggle("Match Parent Names", matchParentNames);
        using (new EditorGUI.DisabledScope(!matchParentNames))
        {
            parentDepth = EditorGUILayout.IntSlider("Parent Search Depth", parentDepth, 1, 6);
        }
        skipObjectsWithColliders = EditorGUILayout.Toggle("Skip Objects With Colliders", skipObjectsWithColliders);
        processInactive = EditorGUILayout.Toggle("Include Inactive Objects", processInactive);

        EditorGUILayout.Space();

        if (GUILayout.Button("Dry Run (Report Only)", GUILayout.Height(28)))
        {
            Process(false);
        }

        GUI.backgroundColor = new Color(0.6f, 1f, 0.6f);
        if (GUILayout.Button("Assign Layers", GUILayout.Height(32)))
        {
            Process(true);
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.Space();
        GUI.backgroundColor = new Color(1f, 0.7f, 0.7f);
        if (GUILayout.Button("Revert Matched Objects To 'Default'"))
        {
            Revert();
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.EndScrollView();
    }

    private static HashSet<string> ToSet(string csv)
    {
        var set = new HashSet<string>();
        foreach (string raw in csv.Split(','))
        {
            string t = raw.Trim();
            if (t.Length > 0)
            {
                set.Add(t.ToLowerInvariant());
            }
        }
        return set;
    }

    private void Process(bool apply)
    {
        int roadLayer = LayerMask.NameToLayer(roadLayerName);
        int buildingLayer = LayerMask.NameToLayer(buildingLayerName);
        if (roadLayer < 0 || buildingLayer < 0)
        {
            EditorUtility.DisplayDialog("Minimap Layers",
                $"Layer not found.\nRoad: '{roadLayerName}' ({roadLayer})\nBuilding: '{buildingLayerName}' ({buildingLayer})\n\nCreate them in Project Settings > Tags and Layers.",
                "OK");
            return;
        }

        var roadTagSet = ToSet(roadTags);
        var roadKw = ToSet(roadNameKeywords);
        var buildingTagSet = ToSet(buildingTags);
        var buildingKw = ToSet(buildingNameKeywords);

        Renderer[] renderers = Object.FindObjectsOfType<Renderer>(processInactive);

        int roadCount = 0, buildingCount = 0, skippedColliders = 0;
        var samplesRoad = new List<string>();
        var samplesBuilding = new List<string>();

        if (apply)
        {
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Assign Minimap Map Layers");
        }

        foreach (Renderer r in renderers)
        {
            if (r == null)
            {
                continue;
            }

            GameObject go = r.gameObject;
            int target;

            if (Matches(go, roadTagSet, roadKw))
            {
                target = roadLayer;
            }
            else if (Matches(go, buildingTagSet, buildingKw))
            {
                target = buildingLayer;
            }
            else
            {
                continue;
            }

            if (skipObjectsWithColliders && go.GetComponent<Collider>() != null)
            {
                skippedColliders++;
                continue;
            }

            if (target == roadLayer)
            {
                roadCount++;
                if (samplesRoad.Count < 8) samplesRoad.Add(go.name);
            }
            else
            {
                buildingCount++;
                if (samplesBuilding.Count < 8) samplesBuilding.Add(go.name);
            }

            if (apply)
            {
                AssignLayer(go, target);
            }
        }

        string summary =
            $"[MinimapLayerAssigner] {(apply ? "ASSIGNED" : "DRY RUN")} -> Roads: {roadCount}, Buildings: {buildingCount}" +
            (skipObjectsWithColliders ? $", Skipped (has Collider): {skippedColliders}" : "");
        Debug.Log(summary);
        if (samplesRoad.Count > 0) Debug.Log("  Road samples: " + string.Join(", ", samplesRoad));
        if (samplesBuilding.Count > 0) Debug.Log("  Building samples: " + string.Join(", ", samplesBuilding));

        if (apply)
        {
            MarkOpenScenesDirty();
            EditorUtility.DisplayDialog("Minimap Layers",
                $"Done.\nRoads: {roadCount}\nBuildings: {buildingCount}\nSkipped (Collider): {skippedColliders}\n\nUse Ctrl+Z to undo.",
                "OK");
        }
        else
        {
            EditorUtility.DisplayDialog("Minimap Layers (Dry Run)",
                $"Would assign:\nRoads: {roadCount}\nBuildings: {buildingCount}\nSkipped (Collider): {skippedColliders}\n\nSee Console for sample names. Nothing changed.",
                "OK");
        }
    }

    private bool Matches(GameObject go, HashSet<string> tags, HashSet<string> keywords)
    {
        if (tags.Contains(go.tag.ToLowerInvariant()))
        {
            return true;
        }

        if (NameHasKeyword(go.name, keywords))
        {
            return true;
        }

        if (matchParentNames)
        {
            Transform t = go.transform.parent;
            int depth = 0;
            while (t != null && depth < parentDepth)
            {
                if (NameHasKeyword(t.name, keywords))
                {
                    return true;
                }
                t = t.parent;
                depth++;
            }
        }

        return false;
    }

    private static bool NameHasKeyword(string name, HashSet<string> keywords)
    {
        string n = name.ToLowerInvariant();
        foreach (string kw in keywords)
        {
            if (n.Contains(kw))
            {
                return true;
            }
        }
        return false;
    }

    private void AssignLayer(GameObject go, int layer)
    {
        Undo.RecordObject(go, "Assign Map Layer");
        go.layer = layer;

        if (includeChildren)
        {
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true))
            {
                if (child.gameObject == go)
                {
                    continue;
                }
                if (skipObjectsWithColliders && child.GetComponent<Collider>() != null)
                {
                    continue;
                }
                Undo.RecordObject(child.gameObject, "Assign Map Layer");
                child.gameObject.layer = layer;
            }
        }
    }

    private void Revert()
    {
        int roadLayer = LayerMask.NameToLayer(roadLayerName);
        int buildingLayer = LayerMask.NameToLayer(buildingLayerName);
        int defaultLayer = 0;

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Revert Minimap Map Layers");

        int reverted = 0;
        foreach (Renderer r in Object.FindObjectsOfType<Renderer>(processInactive))
        {
            if (r == null)
            {
                continue;
            }
            GameObject go = r.gameObject;
            if (go.layer == roadLayer || go.layer == buildingLayer)
            {
                Undo.RecordObject(go, "Revert Map Layer");
                go.layer = defaultLayer;
                reverted++;
            }
        }

        MarkOpenScenesDirty();
        Debug.Log($"[MinimapLayerAssigner] Reverted {reverted} objects to 'Default'.");
        EditorUtility.DisplayDialog("Minimap Layers", $"Reverted {reverted} objects to 'Default' layer.", "OK");
    }

    private static void MarkOpenScenesDirty()
    {
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
        {
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetSceneAt(i));
        }
    }
}
#endif
