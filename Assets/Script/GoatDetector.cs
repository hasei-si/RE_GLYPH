using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Four straight segments: C-A and C-B form a V; A-D and B-E cross at X,
/// with E strictly between C/A and D strictly between C/B. Extra geometry is ignored.
/// </summary>
internal static class GoatDetector
{
    private const float Epsilon = 0.00001f;

    // Reference fixture: angle ACB = 53.13 degrees, angles CAX/CBX = 29.74
    // degrees, AE/AC = BD/BC = 0.5, and both left/right length ratios = 1.
    // Deliberately broad bounds allow imperfect goats, but not collapsed horns.
    private const float MinBodyAngle = 25f;
    private const float MaxBodyAngle = 100f;
    private const float MinHornAngle = 15f;
    private const float MaxHornAngle = 65f;
    private const float MinHornFraction = 0.2f;
    private const float MaxHornFraction = 0.75f;
    private const float MinBalancedLengthRatio = 0.5f;

    public static List<Shape> Find(VertexManager manager) =>
        Enumerate(manager).Where(shape => shape != null).ToList();

    public static IEnumerable<Shape> Enumerate(VertexManager manager)
    {

        HashSet<string> keys = new();
        List<Line> lines = manager.lineManager.Lines.ToList();
        List<VertexManager.Vertex> sourceVertices = manager.Vertices.ToList();
        Vector2?[,] hits = new Vector2?[lines.Count, lines.Count];
        Dictionary<VertexManager.Vertex, int> vertexIds = new();
        for (int i = 0; i < sourceVertices.Count; i++) vertexIds[sourceVertices[i]] = i;
        Dictionary<(int, int), VertexManager.Vertex> vertexCache = new();
        VertexManager.Vertex VertexAt(int first, int second)
        {
            var key = (Mathf.Min(first, second), Mathf.Max(first, second));
            if (!vertexCache.TryGetValue(key, out var vertex))
            {
                Vector2 p = hits[first, second].Value;
                vertex = sourceVertices.FirstOrDefault(v => (v.Position - p).sqrMagnitude <= Epsilon * Epsilon);
                vertexCache[key] = vertex;
            }
            return vertex;
        }
        // Cache finite-segment intersections, including endpoints. Unrelated crossings
        // never split a required side, and no shared graph state is modified.
        for (int i = 0; i < lines.Count; i++)
        for (int j = i + 1; j < lines.Count; j++)
        {
            yield return null;
            if (Intersect(lines[i], lines[j], out Vector2 hit))
                hits[i, j] = hits[j, i] = hit;
        }

        for (int i = 0; i < lines.Count; i++)
        for (int j = i + 1; j < lines.Count; j++)
        {
            yield return null;
            if (!hits[i, j].HasValue) continue;
            Vector2 c = hits[i, j].Value;
            List<int> common = new();
            for (int candidate = 0; candidate < lines.Count; candidate++)
                if (candidate != i && candidate != j && hits[i, candidate].HasValue && hits[j, candidate].HasValue)
                    common.Add(candidate);
            foreach (int k in common)
            {
                yield return null;
                if (k == i || k == j || !hits[i, k].HasValue || !hits[j, k].HasValue) continue;
                Vector2 a = hits[i, k].Value;
                Vector2 d = hits[j, k].Value;
                foreach (int l in common)
                {
                    yield return null;
                    if (l == i || l == j || l == k || !hits[i, l].HasValue ||
                        !hits[j, l].HasValue || !hits[k, l].HasValue) continue;
                    Vector2 e = hits[i, l].Value;
                    Vector2 b = hits[j, l].Value;
                    Vector2 x = hits[k, l].Value;
                    if (!Between(e, c, a) || !Between(d, c, b) ||
                        !Between(x, a, d) || !Between(x, b, e)) continue;
                    if (!HasGoatProportions(c, a, e, x, d, b)) continue;

                    // Geometry, rather than the selected Line identities, defines a role.
                    List<VertexManager.Vertex> vertices = new()
                    { VertexAt(i, j), VertexAt(i, k), VertexAt(i, l), VertexAt(k, l), VertexAt(j, k), VertexAt(j, l) };
                    if (vertices.Any(v => v == null)) continue;
                    string key = string.Join(",", vertices.Select(v => vertexIds[v]).OrderBy(id => id));
                    if (!keys.Add(key)) continue;
                    Shape shape = new() { Type = Shape.ShapeType.Goat };
                    shape.Vertices.AddRange(vertices);
                    yield return shape;
                }
            }
        }

    }

    private static bool HasGoatProportions(Vector2 c, Vector2 a, Vector2 e,
        Vector2 x, Vector2 d, Vector2 b)
    {
        // Only the six detected intersections participate. Extending source Lines
        // or adding unrelated crossings cannot change these measurements.
        float leftSide = (a - c).magnitude;
        float rightSide = (b - c).magnitude;
        float leftHorn = (a - e).magnitude;
        float rightHorn = (b - d).magnitude;
        if (!Balanced(leftSide, rightSide) || !Balanced(leftHorn, rightHorn)) return false;
        if (!InRange(leftHorn / leftSide, MinHornFraction, MaxHornFraction) ||
            !InRange(rightHorn / rightSide, MinHornFraction, MaxHornFraction)) return false;

        return InRange(Vector2.Angle(a - c, b - c), MinBodyAngle, MaxBodyAngle) &&
            InRange(Vector2.Angle(c - a, x - a), MinHornAngle, MaxHornAngle) &&
            InRange(Vector2.Angle(c - b, x - b), MinHornAngle, MaxHornAngle);
    }

    private static bool Balanced(float first, float second) =>
        Mathf.Min(first, second) >= Mathf.Max(first, second) * MinBalancedLengthRatio;

    private static bool InRange(float value, float minimum, float maximum) =>
        value >= minimum && value <= maximum;

    private static bool Between(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 delta = b - a;
        float length = delta.magnitude;
        if (length <= Epsilon) return false;
        Vector2 direction = delta / length;
        float projection = Vector2.Dot(p - a, direction);
        return Mathf.Abs(Cross(p - a, direction)) <= Epsilon &&
            projection > Epsilon && projection < length - Epsilon;
    }

    private static bool Intersect(Line first, Line second, out Vector2 hit)
    {
        Vector2 a = first.StartNode.transform.position;
        Vector2 b = first.EndNode.transform.position;
        Vector2 c = second.StartNode.transform.position;
        Vector2 d = second.EndNode.transform.position;
        Vector2 u = b - a, v = d - c;
        hit = default;
        if (u.magnitude <= Epsilon || v.magnitude <= Epsilon ||
            Mathf.Abs(Cross(u.normalized, v.normalized)) <= Epsilon) return false;
        float denominator = Cross(u, v);
        float t = Cross(c - a, v) / denominator;
        float s = Cross(c - a, u) / denominator;
        if (t < -Epsilon / u.magnitude || t > 1 + Epsilon / u.magnitude ||
            s < -Epsilon / v.magnitude || s > 1 + Epsilon / v.magnitude) return false;
        // Match the graph's crossing exactly. Vector arithmetic here used to round
        // differently from IntersectionManager's scalar expression on Mono.
        hit = IntersectionManager.CalculateIntersectionPoint(a, b, c, d);
        return true;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
}

