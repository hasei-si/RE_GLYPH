using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Draws detected five-point stars as translucent, softly glowing concave meshes.
/// </summary>
public class StarVisualizer : MonoBehaviour
{
    private const string SpriteShaderName = "Sprites/Default";
    private const string FallbackShaderName = "Unlit/Transparent";

    [SerializeField] private ShapeManager shapeManager;
    [SerializeField] private Color glowColor = new(0.1f, 0.65f, 1f, 1f);
    [SerializeField, Range(0f, 1f)] private float fillOpacity = 0.2f;
    [SerializeField, Range(0f, 1f)] private float centerOpacity = 0.42f;
    [SerializeField, Min(1f)] private float centerBrightness = 1.25f;
    [SerializeField] private int sortingOrder = -11;

    private readonly List<StarView> starViews = new();
    private Material starMaterial;
    private IEnumerator<int> rendering;
    private bool styleDirty = true;
    private Matrix4x4 lastTransform;

    private void OnValidate() => styleDirty = true;
    private void LateUpdate()
    {
        if (styleDirty || lastTransform != transform.localToWorldMatrix) Refresh();
        AdvanceRendering();
    }

    private void Awake()
    {
        shapeManager ??= FindAnyObjectByType<ShapeManager>();
        starMaterial = CreateMaterial();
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

        ClearViews();
    }

    private void OnDestroy()
    {
        if (starMaterial != null)
        {
            Destroy(starMaterial);
        }
    }

    private void Refresh()
    {
        if (shapeManager == null || starMaterial == null) return;
        rendering?.Dispose();
        styleDirty = false;
        lastTransform = transform.localToWorldMatrix;
        if (shapeManager.Shapes.Count == 0)
        {
            rendering = null;
            ClearViews();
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
        if (shapeManager == null || starMaterial == null)
        {
            yield break;
        }

        int starIndex = 0;
        styleDirty = false;
        lastTransform = transform.localToWorldMatrix;

        foreach (Shape shape in snapshot)
        {
            if (shape.Type != Shape.ShapeType.Star || !TryBuildOutline(shape, out List<OutlinePoint> outline))
            {
                continue;
            }

            StarView view = GetOrCreateView(starIndex);
            UpdateMesh(view.Mesh, outline);
            starIndex++;
            yield return 0;
        }

        while (starViews.Count > starIndex) { RemoveUnusedViews(starViews.Count - 1); yield return 0; }
    }

    private bool TryBuildOutline(Shape shape, out List<OutlinePoint> outline)
    {
        outline = new List<OutlinePoint>(10);
        if (shape.Vertices.Count != 10) return false;
        for (int i = 0; i < 10; i++)
            outline.Add(new OutlinePoint(shape.Vertices[i].Position, i % 2 == 0));
        return true;
    }
    private StarView GetOrCreateView(int index)
    {
        if (index < starViews.Count)
        {
            return starViews[index];
        }

        GameObject viewObject = new($"Star Glow {index + 1}");
        viewObject.transform.SetParent(transform, false);

        MeshFilter meshFilter = viewObject.AddComponent<MeshFilter>();
        MeshRenderer meshRenderer = viewObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = starMaterial;
        meshRenderer.sortingOrder = sortingOrder;

        Mesh mesh = new()
        {
            name = "Star Glow Mesh"
        };
        mesh.MarkDynamic();
        meshFilter.sharedMesh = mesh;

        StarView view = new(viewObject, mesh);
        starViews.Add(view);
        return view;
    }

    // 耳切り法で凹形状の星形輪郭を分割し、中央の内側五角形に穏やかな輝きを重ねます。
    private void UpdateMesh(Mesh mesh, List<OutlinePoint> outline)
    {
        List<Vector3> vertices = outline
            .Select(point => transform.InverseTransformPoint(point.Position))
            .ToList();
        // Five tips and the inner convex pentagon form the base fill at any scale.
        List<int> triangles = new();
        for (int tip = 0; tip < 10; tip += 2)
            triangles.AddRange(new[] { (tip + 9) % 10, tip, tip + 1 });
        for (int inner = 3; inner < 9; inner += 2)
            triangles.AddRange(new[] { 1, inner, inner + 2 });
        Color fillColor = new(glowColor.r, glowColor.g, glowColor.b, glowColor.a * fillOpacity);
        Color brightColor = new(
            Mathf.Min(glowColor.r * centerBrightness, 1f),
            Mathf.Min(glowColor.g * centerBrightness, 1f),
            Mathf.Min(glowColor.b * centerBrightness, 1f),
            glowColor.a * centerOpacity);
        List<Color> colors = Enumerable.Repeat(fillColor, vertices.Count).ToList();

        Vector3 innerCenter = Vector3.zero;
        List<int> innerIndices = new();
        for (int index = 0; index < outline.Count; index++)
        {
            if (!outline[index].IsOuter)
            {
                innerCenter += vertices[index];
                innerIndices.Add(index);
            }
        }

        innerCenter /= innerIndices.Count;
        int centerIndex = vertices.Count;
        vertices.Add(innerCenter);
        colors.Add(brightColor);

        // 内側交点だけを結ぶ五角形は星形の内部に収まるため、安全に発光レイヤーを加えられます。
        for (int index = 0; index < innerIndices.Count; index++)
        {
            int nextIndex = (index + 1) % innerIndices.Count;
            triangles.Add(innerIndices[index]);
            triangles.Add(innerIndices[nextIndex]);
            triangles.Add(centerIndex);
        }

        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }

    private void RemoveUnusedViews(int usedCount)
    {
        for (int index = starViews.Count - 1; index >= usedCount; index--)
        {
            StarView view = starViews[index];
            Destroy(view.Mesh);
            Destroy(view.GameObject);
            starViews.RemoveAt(index);
        }
    }

    private void ClearViews()
    {
        foreach (StarView view in starViews)
        {
            view.GameObject.SetActive(false);
            if (Application.isPlaying)
            {
                Destroy(view.Mesh);
                Destroy(view.GameObject);
            }
            else
            {
                DestroyImmediate(view.Mesh);
                DestroyImmediate(view.GameObject);
            }
        }

        starViews.Clear();
    }

    private Material CreateMaterial()
    {
        Shader shader = Shader.Find(SpriteShaderName) ?? Shader.Find(FallbackShaderName);
        if (shader == null)
        {
            Debug.LogError("五芒星表示用の半透明シェーダーが見つかりません。");
            return null;
        }

        Material material = new(shader)
        {
            name = "Star Glow Material",
            hideFlags = HideFlags.DontSave
        };
        material.color = Color.white;
        return material;
    }

    private readonly struct OutlinePoint
    {
        public Vector2 Position { get; }
        public bool IsOuter { get; }

        public OutlinePoint(Vector2 position, bool isOuter)
        {
            Position = position;
            IsOuter = isOuter;
        }
    }

    private readonly struct StarView
    {
        public GameObject GameObject { get; }
        public Mesh Mesh { get; }

        public StarView(GameObject gameObject, Mesh mesh)
        {
            GameObject = gameObject;
            Mesh = mesh;
        }
    }
}

