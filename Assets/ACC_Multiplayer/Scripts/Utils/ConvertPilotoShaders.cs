#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using System.IO;

/// <summary>
/// Converts Piloto Studio URP materials to Built-in Render Pipeline
/// Run once from: Tools → Convert Piloto Shaders
/// </summary>
public class ConvertPilotoShaders : EditorWindow
{
    [MenuItem("Tools/Convert Piloto Shaders to Built-in")]
    static void ConvertShaders()
    {
        string[] materialGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Piloto Studio" });
        int convertedCount = 0;
        
        foreach (string guid in materialGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            
            if (mat != null && mat.shader != null)
            {
                string shaderName = mat.shader.name;
                
                // Check if it's a URP/Shader Graph shader
                if (shaderName.Contains("Shader Graphs") || 
                    shaderName.Contains("UberFXSG") || 
                    shaderName.Contains("Universal Render Pipeline"))
                {
                    // Get the render queue to determine blend mode
                    bool isAdditive = mat.renderQueue >= 3000;
                    
                    // Convert to appropriate Built-in shader
                    if (mat.HasProperty("_BaseColor") || mat.HasProperty("_Color"))
                    {
                        // Particle material
                        if (isAdditive)
                        {
                            mat.shader = Shader.Find("Mobile/Particles/Additive");
                        }
                        else if (mat.HasProperty("_AlphaClip"))
                        {
                            mat.shader = Shader.Find("Mobile/Particles/Alpha Blended");
                        }
                        else
                        {
                            mat.shader = Shader.Find("Particles/Standard Unlit");
                        }
                    }
                    else
                    {
                        // Default fallback
                        mat.shader = Shader.Find("Particles/Additive");
                    }
                    
                    EditorUtility.SetDirty(mat);
                    convertedCount++;
                    Debug.Log($"Converted: {path} → {mat.shader.name}");
                }
            }
        }
        
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        
        EditorUtility.DisplayDialog("Conversion Complete", 
            $"Converted {convertedCount} materials to Built-in pipeline shaders.\n\n" +
            "Pink materials should now display correctly!", "OK");
    }
}
#endif
