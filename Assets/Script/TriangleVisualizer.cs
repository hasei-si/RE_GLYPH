using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws detected triangles, SpiderWeb and Goat outlines as softly glowing meshes.
/// </summary>
public class TriangleVisualizer : MonoBehaviour
{
    private const string SpriteShaderName = "Sprites/Default";
    private const string FallbackShaderName = "Unlit/Transparent";

    [SerializeField] private ShapeManager shapeManager;
    [SerializeField] private Color glowColor = new(0.08f, 0.78f, 1f, 0.42f);
    [SerializeField, Min(1f)] private float centerBrightness = 1.35f;
    [SerializeField] private int sortingOrder = -10;

    [Header("SpiderWeb Glow")]
    [SerializeField] private Color spiderWebGlowColor = new(0.65f, 0.3f, 1f, 0.42f);
    [SerializeField, Min(1f)] private float spiderWebBrightness = 1.35f;
    [Tooltip("Width of the inward fade, measured in world units. No glow extends beyond the outline.")]
    [SerializeField, Min(0.001f)] private float spiderWebFadeWidth = 0.6f;

    [Header("Goat Glow")]
    [SerializeField] private Color goatGlowColor = new(1f, 0.42f, 0.08f, 0.42f);
    [SerializeField, Min(1f)] private float goatBrightness = 1.35f;
    [SerializeField, Min(0.001f)] private float goatFadeWidth = 0.6f;

    private readonly List<GlowView> triangleViews = new();
    private readonly List<GlowView> spiderWebViews = new();
    private readonly List<GlowView> goatViews = new();
    private Material triangleMaterial;
    private IEnumerator<int> rendering;
    private bool styleDirty = true;
    private Matrix4x4 lastTransform;

    // Geometry notifications no longer arrive on idle frames. Inspector edits and parent
    // transform changes still need a redraw, without rebuilding unchanged meshes every frame.
    private void OnValidate() => styleDirty = true;
    private void LateUpdate()
    {
        if (styleDirty || lastTransform != transform.localToWorldMatrix) Refresh();
        AdvanceRendering();
    }

    private void Awake()
    {
        shapeManager ??= FindAnyObjectByType<ShapeManager>();
        triangleMaterial = CreateMaterial();
    }

    private void OnEnable()
    {
        styleDirty = true;
        if (shapeManager != null)
        {
            shapeManager.ShapesRecalculated += Refresh;
        }
    }

    private void Start()
    {
        Refresh();
    }

    private void OnDisable()
    {
        rendering?.Dispose();
        rendering = null;
        if (shapeManager != null)
        {
            shapeManager.ShapesRecalculated -= Refresh;
        }

        RemoveUnusedViews(triangleViews, 0);
        RemoveUnusedViews(spiderWebViews, 0);
        RemoveUnusedViews(goatViews, 0);
    }

    private void OnDestroy()
    {
        if (triangleMaterial != null)
        {
            Release(triangleMaterial);
        }
    }

    private void Refresh()
    {
        if (shapeManager == null || triangleMaterial == null) return;
        rendering?.Dispose();
        styleDirty = false;
        lastTransform = transform.localToWorldMatrix;
        if (shapeManager.Shapes.Count == 0)
        {
            rendering = null;
            RemoveUnusedViews(triangleViews, 0);
            RemoveUnusedViews(spiderWebViews, 0);
            RemoveUnusedViews(goatViews, 0);
            return;
        }
        rendering = RefreshViews(new List<Shape>(shapeManager.Shapes));
        if (!Application.isPlaying) AdvanceRendering();
    }

    private void AdvanceRendering()
    {
        if (rendering == null) return;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        do
        {
            if (!rendering.MoveNext())
            {
                rendering.Dispose();
                rendering = null;
                return;
            }
        } while (!Application.isPlaying || (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 /
            System.Diagnostics.Stopwatch.Frequency < 1.0);
    }
    private IEnumerator<int> RefreshViews(List<Shape> snapshot)
    {
        if (shapeManager == null || triangleMaterial == null)
        {
            yield break;
        }

        int triangleIndex = 0;
        styleDirty = false;
        lastTransform = transform.localToWorldMatrix;
        int spiderWebIndex = 0;
        int goatIndex = 0;

        foreach (Shape shape in snapshot)
        {
            if (shape.Type == Shape.ShapeType.Goat && shape.Vertices.Count == 6)
            {
                GlowView goatView = GetOrCreateView(goatViews, goatIndex, "Goat");
                UpdateGoatMesh(goatView.Mesh, shape);
                goatIndex++;
                yield return 0;
                continue;
            }
            if (shape.Type == Shape.ShapeType.SpiderWeb && shape.Vertices.Count >= 4)
            {
                GlowView webView = GetOrCreateView(spiderWebViews, spiderWebIndex, "SpiderWeb");
                UpdateSpiderWebMesh(webView.Mesh, shape);
                spiderWebIndex++;
                yield return 0;
                continue;
            }
            if (shape.Type != Shape.ShapeType.Triangle || shape.Vertices.Count != 3)
                continue;

            GlowView view = GetOrCreateView(triangleViews, triangleIndex, "Triangle");
            UpdateMesh(view.Mesh, shape);
            triangleIndex++;
            yield return 0;
        }

        while (triangleViews.Count > triangleIndex) { RemoveUnusedViews(triangleViews, triangleViews.Count - 1); yield return 0; }
        while (spiderWebViews.Count > spiderWebIndex) { RemoveUnusedViews(spiderWebViews, spiderWebViews.Count - 1); yield return 0; }
        while (goatViews.Count > goatIndex) { RemoveUnusedViews(goatViews, goatViews.Count - 1); yield return 0; }
    }

    private GlowView GetOrCreateView(List<GlowView> views, int index, string shapeName)
    {
        if (index < views.Count)
        {
            views[index].GameObject.GetComponent<MeshRenderer>().sortingOrder = sortingOrder;
            return views[index];
        }

        GameObject viewObject = new($"{shapeName} Glow {index + 1}");
        viewObject.transform.SetParent(transform, false);

        MeshFilter meshFilter = viewObject.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer = viewObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = triangleMaterial;
        meshRenderer.sortingOrder = sortingOrder;

        Mesh mesh = new()
        {
            name = $"{shapeName} Glow Mesh"
        };
        mesh.MarkDynamic();
        meshFilter.sharedMesh = mesh;

        GlowView view = new(viewObject, mesh);
        views.Add(view);
        return view;
    }

    private void UpdateMesh(Mesh mesh, Shape shape)
    {
        Vector3 first = transform.InverseTransformPoint(shape.Vertices[0].Position);
        Vector3 second = transform.InverseTransformPoint(shape.Vertices[1].Position);
        Vector3 third = transform.InverseTransformPoint(shape.Vertices[2].Position);
        Vector3 center = (first + second + third) / 3f;

        Color edgeColor = new(glowColor.r, glowColor.g, glowColor.b, 0f);
        Color centerColor = new(
            Mathf.Min(glowColor.r * centerBrightness, 1f),
            Mathf.Min(glowColor.g * centerBrightness, 1f),
            Mathf.Min(glowColor.b * centerBrightness, 1f),
            glowColor.a);

        mesh.Clear();
        mesh.vertices = new[] { first, second, third, center };
        mesh.colors = new[] { edgeColor, edgeColor, edgeColor, centerColor };
        mesh.triangles = new[]
        {
            0, 1, 3,
            1, 2, 3,
            2, 0, 3
        };
        mesh.RecalculateBounds();
    }

    private void UpdateSpiderWebMesh(Mesh mesh, Shape shape)
    {
        // SpiderWebDetector stores the center first, followed by the ordered outline.
        // In particular, neither the center nor spoke endpoints outside this outline
        // participate in triangulation. Angular sorting would break concave outlines.
        List<Vector3> outline = new();
        for (int i = 1; i < shape.Vertices.Count; i++)
            outline.Add(shape.Vertices[i].Position);

        UpdateOutlineMesh(mesh, outline, spiderWebGlowColor, spiderWebBrightness, spiderWebFadeWidth);
    }

    private void UpdateGoatMesh(Mesh mesh, Shape shape)
    {
        // GoatDetector stores C, A, E, X, D, B. The boundary is C-A-X-B:
        // E/D lie on the two outer sides; the notch above X must stay empty.
        // Use the detected corners, never the original Line endpoints or angular sorting.
        List<Vector3> outline = new()
        {
            shape.Vertices[0].Position, shape.Vertices[1].Position,
            shape.Vertices[3].Position, shape.Vertices[5].Position
        };
        UpdateOutlineMesh(mesh, outline, goatGlowColor, goatBrightness, goatFadeWidth);
    }

    private void UpdateOutlineMesh(Mesh mesh, List<Vector3> outline, Color color, float brightness, float fadeWidth)
    {
        List<int> triangles = PolygonTriangulator.Triangulate(outline);
        mesh.Clear();
        if (triangles.Count == 0)
            return;

        List<Vector3> vertices = new(outline);
        // Subdivide only triangles already clipped to the polygon. Shared midpoints
        // produce a continuous fade across diagonals without overlapping glow layers.
        for (int level = 0; level < 3; level++)
        {
            Dictionary<long, int> midpoints = new();
            List<int> refined = new(triangles.Count * 4);
            for (int i = 0; i < triangles.Count; i += 3)
            {
                int a = triangles[i];
                int b = triangles[i + 1];
                int c = triangles[i + 2];
                int ab = Midpoint(vertices, midpoints, a, b);
                int bc = Midpoint(vertices, midpoints, b, c);
                int ca = Midpoint(vertices, midpoints, c, a);
                refined.Add(a); refined.Add(ab); refined.Add(ca);
                refined.Add(ab); refined.Add(b); refined.Add(bc);
                refined.Add(ca); refined.Add(bc); refined.Add(c);
                refined.Add(ab); refined.Add(bc); refined.Add(ca);
            }
            triangles = refined;
        }

        Color edgeColor = new(color.r, color.g, color.b, 0f);
        Color innerColor = new(
            Mathf.Min(color.r * brightness, 1f),
            Mathf.Min(color.g * brightness, 1f),
            Mathf.Min(color.b * brightness, 1f),
            color.a);
        List<Color> colors = new(vertices.Count);
        for (int i = 0; i < vertices.Count; i++)
        {
            float distance = float.PositiveInfinity;
            for (int edge = 0; edge < outline.Count; edge++)
                distance = Mathf.Min(distance, DistanceToSegment(vertices[i], outline[edge], outline[(edge + 1) % outline.Count]));
            float fade = Mathf.SmoothStep(0f, 1f, distance / Mathf.Max(0.001f, fadeWidth));
            colors.Add(Color.Lerp(edgeColor, innerColor, fade));
            vertices[i] = transform.InverseTransformPoint(vertices[i]);
        }

        mesh.indexFormat = vertices.Count > 65535
            ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }

    private static int Midpoint(List<Vector3> vertices, Dictionary<long, int> cache, int a, int b)
    {
        long key = ((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
        if (!cache.TryGetValue(key, out int index))
        {
            index = vertices.Count;
            vertices.Add((vertices[a] + vertices[b]) * 0.5f);
            cache.Add(key, index);
        }
        return index;
    }

    private static float DistanceToSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 delta = b - a;
        float t = delta.sqrMagnitude > 0f ? Mathf.Clamp01(Vector3.Dot(point - a, delta) / delta.sqrMagnitude) : 0f;
        return Vector3.Distance(point, a + delta * t);
    }

    private void RemoveUnusedViews(List<GlowView> views, int usedCount)
    {
        for (int index = views.Count - 1; index >= usedCount; index--)
        {
            GlowView view = views[index];
            // Hide immediately; Unity releases the objects at the end of this frame.
            view.GameObject.SetActive(false);
            Release(view.Mesh);
            Release(view.GameObject);
            views.RemoveAt(index);
        }
    }

    private static void Release(Object value)
    {
        if (Application.isPlaying)
            Destroy(value);
        else
            DestroyImmediate(value);
    }

    private Material CreateMaterial()
    {
        Shader shader = Shader.Find(SpriteShaderName) ?? Shader.Find(FallbackShaderName);
        if (shader == null)
        {
            Debug.LogError("形状表示用の半透明シェーダーが見つかりません。");
            return null;
        }

        Material material = new(shader)
        {
            name = "Triangle Glow Material",
            hideFlags = HideFlags.DontSave
        };
        material.color = Color.white;
        return material;
    }

    private readonly struct GlowView
    {
        public GameObject GameObject { get; }
        public Mesh Mesh { get; }

        public GlowView(GameObject gameObject, Mesh mesh)
        {
            GameObject = gameObject;
            Mesh = mesh;
        }
    }
}

