using System.Collections.Generic;
using UnityEngine;
using System.Collections;

public class LineManager : MonoBehaviour
{
    [SerializeField] private NodeManager nodeManager;
    [SerializeField] private Line linePrefab;
    [SerializeField] private ShapeManager shapes;
    [SerializeField] private int lineCount =9;

    [Header("Intersection Snap")]
    [Tooltip("Align a dragged node's Line through the crossing of two stationary Lines.")]
    [SerializeField] private bool enableIntersectionSnap = true;
    [SerializeField, Min(0f)] private float snapDistancePixels = 18f;

    private const float SnapPrecision = 0.00001f;

    private readonly List<Line> lines = new();
    public IReadOnlyList<Line> Lines => lines;

    /// <summary>
    /// Returns a snapped position without moving other nodes or changing shape tolerances.
    /// A null node places a new node at an existing crossing.
    /// </summary>
    public Vector2 SnapNodePosition(Node movingNode, Vector2 requested, Camera camera)
    {
        if (!enableIntersectionSnap || snapDistancePixels <= 0f || camera == null)
            return requested;

        Vector3 screen = camera.WorldToScreenPoint(requested);
        if (screen.z <= 0f)
            return requested;

        Vector2 best = requested;
        float bestDistance = snapDistancePixels * snapDistancePixels;
        List<Line> incidentLines = new();
        if (movingNode != null)
            foreach (Line line in lines)
                if (line != null && line.gameObject.activeInHierarchy &&
                    (line.StartNode == movingNode || line.EndNode == movingNode)) incidentLines.Add(line);
        RefreshSnapCache(movingNode);
        foreach (var crossing in snapCrossings)
        {
            Vector2 a = crossing.A, b = crossing.B, c = crossing.C, d = crossing.D, center = crossing.Center;
            if (movingNode == null)
            {
                Consider(center);
                continue;
            }
            foreach (Line incident in incidentLines)
            {
                Node fixedNode = incident.StartNode == movingNode ? incident.EndNode : incident.StartNode;
                if (fixedNode == null) continue;
                Vector2 anchor = fixedNode.transform.position;
                Vector2 axis = center - anchor;
                if (axis.sqrMagnitude <= SnapPrecision * SnapPrecision) continue;
                Vector2 candidate = anchor + axis * (Vector2.Dot(requested - anchor, axis) / axis.sqrMagnitude);
                if (!TryInteriorIntersection(anchor, candidate, a, b, out Vector2 firstCross) ||
                    !TryInteriorIntersection(anchor, candidate, c, d, out Vector2 secondCross) ||
                    (firstCross - center).sqrMagnitude > SnapPrecision * SnapPrecision ||
                    (secondCross - center).sqrMagnitude > SnapPrecision * SnapPrecision)
                    continue;
                Consider(candidate);
            }
        }        return best;

        void Consider(Vector2 candidate)
        {
            Vector3 projected = camera.WorldToScreenPoint(candidate);
            if (projected.z <= 0f || !camera.pixelRect.Contains(projected)) return;
            float distance = ((Vector2)projected - (Vector2)screen).sqrMagnitude;
            if (distance > bestDistance) return;
            bestDistance = distance;
            best = candidate;
        }
    }

    private readonly List<(Line Line, Node Start, Node End, Vector2 A, Vector2 B)> snapLines = new();
    private readonly List<(Line Line, Node Start, Node End, Vector2 A, Vector2 B)> snapScratch = new();
    private readonly List<(Vector2 A, Vector2 B, Vector2 C, Vector2 D, Vector2 Center)> snapCrossings = new();

    private void RefreshSnapCache(Node movingNode)
    {
        snapScratch.Clear();
        foreach (Line line in lines)
            if (CanAnchorSnap(line, movingNode))
                snapScratch.Add((line, line.StartNode, line.EndNode, line.StartNode.transform.position, line.EndNode.transform.position));
        bool changed = snapLines.Count != snapScratch.Count;
        for (int i = 0; !changed && i < snapLines.Count; i++) changed = !snapLines[i].Equals(snapScratch[i]);
        if (!changed) return;
        snapLines.Clear();
        snapLines.AddRange(snapScratch);
        snapCrossings.Clear();
        for (int i = 0; i < snapLines.Count - 1; i++)
        for (int j = i + 1; j < snapLines.Count; j++)
        {
            var first = snapLines[i];
            var second = snapLines[j];
            if (TryInteriorIntersection(first.A, first.B, second.A, second.B, out Vector2 center))
                snapCrossings.Add((first.A, first.B, second.A, second.B, center));
        }
    }
    private static bool CanAnchorSnap(Line line, Node movingNode)
    {
        return line != null && line.gameObject.activeInHierarchy &&
            line.StartNode != null && line.EndNode != null &&
            line.StartNode != movingNode && line.EndNode != movingNode;
    }

    private static bool TryInteriorIntersection(Vector2 a, Vector2 b, Vector2 c, Vector2 d, out Vector2 point)
    {
        point = default;
        Vector2 first = b - a;
        Vector2 second = d - c;
        float denominator = Cross(first, second);
        // Match the intersection/detector precision; parallel or coincident Lines
        // and endpoint-only contacts must never serve as a three-Line center.
        if (Mathf.Abs(denominator) < 0.0001f ||
            Mathf.Abs(Cross(first.normalized, second.normalized)) <= SnapPrecision)
            return false;
        float t = Cross(c - a, second) / denominator;
        float u = Cross(c - a, first) / denominator;
        if (t * first.magnitude <= SnapPrecision || (1f - t) * first.magnitude <= SnapPrecision ||
            u * second.magnitude <= SnapPrecision || (1f - u) * second.magnitude <= SnapPrecision)
            return false;
        point = a + t * first;
        return true;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

    private IEnumerator Start()
    {
        yield return null;

        GenerateLines();
    }

    private void GenerateLines()
    {
        if (nodeManager == null || nodeManager.IsDebugMode || nodeManager.Nodes.Count < 2)
            return;

        GenerateConnections(Mathf.Max(lineCount, nodeManager.Nodes.Count - 1));
    }

    internal bool TryResetBoard()
    {
        if (nodeManager == null) return false;
        var nodes = nodeManager.Nodes;
        foreach (Node node in nodes)
            if (node == null) return false;
        foreach (Line line in lines)
            if (line == null) return false;
        int count = lines.Count;
        if ((count > 0 && linePrefab == null) || count > (long)nodes.Count * (nodes.Count - 1) / 2 ||
            !nodeManager.TryPlanPositions(nodes.Count, out var positions)) return false;

        // Keep node identities (and future node abilities). Remove both ends of each old edge.
        while (lines.Count > 0) RemoveLine(lines[lines.Count - 1]);
        snapLines.Clear();
        snapScratch.Clear();
        snapCrossings.Clear();
        for (int i = 0; i < nodes.Count; i++) nodes[i].ResetBoardPosition(positions[i]);
        GenerateConnections(count);
        Physics2D.SyncTransforms();
        if (shapes == null) shapes = FindAnyObjectByType<ShapeManager>();
        if (shapes != null) shapes.RefreshAfterBoardReset();
        else FindAnyObjectByType<VertexManager>()?.EnsureCurrent();
        return true;
    }

    private void GenerateConnections(int requested)
    {
        var nodes = new List<Node>(nodeManager.Nodes);
        for (int i = 0; i < nodes.Count; i++)
        {
            int j = Random.Range(i, nodes.Count);
            (nodes[i], nodes[j]) = (nodes[j], nodes[i]);
        }

        // The initial board's spanning path, shortened when skills removed more lines.
        int pathLength = Mathf.Min(nodes.Count - 1, requested);
        for (int i = 0; i < pathLength; i++) AddLine(nodes[i], nodes[i + 1]);
        if (lines.Count >= requested) return;

        var remaining = new List<(Node A, Node B)>();
        for (int i = 0; i < nodes.Count; i++)
        for (int j = i + 2; j < nodes.Count; j++)
            remaining.Add((nodes[i], nodes[j]));
        int extra = Mathf.Min(requested - lines.Count, remaining.Count);
        for (int i = 0; i < extra; i++)
        {
            int j = Random.Range(i, remaining.Count);
            (remaining[i], remaining[j]) = (remaining[j], remaining[i]);
            AddLine(remaining[i].A, remaining[i].B);
        }
    }

    private bool LineExists(Node a, Node b)
    {
        foreach (Line line in lines)
        {
            bool sameDirection =
                line.StartNode == a &&
                line.EndNode == b;

            bool reverseDirection =
                line.StartNode == b &&
                line.EndNode == a;

            if (sameDirection || reverseDirection)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Adds a managed line between two distinct, currently unconnected nodes.
    /// This is shared by initial generation, debug tools, and future skills.
    /// </summary>
    public bool AddLine(Node a, Node b)
    {
        if (linePrefab == null || a == null || b == null || a == b || LineExists(a, b))
        {
            return false;
        }

        Line newLine =
            Instantiate(linePrefab, transform);

        newLine.Initialize(a, b);

        a.AddConnection(b);
        b.AddConnection(a);

        lines.Add(newLine);
        return true;
    }

    public bool HasRemovableLine()
    {
        foreach (Line line in lines)
            if (line != null && line.gameObject.activeInHierarchy &&
                line.StartNode != null && line.EndNode != null) return true;
        return false;
    }

    public bool RemoveLine(Line line)
    {
        if (line == null || !lines.Remove(line)) return false;
        Node start = line.StartNode;
        Node end = line.EndNode;
        if (start != null) start.RemoveConnection(end);
        if (end != null) end.RemoveConnection(start);
        // Exclude it from graph/detector searches immediately, before deferred destruction.
        line.gameObject.SetActive(false);
        if (Application.isPlaying) Destroy(line.gameObject);
        else DestroyImmediate(line.gameObject);
        return true;
    }

    /// <summary>Whether the board (or a particular start node) has a free connection.</summary>
    public bool HasAvailableConnection(Node start = null)
    {
        if (linePrefab == null || nodeManager == null) return false;
        foreach (Node a in nodeManager.Nodes)
        {
            if (a == null || !a.gameObject.activeInHierarchy || (start != null && a != start)) continue;
            foreach (Node b in nodeManager.Nodes)
            {
                if (b != null && b.gameObject.activeInHierarchy && a != b && !LineExists(a, b))
                    return true;
            }
        }
        return false;
    }
}

