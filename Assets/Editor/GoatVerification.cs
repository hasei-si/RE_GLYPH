#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class GoatVerification
{
    [MenuItem("Tools/Tests/Verify Goat Detection")]
    public static void Run()
    {
        int passed = 0;
        for (int mirror = -1; mirror <= 1; mirror += 2)
        for (int rotation = 0; rotation < 4; rotation++)
        for (int extended = 0; extended < 2; extended++)
        {
            using SpiderWebVerification.Fixture f = new();
            Build(f, mirror, rotation * 0.73f, extended == 1, -1);
            Assert(f, 1);
            f.Rebuild();
            Assert(f, 1);
            if (extended == 0)
            {
                f.Line(new Vector2(-5, 0.3f), new Vector2(5, 0.3f));
                f.Line(new Vector2(8, 8), new Vector2(9, 9));
                f.Rebuild();
                Require(Count(f) >= 1, "Extra lines must preserve goat.");
            }
            passed++;
        }
        for (int missing = 0; missing < 4; missing++)
        {
            using SpiderWebVerification.Fixture f = new();
            Build(f, 1, 0, false, missing);
            Assert(f, 0);
            passed++;
        }
        using (SpiderWebVerification.Fixture f = new())
        {
            Build(f, 1, 0, false, -1);
            f.Rebuild();
            ScoreManager score = f.Root.AddComponent<ScoreManager>();
            typeof(ScoreManager).GetField("shapeManager", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(score, f.Shapes);
            score.MultiplyRoundScore(1.5f);
            typeof(ScoreManager).GetMethod("AddRoundEndScore", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(score, new object[] { 1 });
            int triangles = f.Shapes.Shapes.Count(s => s.Type == Shape.ShapeType.Triangle);
            Require(score.CurrentScore == (800 + triangles * 100) * 1.5f, "Goat and triangles share score multiplier.");
            passed++;
        }
        using (SpiderWebVerification.Fixture f = new())
        {
            // Bow tie without the common V tip is insufficient.
            f.Polygon(new Vector2(-3, 3), new Vector2(2, -1), new Vector2(3, 3), new Vector2(-2, -1));
            Assert(f, 0);
            passed++;
        }
        passed += VerifyProportions();
        passed += VerifyPrecisionRegression();
        SpiderWebVerification.Run();
        Debug.Log($"Goat verification: {passed} cases passed; SpiderWeb regressions passed.");
    }

    private static int VerifyProportions()
    {
        int passed = 0;
        Vector2 c = new(0, -3), a = new(-3, 3), b = new(3, 3);
        Check("reference", Segments(c, a, b, 0.5f, 0.5f), 1);
        Check("moderately asymmetric", Segments(c, new(-2.6f, 3.3f), new(3.4f, 2.7f), 0.45f, 0.58f), 1);
        Check("shorter horns", Segments(c, a, b, 0.65f, 0.65f), 1);
        Check("longer horns", Segments(c, a, b, 0.35f, 0.35f), 1);
        Check("both horns collapsed / almost triangle", Segments(c, a, b, 0.95f, 0.95f), 0);
        Check("one horn collapsed", Segments(c, a, b, 0.95f, 0.5f), 0);
        Check("unequal side lengths", Segments(c, new(-1, 0), b, 0.5f, 0.5f), 0);
        Check("excessively wide body", Segments(Vector2.zero, new(-3, 1), new(3, 1), 0.5f, 0.5f), 0);
        Check("excessively narrow body", Segments(c, new(-0.4f, 3), new(0.4f, 3), 0.5f, 0.5f), 0);
        Check("oversized horns", Segments(c, a, b, 0.1f, 0.1f), 0);
        Check("severe shear", Segments(c, a, b, 0.5f, 0.5f).Select(line =>
            (new Vector2(line.Start.x * 0.03f + line.Start.y * 1.6f, line.Start.y),
             new Vector2(line.End.x * 0.03f + line.End.y * 1.6f, line.End.y))).ToArray(), 0);

        var screenshot = ScreenshotSegments();
        // The old detector accepted each four-Line subset separately and counted
        // two goats on the full reconstructed board. These are not duplicate roles.
        Check("screenshot candidate 1", new[] { screenshot[3], screenshot[4], screenshot[5], screenshot[6] }, 0);
        Check("screenshot candidate 2", new[] { screenshot[5], screenshot[7], screenshot[6], screenshot[4] }, 0);
        Check("screenshot full board", screenshot, 0);
        return passed;

        void Check(string name, (Vector2 Start, Vector2 End)[] segments, int expected)
        {
            foreach (float scale in new[] { 0.1f, 1f, 10f })
            for (int mirror = -1; mirror <= 1; mirror += 2)
            for (int rotation = 0; rotation < 4; rotation++)
            for (int extended = 0; extended < 2; extended++)
            {
                using SpiderWebVerification.Fixture f = new();
                float angle = rotation * 0.73f;
                Vector2 Transform(Vector2 p) => scale * new Vector2(
                    p.x * mirror * Mathf.Cos(angle) - p.y * Mathf.Sin(angle),
                    p.x * mirror * Mathf.Sin(angle) + p.y * Mathf.Cos(angle));
                for (int i = 0; i < segments.Length; i++)
                {
                    var line = segments[i];
                    Vector2 delta = line.End - line.Start;
                    // Different extensions on both ends of each Line must not
                    // change the proportions of any given six-intersection goat.
                    float before = extended == 1 ? 0.2f + i * 0.03f : 0;
                    float after = extended == 1 ? 0.4f + i * 0.02f : 0;
                    f.Line(Transform(line.Start - delta * before), Transform(line.End + delta * after));
                }
                try
                {
                    Assert(f, expected);
                    if (expected == 1)
                    {
                        Vector2[] original = f.Shapes.Shapes.Single(shape => shape.Type == Shape.ShapeType.Goat)
                            .Vertices.Select(vertex => vertex.Position).ToArray();
                        f.Line(Transform(new Vector2(-5, 0.3f)), Transform(new Vector2(5, 0.3f)));
                        f.Line(Transform(new Vector2(8, 8)), Transform(new Vector2(9, 9)));
                        f.Rebuild();
                        Require(f.Shapes.Shapes.Any(shape => shape.Type == Shape.ShapeType.Goat &&
                            original.All(point => shape.Vertices.Any(vertex =>
                                Vector2.Distance(point, vertex.Position) < scale * 0.0001f))),
                            "Extra lines must preserve the original goat, not just its total count.");
                    }
                }
                catch (Exception error)
                {
                    throw new Exception($"{name}: scale={scale}, mirror={mirror}, rotation={rotation}, extended={extended}", error);
                }
                passed++;
            }
            Debug.Log($"PASS Goat proportions: {name} (48 transforms)");
        }
    }

    private static int VerifyPrecisionRegression()
    {
        // The same crossing used to miss its graph vertex on Mono after this
        // transformation, despite passing every geometry/proportion predicate.
        using SpiderWebVerification.Fixture f = new();
        Vector2 Transform(Vector2 p) => 10 * new Vector2(
            -p.x * Mathf.Cos(0.73f) - p.y * Mathf.Sin(0.73f),
            -p.x * Mathf.Sin(0.73f) + p.y * Mathf.Cos(0.73f));
        var segments = Segments(new(0, -3), new(-3, 3), new(3, 3), 0.5f, 0.5f)
            .Select((line, i) =>
            {
                Vector2 delta = line.End - line.Start;
                return (Start: Transform(line.Start - delta * (0.2f + i * 0.03f)),
                    End: Transform(line.End + delta * (0.4f + i * 0.02f)));
            }).ToArray();
        foreach (var line in segments) f.Line(line.Start, line.End);
        Assert(f, 1);
        Assert(f, 1);
        var graph = f.Root.GetComponent<VertexManager>();
        Require(f.Shapes.Shapes.Single(s => s.Type == Shape.ShapeType.Goat).Vertices.All(graph.Vertices.Contains),
            "Precision recovery must reuse graph vertices, not create geometry or alter the graph.");
        // Duplicate source lines still describe one geometric role, including when
        // the additional lines use the opposite endpoint order.
        foreach (var line in segments) f.Line(line.End, line.Start);
        Assert(f, 1);
        Debug.Log("PASS Goat precision: transformed crossing, graph vertex reuse, repeat search and duplicate reversed lines.");
        return 1;
    }

    private static (Vector2 Start, Vector2 End)[] Segments(Vector2 c, Vector2 a, Vector2 b,
        float leftAttachment, float rightAttachment) => new[]
    {
        (c, a), (c, b), (a, Vector2.Lerp(c, b, rightAttachment)),
        (b, Vector2.Lerp(c, a, leftAttachment))
    };

    private static (Vector2 Start, Vector2 End)[] ScreenshotSegments()
    {
        // Approximation of the reported image, not a capture of runtime coordinates.
        Vector2 p = new(1.55f, 3.19f), q = new(3.31f, 1.47f), r = new(4.61f, 1.38f);
        Vector2 s = new(4.85f, 0.74f), u = new(3.51f, 3.95f), v = new(2.52f, 3.86f), w = new(3.35f, 4.14f);
        Vector2 center = new(3.416912945f, 2.795720524f);
        Vector2 t = new(4.84f, p.y + (center.y - p.y) * (4.84f - p.x) / (center.x - p.x));
        return new[] { (p, q), (p, t), (p, v), (q, r), (q, u), (r, v), (s, w), (v, u) };
    }

    private static void Build(SpiderWebVerification.Fixture f, int mirror, float angle, bool extend, int missing)
    {
        Vector2 c = new(0, -3), a = new(-3, 3), b = new(3, 3);
        Vector2 e = Vector2.Lerp(c, a, 0.5f), d = Vector2.Lerp(c, b, 0.5f);
        Vector2[] starts = { c, c, a, b }, ends = { a, b, d, e };
        Vector2 Transform(Vector2 p) => new Vector2(
            p.x * mirror * Mathf.Cos(angle) - p.y * Mathf.Sin(angle),
            p.x * mirror * Mathf.Sin(angle) + p.y * Mathf.Cos(angle)) + new Vector2(0.7f, -0.4f);
        for (int i = 0; i < 4; i++)
        {
            if (i == missing) continue;
            Vector2 u = starts[i], v = ends[i], delta = v - u;
            f.Line(Transform(extend ? u - delta * 0.4f : u), Transform(extend ? v + delta * 0.4f : v));
        }
    }

    private static int Count(SpiderWebVerification.Fixture f) => f.Shapes.Shapes.Count(s => s.Type == Shape.ShapeType.Goat);
    private static void Assert(SpiderWebVerification.Fixture f, int expected)
    {
        f.Rebuild();
        Require(Count(f) == expected, $"Expected {expected} goats, got {Count(f)}.");
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
#endif
