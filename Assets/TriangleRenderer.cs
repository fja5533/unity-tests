
using UnityEditor.ShaderGraph.Internal;
using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class TriangleRenderer : MonoBehaviour
{
    private Mesh mesh;
    private MeshRenderer meshRenderer;

    private void Awake()
    {
        mesh = new Mesh();
        mesh.name = "Triangle";

        GetComponent<MeshFilter>().mesh = mesh;
        meshRenderer = GetComponent<MeshRenderer>();
    }

    public void Initialize(
        Vector2 a,
        Vector2 b,
        Vector2 c,
        Color color)
    {
        if (float.IsNaN(a.x) || float.IsNaN(a.y) ||
            float.IsNaN(b.x) || float.IsNaN(b.y) ||
            float.IsNaN(c.x) || float.IsNaN(c.y) ||
            float.IsInfinity(a.x) || float.IsInfinity(a.y) ||
            float.IsInfinity(b.x) || float.IsInfinity(b.y) ||
            float.IsInfinity(c.x) || float.IsInfinity(c.y))
        {
            return;
        }

        mesh.Clear();

        mesh.vertices = new Vector3[]
        {
            new Vector3(a.x, a.y, 0),
            new Vector3(b.x, b.y, 0),
            new Vector3(c.x, c.y, 0)
        };

        mesh.triangles = new int[] { 0, 1, 2 };

        mesh.RecalculateBounds();

        // A 2D camera looking along +Z needs normals facing -Z
        mesh.normals = new Vector3[]
        {
            Vector3.back,
            Vector3.back,
            Vector3.back
        };

        color.a = 0.3f;
        meshRenderer.material.color = color;
    }
}
