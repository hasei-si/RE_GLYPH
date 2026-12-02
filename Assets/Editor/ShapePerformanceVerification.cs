#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static class ShapePerformanceVerification
{
    [MenuItem("Tools/Tests/Verify Shape Performance")]
    public static void Run()
    {
        VerifyIdleAndInvalidation();
        VerifySlicingAndCancellation();
        VerifyLatestScore();
        VerifyDenseBoard();
        GoatGlowVerification.Run();
        IntersectionSnapVerification.Run();
        FinalRoundVerification.Run();
        Debug.Log("Shape performance verification passed: idle caching, edits, cancellation, slicing, latest scoring, dense board and regressions.");
    }

    private static void VerifyIdleAndInvalidation()
    {
        using SpiderWebVerification.Fixture f = new();
        f.Web(Vector2.zero);
        int updates = 0;
        f.Shapes.ShapesRecalculated += () => updates++;
        Require(f.Shapes.RefreshCurrent(), "Edit Mode must complete synchronously by default.");
        VertexManager vertices = f.Root.GetComponent<VertexManager>();
        int revision = vertices.Revision;
        long steps = f.Shapes.SearchSteps;
        var vertex = vertices.Vertices[0];
        Stopwatch watch = Stopwatch.StartNew();
        for (int i = 0; i < 1000; i++) f.Shapes.RefreshCurrent();
        Require(updates == 1 && vertices.Revision == revision && steps == f.Shapes.SearchSteps &&
            ReferenceEquals(vertex, vertices.Vertices[0]), "Idle frames must not rebuild graphs, search or notify renderers.");
        Debug.Log($"PERF idle: 1000 refreshes {watch.Elapsed.TotalMilliseconds:F2} ms; 0 searches and 0 mesh notifications.");
        f.Line(new Vector2(-6, 0.4f), new Vector2(6, 0.4f));
        f.Shapes.RefreshCurrent();
        Require(vertices.Revision > revision && updates == 2, "Adding a line must invalidate.");
        revision = vertices.Revision;
        Node moving = f.Root.GetComponent<NodeManager>().Nodes[0];
        moving.transform.position += new Vector3(0.000001f, 0, 0);
        f.Shapes.RefreshCurrent();
        Require(vertices.Revision > revision, "Sub-tolerance movement must still invalidate.");
        var lines = f.Root.GetComponent<LineManager>();
        Line removed = lines.Lines[lines.Lines.Count - 1];
        revision = vertices.Revision;
        lines.RemoveLine(removed);
        f.Shapes.RefreshCurrent();
        Require(vertices.Revision > revision && f.Root.GetComponent<IntersectionManager>().Intersections.All(i =>
            !ReferenceEquals(i.LineA, removed) && !ReferenceEquals(i.LineB, removed)), "Removal must invalidate stale intersections.");
    }

    private static void VerifySlicingAndCancellation()
    {
        using SpiderWebVerification.Fixture f = new();
        f.Web(Vector2.zero);
        int updates = 0;
        f.Shapes.ShapesRecalculated += () => updates++;
        Require(!f.Shapes.RefreshCurrent(0) && updates == 0, "One checkpoint must not publish partial shapes.");
        f.Root.GetComponent<NodeManager>().Nodes[0].transform.position += Vector3.right * 0.2f;
        Require(!f.Shapes.RefreshCurrent(0), "Editing while searching must restart on the new revision.");
        int calls = 0;
        while (!f.Shapes.RefreshCurrent(0)) Require(++calls < 200000, "Resumable search must terminate.");
        Require(updates == 1 && f.Shapes.CompletedRevision == f.Root.GetComponent<VertexManager>().Revision,
            "Only the completed current revision may be published.");
        string sliced = Signature(f.Shapes);
        Invoke(f.Shapes, "OnDisable");
        f.Shapes.RefreshCurrent();
        Require(sliced == Signature(f.Shapes), "Sliced and uninterrupted searches must agree.");
    }

    private static void VerifyLatestScore()
    {
        using SpiderWebVerification.Fixture f = new();
        f.Polygon(new Vector2(0, 3), new Vector2(-3, -2), new Vector2(3, -2));
        f.Shapes.RefreshCurrent();
        f.Polygon(new Vector2(10, 3), new Vector2(7, -2), new Vector2(13, -2));
        ScoreManager scores = f.Root.AddComponent<ScoreManager>();
        Set(scores, "shapeManager", f.Shapes);
        Invoke(scores, "AddRoundEndScore", 1);
        Require(scores.CurrentScore == 200, "Scoring must include the latest edit even before the next Update.");
    }

    private static void VerifyDenseBoard()
    {
        using SpiderWebVerification.Fixture f = new();
        for (int i = 0; i < 32; i++)
            f.Line(new Vector2(-4, i * 0.13f), new Vector2(4, -i * 0.09f + Mathf.Sin(i * 0.6f)));
        Stopwatch total = Stopwatch.StartNew();
        double longest = 0;
        int slices = 0;
        bool done;
        do
        {
            Stopwatch slice = Stopwatch.StartNew();
            done = f.Shapes.RefreshCurrent(2);
            longest = Math.Max(longest, slice.Elapsed.TotalMilliseconds);
            slices++;
            Require(total.Elapsed.TotalSeconds < 30, "Dense board regression: search did not complete within 30 seconds.");
        } while (!done);
        Require(slices > 1, "Dense search must yield between frames.");
        Debug.Log($"PERF dense: 32 lines, {f.Root.GetComponent<VertexManager>().Vertices.Count} vertices, " +
            $"{f.Shapes.Shapes.Count} shapes, {slices} slices, total {total.Elapsed.TotalMilliseconds:F2} ms, " +
            $"max call including graph setup {longest:F2} ms.");
    }

    private static string Signature(ShapeManager manager) => string.Join("|", manager.Shapes.Select(shape =>
        shape.Type + ":" + string.Join(";", shape.Vertices.Select(v => v.Position.ToString("F5")).OrderBy(p => p))).OrderBy(s => s));
    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object Invoke(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    private static void Set(object target, string field, object value) =>
        target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
}

// Separate batch entry exercises the real Play Mode coroutine and renderer scheduling.
[InitializeOnLoad]
public static class ShapePerformancePlayVerification
{
    private const string Flag = "Ayatori.PerformancePlayVerification";
    private static SpiderWebVerification.Fixture fixture;
    private static ScoreManager scores;
    private static TriangleVisualizer visualizer;
    private static int scored;
    private static double deadline;
    static ShapePerformancePlayVerification()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag, false)) Begin();
        };
    }
    public static void Run()
    {
        if (!Application.isBatchMode) throw new Exception("Run this entry in an isolated batch project.");
        SessionState.SetBool(Flag, true);
        EditorApplication.EnterPlaymode();
    }
    private static void Begin()
    {
        try
        {
            fixture = new SpiderWebVerification.Fixture();
            foreach (MonoBehaviour component in fixture.Root.GetComponents<MonoBehaviour>()) component.enabled = false;
            fixture.Polygon(new Vector2(0, 3), new Vector2(-3, -2), new Vector2(3, -2));
            fixture.Root.SetActive(true);
            fixture.Shapes.RefreshCurrent(double.PositiveInfinity);
            scores = fixture.Root.AddComponent<ScoreManager>();
            Set(scores, "shapeManager", fixture.Shapes);
            scores.RoundScored += _ => scored++;
            visualizer = fixture.Root.AddComponent<TriangleVisualizer>();
            Set(visualizer, "shapeManager", fixture.Shapes);
            fixture.Polygon(new Vector2(10, 3), new Vector2(7, -2), new Vector2(13, -2));
            Set(fixture.Shapes, "searchBudgetMilliseconds", 0.0000001f);
            Invoke(scores, "AddRoundEndScore", 1);
            Invoke(scores, "AddRoundEndScore", 1);
            if (scored != 0 || scores.CurrentScore != 0) throw new Exception("Scoring must wait without publishing stale or duplicate scores.");
            Set(fixture.Shapes, "searchBudgetMilliseconds", 0.25f);
            deadline = EditorApplication.timeSinceStartup + 20;
            EditorApplication.update += Poll;
        }
        catch (Exception error) { Finish(error); }
    }
    private static void Poll()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Play Mode verification timed out.");
            if (scored == 0) return;
            if (scored != 1 || scores.CurrentScore != 200) throw new Exception("Deferred scoring must happen once, for the latest board.");
            if (fixture.Root.transform.Find("Triangle Glow 2") == null) return;
            visualizer.enabled = false;
            if (Get(visualizer, "rendering") != null) throw new Exception("Disabling must cancel rendering work.");
            Debug.Log("PERF Play Mode passed: deferred latest-board scoring, duplicate request guard, scheduled rendering and disable cancellation.");
            Finish(null);
        }
        catch (Exception error) { Finish(error); }
    }
    private static void Finish(Exception error)
    {
        EditorApplication.update -= Poll;
        SessionState.SetBool(Flag, false);
        if (error != null) Debug.LogException(error);
        fixture?.Dispose();
        EditorApplication.Exit(error == null ? 0 : 1);
    }
    private static object Get(object target, string field) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static object Invoke(object target, string method, params object[] args) => target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
}
#endif
