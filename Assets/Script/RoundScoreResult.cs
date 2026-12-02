using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>A frozen receipt. Presentation never runs detectors or calculates awards.</summary>
public sealed class RoundScoreResult
{
    public sealed class Group
    {
        public Shape.ShapeType Type { get; }
        public string Name { get; }
        public int Count { get; }
        public int Points { get; }
        public IReadOnlyList<Vector3[]> Paths { get; }

        internal Group(Shape.ShapeType type, string name, int unitPoints, List<Shape> shapes)
        {
            Type = type;
            Name = name;
            Count = shapes.Count;
            Points = Count * unitPoints;
            Paths = shapes.SelectMany(ScoreShapeOutline.Build).ToList().AsReadOnly();
        }
    }

    public int Round { get; }
    public int PreviousScore { get; }
    public int BaseScore { get; }
    public int AwardedScore { get; }
    public int PointsPerIntersection { get; }
    public int IntersectionPoints => Intersections.Count * PointsPerIntersection;
    public IReadOnlyList<Vector3> Intersections { get; }
    public IReadOnlyList<Group> Groups { get; }
    public IReadOnlyList<(string Name, decimal Factor)> Modifiers { get; }
    public decimal Multiplier { get; }

    public RoundScoreResult(int round, int previousScore, IEnumerable<Shape> shapes,
        IEnumerable<Vector3> intersections, decimal multiplier,
        IEnumerable<(string Name, decimal Factor)> modifiers, int pointsPerIntersection = 0)
    {
        if (pointsPerIntersection < 0) throw new ArgumentOutOfRangeException(nameof(pointsPerIntersection));
        Round = round;
        PreviousScore = previousScore;
        Multiplier = multiplier;
        Modifiers = modifiers.ToList().AsReadOnly();
        Intersections = intersections.ToList().AsReadOnly();
        PointsPerIntersection = pointsPerIntersection;
        Groups = shapes.GroupBy(s => s.Type)
            .Where(g => ScoreManager.PointsFor(g.Key) != 0)
            .OrderBy(g => g.Key)
            .Select(g => new Group(g.Key, ScoreManager.NameFor(g.Key), ScoreManager.PointsFor(g.Key), g.ToList()))
            .ToList().AsReadOnly();
        BaseScore = Groups.Sum(g => g.Points) + IntersectionPoints;
        // Preserve decimal arithmetic and the single final floor of the original scorer.
        AwardedScore = (int)decimal.Floor(BaseScore * Multiplier);
    }

    public int Count(Shape.ShapeType type) => Groups.FirstOrDefault(g => g.Type == type)?.Count ?? 0;

    public IEnumerable<Group> InOrder(IEnumerable<Shape.ShapeType> order)
    {
        HashSet<Shape.ShapeType> used = new();
        foreach (Shape.ShapeType type in order ?? Array.Empty<Shape.ShapeType>())
        {
            Group group = Groups.FirstOrDefault(g => g.Type == type);
            if (group != null && used.Add(type)) yield return group;
        }
        // New or omitted types are still presented exactly once.
        foreach (Group group in Groups)
            if (used.Add(group.Type)) yield return group;
    }
}

/// <summary>Only interprets already-detected vertices; no matching or deduplication changes.</summary>
public static class ScoreShapeOutline
{
    public static IEnumerable<Vector3[]> Build(Shape shape)
    {
        Vector3[] points = shape.Vertices.Select(v => (Vector3)v.Position).ToArray();
        if (shape.Type == Shape.ShapeType.Goat && points.Length == 6)
        {
            // Detector order: C,A,E,X,D,B. Include both crossing strokes, clipped to the role.
            yield return new[] { points[0], points[1], points[4] };
            yield return new[] { points[0], points[5], points[2] };
        }
        else if (shape.Type == Shape.ShapeType.Star)
        {
            // Even contour indices are tips. Step across one tip on each stroke.
            if (points.Length == 10)
                yield return new[] { points[0], points[4], points[8], points[2], points[6], points[0] };
        }
        else
        {
            int start = shape.Type == Shape.ShapeType.SpiderWeb ? 1 : 0;
            if (points.Length - start < 3) yield break;
            yield return points.Skip(start).Concat(new[] { points[start] }).ToArray();
        }
    }
}
