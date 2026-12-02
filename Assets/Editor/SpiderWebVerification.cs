#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Run from Tools/Tests or with -executeMethod SpiderWebVerification.Run.</summary>
public static class SpiderWebVerification
{
    private static readonly Vector2[] Hexagon =
    {
        new(3, 0), new(2, 3), new(-2, 3), new(-3, 0), new(-2, -3), new(2, -3)
    };

    [MenuItem("Tools/Tests/Verify SpiderWeb Detection")]
    public static void Run()
    {
        int passed = 0;
        Check("endpoint outline, deduplication, triangles and scoring", f =>
        {
            f.Web(Vector2.zero);
            f.AssertWebs(1);
            int triangles = f.Shapes.Shapes.Count(s => s.Type == Shape.ShapeType.Triangle);
            // The existing graph keeps three separate center vertices. Compare against
            // its actual triangle detector rather than assuming it yields six triangles.
            ((List<Shape>)f.Shapes.Shapes).Clear();
            Invoke(f.Shapes, "FindTriangles");
            Require(f.Shapes.Shapes.Count == triangles, "Existing triangle detection must remain unchanged.");
            f.Rebuild();
            f.AssertWebs(1);
            ScoreManager score = f.Root.AddComponent<ScoreManager>();
            Set(score, "shapeManager", f.Shapes);
            Invoke(score, "AddRoundEndScore", 1);
            Require(score.CurrentScore == 2000 + triangles * 100, "SpiderWeb must add 2000 alongside triangles.");
        }, ref passed);
        Check("outline crosses spoke interiors", f =>
        {
            f.Spokes(Vector2.zero, 2);
            f.Polygon(Hexagon);
            f.AssertWebs(1);
        }, ref passed);
        Check("triangular outline: one Line crosses two spokes", f =>
        {
            f.Spokes(Vector2.zero, 4);
            f.Polygon(new Vector2(0, 6), new Vector2(-6, -3), new Vector2(6, -3));
            f.AssertWebs(1);
        }, ref passed);
        Check("distorted outline", f =>
        {
            f.Spokes(Vector2.zero, 3);
            f.Polygon(Hexagon.Select((p, i) => p * (i % 2 == 0 ? 0.8f : 1.3f)).ToArray());
            f.AssertWebs(1);
        }, ref passed);
        Check("extra outline intersections and coincident Node", f =>
        {
            f.Web(Vector2.zero);
            f.Node(Vector2.zero);
            f.Line(new Vector2(-5, 1), new Vector2(5, 1));
            f.Rebuild();
            int count = f.WebCount;
            Require(count >= 1, "Additional intersections must not hide the original web.");
            f.Rebuild();
            f.AssertWebs(count);
        }, ref passed);
        Check("six Lines ending at center are not three through Lines", f =>
        {
            foreach (Vector2 point in Hexagon)
                f.Line(Vector2.zero, point);
            f.Polygon(Hexagon);
            f.AssertWebs(0);
        }, ref passed);
        Check("one of three Lines ends at center", f =>
        {
            f.Line(Vector2.zero, Hexagon[0]);
            f.Line(Hexagon[1], Hexagon[4]);
            f.Line(Hexagon[2], Hexagon[5]);
            f.Polygon(Hexagon);
            f.AssertWebs(0);
        }, ref passed);
        Check("three nearby intersections are not concurrent", f =>
        {
            f.Line(Hexagon[0], Hexagon[3]);
            f.Line(Hexagon[1], Hexagon[4]);
            f.Line(Hexagon[2] + new Vector2(0.01f, 0), Hexagon[5] + new Vector2(0.01f, 0));
            f.Polygon(Hexagon);
            f.AssertWebs(0);
        }, ref passed);
        Check("open outline", f =>
        {
            f.Spokes(Vector2.zero, 1);
            for (int i = 0; i < 5; i++)
                f.Line(Hexagon[i], Hexagon[i + 1]);
            f.AssertWebs(0);
        }, ref passed);
        Check("closed outline missing a spoke direction", f =>
        {
            f.Line(Hexagon[0], Hexagon[3]);
            f.Line(Hexagon[1], Hexagon[4]);
            f.Line(Hexagon[2], Hexagon[5] * 0.1f);
            f.Polygon(Hexagon);
            f.AssertWebs(0);
        }, ref passed);
        Check("two independent webs", f =>
        {
            f.Web(new Vector2(-10, 0));
            f.Web(new Vector2(10, 0));
            f.AssertWebs(2);
        }, ref passed);
        foreach (bool outerFirst in new[] { false, true })
        Check($"same three Lines, largest outline (outer first: {outerFirst})", f =>
        {
            f.Spokes(Vector2.zero, 3);
            Vector2[] outer = Hexagon.Select(p => p * 2).ToArray();
            f.Polygon(outerFirst ? outer.Reverse().ToArray() : Hexagon);
            f.Polygon(outerFirst ? Hexagon.Reverse().ToArray() : outer);
            f.AssertWebs(1);
            Shape web = f.Shapes.Shapes.Single(s => s.Type == Shape.ShapeType.SpiderWeb);
            Require(web.Vertices[0].Position.sqrMagnitude < 1e-10f, "Center must remain the first vertex.");
            Require(web.Vertices.Count == 7 && outer.All(p => web.Vertices.Skip(1).Any(v =>
                (v.Position - p).sqrMagnitude < 1e-10f)), "Must retain the larger hexagon's vertices.");
            Require(Math.Abs(OutlineArea(web) - 120) < 0.001, "Must select area 120, not inner area 30.");
            ScoreManager score = f.Root.AddComponent<ScoreManager>();
            Set(score, "shapeManager", f.Shapes);
            Invoke(score, "AddRoundEndScore", 1);
            int triangles = f.Shapes.Shapes.Count(s => s.Type == Shape.ShapeType.Triangle);
            Require(score.CurrentScore == 2000 + triangles * 100, "Alternative outlines must score only one web.");
        }, ref passed);
        Check("same center with four Lines preserves all four distinct triples", f =>
        {
            f.Spokes(Vector2.zero, 3);
            f.Line(new Vector2(0, -9), new Vector2(0, 9));
            f.Polygon(Hexagon);
            f.AssertWebs(4);
        }, ref passed);
        Check("screenshot layout with a shortcut outline", f =>
        {
            Vector2[] outline = BuildShortcutWeb(f);
            f.AssertWebs(1);
            Shape web = f.Shapes.Shapes.Single(s => s.Type == Shape.ShapeType.SpiderWeb);
            Shape expected = new();
            expected.Vertices.Add(new VertexManager.Vertex { Position = Vector2.zero });
            expected.Vertices.AddRange(outline.Select(p => new VertexManager.Vertex { Position = p }));
            Require(Math.Abs(OutlineArea(web) - OutlineArea(expected)) < 0.001,
                "The shortcut must not replace the larger original outline.");
        }, ref passed);
        Check("ordinary triangle regression", f =>
        {
            f.Polygon(new Vector2(0, 3), new Vector2(-3, -2), new Vector2(3, -2));
            f.AssertWebs(0);
            Require(f.Shapes.Shapes.Count(s => s.Type == Shape.ShapeType.Triangle) == 1, "Triangle regression.");
        }, ref passed);
        Check("pentagram regression", f =>
        {
            Vector2[] nodes = Enumerable.Range(0, 5).Select(i =>
                new Vector2(Mathf.Cos(i * Mathf.PI * 2 / 5), Mathf.Sin(i * Mathf.PI * 2 / 5)) * 3).ToArray();
            for (int i = 0; i < 5; i++)
                f.Line(nodes[i], nodes[(i + 2) % 5]);
            f.AssertWebs(0);
            Require(f.Shapes.Shapes.Count(s => s.Type == Shape.ShapeType.Star) == 1, "Pentagram regression.");
        }, ref passed);
        Debug.Log($"SpiderWeb verification: {passed} cases passed.");
    }

    private static void Check(string name, Action<Fixture> test, ref int passed)
    {
        using Fixture fixture = new();
        try { test(fixture); }
        catch (Exception error) { throw new Exception("SpiderWeb verification failed: " + name, error); }
        passed++;
        Debug.Log("PASS: " + name);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static double OutlineArea(Shape web)
    {
        double twiceArea = 0;
        for (int i = 1; i < web.Vertices.Count; i++)
        {
            Vector2 a = web.Vertices[i].Position;
            Vector2 b = web.Vertices[i + 1 < web.Vertices.Count ? i + 1 : 1].Position;
            twiceArea += (double)a.x * b.y - (double)a.y * b.x;
        }
        return Math.Abs(twiceArea) / 2;
    }

    internal static Vector2[] BuildShortcutWeb(Fixture f)
    {
        // Image-like layout, with the three spokes meeting exactly at the origin.
        Vector2[] outline = { new(-3, 0.13f), new(-0.03f, -2), new(2.5f, -2),
            new(2.7f, -0.117f), new(0.03f, 2), new(-2, 1.6f) };
        for (int i = 0; i < 3; i++) f.Line(outline[i], outline[i + 3]);
        f.Polygon(outline);
        f.Line(new Vector2(1, -2.5f), new Vector2(2.65f, 1.85f));
        return outline;
    }

    private static object Invoke(object target, string method, params object[] arguments) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(target, arguments);

    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    internal sealed class Fixture : IDisposable
    {
        public readonly GameObject Root = new("SpiderWeb verification (temporary)");
        public readonly ShapeManager Shapes;
        private readonly VertexManager vertices;
        private readonly IntersectionManager intersections;
        private readonly NodeManager nodes;
        private readonly LineManager lines;
        private readonly List<Node> nodeList;
        private readonly List<Line> lineList;
        private readonly List<IntersectionData> intersectionList;
        public int WebCount => Shapes.Shapes.Count(shape => shape.Type == Shape.ShapeType.SpiderWeb);

        public Fixture()
        {
            // Prevent Start/Update/OnEnable and scene-wide searches; only explicit rebuilds run.
            Root.SetActive(false);
            Shapes = Root.AddComponent<ShapeManager>();
            vertices = Root.AddComponent<VertexManager>();
            intersections = Root.AddComponent<IntersectionManager>();
            nodes = Root.AddComponent<NodeManager>();
            lines = Root.AddComponent<LineManager>();
            vertices.nodeManager = nodes;
            vertices.lineManager = lines;
            vertices.intersectionManager = intersections;
            Set(Shapes, "vertexManager", vertices);
            nodeList = (List<Node>)typeof(NodeManager).GetField("nodes", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(nodes);
            lineList = (List<Line>)typeof(LineManager).GetField("lines", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(lines);
            intersectionList = (List<IntersectionData>)typeof(IntersectionManager).GetField("intersections", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(intersections);
        }

        public Node Node(Vector2 position)
        {
            Node existing = nodeList.Find(node => ((Vector2)node.transform.position - position).sqrMagnitude < 1e-12f);
            if (existing != null) return existing;
            GameObject gameObject = new("Node");
            gameObject.transform.SetParent(Root.transform);
            gameObject.transform.position = position;
            Node result = gameObject.AddComponent<Node>();
            result.Initialize(nodeList.Count);
            nodeList.Add(result);
            return result;
        }

        public void Line(Vector2 a, Vector2 b)
        {
            GameObject gameObject = new("Line");
            gameObject.transform.SetParent(Root.transform);
            gameObject.AddComponent<LineRenderer>();
            Line line = gameObject.AddComponent<Line>();
            line.Initialize(Node(a), Node(b));
            lineList.Add(line);
        }

        public void Polygon(params Vector2[] positions)
        {
            for (int i = 0; i < positions.Length; i++)
                Line(positions[i], positions[(i + 1) % positions.Length]);
        }

        public void Spokes(Vector2 offset, float scale)
        {
            for (int i = 0; i < 3; i++)
                Line(offset + Hexagon[i] * scale, offset + Hexagon[i + 3] * scale);
        }

        public void Web(Vector2 offset)
        {
            Spokes(offset, 1);
            Polygon(Hexagon.Select(point => point + offset).ToArray());
        }

        public void AssertWebs(int expected)
        {
            Rebuild();
            Require(WebCount == expected, $"Expected {expected} webs, found {WebCount}.");
        }

        public void Rebuild()
        {
            intersectionList.Clear();
            for (int i = 0; i < lineList.Count; i++)
            for (int j = i + 1; j < lineList.Count; j++)
            {
                Line a = lineList[i];
                Line b = lineList[j];
                if (a.StartNode == b.StartNode || a.StartNode == b.EndNode ||
                    a.EndNode == b.StartNode || a.EndNode == b.EndNode)
                    continue;
                object[] positions = { (Vector2)a.StartNode.transform.position, (Vector2)a.EndNode.transform.position,
                    (Vector2)b.StartNode.transform.position, (Vector2)b.EndNode.transform.position };
                // Use the production intersection predicates, restricted to this fixture.
                if ((bool)Invoke(intersections, "IsIntersecting", positions))
                    intersectionList.Add(new IntersectionData { LineA = a, LineB = b,
                        Position = (Vector2)Invoke(intersections, "GetIntersectionPoint", positions) });
            }
            Invoke(vertices, "RebuildVertices");
            Invoke(vertices, "RebuildEdges");
            Invoke(Shapes, "Update");
        }

        public void Dispose() => UnityEngine.Object.DestroyImmediate(Root);
    }
}
#endif
