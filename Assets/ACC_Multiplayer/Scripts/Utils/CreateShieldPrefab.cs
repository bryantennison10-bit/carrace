#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

/// <summary>
/// Creates a shield prefab for the ShieldPowerUp system
/// Run from: GameObject → 3D Object → Create Shield Prefab
/// </summary>
public class CreateShieldPrefab : MonoBehaviour
{
    [MenuItem("GameObject/3D Object/Create Shield Prefab", false, 0)]
    static void CreateShield()
    {
        // Create shield sphere
        GameObject shield = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shield.name = "ShieldBubble";
        
        // Remove collider (we don't want shield to physically collide)
        DestroyImmediate(shield.GetComponent<Collider>());
        
        // Setup material for transparency
        Renderer renderer = shield.GetComponent<Renderer>();
        Material shieldMat = new Material(Shader.Find("Standard"));
        
        // Configure transparent shader
        shieldMat.SetFloat("_Mode", 3); // Transparent mode
        shieldMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        shieldMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        shieldMat.SetInt("_ZWrite", 0);
        shieldMat.DisableKeyword("_ALPHATEST_ON");
        shieldMat.EnableKeyword("_ALPHABLEND_ON");
        shieldMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        shieldMat.renderQueue = 3000;
        
        // Set shield appearance
        shieldMat.color = new Color(0.3f, 0.6f, 1f, 0.3f); // Blue, semi-transparent
        shieldMat.SetFloat("_Metallic", 0.5f);
        shieldMat.SetFloat("_Glossiness", 0.9f);
        shieldMat.EnableKeyword("_EMISSION");
        shieldMat.SetColor("_EmissionColor", new Color(0.2f, 0.4f, 0.8f, 1f));
        
        renderer.material = shieldMat;
        
        // Add particle system for glow effect
        GameObject particles = new GameObject("ShieldParticles");
        particles.transform.SetParent(shield.transform);
        particles.transform.localPosition = Vector3.zero;
        
        ParticleSystem ps = particles.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 1f;
        main.startSpeed = 0.5f;
        main.startSize = 0.1f;
        main.startColor = new Color(0.3f, 0.6f, 1f, 0.5f);
        main.maxParticles = 50;
        
        var emission = ps.emission;
        emission.rateOverTime = 20;
        
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1f;
        
        // Create prefab
        string path = "Assets/ACC_Multiplayer/Prefabs/ShieldBubble.prefab";
        
        // Ensure directory exists
        string directory = System.IO.Path.GetDirectoryName(path);
        if (!System.IO.Directory.Exists(directory))
        {
            System.IO.Directory.CreateDirectory(directory);
        }
        
        // Save as prefab
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(shield, path);
        
        // Select the prefab
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        
        // Destroy the scene instance
        DestroyImmediate(shield);
        
        EditorUtility.DisplayDialog("Shield Created!", 
            $"Shield prefab created at:\n{path}\n\n" +
            "Now drag this prefab to your car's ShieldPowerUp component → Shield Visual Prefab field!", 
            "OK");
    }
}
#endif
