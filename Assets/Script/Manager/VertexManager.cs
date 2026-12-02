using System.Collections.Generic;
using UnityEngine;

public class VertexManager : MonoBehaviour
{
    private readonly List<Vertex> vertices = new();

    public IReadOnlyList<Vertex> Vertices => vertices;
    public NodeManager nodeManager;
    public IntersectionManager intersectionManager;
    public LineManager lineManager;
    private readonly List<Edge> edges = new();

    public IReadOnlyList<Edge> Edges => edges;
    public int Revision { get; private set; }
    private readonly List<(Node Node, Vector2 Position)> nodeSnapshot = new();
    private readonly List<(Line Line, Node Start, Node End)> lineSnapshot = new();
    private bool initialized;

    public void EnsureCurrent()
    {
        if (nodeManager == null || lineManager == null || intersectionManager == null) return;
        bool changed = !initialized || nodeSnapshot.Count != nodeManager.Nodes.Count ||
            lineSnapshot.Count != lineManager.Lines.Count;
        for (int i = 0; !changed && i < nodeSnapshot.Count; i++)
        {
            Node node = nodeManager.Nodes[i];
            // Exact position comparison: tiny movements still matter to intersection tolerances.
            changed = nodeSnapshot[i].Node != node ||
                !nodeSnapshot[i].Position.Equals((Vector2)node.transform.position);
        }
        for (int i = 0; !changed && i < lineSnapshot.Count; i++)
        {
            Line line = lineManager.Lines[i];
            changed = lineSnapshot[i].Line != line || lineSnapshot[i].Start != line.StartNode ||
                lineSnapshot[i].End != line.EndNode;
        }
        if (!changed) return;
        nodeSnapshot.Clear();
        foreach (Node node in nodeManager.Nodes) nodeSnapshot.Add((node, node.transform.position));
        lineSnapshot.Clear();
        foreach (Line line in lineManager.Lines) lineSnapshot.Add((line, line.StartNode, line.EndNode));
        initialized = true;
        intersectionManager.Rebuild(lineManager.Lines);
        RebuildVertices();
        RebuildEdges();
    }

    public class Vertex
    {
        public Vector2 Position;

        public Node Node;
        public IntersectionData Intersection;

        public List<Edge> ConnectedEdges = new();
        public IEnumerable<Vertex> GetConnectedVertices()
        {
            foreach (Edge edge in ConnectedEdges)
            {
                if (edge.Start == this)
                {
                    yield return edge.End;
                }
                else
                {
                    yield return edge.Start;
                }
            }
        }
    }


    void RebuildVertices()
    {
        vertices.Clear();

        // Node由来
        foreach (Node node in nodeManager.Nodes)
        {
                Vertex vertex = new();
                vertex.Position = node.transform.position;
                vertex.Node = node;

                vertices.Add(vertex);
            
        }

        // 交点由来
        foreach (IntersectionData intersection in intersectionManager.Intersections)
        {
            Vertex vertex = new();
            vertex.Position = intersection.Position;
            vertex.Intersection = intersection;

            vertices.Add(vertex);
        }

    }

    void RebuildEdges()
    {
        edges.Clear();

        Dictionary<Node, Vertex> byNode = new();
        Dictionary<Node, int> nodeOrder = new();
        Dictionary<Line, List<Vertex>> byLine = new();
        foreach (Line line in lineManager.Lines) byLine[line] = new List<Vertex>();
        foreach (Vertex vertex in vertices)
        {
            vertex.ConnectedEdges.Clear();
            if (vertex.Node != null)
            {
                nodeOrder[vertex.Node] = nodeOrder.Count;
                byNode[vertex.Node] = vertex;
            }
            if (vertex.Intersection == null) continue;
            if (byLine.TryGetValue(vertex.Intersection.LineA, out var first)) first.Add(vertex);
            if (byLine.TryGetValue(vertex.Intersection.LineB, out var second)) second.Add(vertex);
        }

        foreach (Line line in lineManager.Lines)
        {
            // Keep the original node-before-intersection insertion order and distance ordering.
            List<Vertex> lineVertices = new();
            if (byNode.TryGetValue(line.StartNode, out var startNode)) lineVertices.Add(startNode);
            if (byNode.TryGetValue(line.EndNode, out var endNode) && endNode != startNode) lineVertices.Add(endNode);
            if (lineVertices.Count == 2 && nodeOrder[line.StartNode] > nodeOrder[line.EndNode]) lineVertices.Reverse();
            lineVertices.AddRange(byLine[line]);
            Vector2 origin = line.StartNode.transform.position;
            lineVertices.Sort((a, b) => Vector2.Distance(origin, a.Position).CompareTo(Vector2.Distance(origin, b.Position)));

            for (int i = 0; i < lineVertices.Count - 1; i++)
            {
                Vertex start = lineVertices[i];
                Vertex end = lineVertices[i + 1];

                Edge edge = new();

                edge.Start = start;
                edge.End = end;

                edges.Add(edge);

                start.ConnectedEdges.Add(edge);
                end.ConnectedEdges.Add(edge);
            }
        }
        Revision++;
    }

}

