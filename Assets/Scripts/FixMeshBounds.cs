using UnityEngine;

/// <summary>
/// Fix mesh bounds for objects that disappear from far distance
/// Attach this to the arrow object that's not visible from far away
/// </summary>
public class FixMeshBounds : MonoBehaviour
{
    [Header("Bounds Fix")]
    [Tooltip("Large size to ensure object is always visible")]
    [SerializeField] private float boundsSize = 1000f;
    
    void Start()
    {
        FixBounds();
    }
    
    void FixBounds()
    {
        // Get all renderers on this object and children
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        
        foreach (Renderer renderer in renderers)
        {
            if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer)
            {
                // Create large bounds so Unity doesn't cull it
                Bounds newBounds = new Bounds(renderer.bounds.center, Vector3.one * boundsSize);
                
                if (renderer is MeshRenderer)
                {
                    MeshFilter meshFilter = renderer.GetComponent<MeshFilter>();
                    if (meshFilter != null && meshFilter.sharedMesh != null)
                    {
                        Mesh mesh = meshFilter.sharedMesh;
                        mesh.bounds = newBounds;
                        #if UNITY_EDITOR
                        Debug.Log($"[FixMeshBounds] Fixed bounds for: {renderer.gameObject.name}");
                        #endif
                    }
                }
                else if (renderer is SkinnedMeshRenderer)
                {
                    SkinnedMeshRenderer skinnedRenderer = (SkinnedMeshRenderer)renderer;
                    skinnedRenderer.localBounds = newBounds;
                    #if UNITY_EDITOR
                    Debug.Log($"[FixMeshBounds] Fixed skinned mesh bounds for: {renderer.gameObject.name}");
                    #endif
                }
            }
        }
    }
    
    // Editor helper - call this to fix bounds
    [ContextMenu("Fix Mesh Bounds Now")]
    void FixBoundsEditor()
    {
        FixBounds();
    }
}
