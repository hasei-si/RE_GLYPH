using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class ShapeManager : MonoBehaviour
{
    private readonly List<Shape> shapes = new();

    public IReadOnlyList<Shape> Shapes => shapes;
    public event Action ShapesRecalculated;
    [SerializeField] private VertexManager vertexManager;

    // Kept for editor verification; runtime consumes the same resumable search.
    void FindTriangles()
    {
        foreach (Shape shape in EnumerateTriangles())
            if (shape != null) shapes.Add(shape);
    }

    private IEnumerable<Shape> EnumerateTriangles()
    {
        var vertices = vertexManager.Vertices;
        Dictionary<VertexManager.Vertex, int> ids = new();
        Dictionary<VertexManager.Vertex, HashSet<VertexManager.Vertex>> adjacent = new();
        for (int i = 0; i < vertices.Count; i++)
        {
            ids[vertices[i]] = i;
            adjacent[vertices[i]] = new HashSet<VertexManager.Vertex>(vertices[i].GetConnectedVertices());
        }
        foreach (var a in vertices)
        foreach (var b in adjacent[a])
        {
            yield return null;
            if (ids[b] <= ids[a]) continue;
            foreach (var c in adjacent[b])
            {
                yield return null;
                if (ids[c] <= ids[b] || !adjacent[c].Contains(a)) continue;
                Shape shape = new() { Type = Shape.ShapeType.Triangle };
                shape.Vertices.AddRange(new[] { a, b, c });
                yield return shape;
            }
        }
    }

    public class Triangle
    {
        public VertexManager.Vertex A;
        public VertexManager.Vertex B;
        public VertexManager.Vertex C;
    }


    [SerializeField, Min(0.1f)] private float searchBudgetMilliseconds = 2f;
    private IEnumerator<Shape> search;
    private readonly List<Shape> pendingShapes = new();
    private int searchRevision = -1;
    public bool IsRecalculating => search != null;
    public int CompletedRevision { get; private set; } = -1;
    public long SearchSteps { get; private set; }

    void Update() => RefreshCurrent();

    // Called before scoring too, so mouse release cannot score the previous board.
    public bool RefreshCurrent(double? budgetMilliseconds = null)
    {
        if (vertexManager == null) return true;
        vertexManager.EnsureCurrent();
        if (searchRevision != vertexManager.Revision)
        {
            search?.Dispose();
            pendingShapes.Clear();
            searchRevision = vertexManager.Revision;
            search = EnumerateShapes().GetEnumerator();
        }
        AdvanceSearch(budgetMilliseconds ?? (Application.isPlaying ? searchBudgetMilliseconds : double.PositiveInfinity));
        return search == null;
    }

    private void AdvanceSearch(double milliseconds)
    {
        if (search == null) return;
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        do
        {
            SearchSteps++;
            if (!search.MoveNext())
            {
                search.Dispose();
                search = null;
                shapes.Clear();
                shapes.AddRange(pendingShapes);
                pendingShapes.Clear();
                CompletedRevision = searchRevision;
                ShapesRecalculated?.Invoke();
                return;
            }
            if (search.Current != null) pendingShapes.Add(search.Current);
        }
        while ((System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 /
               System.Diagnostics.Stopwatch.Frequency < milliseconds);
    }

    private IEnumerable<Shape> EnumerateShapes()
    {
        foreach (Shape shape in EnumerateTriangles()) yield return shape;
        foreach (Shape shape in StarDetector.Enumerate(vertexManager.lineManager.Lines)) yield return shape;
        foreach (Shape shape in SpiderWebDetector.Enumerate(vertexManager)) yield return shape;
        foreach (Shape shape in GoatDetector.Enumerate(vertexManager)) yield return shape;
    }

    internal void RefreshAfterBoardReset()
    {
        ClearSearch();
        shapes.Clear();
        CompletedRevision = -1;
        ShapesRecalculated?.Invoke();
        RefreshCurrent();
    }

    private void OnDisable() => ClearSearch();

    private void ClearSearch()
    {
        search?.Dispose();
        search = null;
        pendingShapes.Clear();
        searchRevision = -1;
    }
}
