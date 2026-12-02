#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class StarVerification
{
    private static readonly Vector2[] Starts =
    {
        new(347, 90), new(419, 90), new(263, 331), new(466, 177), new(281, 213)
    };
    private static readonly Vector2[] Ends =
    {
        new(437, 366), new(263, 331), new(466, 177), new(281, 213), new(437, 366)
    };

    [MenuItem("Tools/Tests/Verify Stars")]
    public static void Run()
    {
        using (var f = new SpiderWebVerification.Fixture())
        {
            Vector2[] tips = Enumerable.Range(0, 5).Select(i =>
                new Vector2(Mathf.Cos(i * 2 * Mathf.PI / 5), Mathf.Sin(i * 2 * Mathf.PI / 5))).ToArray();
            for (int i = 0; i < 5; i++) f.Line(tips[i], tips[(i + 2) % 5]);
            AssertCount(f, 1);
        }
        foreach (float scale in new[] { 1f, -0.25f, 3f })
        {
            using var f = new SpiderWebVerification.Fixture();
            Vector2 Map(Vector2 p) => new Vector2(-p.y, Mathf.Sign(scale) * p.x) * Mathf.Abs(scale) / 64;
            for (int i = 0; i < 5; i++) f.Line(Map(Starts[i]), Map(Ends[i]));
            Shape star = AssertCount(f, 1);
            // Independently digitized contour, clockwise in screenshot coordinates.
            Vector2[] contour = { new(371,164), new(381,194), new(466,177), new(393,232),
                new(437,366), new(341,272), new(263,331), new(317,248), new(281,213), new(348,200) };
            VerifyView(f, star, contour.Select(Map).ToArray(), Mathf.Abs(scale) / 64);
            // Cross the star, then duplicate a supporting stroke in reverse.
            f.Line(Map(new Vector2(200, 255)), Map(new Vector2(500, 255)));
            int withExtra = CountOriginal(f, star);
            Require(withExtra == 1, "An unrelated crossing must preserve the original star exactly once.");
            f.Line(Map(Ends[0]), Map(Starts[0]));
            Require(CountOriginal(f, star) == 1, "Overlapping strokes duplicated the star.");
        }
        using (var f = new SpiderWebVerification.Fixture())
        {
            for (int i = 0; i < 5; i++)
            {
                Vector2 delta = Ends[i] - Starts[i];
                f.Line(Starts[i] - delta, Ends[i] + delta);
            }
            AssertCount(f, 1);
        }
        for (int missing = 0; missing < 5; missing++)
        {
            using var f = new SpiderWebVerification.Fixture();
            for (int i = 0; i < 5; i++)
                if (i != missing) f.Line(Starts[i], Ends[i]);
            f.Line(new Vector2(200, 500), new Vector2(500, 500));
            AssertCount(f, 0);
        }
        using (var f = new SpiderWebVerification.Fixture())
        {
            for (int i = 1; i < 5; i++) f.Line(Starts[i], Ends[i]);
            f.Line(Vector2.Lerp(Starts[0], Ends[0], 0.4f), Ends[0]);
            AssertCount(f, 0); // Infinite extensions would meet, the actual stroke falls short.
        }
        Debug.Log("Star verification passed: ordinary, screenshot, transforms, extensions, unrelated line, missing strokes, duplicate and both outlines.");
    }

    private static Shape AssertCount(SpiderWebVerification.Fixture f, int expected)
    {
        f.Shapes.RefreshCurrent(double.PositiveInfinity);
        var stars = f.Shapes.Shapes.Where(s => s.Type == Shape.ShapeType.Star).ToArray();
        Require(stars.Length == expected, $"Expected {expected} stars, found {stars.Length}.");
        return stars.FirstOrDefault();
    }

    private static int CountOriginal(SpiderWebVerification.Fixture f, Shape original)
    {
        f.Shapes.RefreshCurrent(double.PositiveInfinity);
        return f.Shapes.Shapes.Count(s => s.Type == Shape.ShapeType.Star && original.Vertices.All(v =>
            s.Vertices.Any(w => Vector2.Distance(v.Position, w.Position) < 0.00001f)));
    }

    private static void VerifyView(SpiderWebVerification.Fixture f, Shape star, Vector2[] expected, float tolerance)
    {
        var visualizer = f.Root.AddComponent<StarVisualizer>();
        var mesh = new Mesh();
        try
        {
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            object[] args = { star, null };
            Require((bool)typeof(StarVisualizer).GetMethod("TryBuildOutline", flags).Invoke(visualizer, args), "Missing glow contour.");
            typeof(StarVisualizer).GetMethod("UpdateMesh", flags).Invoke(visualizer, new[] { mesh, args[1] });
            var positions = mesh.vertices;
            Require(positions.Length == 11 && mesh.triangles.Length == 39, "Incomplete glow mesh.");
            int first = Array.FindIndex(expected, p => Vector2.Distance(p, positions[0]) < tolerance);
            int direction = first >= 0 && Vector2.Distance(expected[(first + 1) % 10], positions[1]) < tolerance ? 1 : -1;
            for (int i = 0; i < 10; i++)
                Require(first >= 0 && first % 2 == 0 && Vector2.Distance(positions[i],
                    expected[(first + direction * i + 10) % 10]) < tolerance, "Incorrect glow boundary.");
            Vector3[] path = ScoreShapeOutline.Build(star).Single();
            Require(path.Length == 6 && path[0] == path[5], "Missing closed scoring path.");
            for (int i = 0; i < 5; i++)
                Require(path[i] == positions[i * 4 % 10], "Score stroke misses a tip.");
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}
#endif
