using UnityEngine;

/// <summary>
/// Alternative waypoint renderer using mesh for better performance
/// Attach this to the minimap root if you want mesh-based waypoint rendering
/// </summary>
public class MinimapWaypointRenderer : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WaypointCircuit waypointCircuit;
    [SerializeField] private Material waypointMaterial;
    
    [Header("Settings")]
    [SerializeField] private Color waypointColor = Color.cyan;
    [SerializeField] private float lineWidth = 2f;
    [SerializeField] private int segments = 200;
    [SerializeField] private float heightOffset = 0.5f;
    [SerializeField] private LayerMask minimapLayer;
    
    private MeshFilter meshFilter;
    private MeshRenderer meshRenderer;
    
    private void Start()
    {
        SetupMesh();
        GenerateWaypointMesh();
    }
    
    private void SetupMesh()
    {
        meshFilter = gameObject.AddComponent<MeshFilter>();
        meshRenderer = gameObject.AddComponent<MeshRenderer>();
        
        if (waypointMaterial == null)
        {
            waypointMaterial = new Material(Shader.Find("Unlit/Color"));
        }
        
        waypointMaterial.color = waypointColor;
        meshRenderer.material = waypointMaterial;
        
        gameObject.layer = LayerFromMask(minimapLayer);
    }
    
    private void GenerateWaypointMesh()
    {
        if (waypointCircuit == null)
        {
            waypointCircuit = FindObjectOfType<WaypointCircuit>();
        }
        
        if (waypointCircuit == null || waypointCircuit.Waypoints.Count < 2)
        {
            Debug.LogWarning("MinimapWaypointRenderer: No valid waypoint circuit found!");
            return;
        }

        if (waypointCircuit.IsOpenWorld)
        {
            meshRenderer.enabled = false;
            return;
        }
        
        Mesh mesh = new Mesh();
        mesh.name = "WaypointPathMesh";
        
        Vector3[] vertices = new Vector3[segments * 2];
        int[] triangles = new int[segments * 6];
        Vector2[] uvs = new Vector2[segments * 2];
        
        float circuitLength = waypointCircuit.Length;
        
        for (int i = 0; i < segments; i++)
        {
            float t = (float)i / segments;
            float tNext = (float)(i + 1) / segments;
            
            // Get positions along the circuit
            WaypointCircuit.RoutePoint routePoint = waypointCircuit.GetRoutePoint(t * circuitLength);
            WaypointCircuit.RoutePoint nextPoint = waypointCircuit.GetRoutePoint(tNext * circuitLength);
            
            Vector3 pos = routePoint.position;
            pos.y = heightOffset;
            
            Vector3 nextPos = nextPoint.position;
            nextPos.y = heightOffset;
            
            // Calculate perpendicular direction for width
            Vector3 direction = (nextPos - pos).normalized;
            Vector3 perpendicular = Vector3.Cross(direction, Vector3.up).normalized;
            
            // Create quad vertices
            int vertIndex = i * 2;
            vertices[vertIndex] = pos - perpendicular * (lineWidth * 0.5f);
            vertices[vertIndex + 1] = pos + perpendicular * (lineWidth * 0.5f);
            
            // UVs
            float uvY = t;
            uvs[vertIndex] = new Vector2(0, uvY);
            uvs[vertIndex + 1] = new Vector2(1, uvY);
            
            // Triangles
            if (i < segments - 1)
            {
                int triIndex = i * 6;
                int nextVertIndex = ((i + 1) % segments) * 2;
                
                // First triangle
                triangles[triIndex] = vertIndex;
                triangles[triIndex + 1] = nextVertIndex;
                triangles[triIndex + 2] = vertIndex + 1;
                
                // Second triangle
                triangles[triIndex + 3] = vertIndex + 1;
                triangles[triIndex + 4] = nextVertIndex;
                triangles[triIndex + 5] = nextVertIndex + 1;
            }
            else
            {
                // Connect last segment to first (loop)
                int triIndex = i * 6;
                int nextVertIndex = 0;
                
                triangles[triIndex] = vertIndex;
                triangles[triIndex + 1] = nextVertIndex;
                triangles[triIndex + 2] = vertIndex + 1;
                
                triangles[triIndex + 3] = vertIndex + 1;
                triangles[triIndex + 4] = nextVertIndex;
                triangles[triIndex + 5] = nextVertIndex + 1;
            }
        }
        
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.uv = uvs;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        
        meshFilter.mesh = mesh;
    }
    
    private int LayerFromMask(LayerMask mask)
    {
        int layerNumber = 0;
        int layer = mask.value;
        while (layer > 1)
        {
            layer = layer >> 1;
            layerNumber++;
        }
        return layerNumber;
    }
}
