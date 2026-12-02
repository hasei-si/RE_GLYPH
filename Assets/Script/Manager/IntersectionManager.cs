using UnityEngine;
using System.Collections.Generic;

public class IntersectionManager : MonoBehaviour
{
    public int CurrentIntersectionCount { get; private set; }
    private readonly List<IntersectionData> intersections = new();


    public IReadOnlyList<IntersectionData> Intersections
        => intersections;


    public int GetIntersectionCount()
    {
        return CurrentIntersectionCount;
    }

    // VertexManager owns refresh ordering; this never searches the scene.
    public void Rebuild(IReadOnlyList<Line> lines)
    {
        int count = 0;
        intersections.Clear();

        for (int i = 0; i < lines.Count; i++)
        {
            for (int j = i + 1; j < lines.Count; j++)
            {
                if (lines[i].StartNode == lines[j].StartNode ||
                    lines[i].StartNode == lines[j].EndNode ||
                    lines[i].EndNode == lines[j].StartNode ||
                    lines[i].EndNode == lines[j].EndNode)
                {
                    continue;
                }

                if (IsIntersecting(
                    lines[i].StartNode.transform.position,
                    lines[i].EndNode.transform.position,
                    lines[j].StartNode.transform.position,
                    lines[j].EndNode.transform.position))
                {
                    count++;

                    IntersectionData data = new();

                    data.Position = GetIntersectionPoint(
                        lines[i].StartNode.transform.position,
                        lines[i].EndNode.transform.position,
                        lines[j].StartNode.transform.position,
                        lines[j].EndNode.transform.position);

                    data.LineA = lines[i];
                    data.LineB = lines[j];

                    intersections.Add(data);
                }
            }
        }

        CurrentIntersectionCount = count;
    }

    bool IsIntersecting(Vector2 a1, Vector2 a2,
                        Vector2 b1, Vector2 b2)
    {
        float denominator =
            (a2.x - a1.x) * (b2.y - b1.y) -
            (a2.y - a1.y) * (b2.x - b1.x);

        if (Mathf.Abs(denominator) < 0.0001f)
            return false;

        float ua =
            ((b2.x - b1.x) * (a1.y - b1.y) -
             (b2.y - b1.y) * (a1.x - b1.x))
            / denominator;

        float ub =
            ((a2.x - a1.x) * (a1.y - b1.y) -
             (a2.y - a1.y) * (a1.x - b1.x))
            / denominator;

        return ua >= 0 && ua <= 1 &&
               ub >= 0 && ub <= 1;
    }

    Vector2 GetIntersectionPoint(
    Vector2 a1, Vector2 a2,
    Vector2 b1, Vector2 b2)
        => CalculateIntersectionPoint(a1, a2, b1, b2);

    // Shared with role detection so a crossing has one numerical representation.
    // Keep the original scalar arithmetic and rounding used by the vertex graph.
    internal static Vector2 CalculateIntersectionPoint(
        Vector2 a1, Vector2 a2, Vector2 b1, Vector2 b2)
    {
        float denominator =
            (a2.x - a1.x) * (b2.y - b1.y) -
            (a2.y - a1.y) * (b2.x - b1.x);

        float ua =
            ((b2.x - b1.x) * (a1.y - b1.y) -
             (b2.y - b1.y) * (a1.x - b1.x))
            / denominator;

        return new Vector2(
            a1.x + ua * (a2.x - a1.x),
            a1.y + ua * (a2.y - a1.y)
        );
    }

    public List<IntersectionData> GetIntersectionsOnLine(Line targetLine)
    {
        List<IntersectionData> result = new();

        foreach (IntersectionData intersection in intersections)
        {
            if (intersection.LineA == targetLine ||
                intersection.LineB == targetLine)
            {
                result.Add(intersection);
            }
        }

        result.Sort((a, b) =>
        {
            float distanceA =
                Vector2.Distance(
                    targetLine.StartNode.transform.position,
                    a.Position);

            float distanceB =
                Vector2.Distance(
                    targetLine.StartNode.transform.position,
                    b.Position);

            return distanceA.CompareTo(distanceB);
        });



        return result;
    }
}
