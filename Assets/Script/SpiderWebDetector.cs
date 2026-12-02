using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Builds a private, position-merged graph without changing the graph used by other shapes.
/// A spoke must be one original Line passing through the center, never two joined Lines.
/// </summary>
internal sealed class SpiderWebDetector
{
    private const float Epsilon = 0.00001f;
    private readonly List<Point> points = new();
    private readonly List<Shape> shapes = new();
    private readonly Dictionary<string, (Shape Shape, double Area)> websBySpokes = new();
    private readonly Dictionary<(long, long), List<Point>> cells = new();

    private sealed class Point
    {
        public VertexManager.Vertex Vertex;
        public Vector2 Position => Vertex.Position;
        public readonly HashSet<Line> Lines = new();
        public readonly List<Link> Links = new();
        public int Id;
    }

    private sealed class Link
    {
        public Point Other;
        public Line Line;
    }

    public static List<Shape> Find(VertexManager manager) =>
        Enumerate(manager).Where(shape => shape != null).ToList();

    // Null is a cooperative checkpoint, not a detected shape.
    public static IEnumerable<Shape> Enumerate(VertexManager manager)
    {
        SpiderWebDetector detector = new();
        foreach (Shape step in detector.BuildGraph(manager)) yield return step;
        foreach (Shape step in detector.FindCenters()) yield return step;
        foreach (Shape shape in detector.shapes) yield return shape;
    }
    private IEnumerable<Shape> BuildGraph(VertexManager manager)
    {
        foreach (VertexManager.Vertex vertex in manager.Vertices)
        {
            yield return null;
            long x = (long)System.Math.Floor(vertex.Position.x / (double)Epsilon);
            long y = (long)System.Math.Floor(vertex.Position.y / (double)Epsilon);
            Point point = null;
            for (long dx = -1; dx <= 1; dx++)
            for (long dy = -1; dy <= 1; dy++)
                if (cells.TryGetValue((x + dx, y + dy), out var nearby))
                    foreach (Point candidate in nearby)
                        if ((candidate.Position - vertex.Position).sqrMagnitude <= Epsilon * Epsilon &&
                            (point == null || candidate.Id < point.Id)) point = candidate;
            if (point == null)
            {
                point = new Point { Vertex = vertex, Id = points.Count };
                points.Add(point);
                if (!cells.TryGetValue((x, y), out var bucket)) cells[(x, y)] = bucket = new List<Point>();
                bucket.Add(point);
            }

            if (vertex.Intersection != null)
            {
                point.Lines.Add(vertex.Intersection.LineA);
                point.Lines.Add(vertex.Intersection.LineB);
            }
        }

        foreach (Line line in manager.lineManager.Lines)
        {
            yield return null;
            Vector2 start = line.StartNode.transform.position;
            Vector2 end = line.EndNode.transform.position;
            // Also include Nodes lying inside a Line, even when that Node is not its endpoint.
            List<Point> onLine = points.Where(point => OnSegment(point.Position, start, end))
                .OrderBy(point => Vector2.Dot(point.Position - start, end - start)).ToList();
            foreach (Point point in onLine)
                point.Lines.Add(line);

            for (int i = 1; i < onLine.Count; i++)
            {
                Point a = onLine[i - 1];
                Point b = onLine[i];
                if ((a.Position - b.Position).sqrMagnitude <= Epsilon * Epsilon)
                    continue;
                a.Links.Add(new Link { Other = b, Line = line });
                b.Links.Add(new Link { Other = a, Line = line });
            }
        }
    }

    private IEnumerable<Shape> FindCenters()
    {
        foreach (Point center in points)
        {
            yield return null;
            List<Line> through = center.Lines.Where(line => PassesThrough(line, center.Position))
                .OrderBy(line => line.GetInstanceID()).ToList();
            for (int a = 0; a < through.Count - 2; a++)
            for (int b = a + 1; b < through.Count - 1; b++)
            for (int c = b + 1; c < through.Count; c++)
            {
                yield return null;
                Line[] spokes = { through[a], through[b], through[c] };
                if (!Concurrent(spokes[0], spokes[1], center.Position) ||
                    !Concurrent(spokes[1], spokes[2], center.Position) ||
                    !Concurrent(spokes[2], spokes[0], center.Position))
                    continue;
                foreach (Shape step in FindOutlines(center, spokes)) yield return step;
            }
        }
    }

    private static bool PassesThrough(Line line, Vector2 center)
    {
        Vector2 a = line.StartNode.transform.position;
        Vector2 b = line.EndNode.transform.position;
        // Signed projection is strictly interior: six endpoint-only spokes cannot pass.
        Vector2 direction = (b - a).normalized;
        return OnSegment(center, a, b) &&
            Vector2.Dot(center - a, direction) > Epsilon &&
            Vector2.Dot(b - center, direction) > Epsilon;
    }

    private static bool Concurrent(Line first, Line second, Vector2 center)
    {
        Vector2 a = first.StartNode.transform.position;
        Vector2 b = first.EndNode.transform.position;
        Vector2 c = second.StartNode.transform.position;
        Vector2 d = second.EndNode.transform.position;
        float denominator = Cross(b - a, d - c);
        // Reject coincident directions as well as parallel Lines.
        if (Mathf.Abs(Cross((b - a).normalized, (d - c).normalized)) <= Epsilon)
            return false;
        Vector2 intersection = a + (b - a) * (Cross(c - a, d - c) / denominator);
        return (intersection - center).sqrMagnitude <= Epsilon * Epsilon;
    }

    private IEnumerable<Shape> FindOutlines(Point center, Line[] spokes)
    {
        List<Vector2> directions = spokes.SelectMany(line => new[]
        {
            ((Vector2)line.StartNode.transform.position - center.Position).normalized,
            ((Vector2)line.EndNode.transform.position - center.Position).normalized
        }).OrderBy(direction => Mathf.Atan2(direction.y, direction.x)).ToList();

        Dictionary<Point, int> contacts = new();
        foreach (Point point in points)
        {
            yield return null;
            if (point == center)
                continue;
            for (int i = 0; i < directions.Count; i++)
            {
                Vector2 offset = point.Position - center.Position;
                if (Vector2.Dot(offset, directions[i]) > Epsilon &&
                    Mathf.Abs(Cross(offset, directions[i])) <= Epsilon &&
                    spokes.Any(line => point.Lines.Contains(line) &&
                        OnSegment(point.Position, line.StartNode.transform.position, line.EndNode.transform.position)))
                {
                    contacts[point] = i;
                    break;
                }
            }
        }
        if (Enumerable.Range(0, 6).Any(direction => !contacts.ContainsValue(direction)))
            yield break;

        // A simple cycle can contain only vertices in the non-spoke graph's 2-core.
        // Removing leaves is exact: it never removes a valid outline.
        Dictionary<Point, HashSet<Point>> neighbors = new();
        foreach (Point point in points)
        {
            yield return null;
            if (point == center) continue;
            neighbors[point] = new HashSet<Point>(point.Links
                .Where(link => link.Other != center && !spokes.Contains(link.Line)).Select(link => link.Other));
        }
        Queue<Point> leaves = new(neighbors.Where(pair => pair.Value.Count < 2).Select(pair => pair.Key));
        HashSet<Point> allowed = new(neighbors.Keys);
        while (leaves.Count > 0)
        {
            yield return null;
            Point leaf = leaves.Dequeue();
            if (!allowed.Remove(leaf)) continue;
            foreach (Point neighbor in neighbors[leaf])
                if (allowed.Contains(neighbor) && neighbors[neighbor].Remove(leaf) && neighbors[neighbor].Count < 2)
                    leaves.Enqueue(neighbor);
        }
        if (Enumerable.Range(0, 6).Any(direction => !contacts.Any(pair => pair.Value == direction && allowed.Contains(pair.Key))))
            yield break;

        // Every accepted cycle contains a direction-0 contact. Starting only there avoids
        // enumerating unrelated cycles; registration keeps the largest outline per Line triple.
        foreach (Point start in contacts.Where(pair => pair.Value == 0).Select(pair => pair.Key))
        {
            if (!allowed.Contains(start)) continue;
            List<Point> path = new() { start };
            HashSet<Point> visited = new() { start };
            foreach (Shape step in SearchOutline(start, center, spokes, contacts, path, visited, allowed, 1)) yield return step;
        }
    }

    private IEnumerable<Shape> SearchOutline(Point start, Point center, Line[] spokes,
        Dictionary<Point, int> contacts, List<Point> path, HashSet<Point> visited, HashSet<Point> allowed, int mask)
    {
        Point current = path[path.Count - 1];
        foreach (Link link in current.Links)
        {
            yield return null;
            Point next = link.Other;
            if (!allowed.Contains(next) || next == center || spokes.Contains(link.Line))
                continue;
            if (next == start)
            {
                if (path.Count >= 3 && path[1].Id < current.Id && mask == 63 && CanAppend(path, start) &&
                    EnclosesCenter(path, center.Position) && ContactsInOrder(path, contacts))
                    AddShape(center, spokes, path);
                continue;
            }
            if (visited.Contains(next) || !CanAppend(path, next))
                continue;

            visited.Add(next);
            path.Add(next);
            int nextMask = contacts.TryGetValue(next, out int direction) ? mask | (1 << direction) : mask;
            foreach (Shape step in SearchOutline(start, center, spokes, contacts, path, visited, allowed, nextMask)) yield return step;
            path.RemoveAt(path.Count - 1);
            visited.Remove(next);
        }
    }

    // Allow additional crossings on a distorted outline. The six selected contacts must
    // occur in angular order on the cycle, in either traversal direction.
    private static bool ContactsInOrder(List<Point> path, Dictionary<Point, int> contacts)
    {
        for (int step = -1; step <= 1; step += 2)
        {
            int expected = 1;
            for (int i = 1; i < path.Count && expected < 6; i++)
            {
                int index = step > 0 ? i : path.Count - i;
                if (contacts.TryGetValue(path[index], out int direction) && direction == expected)
                    expected++;
            }
            if (expected == 6)
                return true;
        }
        return false;
    }

    private static bool CanAppend(List<Point> path, Point next)
    {
        Vector2 a = path[path.Count - 1].Position;
        Vector2 b = next.Position;
        // Adjacent segments share an endpoint; every other contact is a self-intersection.
        for (int i = 0; i < path.Count - 2; i++)
        {
            if (next == path[0] && i == 0)
                continue;
            if (SegmentsTouch(a, b, path[i].Position, path[i + 1].Position))
                return false;
        }
        return true;
    }

    private static bool EnclosesCenter(List<Point> path, Vector2 center)
    {
        float angle = 0;
        for (int i = 0; i < path.Count; i++)
        {
            Vector2 a = path[i].Position;
            Vector2 b = path[(i + 1) % path.Count].Position;
            if (OnSegment(center, a, b))
                return false;
            a -= center;
            b -= center;
            angle += Mathf.Atan2(Cross(a, b), Vector2.Dot(a, b));
        }
        return Mathf.Abs(angle) > Mathf.PI;
    }

    private void AddShape(Point center, Line[] spokes, List<Point> path)
    {
        string key = string.Join(",", spokes.Select(line => line.GetInstanceID()).OrderBy(id => id));
        double area = OutlineArea(path);
        Shape shape;
        if (websBySpokes.TryGetValue(key, out var existing))
        {
            // Equal-area alternatives retain the first outline. Only strictly larger ones replace it.
            if (area <= existing.Area) return;
            shape = existing.Shape;
            shape.Vertices.Clear();
        }
        else
        {
            shape = new Shape { Type = Shape.ShapeType.SpiderWeb };
            shapes.Add(shape);
        }

        // Keep the visualizer's center-first, ordered-outline format. Shapes are yielded
        // only after all candidates have been examined, so consumers see the final outline.
        shape.Vertices.Add(center.Vertex);
        shape.Vertices.AddRange(path.Select(point => point.Vertex));
        websBySpokes[key] = (shape, area);
    }

    private static double OutlineArea(List<Point> path)
    {
        // Shoelace formula, translated near the origin to reduce cancellation.
        Vector2 origin = path[0].Position;
        double twiceArea = 0;
        for (int i = 0; i < path.Count; i++)
        {
            Vector2 a = path[i].Position;
            Vector2 b = path[(i + 1) % path.Count].Position;
            double ax = (double)a.x - origin.x, ay = (double)a.y - origin.y;
            double bx = (double)b.x - origin.x, by = (double)b.y - origin.y;
            twiceArea += ax * by - ay * bx;
        }
        return System.Math.Abs(twiceArea) * 0.5;
    }

    private static bool OnSegment(Vector2 point, Vector2 a, Vector2 b)
    {
        Vector2 delta = b - a;
        float length = delta.magnitude;
        if (length <= Epsilon)
            return (point - a).sqrMagnitude <= Epsilon * Epsilon;
        Vector2 direction = delta / length;
        float projection = Vector2.Dot(point - a, direction);
        return Mathf.Abs(Cross(point - a, direction)) <= Epsilon &&
            projection >= -Epsilon && projection <= length + Epsilon;
    }

    private static bool SegmentsTouch(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        if (OnSegment(a, c, d) || OnSegment(b, c, d) ||
            OnSegment(c, a, b) || OnSegment(d, a, b))
            return true;
        return ((Cross(b - a, c - a) > 0) != (Cross(b - a, d - a) > 0)) &&
            ((Cross(d - c, a - c) > 0) != (Cross(d - c, b - c) > 0));
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
}

