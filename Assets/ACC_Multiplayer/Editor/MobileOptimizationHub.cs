using UnityEngine;
using UnityEditor;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using UnityEngine.Rendering;

/// <summary>
/// Mobile Optimization Hub — 7 tools in one window.
/// Menu: Tools > Mobile Optimization Hub
/// </summary>
public class MobileOptimizationHub : EditorWindow
{
    // ─────────────────────────────────────────────────────────────────
    // WINDOW
    // ─────────────────────────────────────────────────────────────────

    private int tab = 0;
    private readonly string[] tabs =
        { "Build Size", "Textures", "Audio", "Meshes", "FBX Delete", "Missing Refs", "Cache", "Shadows", "Unused Assets" };

    private Vector2 scroll;

    [MenuItem("Tools/Mobile Optimization Hub")]
    public static void Open() => GetWindow<MobileOptimizationHub>("Mobile Optimization Hub");

    private void OnGUI()
    {
        tab = GUILayout.Toolbar(tab, tabs);
        GUILayout.Space(4);
        scroll = GUILayout.BeginScrollView(scroll);

        switch (tab)
        {
            case 0: DrawBuildSize();    break;
            case 1: DrawTextures();     break;
            case 2: DrawAudio();        break;
            case 3: DrawMeshes();       break;
            case 4: DrawFbxDelete();    break;
            case 5: DrawMissingRefs();  break;
            case 6: DrawCache();        break;
            case 7: DrawShadows();      break;
            case 8: DrawUnusedAssets(); break;
        }

        GUILayout.EndScrollView();
    }

    // ═════════════════════════════════════════════════════════════════
    // 1. BUILD SIZE
    // ═════════════════════════════════════════════════════════════════

    private List<(string path, long bytes)> buildAssets      = new List<(string, long)>();
    private Dictionary<string, long>        buildByType      = new Dictionary<string, long>();
    private bool                            buildScanned     = false;
    private int                             buildTypeIndex   = 0;
    private string                          buildSearch      = "";
    private float                           buildMinSizeMb   = 0f;
    private bool                            buildShowFullPath = true;

    private void DrawBuildSize()
    {
        GUILayout.Label("Build Size Analyzer", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Scans all project assets and shows which types take the most disk space. Read-only — no changes are made.",
            MessageType.Info);

        if (GUILayout.Button("Scan Project Assets", GUILayout.Height(30)))
            ScanBuildSize();

        if (!buildScanned) return;

        GUILayout.Space(6);
        GUILayout.Label("Space by Type", EditorStyles.boldLabel);

        long maxBytes = buildByType.Count > 0 ? buildByType.Values.Max() : 1;
        foreach (var kv in buildByType.OrderByDescending(x => x.Value))
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(kv.Key, GUILayout.Width(100));
            Rect r = GUILayoutUtility.GetRect(0, 18, GUILayout.ExpandWidth(true));
            EditorGUI.ProgressBar(r, (float)kv.Value / maxBytes, FormatBytes(kv.Value));
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(8);

        long total = buildAssets.Sum(a => a.bytes);
        EditorGUILayout.LabelField("Total assets scanned:", $"{buildAssets.Count}  ({FormatBytes(total)})");

        GUILayout.Space(6);
        GUILayout.Label("File List", EditorStyles.boldLabel);

        string[] typeOptions = GetBuildTypeOptions();
        if (buildTypeIndex >= typeOptions.Length)
            buildTypeIndex = 0;

        GUILayout.BeginHorizontal();
        GUILayout.Label("Type", GUILayout.Width(45));
        buildTypeIndex = EditorGUILayout.Popup(buildTypeIndex, typeOptions, GUILayout.Width(150));
        GUILayout.Label("Min MB", GUILayout.Width(50));
        buildMinSizeMb = Mathf.Max(0f, EditorGUILayout.FloatField(buildMinSizeMb, GUILayout.Width(70)));
        GUILayout.Label("Search", GUILayout.Width(50));
        buildSearch = EditorGUILayout.TextField(buildSearch);
        GUILayout.EndHorizontal();

        buildShowFullPath = EditorGUILayout.ToggleLeft("Show full paths", buildShowFullPath);

        string selectedType = typeOptions[buildTypeIndex];
        long minBytes = (long)(buildMinSizeMb * 1024f * 1024f);
        string search = buildSearch.Trim();

        var filteredAssets = buildAssets
            .Where(a => selectedType == "All" || ExtToType(Path.GetExtension(a.path).ToLower()) == selectedType)
            .Where(a => a.bytes >= minBytes)
            .Where(a => string.IsNullOrEmpty(search) || a.path.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)
            .ToList();

        long filteredTotal = filteredAssets.Sum(a => a.bytes);
        EditorGUILayout.LabelField("Showing:", $"{filteredAssets.Count} files  ({FormatBytes(filteredTotal)})");

        foreach (var a in filteredAssets)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(FormatBytes(a.bytes), GUILayout.Width(80));
            string label = buildShowFullPath ? a.path : Path.GetFileName(a.path);
            if (GUILayout.Button(label, EditorStyles.linkLabel))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(a.path));
            GUILayout.EndHorizontal();
        }
    }

    private void ScanBuildSize()
    {
        buildAssets.Clear();
        buildByType.Clear();

        foreach (string path in AssetDatabase.GetAllAssetPaths())
        {
            if (!path.StartsWith("Assets/")) continue;
            string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));
            if (!File.Exists(full)) continue;

            long   size = new FileInfo(full).Length;
            string type = ExtToType(Path.GetExtension(path).ToLower());

            buildAssets.Add((path, size));
            if (!buildByType.ContainsKey(type)) buildByType[type] = 0;
            buildByType[type] += size;
        }

        buildAssets = buildAssets.OrderByDescending(x => x.bytes).ToList();
        buildScanned = true;
    }

    private string[] GetBuildTypeOptions()
    {
        return new[] { "All" }
            .Concat(buildByType.Keys.OrderBy(k => k))
            .ToArray();
    }

    private static string ExtToType(string ext)
    {
        switch (ext)
        {
            case ".png": case ".jpg": case ".jpeg": case ".psd":
            case ".tga": case ".bmp": case ".exr":  case ".hdr":
            case ".tif": case ".tiff": case ".webp":               return "Textures";
            case ".mp3": case ".wav": case ".ogg":
            case ".aif": case ".aiff":                           return "Audio";
            case ".fbx": case ".obj": case ".blend":
            case ".dae": case ".3ds": case ".gltf": case ".glb":  return "Meshes";
            case ".cs":                                          return "Scripts";
            case ".unity":                                       return "Scenes";
            case ".prefab":                                      return "Prefabs";
            case ".mat":                                         return "Materials";
            case ".shader": case ".shadergraph":                 return "Shaders";
            case ".ttf": case ".otf":                            return "Fonts";
            default:                                             return "Other";
        }
    }

    // ═════════════════════════════════════════════════════════════════
    // 2. TEXTURES
    // ═════════════════════════════════════════════════════════════════

    private class TexIssue
    {
        public string         path;
        public string         issue;
        public TextureImporter importer;
        public bool           selected;
    }

    private List<TexIssue> texIssues  = new List<TexIssue>();
    private bool           texScanned = false;
    private readonly List<string> textureRepairPaths = new List<string>();

    private void DrawTextures()
    {
        GUILayout.Label("Texture Optimizer", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Finds textures with sub-optimal import settings for mobile.\n" +
            "Changes only import settings — original source files are never touched.",
            MessageType.Info);

        DrawTextureRepairDropBox();

        if (GUILayout.Button("Scan Textures", GUILayout.Height(30)))
            ScanTextures();

        if (!texScanned) return;

        if (texIssues.Count == 0)
        {
            EditorGUILayout.HelpBox("No issues found!", MessageType.None);
            return;
        }

        GUILayout.Label($"Found {texIssues.Count} issues:", EditorStyles.boldLabel);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Select All"))   texIssues.ForEach(t => t.selected = true);
        if (GUILayout.Button("Deselect All")) texIssues.ForEach(t => t.selected = false);
        int sel = texIssues.Count(t => t.selected);
        if (sel > 0 && GUILayout.Button($"Fix Selected ({sel})", GUILayout.Width(160)))
            FixSelectedTextures();
        GUILayout.EndHorizontal();

        GUILayout.Space(4);
        foreach (var issue in texIssues)
        {
            GUILayout.BeginHorizontal();
            issue.selected = GUILayout.Toggle(issue.selected, "", GUILayout.Width(20));
            if (GUILayout.Button(Path.GetFileName(issue.path), EditorStyles.linkLabel, GUILayout.Width(200)))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(issue.path));
            GUILayout.Label(issue.issue, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
        }
    }

    private void ScanTextures()
    {
        texIssues.Clear();
        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets" });

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;

            TextureImporterPlatformSettings android = imp.GetPlatformTextureSettings("Android");

            if (!android.overridden || android.format == TextureImporterFormat.Automatic)
                texIssues.Add(new TexIssue { path = path, issue = "No Android override — not using ASTC", importer = imp });

            if (imp.isReadable)
                texIssues.Add(new TexIssue { path = path, issue = "Read/Write enabled — doubles GPU memory", importer = imp });

            if (imp.textureType == TextureImporterType.Sprite && imp.mipmapEnabled)
                texIssues.Add(new TexIssue { path = path, issue = "UI Sprite with Mipmaps ON — wasted memory", importer = imp });

            if (imp.maxTextureSize > 2048)
                texIssues.Add(new TexIssue { path = path, issue = $"Max size {imp.maxTextureSize} — consider 2048 max for mobile", importer = imp });
        }

        texScanned = true;
    }

    private void FixSelectedTextures()
    {
        int count = 0;
        foreach (var group in texIssues.Where(t => t.selected).GroupBy(t => t.path))
        {
            TextureImporter imp     = group.First().importer;
            bool            changed = false;

            foreach (var issue in group)
            {
                if (issue.issue.Contains("Read/Write"))
                {
                    imp.isReadable = false;
                    changed = true;
                }
                if (issue.issue.Contains("Mipmaps"))
                {
                    imp.mipmapEnabled = false;
                    changed = true;
                }
                if (issue.issue.Contains("ASTC"))
                {
                    var s = new TextureImporterPlatformSettings
                    {
                        name             = "Android",
                        overridden       = true,
                        maxTextureSize   = Mathf.Min(imp.maxTextureSize, 2048),
                        format           = TextureImporterFormat.ASTC_6x6,
                        compressionQuality = (int)TextureCompressionQuality.Normal
                    };
                    imp.SetPlatformTextureSettings(s);
                    changed = true;
                }
            }

            if (changed) { imp.SaveAndReimport(); count++; }
        }

        EditorUtility.DisplayDialog("Done", $"Fixed {count} textures.", "OK");
        ScanTextures();
    }

    private void DrawTextureRepairDropBox()
    {
        GUILayout.Space(6);
        GUILayout.Label("Repair Affected Textures", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Drop textures/sprites here if compression made them invisible. Repair removes mobile platform overrides, disables forced compression, keeps alpha visible, and reapplies safe import settings.",
            MessageType.Info);

        Rect dropRect = GUILayoutUtility.GetRect(0, 54, GUILayout.ExpandWidth(true));
        GUI.Box(dropRect, "Drag affected textures here");
        HandleTextureRepairDragAndDrop(dropRect);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Selected Textures", GUILayout.Height(24)))
            AddSelectedTexturesToRepairList();

        GUI.enabled = textureRepairPaths.Count > 0;
        if (GUILayout.Button("Clear", GUILayout.Height(24), GUILayout.Width(70)))
            textureRepairPaths.Clear();
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        if (textureRepairPaths.Count == 0) return;

        int missingCount = textureRepairPaths.Count(p => AssetImporter.GetAtPath(p) as TextureImporter == null);
        EditorGUILayout.LabelField("Queued:", $"{textureRepairPaths.Count} textures");
        if (missingCount > 0)
            EditorGUILayout.HelpBox($"{missingCount} queued paths are no longer valid textures.", MessageType.Warning);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button($"Repair Dropped Textures ({textureRepairPaths.Count})", GUILayout.Height(28)))
            RepairQueuedTextures();
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Relink Queued Textures To Selected Material/Object", GUILayout.Height(28)))
            RelinkQueuedTexturesToSelection();
        GUILayout.EndHorizontal();

        GUILayout.Space(3);
        foreach (string path in textureRepairPaths.ToList())
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("X", GUILayout.Width(24)))
            {
                textureRepairPaths.Remove(path);
                GUILayout.EndHorizontal();
                continue;
            }

            if (GUILayout.Button(path, EditorStyles.linkLabel))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path));
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(8);
    }

    private void HandleTextureRepairDragAndDrop(Rect dropRect)
    {
        Event evt = Event.current;
        if (!dropRect.Contains(evt.mousePosition)) return;

        if (evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform)
        {
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (evt.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                foreach (UnityEngine.Object obj in DragAndDrop.objectReferences)
                    AddTextureToRepairList(AssetDatabase.GetAssetPath(obj));
            }

            evt.Use();
        }
    }

    private void AddSelectedTexturesToRepairList()
    {
        foreach (UnityEngine.Object obj in Selection.objects)
            AddTextureToRepairList(AssetDatabase.GetAssetPath(obj));
    }

    private void AddTextureToRepairList(string path)
    {
        path = NormalizeAssetPath(path);
        if (string.IsNullOrEmpty(path)) return;

        if (AssetDatabase.IsValidFolder(path))
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { path }))
                AddTextureToRepairList(AssetDatabase.GUIDToAssetPath(guid));
            return;
        }

        if (AssetImporter.GetAtPath(path) as TextureImporter == null) return;
        if (!textureRepairPaths.Contains(path))
            textureRepairPaths.Add(path);
    }

    private void RepairQueuedTextures()
    {
        int repaired = 0;
        foreach (string path in textureRepairPaths.ToList())
        {
            TextureImporter imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;

            imp.ClearPlatformTextureSettings("Android");
            imp.ClearPlatformTextureSettings("iPhone");
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.crunchedCompression = false;
            imp.isReadable = false;
            imp.maxTextureSize = Mathf.Max(imp.maxTextureSize, 2048);

            if (imp.textureType == TextureImporterType.Sprite)
            {
                imp.mipmapEnabled = false;
                imp.alphaIsTransparency = true;
            }
            else if (imp.textureType != TextureImporterType.NormalMap)
            {
                imp.alphaIsTransparency = true;
            }

            imp.SaveAndReimport();
            repaired++;
        }

        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("Done", $"Repaired {repaired} textures.", "OK");
        if (texScanned) ScanTextures();
    }

    // ═════════════════════════════════════════════════════════════════
    private void RelinkQueuedTexturesToSelection()
    {
        List<Texture> textures = textureRepairPaths
            .Select(path => AssetDatabase.LoadAssetAtPath<Texture>(path))
            .Where(t => t != null)
            .ToList();

        if (textures.Count == 0)
        {
            EditorUtility.DisplayDialog("No Textures", "Add affected textures to the repair queue first.", "OK");
            return;
        }

        List<Material> materials = GetSelectedMaterialsForRelink();
        if (materials.Count == 0)
        {
            EditorUtility.DisplayDialog("No Materials", "Select the white material or the affected GameObject/model in the Scene/Project, then run relink.", "OK");
            return;
        }

        int relinked = 0;
        foreach (Material mat in materials)
        {
            Texture match = FindBestTextureMatch(mat, textures);
            if (match == null) continue;

            Undo.RecordObject(mat, "Relink Material Texture");
            SetMaterialMainTexture(mat, match);
            EditorUtility.SetDirty(mat);
            relinked++;
        }

        AssetDatabase.SaveAssets();
        EditorUtility.DisplayDialog("Done", $"Relinked {relinked} materials.", "OK");
    }

    private static List<Material> GetSelectedMaterialsForRelink()
    {
        List<Material> materials = new List<Material>();
        foreach (UnityEngine.Object obj in Selection.objects)
        {
            if (obj is Material material)
            {
                AddUniqueMaterial(materials, material);
                continue;
            }

            if (obj is GameObject go)
            {
                foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
                    foreach (Material mat in renderer.sharedMaterials)
                        AddUniqueMaterial(materials, mat);
            }
        }

        return materials;
    }

    private static void AddUniqueMaterial(List<Material> materials, Material material)
    {
        if (material != null && !materials.Contains(material))
            materials.Add(material);
    }

    private static Texture FindBestTextureMatch(Material mat, List<Texture> textures)
    {
        if (textures.Count == 1)
            return textures[0];

        string materialName = NormalizeMatchName(mat.name);
        Texture best = textures.FirstOrDefault(t =>
        {
            string textureName = NormalizeMatchName(t.name);
            return materialName.Contains(textureName) || textureName.Contains(materialName);
        });

        if (best != null)
            return best;

        return textures
            .OrderByDescending(t => SharedPrefixLength(materialName, NormalizeMatchName(t.name)))
            .FirstOrDefault();
    }

    private static void SetMaterialMainTexture(Material mat, Texture texture)
    {
        if (mat.HasProperty("_BaseMap"))
            mat.SetTexture("_BaseMap", texture);
        if (mat.HasProperty("_MainTex"))
            mat.SetTexture("_MainTex", texture);

        if (mat.HasProperty("_BaseColor"))
            mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color"))
            mat.SetColor("_Color", Color.white);
    }

    private static string NormalizeMatchName(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return new string(value.ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
    }

    private static int SharedPrefixLength(string a, string b)
    {
        int length = Mathf.Min(a.Length, b.Length);
        int count = 0;
        for (int i = 0; i < length; i++)
        {
            if (a[i] != b[i]) break;
            count++;
        }

        return count;
    }

    // 3. AUDIO
    // ═════════════════════════════════════════════════════════════════

    private class AudioIssue
    {
        public string        path;
        public string        issue;
        public AudioImporter importer;
        public bool          selected;
    }

    private List<AudioIssue> audioIssues  = new List<AudioIssue>();
    private bool             audioScanned = false;

    private void DrawAudio()
    {
        GUILayout.Label("Audio Optimizer", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Finds audio clips not using mobile-friendly compression.\n" +
            "Changes only import settings — original audio files are never touched.",
            MessageType.Info);

        if (GUILayout.Button("Scan Audio", GUILayout.Height(30)))
            ScanAudio();

        if (!audioScanned) return;

        if (audioIssues.Count == 0)
        {
            EditorGUILayout.HelpBox("No issues found!", MessageType.None);
            return;
        }

        GUILayout.Label($"Found {audioIssues.Count} issues:", EditorStyles.boldLabel);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Select All"))   audioIssues.ForEach(a => a.selected = true);
        if (GUILayout.Button("Deselect All")) audioIssues.ForEach(a => a.selected = false);
        int sel = audioIssues.Count(a => a.selected);
        if (sel > 0 && GUILayout.Button($"Fix Selected ({sel})", GUILayout.Width(160)))
            FixSelectedAudio();
        GUILayout.EndHorizontal();

        GUILayout.Space(4);
        foreach (var issue in audioIssues)
        {
            GUILayout.BeginHorizontal();
            issue.selected = GUILayout.Toggle(issue.selected, "", GUILayout.Width(20));
            if (GUILayout.Button(Path.GetFileName(issue.path), EditorStyles.linkLabel, GUILayout.Width(200)))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(issue.path));
            GUILayout.Label(issue.issue, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
        }
    }

    private void ScanAudio()
    {
        audioIssues.Clear();
        string[] guids = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets" });

        foreach (string guid in guids)
        {
            string        path = AssetDatabase.GUIDToAssetPath(guid);
            AudioImporter imp  = AssetImporter.GetAtPath(path) as AudioImporter;
            if (imp == null) continue;

            AudioImporterSampleSettings s = imp.defaultSampleSettings;

            if (s.compressionFormat == AudioCompressionFormat.PCM)
                audioIssues.Add(new AudioIssue { path = path, issue = "PCM (uncompressed) — use Vorbis to save 60-80% size", importer = imp });

            if (s.loadType == AudioClipLoadType.DecompressOnLoad)
                audioIssues.Add(new AudioIssue { path = path, issue = "DecompressOnLoad — use CompressedInMemory for SFX", importer = imp });

            if (s.compressionFormat == AudioCompressionFormat.Vorbis && s.quality > 0.7f)
                audioIssues.Add(new AudioIssue { path = path, issue = $"Vorbis quality {s.quality * 100:F0}% — 50-60% is fine for mobile", importer = imp });

            string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", path));
            if (!imp.forceToMono && File.Exists(full) && new FileInfo(full).Length > 500 * 1024)
                audioIssues.Add(new AudioIssue { path = path, issue = "Stereo file > 500 KB — ForceToMono halves size for music", importer = imp });
        }

        audioScanned = true;
    }

    private void FixSelectedAudio()
    {
        int count = 0;
        foreach (var group in audioIssues.Where(a => a.selected).GroupBy(a => a.path))
        {
            AudioImporter              imp     = group.First().importer;
            AudioImporterSampleSettings s      = imp.defaultSampleSettings;
            bool                        changed = false;

            foreach (var issue in group)
            {
                if (issue.issue.Contains("PCM"))
                {
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality           = 0.6f;
                    changed             = true;
                }
                if (issue.issue.Contains("DecompressOnLoad"))
                {
                    s.loadType = AudioClipLoadType.CompressedInMemory;
                    changed    = true;
                }
                if (issue.issue.Contains("quality"))
                {
                    s.quality = 0.6f;
                    changed   = true;
                }
                if (issue.issue.Contains("Stereo"))
                {
                    imp.forceToMono = true;
                    changed         = true;
                }
            }

            if (changed) { imp.defaultSampleSettings = s; imp.SaveAndReimport(); count++; }
        }

        EditorUtility.DisplayDialog("Done", $"Fixed {count} audio clips.", "OK");
        ScanAudio();
    }

    // ═════════════════════════════════════════════════════════════════
    // 4. MESHES
    // ═════════════════════════════════════════════════════════════════

    private class MeshIssue
    {
        public string        path;
        public string        issue;
        public ModelImporter importer;
        public bool          selected;
    }

    private List<MeshIssue> meshIssues  = new List<MeshIssue>();
    private bool            meshScanned = false;
    private readonly List<string> meshRepairPaths = new List<string>();

    private void DrawMeshes()
    {
        GUILayout.Label("Mesh Optimizer", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Finds 3D models with Read/Write enabled or no compression.\n" +
            "Changes only import settings — mesh source files are untouched.",
            MessageType.Info);

        DrawMeshCompressionRepairBox();

        if (GUILayout.Button("Scan Meshes", GUILayout.Height(30)))
            ScanMeshes();

        if (!meshScanned) return;

        if (meshIssues.Count == 0)
        {
            EditorGUILayout.HelpBox("No issues found!", MessageType.None);
            return;
        }

        GUILayout.Label($"Found {meshIssues.Count} issues:", EditorStyles.boldLabel);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Select All"))   meshIssues.ForEach(m => m.selected = true);
        if (GUILayout.Button("Deselect All")) meshIssues.ForEach(m => m.selected = false);
        int sel = meshIssues.Count(m => m.selected);
        if (sel > 0 && GUILayout.Button($"Fix Selected ({sel})", GUILayout.Width(160)))
            FixSelectedMeshes();
        GUILayout.EndHorizontal();

        GUILayout.Space(4);
        foreach (var issue in meshIssues)
        {
            GUILayout.BeginHorizontal();
            issue.selected = GUILayout.Toggle(issue.selected, "", GUILayout.Width(20));
            if (GUILayout.Button(Path.GetFileName(issue.path), EditorStyles.linkLabel, GUILayout.Width(200)))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(issue.path));
            GUILayout.Label(issue.issue, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
        }
    }

    private void ScanMeshes()
    {
        meshIssues.Clear();
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { "Assets" });

        foreach (string guid in guids)
        {
            string       path = AssetDatabase.GUIDToAssetPath(guid);
            ModelImporter imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) continue;

            if (imp.isReadable)
                meshIssues.Add(new MeshIssue { path = path, issue = "Read/Write enabled — doubles RAM usage, disable if not modifying at runtime", importer = imp });

            if (imp.meshCompression == ModelImporterMeshCompression.Off)
                meshIssues.Add(new MeshIssue { path = path, issue = "Mesh compression Off — Low compression saves 20-30% GPU memory", importer = imp });
        }

        meshScanned = true;
    }

    private void FixSelectedMeshes()
    {
        int count = 0;
        foreach (var group in meshIssues.Where(m => m.selected).GroupBy(m => m.path))
        {
            ModelImporter imp     = group.First().importer;
            bool          changed = false;

            foreach (var issue in group)
            {
                if (issue.issue.Contains("Read/Write"))   { imp.isReadable        = false;                                   changed = true; }
                if (issue.issue.Contains("compression"))  { imp.meshCompression   = ModelImporterMeshCompression.Low;         changed = true; }
            }

            if (changed) { imp.SaveAndReimport(); count++; }
        }

        EditorUtility.DisplayDialog("Done", $"Fixed {count} models.", "OK");
        ScanMeshes();
    }

    private void DrawMeshCompressionRepairBox()
    {
        GUILayout.Space(6);
        GUILayout.Label("Repair Compressed FBX / Models", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Drop models here if mesh compression caused missing or broken-looking textures. Repair sets Mesh Compression back to Off and reimports the model.",
            MessageType.Warning);

        Rect dropRect = GUILayoutUtility.GetRect(0, 54, GUILayout.ExpandWidth(true));
        GUI.Box(dropRect, "Drag affected FBX/model files here");
        HandleMeshRepairDragAndDrop(dropRect);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Add Selected Models", GUILayout.Height(24)))
            AddSelectedModelsToRepairList();

        GUI.enabled = meshRepairPaths.Count > 0;
        if (GUILayout.Button("Clear", GUILayout.Height(24), GUILayout.Width(70)))
            meshRepairPaths.Clear();
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        if (meshRepairPaths.Count == 0) return;

        EditorGUILayout.LabelField("Queued:", $"{meshRepairPaths.Count} models");
        if (GUILayout.Button($"Repair Model Compression ({meshRepairPaths.Count})", GUILayout.Height(28)))
            RepairQueuedMeshCompression();

        GUILayout.Space(3);
        foreach (string path in meshRepairPaths.ToList())
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("X", GUILayout.Width(24)))
            {
                meshRepairPaths.Remove(path);
                GUILayout.EndHorizontal();
                continue;
            }

            if (GUILayout.Button(path, EditorStyles.linkLabel))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(path));
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(8);
    }

    private void HandleMeshRepairDragAndDrop(Rect dropRect)
    {
        Event evt = Event.current;
        if (!dropRect.Contains(evt.mousePosition)) return;

        if (evt.type == EventType.DragUpdated || evt.type == EventType.DragPerform)
        {
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (evt.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                foreach (UnityEngine.Object obj in DragAndDrop.objectReferences)
                    AddModelToRepairList(AssetDatabase.GetAssetPath(obj));
            }

            evt.Use();
        }
    }

    private void AddSelectedModelsToRepairList()
    {
        foreach (UnityEngine.Object obj in Selection.objects)
            AddModelToRepairList(AssetDatabase.GetAssetPath(obj));
    }

    private void AddModelToRepairList(string path)
    {
        path = NormalizeAssetPath(path);
        if (string.IsNullOrEmpty(path)) return;

        if (AssetDatabase.IsValidFolder(path))
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { path }))
                AddModelToRepairList(AssetDatabase.GUIDToAssetPath(guid));
            return;
        }

        if (AssetImporter.GetAtPath(path) as ModelImporter == null) return;
        if (!meshRepairPaths.Contains(path))
            meshRepairPaths.Add(path);
    }

    private void RepairQueuedMeshCompression()
    {
        int repaired = 0;
        foreach (string path in meshRepairPaths.ToList())
        {
            ModelImporter imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) continue;

            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.SaveAndReimport();
            repaired++;
        }

        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("Done", $"Repaired compression on {repaired} models.", "OK");
        if (meshScanned) ScanMeshes();
    }

    // ═════════════════════════════════════════════════════════════════
    // 5. FBX DELETE
    // ═════════════════════════════════════════════════════════════════

    private class FbxDeleteEntry
    {
        public string path;
        public string type;
        public long bytes;
        public bool selected;
    }

    private UnityEngine.Object fbxDeleteModel;
    private readonly List<FbxDeleteEntry> fbxDeleteEntries = new List<FbxDeleteEntry>();
    private bool fbxDeleteScanned = false;

    private void DrawFbxDelete()
    {
        GUILayout.Label("FBX + Related Asset Delete", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Select an FBX/model asset, then scan to list the model plus related external materials and textures found through Unity dependencies. Review the list before deleting.",
            MessageType.Warning);

        EditorGUI.BeginChangeCheck();
        fbxDeleteModel = EditorGUILayout.ObjectField("FBX / Model", fbxDeleteModel, typeof(UnityEngine.Object), false);
        if (EditorGUI.EndChangeCheck())
        {
            fbxDeleteEntries.Clear();
            fbxDeleteScanned = false;
        }

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Scan Related Assets", GUILayout.Height(28)))
            ScanFbxDeleteAssets();

        GUI.enabled = fbxDeleteEntries.Count > 0;
        if (GUILayout.Button("Select All", GUILayout.Height(28), GUILayout.Width(90)))
            fbxDeleteEntries.ForEach(e => e.selected = true);
        if (GUILayout.Button("Deselect All", GUILayout.Height(28), GUILayout.Width(100)))
            fbxDeleteEntries.ForEach(e => e.selected = false);
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        if (!fbxDeleteScanned) return;

        if (fbxDeleteEntries.Count == 0)
        {
            EditorGUILayout.HelpBox("No related external materials or textures found for this model.", MessageType.None);
            return;
        }

        int selectedCount = fbxDeleteEntries.Count(e => e.selected);
        long selectedBytes = fbxDeleteEntries.Where(e => e.selected).Sum(e => e.bytes);
        EditorGUILayout.LabelField("Selected:", $"{selectedCount} files  ({FormatBytes(selectedBytes)})");

        GUI.enabled = selectedCount > 0;
        if (GUILayout.Button($"Delete Selected ({selectedCount})", GUILayout.Height(30)))
            DeleteSelectedFbxRelatedAssets();
        GUI.enabled = true;

        GUILayout.Space(4);
        foreach (var entry in fbxDeleteEntries.OrderBy(e => e.type).ThenByDescending(e => e.bytes))
        {
            GUILayout.BeginHorizontal();
            entry.selected = GUILayout.Toggle(entry.selected, "", GUILayout.Width(22));
            GUILayout.Label(entry.type, GUILayout.Width(70));
            GUILayout.Label(FormatBytes(entry.bytes), GUILayout.Width(80));
            if (GUILayout.Button(entry.path, EditorStyles.linkLabel))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(entry.path));
            GUILayout.EndHorizontal();
        }
    }

    private void ScanFbxDeleteAssets()
    {
        fbxDeleteEntries.Clear();
        fbxDeleteScanned = true;

        string modelPath = NormalizeAssetPath(AssetDatabase.GetAssetPath(fbxDeleteModel));
        if (string.IsNullOrEmpty(modelPath) || !IsModelAssetPath(modelPath))
        {
            EditorUtility.DisplayDialog("Select Model", "Please select an FBX/model asset from the Project window.", "OK");
            return;
        }

        AddFbxDeleteEntry(modelPath, "Model");

        foreach (string dependency in AssetDatabase.GetDependencies(modelPath, true))
        {
            string path = NormalizeAssetPath(dependency);
            if (path == modelPath || !path.StartsWith("Assets/") || !File.Exists(AssetPathToFullPath(path)))
                continue;

            string type = GetFbxRelatedAssetType(path);
            if (type == null) continue;

            AddFbxDeleteEntry(path, type);
        }
    }

    private void AddFbxDeleteEntry(string path, string type)
    {
        if (fbxDeleteEntries.Any(e => e.path == path)) return;

        string fullPath = AssetPathToFullPath(path);
        long bytes = File.Exists(fullPath) ? new FileInfo(fullPath).Length : 0;
        fbxDeleteEntries.Add(new FbxDeleteEntry
        {
            path = path,
            type = type,
            bytes = bytes,
            selected = true
        });
    }

    private void DeleteSelectedFbxRelatedAssets()
    {
        var selected = fbxDeleteEntries.Where(e => e.selected).ToList();
        if (selected.Count == 0) return;

        string preview = string.Join("\n", selected.Take(12).Select(e => e.path).ToArray());
        if (selected.Count > 12)
            preview += $"\n...and {selected.Count - 12} more";

        if (!EditorUtility.DisplayDialog(
                "Delete FBX related assets?",
                $"Delete {selected.Count} selected files from the project?\n\n{preview}\n\nThis cannot be undone from Unity.",
                "Delete", "Cancel"))
            return;

        int deleted = 0;
        foreach (var entry in selected)
        {
            if (AssetDatabase.DeleteAsset(entry.path)) deleted++;
            else Debug.LogWarning($"[FBXDelete] Could not delete {entry.path}");
        }

        AssetDatabase.Refresh();
        fbxDeleteEntries.RemoveAll(e => selected.Any(s => s.path == e.path));
        EditorUtility.DisplayDialog("Done", $"Deleted {deleted} assets.", "OK");
    }

    private static bool IsModelAssetPath(string path)
    {
        string ext = Path.GetExtension(path).ToLower();
        return ext == ".fbx" || ext == ".obj" || ext == ".blend" || ext == ".dae" || ext == ".3ds" || ext == ".gltf" || ext == ".glb";
    }

    private static string GetFbxRelatedAssetType(string path)
    {
        Type assetType = AssetDatabase.GetMainAssetTypeAtPath(path);
        if (assetType != null && (assetType == typeof(Material) || assetType.IsSubclassOf(typeof(Material))))
            return "Material";

        if (assetType != null && (assetType == typeof(Texture) || assetType.IsSubclassOf(typeof(Texture))))
            return "Texture";

        string extType = ExtToType(Path.GetExtension(path).ToLower());
        if (extType == "Textures") return "Texture";
        if (extType == "Materials") return "Material";
        return null;
    }

    // 6. MISSING REFERENCES

    private class MissingRef
    {
        public string     context;
        public GameObject go;
    }

    private List<MissingRef> missingRefs    = new List<MissingRef>();
    private bool             missingScanned = false;

    private void DrawMissingRefs()
    {
        GUILayout.Label("Missing Reference Finder", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Scans the current open scene for missing scripts and broken object references.\n" +
            "Read-only — highlights objects only, nothing is deleted.",
            MessageType.Info);

        if (GUILayout.Button("Scan Current Scene", GUILayout.Height(30)))
            ScanMissingRefs();

        if (!missingScanned) return;

        if (missingRefs.Count == 0)
        {
            EditorGUILayout.HelpBox("No missing references found!", MessageType.None);
            return;
        }

        GUILayout.Label($"Found {missingRefs.Count} issues:", EditorStyles.boldLabel);

        foreach (var r in missingRefs)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Ping", GUILayout.Width(50)) && r.go != null)
            {
                Selection.activeGameObject = r.go;
                EditorGUIUtility.PingObject(r.go);
            }
            GUILayout.Label(r.context, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
        }
    }

    private void ScanMissingRefs()
    {
        missingRefs.Clear();

        foreach (GameObject go in FindObjectsOfType<GameObject>())
        {
            foreach (Component comp in go.GetComponents<Component>())
            {
                if (comp == null)
                {
                    missingRefs.Add(new MissingRef
                    {
                        context = $"{HierarchyPath(go)} — Missing Script",
                        go      = go
                    });
                    continue;
                }

                SerializedObject   so = new SerializedObject(comp);
                SerializedProperty sp = so.GetIterator();
                while (sp.NextVisible(true))
                {
                    if (sp.propertyType == SerializedPropertyType.ObjectReference &&
                        sp.objectReferenceValue == null &&
                        sp.objectReferenceInstanceIDValue != 0)
                    {
                        missingRefs.Add(new MissingRef
                        {
                            context = $"{HierarchyPath(go)} [{comp.GetType().Name}] → {sp.displayName}",
                            go      = go
                        });
                    }
                }
            }
        }

        missingScanned = true;
    }

    private static string HierarchyPath(GameObject go)
    {
        string    path = go.name;
        Transform t    = go.transform.parent;
        int       depth = 0;
        while (t != null && depth < 5) { path = t.name + "/" + path; t = t.parent; depth++; }
        return path;
    }

    // ═════════════════════════════════════════════════════════════════
    // 6. CACHE CLEANER
    // ═════════════════════════════════════════════════════════════════

    private long shaderCacheSize = -1;
    private long tempSize        = -1;

    private void DrawCache()
    {
        GUILayout.Label("Cache Cleaner", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Deletes Unity's auto-regenerated cache folders.\n" +
            "Unity rebuilds them automatically — no project data is lost.",
            MessageType.Warning);

        if (GUILayout.Button("Check Cache Sizes", GUILayout.Height(30)))
            CheckCacheSizes();

        if (shaderCacheSize < 0) return;

        GUILayout.Space(6);
        DrawCacheRow("Library/ShaderCache",
            Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ShaderCache")),
            shaderCacheSize);
        DrawCacheRow("Temp",
            Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp")),
            tempSize);
    }

    private void DrawCacheRow(string label, string fullPath, long size)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label,          GUILayout.Width(200));
        GUILayout.Label(FormatBytes(size), GUILayout.Width(90));

        GUI.enabled = Directory.Exists(fullPath) && size > 0;
        if (GUILayout.Button("Delete", GUILayout.Width(70)))
        {
            if (EditorUtility.DisplayDialog(
                    "Confirm Delete",
                    $"Delete {label}?\nUnity will rebuild it automatically on next use.",
                    "Delete", "Cancel"))
            {
                Directory.Delete(fullPath, true);
                CheckCacheSizes();
                EditorUtility.DisplayDialog("Done", $"{label} deleted successfully.", "OK");
            }
        }
        GUI.enabled = true;
        GUILayout.EndHorizontal();
    }

    private void CheckCacheSizes()
    {
        shaderCacheSize = DirSize(Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/ShaderCache")));
        tempSize        = DirSize(Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp")));
    }

    private static long DirSize(string path)
    {
        if (!Directory.Exists(path)) return 0;
        return Directory.GetFiles(path, "*", SearchOption.AllDirectories)
                        .Sum(f => new FileInfo(f).Length);
    }

    // ═════════════════════════════════════════════════════════════════
    // 7. SCENE SHADOW TOOL
    // ═════════════════════════════════════════════════════════════════

    private class ShadowEntry
    {
        public Renderer renderer;
        public bool     selected;
    }

    private List<ShadowEntry> shadowEntries = new List<ShadowEntry>();
    private bool              shadowScanned = false;
    private string            shadowFilter  = "";

    private void DrawShadows()
    {
        GUILayout.Label("Scene Shadow Tool", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Scan the scene, check the rows you want, then press Enable/Disable on Selected.\n" +
            "All changes are fully undoable (Ctrl+Z).",
            MessageType.Info);

        // ── TOP BUTTONS ────────────────────────────────────────────
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Scan Scene", GUILayout.Height(28)))
            ScanShadows();

        GUI.enabled = shadowScanned && shadowEntries.Count > 0;
        if (GUILayout.Button("Enable All",  GUILayout.Height(28))) SetAllShadows(ShadowCastingMode.On);
        if (GUILayout.Button("Disable All", GUILayout.Height(28))) SetAllShadows(ShadowCastingMode.Off);
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        if (!shadowScanned || shadowEntries.Count == 0) return;

        // ── FILTER ────────────────────────────────────────────────
        GUILayout.Space(4);
        shadowFilter = EditorGUILayout.TextField("Filter by name:", shadowFilter);
        GUILayout.Space(4);

        var filtered = string.IsNullOrEmpty(shadowFilter)
            ? shadowEntries
            : shadowEntries.Where(e => e.renderer != null &&
                e.renderer.name.ToLower().Contains(shadowFilter.ToLower())).ToList();

        // ── SELECT ALL / DESELECT ALL + ACTION BUTTONS ────────────
        int selCount = filtered.Count(e => e.selected);
        GUILayout.BeginHorizontal();
        GUILayout.Label($"{filtered.Count} shown  |  {selCount} checked", EditorStyles.miniLabel, GUILayout.ExpandWidth(true));
        if (GUILayout.Button("Check All",   GUILayout.Width(80))) filtered.ForEach(e => e.selected = true);
        if (GUILayout.Button("Uncheck All", GUILayout.Width(80))) filtered.ForEach(e => e.selected = false);
        GUILayout.EndHorizontal();

        GUILayout.Space(2);
        GUI.enabled = selCount > 0;
        GUILayout.BeginHorizontal();
        if (GUILayout.Button($"Enable Shadows on Checked ({selCount})",  GUILayout.Height(28)))
            SetCheckedShadows(filtered, ShadowCastingMode.On);
        if (GUILayout.Button($"Disable Shadows on Checked ({selCount})", GUILayout.Height(28)))
            SetCheckedShadows(filtered, ShadowCastingMode.Off);
        GUILayout.EndHorizontal();
        GUI.enabled = true;

        GUILayout.Space(4);

        // ── HEADER ────────────────────────────────────────────────
        GUILayout.BeginHorizontal();
        GUILayout.Label("✓",            EditorStyles.boldLabel, GUILayout.Width(22));
        GUILayout.Label("",             GUILayout.Width(44));
        GUILayout.Label("Name",         EditorStyles.boldLabel, GUILayout.Width(190));
        GUILayout.Label("Cast Shadows", EditorStyles.boldLabel, GUILayout.Width(130));
        GUILayout.Label("Receive",      EditorStyles.boldLabel, GUILayout.Width(60));
        GUILayout.EndHorizontal();

        // ── ROWS ──────────────────────────────────────────────────
        foreach (var entry in filtered)
        {
            if (entry.renderer == null) continue;

            GUILayout.BeginHorizontal();

            entry.selected = GUILayout.Toggle(entry.selected, "", GUILayout.Width(22));

            if (GUILayout.Button("Ping", GUILayout.Width(44)))
            {
                Selection.activeGameObject = entry.renderer.gameObject;
                EditorGUIUtility.PingObject(entry.renderer.gameObject);
            }

            GUILayout.Label(entry.renderer.name, GUILayout.Width(190));

            EditorGUI.BeginChangeCheck();
            ShadowCastingMode newMode = (ShadowCastingMode)EditorGUILayout.EnumPopup(
                entry.renderer.shadowCastingMode, GUILayout.Width(130));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(entry.renderer, "Change Shadow Cast Mode");
                entry.renderer.shadowCastingMode = newMode;
                EditorUtility.SetDirty(entry.renderer);
            }

            EditorGUI.BeginChangeCheck();
            bool newRecv = GUILayout.Toggle(entry.renderer.receiveShadows, "", GUILayout.Width(20));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(entry.renderer, "Toggle Receive Shadows");
                entry.renderer.receiveShadows = newRecv;
                EditorUtility.SetDirty(entry.renderer);
            }

            GUILayout.EndHorizontal();
        }
    }

    private void ScanShadows()
    {
        shadowEntries = FindObjectsOfType<Renderer>()
            .Where(r => r is MeshRenderer || r is SkinnedMeshRenderer)
            .Select(r => new ShadowEntry { renderer = r, selected = false })
            .ToList();
        shadowScanned = true;
    }

    private void SetCheckedShadows(List<ShadowEntry> entries, ShadowCastingMode mode)
    {
        Renderer[] targets = entries.Where(e => e.selected && e.renderer != null)
                                    .Select(e => e.renderer).ToArray();
        if (targets.Length == 0) return;
        Undo.RecordObjects(targets.Cast<UnityEngine.Object>().ToArray(), "Set Shadow Mode on Checked");
        foreach (Renderer r in targets) { r.shadowCastingMode = mode; EditorUtility.SetDirty(r); }
    }

    private void SetAllShadows(ShadowCastingMode mode)
    {
        Renderer[] valid = shadowEntries.Where(e => e.renderer != null)
                                        .Select(e => e.renderer).ToArray();
        Undo.RecordObjects(valid.Cast<UnityEngine.Object>().ToArray(), "Set All Shadow Modes");
        foreach (Renderer r in valid) { r.shadowCastingMode = mode; EditorUtility.SetDirty(r); }
    }

    // ═════════════════════════════════════════════════════════════════
    // HELPERS
    // ═════════════════════════════════════════════════════════════════

    // =========================================================================
    // 8. UNUSED ASSET FINDER
    // =========================================================================

    private class UnusedAssetEntry
    {
        public string path;
        public string type;
        public long bytes;
        public bool selected;
        public string duplicateNote;
    }

    [Serializable]
    private class QuarantineManifest
    {
        public List<QuarantineRecord> records = new List<QuarantineRecord>();
    }

    [Serializable]
    private class QuarantineRecord
    {
        public string originalPath;
        public string quarantinedPath;
    }

    private class QuarantinedAssetEntry
    {
        public string originalPath;
        public string quarantinedPath;
        public long bytes;
        public bool selected;
    }

    private readonly List<UnusedAssetEntry> unusedAssets = new List<UnusedAssetEntry>();
    private readonly List<QuarantinedAssetEntry> quarantinedAssets = new List<QuarantinedAssetEntry>();
    private bool unusedScanned = false;

    // Roots (what's "used")
    private bool unusedIncludeAllScenes = true;
    private bool unusedBuildScenesOnly = false;
    private bool unusedIncludeCarPrefabs = true;
    private bool unusedIncludeAllPrefabs = false;
    private bool unusedIncludeScriptableObjects = true;
    private bool unusedIncludeAddressables = true;
    private bool unusedIncludeAddressableEntries = true;

    // Folder protection (granular)
    private bool unusedProtectResources = true;
    private bool unusedProtectStreamingAssets = true;
    private bool unusedProtectAddressablesData = true;
    private bool unusedProtectEditor = true;
    private bool unusedProtectGizmos = true;
    private bool unusedProtectPlugins = true;

    // Aggressive controls
    private bool unusedAggressiveMode = false;
    private bool unusedIterativePrune = true;
    private bool unusedIncludeAssetFiles = false;
    private bool unusedIncludeAnimationsAndControllers = true;
    private bool unusedIncludeShaderAssets = false;
    private bool unusedIncludeTerrainAssets = true;
    private bool unusedShowOnlyOverMb = false;
    private float unusedMinSizeMb = 0f;
    private string unusedExtraProtectedPaths = "";

    // Folder breakdown
    private bool unusedShowFolderBreakdown = true;
    private Vector2 unusedFolderBreakdownScroll;

    private string unusedFilter = "";
    private const string UnusedQuarantineFolder = "Assets/_UnusedAssetQuarantine";
    private const string QuarantineManifestPath = UnusedQuarantineFolder + "/quarantine_manifest.json";

    private void DrawUnusedAssets()
    {
        GUILayout.Label("Unused Asset Finder (Aggressive)", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Finds assets that are NOT dependencies of your build roots.\n" +
            "Aggressive Mode = only scenes in Build Settings + Addressable entries count as 'used'. Everything else (other scenes, demo prefabs, orphan .anim/.controller/.mat, etc.) becomes a candidate.\n" +
            "Always Quarantine first — it moves files to Assets/_UnusedAssetQuarantine. Build the player, smoke-test, then delete.",
            MessageType.Warning);

        DrawQuarantineRestoreSection();

        GUILayout.Space(8);
        GUILayout.BeginHorizontal();
        GUILayout.Label("Aggressiveness preset:", EditorStyles.boldLabel, GUILayout.Width(160));
        if (GUILayout.Button("Conservative (safe)", GUILayout.Height(22)))
            ApplyUnusedPreset(false);
        if (GUILayout.Button("AGGRESSIVE (build-only)", GUILayout.Height(22)))
            ApplyUnusedPreset(true);
        GUILayout.EndHorizontal();

        unusedAggressiveMode = EditorGUILayout.ToggleLeft(
            "Aggressive mode hint enabled (visual only — toggles below are the source of truth)",
            unusedAggressiveMode);

        GUILayout.Space(6);
        GUILayout.Label("Dependency roots to PROTECT (assets reachable from these survive)", EditorStyles.boldLabel);
        unusedBuildScenesOnly = EditorGUILayout.ToggleLeft("Use Build Settings scenes ONLY (recommended for shipping)", unusedBuildScenesOnly);
        GUI.enabled = !unusedBuildScenesOnly;
        unusedIncludeAllScenes = EditorGUILayout.ToggleLeft("Protect every scene under Assets/ (conservative)", unusedIncludeAllScenes);
        GUI.enabled = true;
        unusedIncludeCarPrefabs = EditorGUILayout.ToggleLeft("Protect car prefabs (paths/filenames containing 'car')", unusedIncludeCarPrefabs);
        unusedIncludeAllPrefabs = EditorGUILayout.ToggleLeft("Protect ALL prefabs (very conservative)", unusedIncludeAllPrefabs);
        unusedIncludeScriptableObjects = EditorGUILayout.ToggleLeft("Protect every ScriptableObject .asset file", unusedIncludeScriptableObjects);
        unusedIncludeAddressables = EditorGUILayout.ToggleLeft("Protect Addressables data folder (settings/groups files)", unusedIncludeAddressables);
        unusedIncludeAddressableEntries = EditorGUILayout.ToggleLeft("Protect every asset registered in Addressable groups (RECOMMENDED)", unusedIncludeAddressableEntries);

        GUILayout.Space(6);
        GUILayout.Label("Folder protection (uncheck to let the scanner reach inside)", EditorStyles.boldLabel);
        unusedProtectResources = EditorGUILayout.ToggleLeft("Protect /Resources/ folders (ships unconditionally)", unusedProtectResources);
        unusedProtectStreamingAssets = EditorGUILayout.ToggleLeft("Protect Assets/StreamingAssets/", unusedProtectStreamingAssets);
        unusedProtectAddressablesData = EditorGUILayout.ToggleLeft("Protect Assets/AddressableAssetsData/", unusedProtectAddressablesData);
        unusedProtectEditor = EditorGUILayout.ToggleLeft("Protect /Editor/ folders (editor-only, never ships)", unusedProtectEditor);
        unusedProtectGizmos = EditorGUILayout.ToggleLeft("Protect /Gizmos/ folders", unusedProtectGizmos);
        unusedProtectPlugins = EditorGUILayout.ToggleLeft("Protect /Plugins/ folders (native libs)", unusedProtectPlugins);

        GUILayout.Space(6);
        GUILayout.Label("Candidate extension set", EditorStyles.boldLabel);
        unusedIncludeAssetFiles = EditorGUILayout.ToggleLeft("Include orphan .asset files (ScriptableObjects, presets, lighting data)", unusedIncludeAssetFiles);
        unusedIncludeAnimationsAndControllers = EditorGUILayout.ToggleLeft("Include .anim, .controller, .overrideController, .mask, .playable, .signal, .timeline", unusedIncludeAnimationsAndControllers);
        unusedIncludeShaderAssets = EditorGUILayout.ToggleLeft("Include .shadergraph, .shadersubgraph, .compute (risky — may break runtime if wrong)", unusedIncludeShaderAssets);
        unusedIncludeTerrainAssets = EditorGUILayout.ToggleLeft("Include .terrainlayer, .cubemap, .physicMaterial, .spriteatlas, .flare, .guiskin, .lighting", unusedIncludeTerrainAssets);

        GUILayout.Space(6);
        unusedIterativePrune = EditorGUILayout.ToggleLeft(
            "Iterative pruning — if an asset is only referenced by other unused assets, it also becomes unused (catches orphan chains)",
            unusedIterativePrune);

        unusedShowOnlyOverMb = EditorGUILayout.ToggleLeft("Output filter: only show candidates over X MB", unusedShowOnlyOverMb);
        if (unusedShowOnlyOverMb)
            unusedMinSizeMb = Mathf.Max(0f, EditorGUILayout.FloatField("    Minimum size (MB)", unusedMinSizeMb));

        GUILayout.Space(4);
        GUILayout.Label("Extra protected paths (one per line — asset paths or folder prefixes under Assets/)", EditorStyles.miniBoldLabel);
        unusedExtraProtectedPaths = EditorGUILayout.TextArea(unusedExtraProtectedPaths, GUILayout.MinHeight(40));

        GUILayout.Space(6);
        if (GUILayout.Button("Scan Unused Assets", GUILayout.Height(32)))
            ScanUnusedAssets();

        if (!unusedScanned) return;

        var visibleAll = unusedShowOnlyOverMb
            ? unusedAssets.Where(a => a.bytes >= (long)(unusedMinSizeMb * 1024f * 1024f)).ToList()
            : new List<UnusedAssetEntry>(unusedAssets);

        long totalBytes = visibleAll.Sum(a => a.bytes);
        GUILayout.Space(6);
        EditorGUILayout.LabelField("Unused candidates:", $"{visibleAll.Count} ({FormatBytes(totalBytes)})");

        if (unusedShowFolderBreakdown && visibleAll.Count > 0)
            DrawUnusedFolderBreakdown(visibleAll);

        unusedShowFolderBreakdown = EditorGUILayout.ToggleLeft("Show top-folder breakdown", unusedShowFolderBreakdown);

        unusedFilter = EditorGUILayout.TextField("Filter:", unusedFilter);
        var filtered = string.IsNullOrEmpty(unusedFilter)
            ? visibleAll
            : visibleAll.Where(a => a.path.ToLower().Contains(unusedFilter.ToLower()) ||
                                    a.type.ToLower().Contains(unusedFilter.ToLower())).ToList();
        filtered = filtered.OrderByDescending(a => a.bytes).ThenBy(a => a.path).ToList();

        int selected = filtered.Count(a => a.selected);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Select Shown")) filtered.ForEach(a => a.selected = true);
        if (GUILayout.Button("Deselect Shown")) filtered.ForEach(a => a.selected = false);
        if (GUILayout.Button("Select Top 100 by size")) {
            filtered.ForEach(a => a.selected = false);
            foreach (var e in filtered.Take(100)) e.selected = true;
        }
        if (GUILayout.Button("Export CSV"))
            ExportUnusedCsv(filtered);
        GUI.enabled = selected > 0;
        if (GUILayout.Button($"Quarantine Selected ({selected})", GUILayout.Width(190)))
            QuarantineSelectedUnusedAssets(filtered);
        if (GUILayout.Button($"Delete Selected ({selected})", GUILayout.Width(160)))
            DeleteSelectedUnusedAssets(filtered);
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        if (visibleAll.Count == 0)
        {
            EditorGUILayout.HelpBox("No unused candidates found with the current settings.", MessageType.None);
            return;
        }

        GUILayout.Space(4);
        GUILayout.BeginHorizontal();
        GUILayout.Label("", GUILayout.Width(22));
        GUILayout.Label("Size", EditorStyles.boldLabel, GUILayout.Width(80));
        GUILayout.Label("Type", EditorStyles.boldLabel, GUILayout.Width(90));
        GUILayout.Label("Asset", EditorStyles.boldLabel, GUILayout.ExpandWidth(true));
        GUILayout.EndHorizontal();

        foreach (var entry in filtered.Take(500))
        {
            GUILayout.BeginHorizontal();
            entry.selected = GUILayout.Toggle(entry.selected, "", GUILayout.Width(22));
            GUILayout.Label(FormatBytes(entry.bytes), GUILayout.Width(80));
            GUILayout.Label(entry.type, GUILayout.Width(90));
            string label = string.IsNullOrEmpty(entry.duplicateNote)
                ? entry.path
                : $"{entry.path}  ({entry.duplicateNote})";
            if (GUILayout.Button(label, EditorStyles.linkLabel))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(entry.path));
            GUILayout.EndHorizontal();
        }

        if (filtered.Count > 500)
            EditorGUILayout.HelpBox($"Showing first 500 of {filtered.Count} filtered results. Use the filter or 'Min MB' to narrow the list.", MessageType.Info);
    }

    private void ApplyUnusedPreset(bool aggressive)
    {
        if (aggressive)
        {
            unusedAggressiveMode = true;
            unusedBuildScenesOnly = true;
            unusedIncludeAllScenes = false;
            unusedIncludeCarPrefabs = false;
            unusedIncludeAllPrefabs = false;
            unusedIncludeScriptableObjects = false;
            unusedIncludeAddressables = true;
            unusedIncludeAddressableEntries = true;
            unusedProtectResources = true;
            unusedProtectStreamingAssets = true;
            unusedProtectAddressablesData = true;
            unusedProtectEditor = true;
            unusedProtectGizmos = true;
            unusedProtectPlugins = true;
            unusedIterativePrune = true;
            unusedIncludeAssetFiles = true;
            unusedIncludeAnimationsAndControllers = true;
            unusedIncludeShaderAssets = false;
            unusedIncludeTerrainAssets = true;
        }
        else
        {
            unusedAggressiveMode = false;
            unusedBuildScenesOnly = false;
            unusedIncludeAllScenes = true;
            unusedIncludeCarPrefabs = true;
            unusedIncludeAllPrefabs = false;
            unusedIncludeScriptableObjects = true;
            unusedIncludeAddressables = true;
            unusedIncludeAddressableEntries = true;
            unusedProtectResources = true;
            unusedProtectStreamingAssets = true;
            unusedProtectAddressablesData = true;
            unusedProtectEditor = true;
            unusedProtectGizmos = true;
            unusedProtectPlugins = true;
            unusedIterativePrune = false;
            unusedIncludeAssetFiles = false;
            unusedIncludeAnimationsAndControllers = false;
            unusedIncludeShaderAssets = false;
            unusedIncludeTerrainAssets = false;
        }
    }

    private void DrawUnusedFolderBreakdown(List<UnusedAssetEntry> entries)
    {
        var byTopFolder = entries
            .GroupBy(a => GetTopAssetFolder(a.path))
            .Select(g => new { Folder = g.Key, Bytes = g.Sum(x => x.bytes), Count = g.Count() })
            .OrderByDescending(x => x.Bytes)
            .Take(15)
            .ToList();

        if (byTopFolder.Count == 0) return;

        GUILayout.Space(4);
        GUILayout.Label("Unused size by top-level Assets/ folder (top 15)", EditorStyles.boldLabel);
        long max = byTopFolder.Max(x => x.Bytes);
        unusedFolderBreakdownScroll = GUILayout.BeginScrollView(unusedFolderBreakdownScroll, GUILayout.MaxHeight(220));
        foreach (var row in byTopFolder)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(row.Folder, GUILayout.Width(220));
            Rect r = GUILayoutUtility.GetRect(0, 18, GUILayout.ExpandWidth(true));
            EditorGUI.ProgressBar(r, max == 0 ? 0 : (float)row.Bytes / max, $"{FormatBytes(row.Bytes)}  ·  {row.Count} files");
            GUILayout.EndHorizontal();
        }
        GUILayout.EndScrollView();
    }

    private static string GetTopAssetFolder(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith("Assets/")) return "Assets";
        int slash = assetPath.IndexOf('/', "Assets/".Length);
        return slash < 0 ? assetPath : assetPath.Substring(0, slash);
    }

    private void ExportUnusedCsv(List<UnusedAssetEntry> entries)
    {
        string path = EditorUtility.SaveFilePanel("Export Unused Assets CSV", Application.dataPath, "unused_assets.csv", "csv");
        if (string.IsNullOrEmpty(path)) return;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Path,Type,Bytes,SizeHuman,DuplicateNote");
        foreach (var e in entries)
            sb.AppendLine($"\"{e.path}\",{e.type},{e.bytes},{FormatBytes(e.bytes)},\"{e.duplicateNote}\"");

        File.WriteAllText(path, sb.ToString());
        EditorUtility.DisplayDialog("Exported", $"Wrote {entries.Count} rows to:\n{path}", "OK");
    }

    private void DrawQuarantineRestoreSection()
    {
        GUILayout.Label("Quarantine / Restore", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Quarantine is a safe holding folder, not a permanent delete. Restore moves assets back to their original paths using the manifest created during quarantine.",
            MessageType.Info);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Refresh Quarantine List", GUILayout.Height(24)))
            ScanQuarantinedAssets();

        GUI.enabled = quarantinedAssets.Count > 0;
        int selected = quarantinedAssets.Count(a => a.selected);
        if (GUILayout.Button("Select All Quarantined", GUILayout.Height(24)))
            quarantinedAssets.ForEach(a => a.selected = true);
        if (GUILayout.Button("Deselect", GUILayout.Height(24)))
            quarantinedAssets.ForEach(a => a.selected = false);
        GUI.enabled = true;
        GUILayout.EndHorizontal();

        if (quarantinedAssets.Count == 0)
        {
            if (AssetDatabase.IsValidFolder(UnusedQuarantineFolder))
                ScanQuarantinedAssets();

            if (quarantinedAssets.Count == 0)
            {
                EditorGUILayout.LabelField("No quarantined assets found.", EditorStyles.miniLabel);
                return;
            }
        }

        selected = quarantinedAssets.Count(a => a.selected);
        GUI.enabled = selected > 0;
        if (GUILayout.Button($"Restore Selected ({selected})", GUILayout.Height(28)))
            RestoreSelectedQuarantinedAssets();
        GUI.enabled = true;

        foreach (var entry in quarantinedAssets.OrderByDescending(a => a.bytes).Take(100))
        {
            GUILayout.BeginHorizontal();
            entry.selected = GUILayout.Toggle(entry.selected, "", GUILayout.Width(22));
            GUILayout.Label(FormatBytes(entry.bytes), GUILayout.Width(80));
            if (GUILayout.Button(Path.GetFileName(entry.quarantinedPath), EditorStyles.linkLabel, GUILayout.Width(180)))
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(entry.quarantinedPath));
            GUILayout.Label($"-> {entry.originalPath}", EditorStyles.miniLabel, GUILayout.ExpandWidth(true));
            GUILayout.EndHorizontal();
        }

        if (quarantinedAssets.Count > 100)
            EditorGUILayout.HelpBox($"Showing first 100 of {quarantinedAssets.Count} quarantined assets.", MessageType.Info);
    }

    private void ScanUnusedAssets()
    {
        unusedAssets.Clear();
        EditorUtility.DisplayProgressBar("Unused Asset Finder", "Collecting dependency roots...", 0f);

        try
        {
            List<string> roots = CollectUnusedScanRoots();
            HashSet<string> used = new HashSet<string>();

            for (int i = 0; i < roots.Count; i++)
            {
                if (i % 25 == 0)
                    EditorUtility.DisplayProgressBar("Unused Asset Finder", $"Scanning dependencies {i + 1}/{roots.Count}", roots.Count == 0 ? 1f : (float)i / roots.Count);

                foreach (string dep in AssetDatabase.GetDependencies(roots[i], true))
                    used.Add(NormalizeAssetPath(dep));
            }

            foreach (string protectedPath in GetAlwaysProtectedPaths())
                used.Add(NormalizeAssetPath(protectedPath));

            HashSet<string> extraProtected = ParseExtraProtectedPaths();

            string[] allPaths = AssetDatabase.GetAllAssetPaths();
            List<UnusedAssetEntry> candidates = new List<UnusedAssetEntry>();
            for (int i = 0; i < allPaths.Length; i++)
            {
                if (i % 200 == 0)
                    EditorUtility.DisplayProgressBar("Unused Asset Finder", $"Checking assets {i + 1}/{allPaths.Length}", allPaths.Length == 0 ? 1f : (float)i / allPaths.Length);

                string path = NormalizeAssetPath(allPaths[i]);
                if (!IsUnusedCandidate(path)) continue;
                if (used.Contains(path)) continue;
                if (IsProtectedByFolder(path)) continue;
                if (IsExtraProtected(path, extraProtected)) continue;

                string full = AssetPathToFullPath(path);
                if (!File.Exists(full)) continue;

                candidates.Add(new UnusedAssetEntry
                {
                    path = path,
                    type = ExtToType(Path.GetExtension(path).ToLower()),
                    bytes = new FileInfo(full).Length,
                    selected = false
                });
            }

            if (unusedIterativePrune && candidates.Count > 0)
            {
                EditorUtility.DisplayProgressBar("Unused Asset Finder", "Iterative pruning (orphan chains)...", 0.95f);
                IterativelyExpandUnused(candidates, used, extraProtected);
            }

            unusedAssets.AddRange(candidates);

            MarkDuplicateUnusedAssets();
            unusedAssets.Sort((a, b) => b.bytes.CompareTo(a.bytes));
            unusedScanned = true;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
    }

    // After the first pass, walk EVERY asset's dependency list. If an asset's
    // ONLY incoming references come from the unused-set, it's also unused.
    // Repeat until the set stabilizes.
    private void IterativelyExpandUnused(List<UnusedAssetEntry> candidates, HashSet<string> usedFromRoots, HashSet<string> extraProtected)
    {
        HashSet<string> unusedSet = new HashSet<string>(candidates.Select(c => c.path));

        // Build reverse map: asset -> list of "live" assets that reference it.
        // "Live" = asset that is in the used set OR not currently in unusedSet.
        string[] allPaths = AssetDatabase.GetAllAssetPaths();
        Dictionary<string, HashSet<string>> incoming = new Dictionary<string, HashSet<string>>();
        for (int i = 0; i < allPaths.Length; i++)
        {
            string source = NormalizeAssetPath(allPaths[i]);
            if (!source.StartsWith("Assets/")) continue;
            if (source.StartsWith(UnusedQuarantineFolder + "/")) continue;

            foreach (string dep in AssetDatabase.GetDependencies(source, false))
            {
                string d = NormalizeAssetPath(dep);
                if (d == source) continue;
                if (!d.StartsWith("Assets/")) continue;
                if (!incoming.TryGetValue(d, out var set))
                {
                    set = new HashSet<string>();
                    incoming[d] = set;
                }
                set.Add(source);
            }
        }

        bool changed = true;
        int passes = 0;
        while (changed && passes < 6)
        {
            changed = false;
            passes++;
            foreach (string assetPath in incoming.Keys.ToList())
            {
                if (unusedSet.Contains(assetPath)) continue;
                if (!IsUnusedCandidate(assetPath)) continue;
                if (IsProtectedByFolder(assetPath)) continue;
                if (IsExtraProtected(assetPath, extraProtected)) continue;
                if (usedFromRoots.Contains(assetPath)) continue;

                var sources = incoming[assetPath];
                bool allUnused = sources.Count > 0 && sources.All(s => unusedSet.Contains(s));
                if (!allUnused) continue;

                string full = AssetPathToFullPath(assetPath);
                if (!File.Exists(full)) continue;

                candidates.Add(new UnusedAssetEntry
                {
                    path = assetPath,
                    type = ExtToType(Path.GetExtension(assetPath).ToLower()) + "*",
                    bytes = new FileInfo(full).Length,
                    selected = false
                });
                unusedSet.Add(assetPath);
                changed = true;
            }
        }
    }

    private HashSet<string> ParseExtraProtectedPaths()
    {
        HashSet<string> set = new HashSet<string>();
        if (string.IsNullOrEmpty(unusedExtraProtectedPaths)) return set;
        foreach (string raw in unusedExtraProtectedPaths.Split('\n'))
        {
            string t = raw.Trim().TrimEnd('\r').Trim('"');
            if (string.IsNullOrEmpty(t)) continue;
            t = NormalizeAssetPath(t);
            if (t.StartsWith("Assets/")) set.Add(t);
        }
        return set;
    }

    private static bool IsExtraProtected(string path, HashSet<string> extras)
    {
        if (extras.Count == 0) return false;
        foreach (string e in extras)
        {
            if (string.IsNullOrEmpty(e)) continue;
            if (path == e) return true;
            if (e.EndsWith("/") && path.StartsWith(e)) return true;
            if (path.StartsWith(e + "/")) return true;
        }
        return false;
    }

    private List<string> CollectUnusedScanRoots()
    {
        HashSet<string> roots = new HashSet<string>();

        if (unusedBuildScenesOnly)
        {
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.enabled && !string.IsNullOrEmpty(scene.path))
                    roots.Add(NormalizeAssetPath(scene.path));
            }
        }
        else if (unusedIncludeAllScenes)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
                roots.Add(NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(guid)));
        }

        if (unusedIncludeCarPrefabs)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(guid));
                string lower = path.ToLower();
                if (lower.Contains("/car") || lower.Contains("carprefab") || lower.Contains("car_prefab") || Path.GetFileNameWithoutExtension(lower).Contains("car"))
                    roots.Add(path);
            }
        }

        if (unusedIncludeAllPrefabs)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
                roots.Add(NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(guid)));
        }

        if (unusedIncludeScriptableObjects)
        {
            foreach (string path in AssetDatabase.GetAllAssetPaths())
            {
                string normalized = NormalizeAssetPath(path);
                if (normalized.StartsWith("Assets/") && Path.GetExtension(normalized).ToLower() == ".asset")
                    roots.Add(normalized);
            }
        }

        if (unusedIncludeAddressables)
        {
            foreach (string path in AssetDatabase.GetAllAssetPaths())
            {
                string normalized = NormalizeAssetPath(path);
                if (normalized.StartsWith("Assets/AddressableAssetsData/"))
                    roots.Add(normalized);
            }
        }

        if (unusedIncludeAddressableEntries)
            AddAddressableEntryRoots(roots);

        // /Resources/ and StreamingAssets always become roots when their folder
        // protection is on — every file in them ships and so it (and its dependencies)
        // must survive.
        if (unusedProtectResources || unusedProtectStreamingAssets)
        {
            foreach (string path in AssetDatabase.GetAllAssetPaths())
            {
                string normalized = NormalizeAssetPath(path);
                if (unusedProtectResources && normalized.Contains("/Resources/")) roots.Add(normalized);
                if (unusedProtectStreamingAssets && normalized.StartsWith("Assets/StreamingAssets/")) roots.Add(normalized);
            }
        }

        return roots.Where(p => !string.IsNullOrEmpty(p) && File.Exists(AssetPathToFullPath(p))).ToList();
    }

    private static void AddAddressableEntryRoots(HashSet<string> roots)
    {
        try
        {
            Type defaultObjType = Type.GetType("UnityEditor.AddressableAssets.AddressableAssetSettingsDefaultObject, Unity.Addressables.Editor");
            if (defaultObjType == null) return;
            PropertyInfo settingsProp = defaultObjType.GetProperty("Settings", BindingFlags.Public | BindingFlags.Static);
            object settings = settingsProp?.GetValue(null);
            if (settings == null) return;

            PropertyInfo groupsProp = settings.GetType().GetProperty("groups");
            var groups = groupsProp?.GetValue(settings) as System.Collections.IEnumerable;
            if (groups == null) return;

            foreach (object group in groups)
            {
                if (group == null) continue;
                PropertyInfo entriesProp = group.GetType().GetProperty("entries");
                var entries = entriesProp?.GetValue(group) as System.Collections.IEnumerable;
                if (entries == null) continue;

                foreach (object entry in entries)
                {
                    if (entry == null) continue;
                    PropertyInfo apProp = entry.GetType().GetProperty("AssetPath");
                    string p = apProp?.GetValue(entry) as string;
                    if (!string.IsNullOrEmpty(p) && p.StartsWith("Assets/"))
                        roots.Add(NormalizeAssetPath(p));
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[UnusedAssetFinder] Addressable entry root scan skipped: {ex.Message}");
        }
    }

    private IEnumerable<string> GetAlwaysProtectedPaths()
    {
        foreach (string path in AssetDatabase.GetAllAssetPaths())
        {
            string normalized = NormalizeAssetPath(path);
            if (!normalized.StartsWith("Assets/")) continue;

            // Always-on hard protections — the project would not compile/run without these.
            if (normalized.EndsWith(".cs")) yield return normalized;
            if (normalized.EndsWith(".asmdef") || normalized.EndsWith(".asmref")) yield return normalized;
            if (normalized.EndsWith(".dll")) yield return normalized;
            if (normalized.EndsWith(".rsp")) yield return normalized;

            // Shaders and fonts: very high blast-radius if mis-deleted; protect by default.
            if (normalized.EndsWith(".shader")) yield return normalized;
            if (!unusedIncludeShaderAssets && (normalized.EndsWith(".shadergraph") || normalized.EndsWith(".shadersubgraph") || normalized.EndsWith(".compute")))
                yield return normalized;
            if (normalized.EndsWith(".ttf") || normalized.EndsWith(".otf")) yield return normalized;

            // Editor tooling folder — never ships, must keep so the hub itself survives.
            if (normalized.StartsWith("Assets/ACC_Multiplayer/Editor/")) yield return normalized;
        }
    }

    private static bool IsUnusedCandidate(string path)
    {
        if (!path.StartsWith("Assets/")) return false;
        if (path.StartsWith(UnusedQuarantineFolder + "/")) return false;
        return InstanceHasSupportedUnusedExtension(path);
    }

    // Wrapper around the instance check so static helpers can call it from a static context.
    private static bool InstanceHasSupportedUnusedExtension(string path)
    {
        var window = Resources.FindObjectsOfTypeAll<MobileOptimizationHub>().FirstOrDefault();
        return window != null
            ? window.HasSupportedUnusedExtension(path)
            : DefaultSupportedUnusedExtension(path);
    }

    private bool HasSupportedUnusedExtension(string path)
    {
        string ext = Path.GetExtension(path).ToLower();
        switch (ext)
        {
            // Textures
            case ".png": case ".jpg": case ".jpeg": case ".psd":
            case ".tga": case ".bmp": case ".exr": case ".hdr":
            case ".tif": case ".tiff": case ".webp": case ".gif":
            // Models
            case ".fbx": case ".obj": case ".blend": case ".dae": case ".3ds":
            case ".gltf": case ".glb": case ".ply": case ".stl":
            // Audio
            case ".mp3": case ".wav": case ".ogg": case ".aif": case ".aiff":
            // Video
            case ".mp4": case ".mov": case ".webm": case ".avi": case ".mkv":
            // Common authored content
            case ".mat":
            case ".prefab":
                return true;
        }

        if (unusedIncludeAssetFiles && ext == ".asset") return true;

        if (unusedIncludeAnimationsAndControllers)
        {
            switch (ext)
            {
                case ".anim": case ".controller": case ".overridecontroller":
                case ".mask": case ".playable": case ".signal": case ".asset.timeline":
                    return true;
            }
        }

        if (unusedIncludeShaderAssets)
        {
            switch (ext)
            {
                case ".shadergraph": case ".shadersubgraph": case ".compute":
                    return true;
            }
        }

        if (unusedIncludeTerrainAssets)
        {
            switch (ext)
            {
                case ".terrainlayer": case ".cubemap": case ".physicmaterial":
                case ".physicsmaterial2d": case ".spriteatlas": case ".spriteatlasv2":
                case ".flare": case ".guiskin": case ".lighting": case ".terraindata":
                    return true;
            }
        }

        return false;
    }

    private static bool DefaultSupportedUnusedExtension(string path)
    {
        string ext = Path.GetExtension(path).ToLower();
        switch (ext)
        {
            case ".png": case ".jpg": case ".jpeg": case ".psd":
            case ".tga": case ".bmp": case ".exr": case ".hdr":
            case ".mat":
            case ".fbx": case ".obj": case ".blend": case ".dae": case ".3ds":
            case ".prefab":
            case ".mp3": case ".wav": case ".ogg": case ".aif": case ".aiff":
                return true;
            default:
                return false;
        }
    }

    private bool IsProtectedByFolder(string path)
    {
        if (unusedProtectEditor && path.Contains("/Editor/")) return true;
        if (unusedProtectGizmos && path.Contains("/Gizmos/")) return true;
        if (unusedProtectPlugins && path.Contains("/Plugins/")) return true;
        if (unusedProtectResources && path.Contains("/Resources/")) return true;
        if (unusedProtectStreamingAssets && path.StartsWith("Assets/StreamingAssets/")) return true;
        if (unusedProtectAddressablesData && path.StartsWith("Assets/AddressableAssetsData/")) return true;
        return false;
    }

    private void MarkDuplicateUnusedAssets()
    {
        var hashGroups = unusedAssets
            .Where(a => a.bytes > 0 && File.Exists(AssetPathToFullPath(a.path)))
            .GroupBy(a => $"{a.type}:{a.bytes}:{ComputeFileHash(AssetPathToFullPath(a.path))}")
            .Where(g => g.Count() > 1);

        int groupIndex = 1;
        foreach (var group in hashGroups)
        {
            foreach (var entry in group)
                entry.duplicateNote = $"duplicate group {groupIndex}";
            groupIndex++;
        }
    }

    private void ScanQuarantinedAssets()
    {
        quarantinedAssets.Clear();
        QuarantineManifest manifest = LoadQuarantineManifest();

        foreach (var record in manifest.records)
        {
            if (string.IsNullOrEmpty(record.quarantinedPath)) continue;
            string full = AssetPathToFullPath(record.quarantinedPath);
            if (!File.Exists(full)) continue;

            quarantinedAssets.Add(new QuarantinedAssetEntry
            {
                originalPath = string.IsNullOrEmpty(record.originalPath)
                    ? GuessOriginalPathFromQuarantine(record.quarantinedPath)
                    : NormalizeAssetPath(record.originalPath),
                quarantinedPath = NormalizeAssetPath(record.quarantinedPath),
                bytes = new FileInfo(full).Length,
                selected = false
            });
        }

        if (AssetDatabase.IsValidFolder(UnusedQuarantineFolder))
        {
            foreach (string guid in AssetDatabase.FindAssets("", new[] { UnusedQuarantineFolder }))
            {
                string path = NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(guid));
                if (path == QuarantineManifestPath || !HasSupportedUnusedExtension(path)) continue;
                if (quarantinedAssets.Any(a => a.quarantinedPath == path)) continue;

                string full = AssetPathToFullPath(path);
                if (!File.Exists(full)) continue;

                quarantinedAssets.Add(new QuarantinedAssetEntry
                {
                    originalPath = GuessOriginalPathFromQuarantine(path),
                    quarantinedPath = path,
                    bytes = new FileInfo(full).Length,
                    selected = false
                });
            }
        }
    }

    private void RestoreSelectedQuarantinedAssets()
    {
        var selected = quarantinedAssets.Where(a => a.selected).ToList();
        if (selected.Count == 0) return;

        if (!EditorUtility.DisplayDialog(
                "Restore quarantined assets?",
                $"Move {selected.Count} assets back to their original locations?\n\nIf an original path is already occupied, Unity will create a unique name.",
                "Restore", "Cancel"))
            return;

        QuarantineManifest manifest = LoadQuarantineManifest();
        int restored = 0;

        foreach (var entry in selected)
        {
            string target = NormalizeAssetPath(entry.originalPath);
            if (string.IsNullOrEmpty(target) || !target.StartsWith("Assets/"))
                target = GuessOriginalPathFromQuarantine(entry.quarantinedPath);

            EnsureAssetFolder(NormalizeAssetPath(Path.GetDirectoryName(target)));
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(target) != null)
                target = AssetDatabase.GenerateUniqueAssetPath(target);

            string error = AssetDatabase.MoveAsset(entry.quarantinedPath, target);
            if (string.IsNullOrEmpty(error))
            {
                restored++;
                manifest.records.RemoveAll(r => NormalizeAssetPath(r.quarantinedPath) == entry.quarantinedPath);
            }
            else
            {
                Debug.LogWarning($"[UnusedAssetFinder] Could not restore {entry.quarantinedPath}: {error}");
            }
        }

        SaveQuarantineManifest(manifest);
        AssetDatabase.Refresh();
        ScanQuarantinedAssets();
        EditorUtility.DisplayDialog("Done", $"Restored {restored} assets.", "OK");
    }

    private static QuarantineManifest LoadQuarantineManifest()
    {
        string fullPath = AssetPathToFullPath(QuarantineManifestPath);
        if (!File.Exists(fullPath))
            return new QuarantineManifest();

        try
        {
            string json = File.ReadAllText(fullPath);
            QuarantineManifest manifest = JsonUtility.FromJson<QuarantineManifest>(json);
            return manifest ?? new QuarantineManifest();
        }
        catch
        {
            return new QuarantineManifest();
        }
    }

    private static void SaveQuarantineManifest(QuarantineManifest manifest)
    {
        EnsureAssetFolder(UnusedQuarantineFolder);
        string fullPath = AssetPathToFullPath(QuarantineManifestPath);
        File.WriteAllText(fullPath, JsonUtility.ToJson(manifest, true));
        AssetDatabase.ImportAsset(QuarantineManifestPath);
    }

    private static string GuessOriginalPathFromQuarantine(string quarantinedPath)
    {
        string normalized = NormalizeAssetPath(quarantinedPath);
        string prefix = UnusedQuarantineFolder + "/";
        if (normalized.StartsWith(prefix))
            return "Assets/" + normalized.Substring(prefix.Length);
        return "Assets/" + Path.GetFileName(normalized);
    }

    private void QuarantineSelectedUnusedAssets(List<UnusedAssetEntry> visibleEntries)
    {
        var selected = visibleEntries.Where(a => a.selected).ToList();
        if (selected.Count == 0) return;

        if (!EditorUtility.DisplayDialog(
                "Quarantine selected assets?",
                $"Move {selected.Count} assets to {UnusedQuarantineFolder}?\n\nTest the project after this. You can move files back from that folder if needed.",
                "Quarantine", "Cancel"))
            return;

        EnsureAssetFolder(UnusedQuarantineFolder);
        QuarantineManifest manifest = LoadQuarantineManifest();
        int moved = 0;
        foreach (var entry in selected)
        {
            string relativePath = entry.path.StartsWith("Assets/")
                ? entry.path.Substring("Assets/".Length)
                : Path.GetFileName(entry.path);
            string target = NormalizeAssetPath(UnusedQuarantineFolder + "/" + relativePath);
            EnsureAssetFolder(NormalizeAssetPath(Path.GetDirectoryName(target)));
            target = AssetDatabase.GenerateUniqueAssetPath(target);

            string error = AssetDatabase.MoveAsset(entry.path, target);
            if (string.IsNullOrEmpty(error))
            {
                moved++;
                manifest.records.RemoveAll(r => NormalizeAssetPath(r.originalPath) == entry.path);
                manifest.records.Add(new QuarantineRecord
                {
                    originalPath = entry.path,
                    quarantinedPath = target
                });
            }
            else Debug.LogWarning($"[UnusedAssetFinder] Could not move {entry.path}: {error}");
        }

        SaveQuarantineManifest(manifest);
        AssetDatabase.Refresh();
        ScanQuarantinedAssets();
        EditorUtility.DisplayDialog("Done", $"Moved {moved} assets to quarantine.", "OK");
        ScanUnusedAssets();
    }

    private void DeleteSelectedUnusedAssets(List<UnusedAssetEntry> visibleEntries)
    {
        var selected = visibleEntries.Where(a => a.selected).ToList();
        if (selected.Count == 0) return;

        if (!EditorUtility.DisplayDialog(
                "Permanently delete selected assets?",
                $"Delete {selected.Count} assets from the project?\n\nThis cannot be undone from Unity. Prefer Quarantine first unless you already tested.",
                "Delete", "Cancel"))
            return;

        int deleted = 0;
        foreach (var entry in selected)
        {
            if (AssetDatabase.DeleteAsset(entry.path)) deleted++;
            else Debug.LogWarning($"[UnusedAssetFinder] Could not delete {entry.path}");
        }

        AssetDatabase.Refresh();
        EditorUtility.DisplayDialog("Done", $"Deleted {deleted} assets.", "OK");
        ScanUnusedAssets();
    }

    private static void EnsureAssetFolder(string folderPath)
    {
        folderPath = NormalizeAssetPath(folderPath);
        if (string.IsNullOrEmpty(folderPath) || folderPath == "Assets") return;

        string[] parts = folderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private static string ComputeFileHash(string fullPath)
    {
        using (var md5 = MD5.Create())
        using (var stream = File.OpenRead(fullPath))
        {
            byte[] hash = md5.ComputeHash(stream);
            return System.BitConverter.ToString(hash);
        }
    }

    private static string NormalizeAssetPath(string path)
    {
        return string.IsNullOrEmpty(path) ? "" : path.Replace('\\', '/');
    }

    private static string AssetPathToFullPath(string assetPath)
    {
        return Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024) return $"{bytes / (1024f * 1024 * 1024):F2} GB";
        if (bytes >= 1024 * 1024)         return $"{bytes / (1024f * 1024):F1} MB";
        if (bytes >= 1024)                return $"{bytes / 1024f:F1} KB";
        return $"{bytes} B";
    }
}
