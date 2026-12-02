using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Triangulates an ordered polygon, preserving indices into the original outline.</summary>
internal static class PolygonTriangulator
{
    private const float GeometryEpsilon = 0.0001f;

    // 凹多角形を処理できる耳切り法です。頂点の時計回り／反時計回りの両方を扱います。
    public static List<int> Triangulate(IReadOnlyList<Vector3> vertices)
    {
        List<int> result = new();
        if (vertices.Count < 3 || Mathf.Abs(SignedArea(vertices)) <= GeometryEpsilon)
            return result;
        List<int> remaining = Enumerable.Range(0, vertices.Count).ToList();
        // Additional intersections often split a straight boundary into several edges.
        // Remove redundant points from the work list, retaining original mesh indices.
        bool removed = true;
        while (removed && remaining.Count > 3)
        {
            removed = false;
            for (int i = 0; i < remaining.Count; i++)
            {
                Vector3 previous = vertices[remaining[(i + remaining.Count - 1) % remaining.Count]];
                Vector3 current = vertices[remaining[i]];
                Vector3 next = vertices[remaining[(i + 1) % remaining.Count]];
                if (Mathf.Abs(Cross(previous, current, next)) <= GeometryEpsilon &&
                    Vector3.Dot(current - previous, current - next) <= 0f)
                {
                    remaining.RemoveAt(i);
                    removed = true;
                    break;
                }
            }
        }
        bool clockwise = SignedArea(vertices) < 0f;
        int guard = vertices.Count * vertices.Count;

        while (remaining.Count > 3 && guard-- > 0)
        {
            bool earFound = false;

            for (int index = 0; index < remaining.Count; index++)
            {
                int previous = remaining[(index - 1 + remaining.Count) % remaining.Count];
                int current = remaining[index];
                int next = remaining[(index + 1) % remaining.Count];

                if (!IsConvex(vertices[previous], vertices[current], vertices[next], clockwise) ||
                    ContainsAnotherVertex(vertices, remaining, previous, current, next))
                {
                    continue;
                }

                result.Add(previous);
                result.Add(current);
                result.Add(next);
                remaining.RemoveAt(index);
                earFound = true;
                break;
            }

            if (!earFound)
            {
                return new List<int>();
            }
        }

        if (remaining.Count == 3)
        {
            result.AddRange(remaining);
        }

        return result;
    }

    private static float SignedArea(IReadOnlyList<Vector3> vertices)
    {
        float area = 0f;
        for (int index = 0; index < vertices.Count; index++)
        {
            Vector3 current = vertices[index];
            Vector3 next = vertices[(index + 1) % vertices.Count];
            area += current.x * next.y - next.x * current.y;
        }

        return area * 0.5f;
    }

    private static bool IsConvex(Vector3 previous, Vector3 current, Vector3 next, bool clockwise)
    {
        float cross = Cross(previous, current, next);
        return clockwise ? cross < -GeometryEpsilon : cross > GeometryEpsilon;
    }

    private static bool ContainsAnotherVertex(
        IReadOnlyList<Vector3> vertices,
        List<int> remaining,
        int first,
        int second,
        int third)
    {
        foreach (int index in remaining)
        {
            if (index == first || index == second || index == third)
            {
                continue;
            }

            if (IsInsideTriangle(vertices[index], vertices[first], vertices[second], vertices[third]))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInsideTriangle(Vector3 point, Vector3 first, Vector3 second, Vector3 third)
    {
        float firstCross = Cross(first, second, point);
        float secondCross = Cross(second, third, point);
        float thirdCross = Cross(third, first, point);
        bool hasNegative = firstCross < -GeometryEpsilon || secondCross < -GeometryEpsilon || thirdCross < -GeometryEpsilon;
        bool hasPositive = firstCross > GeometryEpsilon || secondCross > GeometryEpsilon || thirdCross > GeometryEpsilon;

        return !(hasNegative && hasPositive);
    }

    private static float Cross(Vector3 first, Vector3 second, Vector3 third)
    {
        return (second.x - first.x) * (third.y - first.y) -
               (second.y - first.y) * (third.x - first.x);
    }

}
