
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class TriangleRenderer : MonoBehaviour
{
    private const float SelectionFillAlpha = 0.12f;
    private const float SelectionPulseDuration = 1.25f;

    private static readonly float[,] PulseBandWidths =
    {
        { 0.002f, 0.007f },
        { 0.007f, 0.019f },
        { 0.019f, 0.045f }
    };

    private static readonly float[] PulseBandAlphas =
    {
        0.95f,
        0.42f,
        0.16f
    };

    private Mesh mesh;
    private MeshRenderer meshRenderer;
    private Material triangleMaterial;
    private Mesh selectionFillMesh;
    private Material selectionFillMaterial;
    private readonly Mesh[] pulseMeshes = new Mesh[3];
    private readonly MeshRenderer[] pulseRenderers = new MeshRenderer[3];
    private readonly Material[] pulseMaterials = new Material[3];
    private float selectionPulseElapsed = SelectionPulseDuration;

    private void Awake()
    {
        mesh = new Mesh();
        mesh.name = "Triangle";

        GetComponent<MeshFilter>().mesh = mesh;
        meshRenderer = GetComponent<MeshRenderer>();
    }

    private void Update()
    {
        if (selectionPulseElapsed >= SelectionPulseDuration)
            return;

        selectionPulseElapsed += Time.deltaTime;
        if (selectionPulseElapsed >= SelectionPulseDuration)
        {
            foreach (MeshRenderer pulseRenderer in pulseRenderers)
                pulseRenderer.enabled = false;

            return;
        }

        float progress =
            selectionPulseElapsed / SelectionPulseDuration;
        float pulse = Mathf.Sin(progress * Mathf.PI);

        for (int i = 0; i < pulseMaterials.Length; i++)
        {
            Color color = pulseMaterials[i].color;
            color.a = PulseBandAlphas[i] * pulse;
            pulseMaterials[i].color = color;
        }
    }

    public void Initialize(
        Vector2 a,
        Vector2 b,
        Vector2 c,
        Color color,
        bool isSelected)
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

        mesh.normals = new Vector3[]
        {
            Vector3.back,
            Vector3.back,
            Vector3.back
        };

        color.a = 0.3f;
        triangleMaterial = meshRenderer.material;
        triangleMaterial.color = color;

        if (isSelected)
            CreateSelectionEffect();
    }

    private void CreateSelectionEffect()
    {
        Vector3[] vertices = mesh.vertices;
        int[] triangles = mesh.triangles;

        selectionFillMesh = CreateMesh(
            "Triangle Selection Fill",
            vertices,
            triangles);
        CreateEffectRenderer(
            "Selection Fill",
            selectionFillMesh,
            -0.001f,
            SelectionFillAlpha,
            out selectionFillMaterial);

        float sideLength = Vector3.Distance(vertices[0], vertices[1]);
        float inradius = sideLength * Mathf.Sqrt(3f) / 6f;
        for (int i = 0; i < pulseMeshes.Length; i++)
        {
            Vector3[] bandVertices = CreatePulseBandVertices(
                vertices,
                inradius,
                PulseBandWidths[i, 0] * sideLength,
                PulseBandWidths[i, 1] * sideLength);
            pulseMeshes[i] = CreateMesh(
                "Triangle Selection Pulse",
                bandVertices,
                new[]
                {
                    0, 1, 2, 0, 2, 3,
                    4, 5, 6, 4, 6, 7,
                    8, 9, 10, 8, 10, 11
                });
            pulseRenderers[i] = CreateEffectRenderer(
                "Selection Pulse",
                pulseMeshes[i],
                -0.002f - i * 0.001f,
                PulseBandAlphas[i],
                out pulseMaterials[i]);
        }

        selectionPulseElapsed = 0f;
    }

    private MeshRenderer CreateEffectRenderer(
        string objectName,
        Mesh effectMesh,
        float zOffset,
        float alpha,
        out Material effectMaterial)
    {
        GameObject effectObject = new GameObject(objectName);
        effectObject.transform.SetParent(transform, false);
        effectObject.transform.localPosition =
            new Vector3(0f, 0f, zOffset);

        MeshFilter effectFilter =
            effectObject.AddComponent<MeshFilter>();
        effectFilter.sharedMesh = effectMesh;

        MeshRenderer effectRenderer =
            effectObject.AddComponent<MeshRenderer>();
        effectRenderer.shadowCastingMode = ShadowCastingMode.Off;
        effectRenderer.receiveShadows = false;

        effectMaterial = new Material(meshRenderer.sharedMaterial);
        effectMaterial.color = new Color(1f, 1f, 1f, alpha);
        effectRenderer.sharedMaterial = effectMaterial;

        return effectRenderer;
    }

    private static Vector3[] CreatePulseBandVertices(
        Vector3[] triangleVertices,
        float inradius,
        float innerWidth,
        float outerWidth)
    {
        Vector3 center =
            (triangleVertices[0] +
             triangleVertices[1] +
             triangleVertices[2]) / 3f;
        float innerScale = 1f - innerWidth / inradius;
        float outerScale = 1f + outerWidth / inradius;
        Vector3[] bandVertices = new Vector3[12];

        for (int edge = 0; edge < 3; edge++)
        {
            int next = (edge + 1) % 3;
            int vertex = edge * 4;
            bandVertices[vertex] =
                center + (triangleVertices[edge] - center) * outerScale;
            bandVertices[vertex + 1] =
                center + (triangleVertices[next] - center) * outerScale;
            bandVertices[vertex + 2] =
                center + (triangleVertices[next] - center) * innerScale;
            bandVertices[vertex + 3] =
                center + (triangleVertices[edge] - center) * innerScale;
        }

        return bandVertices;
    }

    private static Mesh CreateMesh(
        string meshName,
        Vector3[] vertices,
        int[] triangles)
    {
        Mesh effectMesh = new Mesh();
        effectMesh.name = meshName;
        effectMesh.vertices = vertices;
        effectMesh.triangles = triangles;
        effectMesh.normals = CreateBackNormals(vertices.Length);
        effectMesh.RecalculateBounds();
        return effectMesh;
    }

    private static Vector3[] CreateBackNormals(int count)
    {
        Vector3[] normals = new Vector3[count];
        for (int i = 0; i < normals.Length; i++)
            normals[i] = Vector3.back;

        return normals;
    }

    private void OnDestroy()
    {
        Destroy(mesh);
        Destroy(triangleMaterial);
        Destroy(selectionFillMesh);
        Destroy(selectionFillMaterial);

        foreach (Mesh pulseMesh in pulseMeshes)
            Destroy(pulseMesh);

        foreach (Material pulseMaterial in pulseMaterials)
            Destroy(pulseMaterial);
    }
}
