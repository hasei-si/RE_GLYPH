using System;
using System.Collections.Generic;
using UnityEngine;

// A star uses five finite straight strokes. Each pair must meet, and only the
// outermost two of the four meetings on each stroke can be its tips.
internal static class StarDetector
{
    private readonly struct Contact
    {
        public readonly Vector2 Point;
        public readonly double Along;
        public readonly bool Exists;
        public Contact(Vector2 point, double along)
        {
            Point = point;
            Along = along;
            Exists = true;
        }
    }

    public static IEnumerable<Shape> Enumerate(IReadOnlyList<Line> lines)
    {
        int count = lines.Count;
        if (count < 5) yield break;
        var start = new Vector2[count];
        var end = new Vector2[count];
        var contacts = new Contact[count, count];
        var support = new int[count];
        for (int i = 0; i < count; i++)
        {
            start[i] = lines[i].StartNode.transform.position;
            end[i] = lines[i].EndNode.transform.position;
            support[i] = i;
            for (int j = 0; j < i; j++)
            {
                yield return null;
                double dx = (double)end[i].x - start[i].x, dy = (double)end[i].y - start[i].y;
                double ex = (double)end[j].x - start[j].x, ey = (double)end[j].y - start[j].y;
                double x = (double)start[j].x - start[i].x, y = (double)start[j].y - start[i].y;
                double determinant = dx * ey - dy * ex;
                if (determinant == 0)
                {
                    if ((dx != 0 || dy != 0) && (ex != 0 || ey != 0) && x * dy == y * dx)
                        support[i] = support[j];
                    continue;
                }
                double t = (x * ey - y * ex) / determinant;
                double u = (x * dy - y * dx) / determinant;
                if (t < 0 || t > 1 || u < 0 || u > 1) continue;
                Vector2 point = new((float)(start[i].x + t * dx), (float)(start[i].y + t * dy));
                contacts[i, j] = new Contact(point, t);
                contacts[j, i] = new Contact(point, u);
            }
        }
        var chosen = new int[5];
        var extremes = new int[5, 2];
        var walk = new int[5];
        var keys = new HashSet<(int, int, int, int, int)>();
        foreach (var star in Choose(0, 0)) yield return star;

        IEnumerable<Shape> Choose(int depth, int first)
        {
            for (int i = first; i <= count - (5 - depth); i++)
            {
                yield return null;
                int j = 0;
                while (j < depth && contacts[i, chosen[j]].Exists) j++;
                if (j < depth) continue;
                chosen[depth] = i;
                if (depth < 4)
                {
                    foreach (var star in Choose(depth + 1, i + 1)) yield return star;
                }
                else if (FindCycle(contacts, chosen, extremes, walk))
                {
                    var ids = Array.ConvertAll(chosen, line => support[line]);
                    Array.Sort(ids);
                    if (keys.Add((ids[0], ids[1], ids[2], ids[3], ids[4])))
                        yield return BuildContour(contacts, chosen, walk);
                }
            }
        }
    }

    private static bool FindCycle(Contact[,] contacts, int[] chosen, int[,] extremes, int[] walk)
    {
        for (int i = 0; i < 5; i++)
        {
            double min = double.PositiveInfinity, max = double.NegativeInfinity;
            for (int j = 0; j < 5; j++)
            {
                if (i == j) continue;
                Contact hit = contacts[chosen[i], chosen[j]];
                for (int k = 0; k < j; k++)
                    if (k != i && contacts[chosen[i], chosen[k]].Point.Equals(hit.Point))
                        return false; // A collapsed tip or a triple crossing.
                if (hit.Along < min) { min = hit.Along; extremes[i, 0] = j; }
                if (hit.Along > max) { max = hit.Along; extremes[i, 1] = j; }
            }
        }

        // A tip must be an extreme on BOTH incident strokes. Walking these
        // tips leaves precisely two proper interior crossings on every stroke.
        int previous = extremes[0, 0], current = 0;
        for (int i = 0; i < 5; i++)
        {
            walk[i] = current;
            int next;
            if (extremes[current, 0] == previous) next = extremes[current, 1];
            else if (extremes[current, 1] == previous) next = extremes[current, 0];
            else return false;
            previous = current;
            current = next;
            if (current == 0 && i < 4) return false;
        }
        return current == 0 && previous == extremes[0, 0];
    }

    private static Shape BuildContour(Contact[,] contacts, int[] chosen, int[] walk)
    {
        Vector2 Meet(int a, int b) => contacts[chosen[walk[a % 5]], chosen[walk[b % 5]]].Point;
        // The walk follows the drawn star. Taking every second tip instead
        // follows its perimeter. The intervening notch lies on the two arms.
        var shape = new Shape { Type = Shape.ShapeType.Star };
        for (int i = 0; i < 5; i++)
        {
            int k = 2 * i;
            shape.Vertices.Add(new VertexManager.Vertex { Position = Meet(k + 4, k) });
            shape.Vertices.Add(new VertexManager.Vertex { Position = Meet(k + 4, k + 2) });
        }
        return shape;
    }
}
