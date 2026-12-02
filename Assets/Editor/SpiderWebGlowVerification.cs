#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Geometry, renderer lifecycle and regression checks using the actual visualizers.</summary>
public static class SpiderWebGlowVerification
{
    private static readonly Vector2[] Concave =
    {
        new(-3, -3), new(3, -3), new(3, 3), new(1, 3),
        new(1, -1), new(-1, -1), new(-1, 3), new(-3, 3)
    };

    [MenuItem("Tools/Tests/Verify SpiderWeb Glow")]
    public static void Run()
    {
        SpiderWebVerification.Run();
        VerifyLargestDetectedOutline();
        using Fixture f = new();
        Shape web = Web(new Vector2(0, -2), Concave);
        f.Shapes.Add(web);
        f.Refresh();
        Mesh mesh = f.Mesh("SpiderWeb Glow 1");
        AssertMesh(mesh, Concave);
        Require(mesh.colors.Any(color => color.a > 0.1f), "Interior should be visible.");
        Require(mesh.colors.All(color => color.a <= 0.42001f), "Glow must remain translucent.");
        Require(f.Renderer("SpiderWeb Glow 1").sortingOrder < 0, "Glow must be behind lines and Nodes.");

        // Reversing traversal must preserve the same region, without angular sorting.
        f.Shapes[0] = Web(new Vector2(0, -2), Concave.Reverse().ToArray());
        f.Refresh();
        AssertMesh(mesh, Concave);

        Vector2[] splitEdges = { new(-3, -2), new(0, -2), new(3, -2), new(3, 0),
            new(3, 2), new(0, 2), new(-3, 2), new(-3, 0) };
        f.Shapes[0] = Web(Vector2.zero, splitEdges);
        f.Refresh();
        AssertMesh(mesh, splitEdges);

        // Validate world-space outlines even under a transformed visualizer parent.
        f.Root.transform.position = new Vector3(7, 2, 0);
        f.Root.transform.localScale = new Vector3(2, 0.6f, 1);
        f.Root.transform.rotation = Quaternion.Euler(0, 0, 23);
        f.Refresh();
        AssertMesh(mesh, splitEdges, f.Root.transform);
        f.Root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        f.Root.transform.localScale = Vector3.one;

        Color chosen = new(0.2f, 0.8f, 0.35f, 0.25f);
        Set(f.Visualizer, "spiderWebGlowColor", chosen);
        f.Refresh();
        Require(mesh.colors.Max(color => color.a) <= 0.25001f, "Inspector alpha must apply.");
        Require(mesh.colors.Any(color => color.g > color.r && color.g > color.b), "Inspector RGB must apply.");

        // Existing triangle geometry and the common material must remain intact.
        Shape triangle = new() { Type = Shape.ShapeType.Triangle };
        triangle.Vertices.AddRange(new[] { Vertex(-2, -1), Vertex(2, -1), Vertex(0, 2) });
        f.Shapes.Add(triangle);
        f.Shapes.Add(Web(Vector2.zero, splitEdges.Select(p => p + new Vector2(8, 0)).ToArray()));
        f.Refresh();
        Require(f.Mesh("Triangle Glow 1").vertexCount == 4, "Triangle mesh regression.");
        Require(f.Mesh("Triangle Glow 1").triangles.Length == 9, "Triangle indices regression.");
        Require(f.Mesh("SpiderWeb Glow 1") == mesh, "Existing meshes should be reused.");
        Require(f.Mesh("SpiderWeb Glow 2").vertexCount > 0, "Multiple webs must each render.");
        Require(f.Renderer("SpiderWeb Glow 1").sharedMaterial == f.Renderer("Triangle Glow 1").sharedMaterial,
            "Triangle and SpiderWeb should share the transparent material.");

        f.Shapes.RemoveAt(2);
        f.Refresh();
        Require(!f.HasView("SpiderWeb Glow 2"), "A removed web must lose its view.");
        f.Shapes.Clear();
        f.Refresh();
        Require(!f.HasView("SpiderWeb Glow 1") && !f.HasView("Triangle Glow 1"), "Empty detection must clear views.");

        // The star's extracted triangulation must still fill its concave outline.
        VerifyStar();
        Debug.Log("SpiderWeb glow verification passed: concavity, reversed order, split edges, transforms, colors, multiple views, removal, triangles and stars.");

        string[] arguments = Environment.GetCommandLineArgs();
        int previewIndex = Array.IndexOf(arguments, "-glowPreview");
        if (previewIndex >= 0 && previewIndex + 1 < arguments.Length)
            SavePreview(f, arguments[previewIndex + 1]);
    }

    private static void VerifyLargestDetectedOutline()
    {
        using SpiderWebVerification.Fixture graph = new();
        using Fixture view = new();
        Vector2[] outline = SpiderWebVerification.BuildShortcutWeb(graph);
        graph.AssertWebs(1);
        view.Shapes.AddRange(graph.Shapes.Shapes.Where(s => s.Type == Shape.ShapeType.SpiderWeb));
        view.Refresh();
        AssertMesh(view.Mesh("SpiderWeb Glow 1"), outline);
        Require(!view.HasView("SpiderWeb Glow 2"), "Alternative outlines must produce only one glow.");
        Debug.Log("PASS: largest detected outline renders its full area with one glow.");
    }

    private static void VerifyStar()
    {
        GameObject root = new("Star regression");
        root.SetActive(false);
        Mesh mesh = new();
        try
        {
            StarVisualizer visualizer = root.AddComponent<StarVisualizer>();
            Shape shape = new() { Type = Shape.ShapeType.Star };
            for (int i = 0; i < 5; i++)
            {
                float outerAngle = i * Mathf.PI * 2 / 5;
                float innerAngle = outerAngle + Mathf.PI / 5;
                shape.Vertices.Add(new VertexManager.Vertex { Node = root.AddComponent<Node>(),
                    Position = new Vector2(Mathf.Cos(outerAngle), Mathf.Sin(outerAngle)) * 3 });
                shape.Vertices.Add(new VertexManager.Vertex { Intersection = new IntersectionData(),
                    Position = new Vector2(Mathf.Cos(innerAngle), Mathf.Sin(innerAngle)) * 1.15f });
            }
            object[] parameters = { shape, null };
            Require((bool)Invoke(visualizer, "TryBuildOutline", parameters), "Star outline regression.");
            Invoke(visualizer, "UpdateMesh", mesh, parameters[1]);
            Require(mesh.vertexCount == 11 && mesh.triangles.Length == 39, "Star mesh regression.");
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); UnityEngine.Object.DestroyImmediate(root); }
    }

    internal static void AssertMesh(Mesh mesh, Vector2[] outline, Transform parent = null)
    {
        Vector3[] positions = mesh.vertices;
        if (parent != null) positions = positions.Select(parent.TransformPoint).ToArray();
        int[] indices = mesh.triangles;
        Require(indices.Length > 0, "No polygon triangles generated.");
        float area = 0f;
        for (int i = 0; i < indices.Length; i += 3)
        {
            Vector2 a = positions[indices[i]];
            Vector2 b = positions[indices[i + 1]];
            Vector2 c = positions[indices[i + 2]];
            area += Mathf.Abs(Cross(b - a, c - a)) / 2;
            foreach (Vector2 sample in new[] { a, b, c, (a + b + c) / 3, (a + b) / 2, (b + c) / 2, (c + a) / 2 })
                Require(InsideOrOnBoundary(sample, outline), "Mesh spills beyond the actual outline.");
        }
        float expected = 0;
        for (int i = 0; i < outline.Length; i++) expected += Cross(outline[i], outline[(i + 1) % outline.Length]);
        Require(Mathf.Abs(area - Mathf.Abs(expected) / 2) < 0.002f, "Mesh must fill precisely the polygon area.");
        // Original boundary vertices are kept at the front of the mesh.
        for (int i = 0; i < outline.Length; i++)
            Require(mesh.colors[i].a < 0.0001f, "Boundary must fade to transparent.");
    }

    private static bool InsideOrOnBoundary(Vector2 point, Vector2[] polygon)
    {
        bool inside = false;
        for (int i = 0; i < polygon.Length; i++)
        {
            Vector2 a = polygon[i];
            Vector2 b = polygon[(i + 1) % polygon.Length];
            Vector2 edge = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(point - a, edge) / edge.sqrMagnitude);
            if (Vector2.Distance(point, a + t * edge) < 0.0001f) return true;
            if ((a.y > point.y) != (b.y > point.y) &&
                point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                inside = !inside;
        }
        return inside;
    }

    private static void SavePreview(Fixture f, string path)
    {
        // Hand lifecycle control back to Unity before activating for the preview.
        Invoke(f.Visualizer, "OnDisable");
        Invoke(f.Visualizer, "OnDestroy");
        f.Shapes.Add(Web(new Vector2(0, -2), Concave));
        f.Root.SetActive(true);
        // Explicit lifecycle calls in Edit Mode tests do not mirror native Awake state.
        // Ensure the material exists after switching this fixture to an active hierarchy.
        if (typeof(TriangleVisualizer).GetField("triangleMaterial", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(f.Visualizer) is Material material && material != null)
            UnityEngine.Object.DestroyImmediate(material);
        Invoke(f.Visualizer, "Awake");
        Invoke(f.Visualizer, "Refresh");
        Require(f.Mesh("SpiderWeb Glow 1").vertexCount > 0 && f.Renderer("SpiderWeb Glow 1").gameObject.activeInHierarchy,
            "Preview mesh should be active.");
        GameObject cameraObject = new("Glow preview camera");
        RenderTexture target = new(768, 768, 24);
        Texture2D image = new(768, 768, TextureFormat.RGB24, false);
        try
        {
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -10);
            camera.orthographic = true;
            camera.orthographicSize = 4;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.035f, 0.07f);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 768, 768), 0, 0);
                image.Apply();
                Require(image.GetPixels().Any(pixel => pixel.g > 0.1f), "Preview must contain visible glow.");
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(cameraObject);
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }

    private static Shape Web(Vector2 center, params Vector2[] outline)
    {
        Shape shape = new() { Type = Shape.ShapeType.SpiderWeb };
        shape.Vertices.Add(new VertexManager.Vertex { Position = center });
        shape.Vertices.AddRange(outline.Select(point => new VertexManager.Vertex { Position = point }));
        return shape;
    }

    private static VertexManager.Vertex Vertex(float x, float y) => new() { Position = new Vector2(x, y) };
    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object Invoke(object target, string method, params object[] arguments) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, arguments);
    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    internal sealed class Fixture : IDisposable
    {
        public readonly GameObject Root = new("SpiderWeb glow verification");
        public readonly TriangleVisualizer Visualizer;
        public readonly List<Shape> Shapes;
        private readonly ShapeManager manager;
        public Fixture()
        {
            Root.SetActive(false);
            manager = Root.AddComponent<ShapeManager>();
            Shapes = (List<Shape>)manager.Shapes;
            Visualizer = Root.AddComponent<TriangleVisualizer>();
            Set(Visualizer, "shapeManager", manager);
            Invoke(Visualizer, "Awake");
            Invoke(Visualizer, "OnEnable");
        }
        public void Refresh() => ((Action)typeof(ShapeManager).GetField("ShapesRecalculated",
            BindingFlags.Instance | BindingFlags.NonPublic).GetValue(manager))?.Invoke();
        public bool HasView(string name) => Root.transform.Cast<Transform>().Any(child => child.name == name && child.gameObject.activeSelf);
        public MeshRenderer Renderer(string name) => Root.transform.Find(name).GetComponent<MeshRenderer>();
        public Mesh Mesh(string name) => Root.transform.Find(name).GetComponent<MeshFilter>().sharedMesh;
        public void Dispose()
        {
            Invoke(Visualizer, "OnDisable");
            Invoke(Visualizer, "OnDestroy");
            UnityEngine.Object.DestroyImmediate(Root);
        }
    }
}
#endif
