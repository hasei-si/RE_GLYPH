#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class GoatGlowVerification
{
    [MenuItem("Tools/Tests/Verify Goat Glow")]
    public static void Run()
    {
        int cases = 0;
        for (int mirror = -1; mirror <= 1; mirror += 2)
        for (int rotation = 0; rotation < 4; rotation++)
        for (int extended = 0; extended < 2; extended++)
        {
            using SpiderWebVerification.Fixture graph = new();
            using SpiderWebGlowVerification.Fixture view = new();
            float angle = rotation * 0.73f;
            Vector2 Transform(Vector2 p) => new Vector2(
                p.x * mirror * Mathf.Cos(angle) - p.y * Mathf.Sin(angle),
                p.x * mirror * Mathf.Sin(angle) + p.y * Mathf.Cos(angle)) + new Vector2(0.7f, -0.4f);
            Vector2 c = new(0, -3), a = new(-3, 3), b = new(3, 3);
            Vector2[] starts = { c, c, a, b };
            Vector2[] ends = { a, b, new(1.5f, 0), new(-1.5f, 0) };
            for (int i = 0; i < starts.Length; i++)
            {
                Vector2 delta = (ends[i] - starts[i]) * (extended == 1 ? 0.4f : 0);
                graph.Line(Transform(starts[i] - delta), Transform(ends[i] + delta));
            }
            graph.Rebuild();
            Shape goat = graph.Shapes.Shapes.Single(s => s.Type == Shape.ShapeType.Goat);
            view.Shapes.Add(goat);
            view.Refresh();
            Mesh mesh = view.Mesh("Goat Glow 1");
            Vector2[] outline = new[] { c, a, new Vector2(0, 1), b }.Select(Transform).ToArray();
            SpiderWebGlowVerification.AssertMesh(mesh, outline);
            Require(mesh.colors.Any(color => color.a > 0.1f && color.r > color.g && color.g > color.b),
                "Goat interior must glow orange.");
            Require(mesh.colors.All(color => color.a <= 0.42001f), "Goat must stay translucent.");
            Require(view.Renderer("Goat Glow 1").sortingOrder < 0, "Lines and Nodes must remain in front.");

            // Crossings and extension endpoints must not change the original filled region.
            graph.Line(Transform(new Vector2(-5, 0.3f)), Transform(new Vector2(5, 0.3f)));
            graph.Rebuild();
            Shape sameGoat = graph.Shapes.Shapes.First(s => s.Type == Shape.ShapeType.Goat &&
                s.Vertices.All(v => goat.Vertices.Any(old => Vector2.Distance(old.Position, v.Position) < 0.0001f)));
            view.Shapes[0] = sameGoat;
            view.Refresh();
            Require(view.Mesh("Goat Glow 1") == mesh, "Reuse the mesh between recalculations.");
            SpiderWebGlowVerification.AssertMesh(mesh, outline);

            view.Root.transform.SetPositionAndRotation(new Vector3(7, 2, 0), Quaternion.Euler(0, 0, 23));
            view.Root.transform.localScale = new Vector3(2, 0.6f, 1);
            view.Refresh();
            SpiderWebGlowVerification.AssertMesh(mesh, outline, view.Root.transform);

            Set(view.Visualizer, "goatGlowColor", new Color(0.2f, 0.8f, 0.35f, 0.25f));
            Set(view.Visualizer, "goatBrightness", 1f);
            Set(view.Visualizer, "goatFadeWidth", 0.1f);
            view.Refresh();
            Require(mesh.colors.Any(color => color.a > 0.24f && Mathf.Abs(color.g - 0.8f) < 0.001f),
                "Inspector color, brightness and alpha must apply.");
            float narrowAlpha = mesh.colors.Sum(color => color.a);
            Set(view.Visualizer, "goatFadeWidth", 10f);
            view.Refresh();
            Require(mesh.colors.Sum(color => color.a) < narrowAlpha, "Inspector fade width must apply.");

            Shape moved = new() { Type = Shape.ShapeType.Goat };
            moved.Vertices.AddRange(sameGoat.Vertices.Select(v => new VertexManager.Vertex
                { Position = v.Position + new Vector2(8, 0) }));
            view.Shapes.Add(moved);
            view.Refresh();
            SpiderWebGlowVerification.AssertMesh(view.Mesh("Goat Glow 2"),
                outline.Select(p => p + new Vector2(8, 0)).ToArray(), view.Root.transform);
            view.Shapes.RemoveAt(1);
            view.Refresh();
            Require(!view.HasView("Goat Glow 2"), "Removed goats must lose their glow.");
            view.Shapes.Clear();
            view.Refresh();
            Require(!view.HasView("Goat Glow 1"), "Empty detection must clear the glow.");
            view.Shapes.Add(sameGoat);
            view.Refresh();
            Invoke(view.Visualizer, "OnDisable");
            Require(!view.HasView("Goat Glow 1"), "Disabling must release goat views.");
            Invoke(view.Visualizer, "OnEnable");
            view.Refresh();
            Require(view.HasView("Goat Glow 1"), "Re-enabling must restore detected goats.");
            cases++;
        }
        GoatVerification.Run();
        SpiderWebGlowVerification.Run();
        Debug.Log($"Goat glow verification: {cases} cases passed; detection and existing glow regressions passed.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static void Invoke(object target, string method) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
}
#endif
