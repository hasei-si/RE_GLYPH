#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoundScoreVerification
{
    [MenuItem("Tools/Tests/Verify Round Score Results")]
    public static void Run()
    {
        var shapes = new List<Shape>
        {
            new() { Type = Shape.ShapeType.Triangle }, new() { Type = Shape.ShapeType.Triangle },
            new() { Type = Shape.ShapeType.Star }, new() { Type = Shape.ShapeType.SpiderWeb },
            new() { Type = Shape.ShapeType.Goat }, new() { Type = Shape.ShapeType.Butterfly }
        };
        var modifiers = new List<(string, decimal)> { ("Last Stand", 1.5m), ("Chaos", 1.8m) };
        var result = new RoundScoreResult(1, 100, shapes, new[] { Vector3.zero }, 2.7m, modifiers);
        Require(result.BaseScore == 5000 && result.AwardedScore == 13500 && result.PreviousScore == 100,
            "All four point values, direct bonuses and decimal multipliers must remain unchanged.");
        Require(result.IntersectionPoints == 0 && result.Intersections.Count == 1, "Intersections must remain unscored.");
        var order = result.InOrder(new[] { Shape.ShapeType.Goat, Shape.ShapeType.Goat, Shape.ShapeType.Triangle }).ToList();
        Require(order.Count == 4 && order[0].Type == Shape.ShapeType.Goat && order[1].Count == 2,
            "Display order must group types, ignore duplicates and append omitted roles.");
        shapes.Clear(); modifiers.Clear();
        Require(result.Groups.Count == 4 && result.Modifiers.Count == 2 && result.AwardedScore == 13500,
            "Receipt must survive source collection changes.");
        foreach (decimal factor in new[] { 1m, 1.5m, 2.7m, 3.375m, 0.333m })
        {
            var single = new RoundScoreResult(9, 100, new[] { new Shape { Type = Shape.ShapeType.Triangle } },
                Array.Empty<Vector3>(), factor, Array.Empty<(string, decimal)>());
            Require(single.AwardedScore == (int)decimal.Floor(100 * factor), "Single final floor changed.");
        }
        var empty = new RoundScoreResult(1, 0, Array.Empty<Shape>(), Array.Empty<Vector3>(), 1m, Array.Empty<(string, decimal)>());
        Require(empty.Groups.Count == 0 && empty.AwardedScore == 0, "Empty boards must award zero.");
        VerifyOutlines();
        VerifySceneWiring();
        FinalRoundVerification.Run();
        GoatVerification.Run(); // Includes SpiderWeb, triangle and pentagram regressions.
        Debug.Log("SCORE STATIC PASS: receipts, point values, order, snapshots, rounding, outlines, scene wiring, round and all role regressions.");
    }

    private static void VerifySceneWiring()
    {
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Game.unity");
        try
        {
            var score = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<ScoreManager>(true)).Single();
            var presentation = score.GetComponent<RoundScorePresentation>();
            Require(presentation != null, "Game scene must expose the presentation in the Inspector.");
            SerializedObject scorer = new(score), view = new(presentation);
            Require(scorer.FindProperty("presentation").objectReferenceValue == presentation &&
                scorer.FindProperty("animateRoundScore").boolValue, "Game scene must enable and wire score animation.");
            TMP_Text source = view.FindProperty("fontSource").objectReferenceValue as TMP_Text;
            Require(source != null && source.font != null, "Presentation must inherit the existing Japanese status font.");
            SerializedProperty order = view.FindProperty("roleOrder");
            Require(order.arraySize == 4, "Game scene must serialize all four role types.");
            int[] expectedOrder = { 0, 1, 3, 4 };
            for (int i = 0; i < expectedOrder.Length; i++)
                Require(order.GetArrayElementAtIndex(i).intValue == expectedOrder[i], "Wrong role order in Game scene.");
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static void VerifyOutlines()
    {
        Shape goat = new() { Type = Shape.ShapeType.Goat };
        Vector2[] points = { new(0, -3), new(-3, 3), new(-1.5f, 0), new(0, 1), new(1.5f, 0), new(3, 3) };
        goat.Vertices.AddRange(points.Select(p => new VertexManager.Vertex { Position = p }));
        var paths = ScoreShapeOutline.Build(goat).ToArray();
        Require(paths.Length == 2 && paths[0].SequenceEqual(new Vector3[] { points[0], points[1], points[4] }) &&
            paths[1].SequenceEqual(new Vector3[] { points[0], points[5], points[2] }), "Goat strokes must follow C-A-D and C-B-E.");
        Shape web = new() { Type = Shape.ShapeType.SpiderWeb };
        web.Vertices.AddRange(points.Select(p => new VertexManager.Vertex { Position = p }));
        var outline = ScoreShapeOutline.Build(web).Single();
        Require(outline.Length == 6 && outline[0] == (Vector3)points[1] && outline[5] == outline[0],
            "Web contour must preserve the detected outline order and omit the center.");
    }

    internal static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    internal static void Set(object target, string field, object value) => target.GetType()
        .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
}

/// <summary>Isolated runtime fixtures; editor scenes are restored by leaving Play Mode.</summary>
[InitializeOnLoad]
public static class RoundScorePlayVerification
{
    private const string Flag = "Ayatori.ScorePlayVerification";
    private const string PreviewFlag = "Ayatori.ScorePreview";
    private static SpiderWebVerification.Fixture fixture;
    private static ScoreManager scores;
    private static RoundManager rounds;
    private static RoundScorePresentation view;
    private static SkillSelect skills;
    private static int scenario, scored, expected, previous;
    private static double deadline;
    private static bool interrupted, resumed;
    private static float originalTimeScale;
    private static double resumeAt;
    private static readonly List<Shape.ShapeType> seenRoles = new();
    private static readonly HashSet<string> phases = new();
    private static Gradient originalLine;
    private static LineRenderer sampleLine;
    private static GameObject skillPanel;
    private static MoveManager moves;
    private static Material previewMaterial;

    static RoundScorePlayVerification()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Flag, false))
            {
                try
                {
                    originalTimeScale = Time.timeScale;
                    // Only runtime copies are deactivated. No scene is saved or replaced in the editor.
                    for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                        foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).GetRootGameObjects())
                            root.SetActive(false);
                    scenario = 0; Setup(); EditorApplication.update += Poll;
                }
                catch (Exception e) { Finish(e); }
            }
        };
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new Exception("Use the batch entry in a temporary project copy.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Flag, true);
        SessionState.SetBool(PreviewFlag, false);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Tools/Tests/Verify Round Score Animation")]
    public static void RunInEditor()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new Exception("Stop Play Mode before running score verification.");
        SessionState.SetBool(Flag, true);
        SessionState.SetBool(PreviewFlag, false);
        EditorApplication.EnterPlaymode();
    }

    [MenuItem("Tools/Tests/Preview Round Score Animation")]
    public static void Preview()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new Exception("Stop Play Mode before previewing score animation.");
        SessionState.SetBool(Flag, true);
        SessionState.SetBool(PreviewFlag, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Setup()
    {
        fixture = new SpiderWebVerification.Fixture();
        foreach (MonoBehaviour component in fixture.Root.GetComponents<MonoBehaviour>()) component.enabled = false;
        if (scenario != 1)
            fixture.Polygon(new Vector2(0, 3), new Vector2(-3, -2), new Vector2(3, -2));
        if (scenario == 0)
        {
            fixture.Polygon(new Vector2(10, 3), new Vector2(7, -2), new Vector2(13, -2));
            fixture.Web(new Vector2(20, 0));
            Vector2 c = new(30, -3), a = new(27, 3), b = new(33, 3);
            fixture.Line(c, a); fixture.Line(c, b);
            fixture.Line(a, Vector2.Lerp(c, b, 0.5f)); fixture.Line(b, Vector2.Lerp(c, a, 0.5f));
            var star = Enumerable.Range(0, 5).Select(i => new Vector2(40 + Mathf.Cos(i * Mathf.PI * 0.4f) * 3,
                Mathf.Sin(i * Mathf.PI * 0.4f) * 3)).ToArray();
            for (int i = 0; i < 5; i++) fixture.Line(star[i], star[(i + 2) % 5]);
        }
        bool preview = SessionState.GetBool(PreviewFlag, false);
        if (preview) ConfigurePreviewBoard();
        fixture.Shapes.RefreshCurrent(double.PositiveInfinity);
        rounds = fixture.Root.AddComponent<RoundManager>();
        view = fixture.Root.AddComponent<RoundScorePresentation>();
        scores = fixture.Root.AddComponent<ScoreManager>();
        skills = fixture.Root.AddComponent<SkillSelect>();
        moves = fixture.Root.AddComponent<MoveManager>();
        RoundScoreVerification.Set(moves, "roundManager", rounds);
        RoundScoreVerification.Set(rounds, "scoreManager", scores);
        RoundScoreVerification.Set(rounds, "currentRound", scenario == 5 ? 1 : 9);
        RoundScoreVerification.Set(rounds, "currentTargetScore", scenario == 5 ? 200 : 1);
        RoundScoreVerification.Set(scores, "roundManager", rounds);
        RoundScoreVerification.Set(scores, "shapeManager", fixture.Shapes);
        RoundScoreVerification.Set(scores, "presentation", view);
        RoundScoreVerification.Set(scores, "intersectionManager", fixture.Root.GetComponent<IntersectionManager>());
        RoundScoreVerification.Set(skills, "roundManager", rounds);
        RoundScoreVerification.Set(skills, "scoreManager", scores);
        RoundScoreVerification.Set(skills, "moveManager", moves);
        skillPanel = new GameObject("Verification skill panel");
        skillPanel.transform.SetParent(fixture.Root.transform);
        skillPanel.SetActive(false);
        RoundScoreVerification.Set(skills, "skillSelectionPanel", skillPanel);
        RoundScoreVerification.Set(skills, "nodeManager", fixture.Root.GetComponent<NodeManager>());
        RoundScoreVerification.Set(fixture.Root.GetComponent<NodeManager>(), "debugMode", true);
        if (!preview)
            foreach (string field in new[] { "openingDuration", "roleHoldDuration", "subtotalCountDuration", "roleGapDuration",
                "multiplierHoldDuration", "drumrollDuration", "finalHoldDuration", "scoreTransferDuration", "popDuration" })
                RoundScoreVerification.Set(view, field, 0.05f);
        else
        {
            RoundScoreVerification.Set(view, "roleHoldDuration", 1.5f);
            RoundScoreVerification.Set(view, "drumrollDuration", 2f);
            RoundScoreVerification.Set(view, "finalHoldDuration", 5f);
        }
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Font/NotoSansJP-Regular 1 SDF.asset");
        RoundScoreVerification.Require(font != null, "Existing Japanese font must load.");
        RoundScoreVerification.Set(view, "font", font);
        var triangleView = fixture.Root.AddComponent<TriangleVisualizer>();
        var starView = fixture.Root.AddComponent<StarVisualizer>();
        RoundScoreVerification.Set(triangleView, "shapeManager", fixture.Shapes);
        RoundScoreVerification.Set(starView, "shapeManager", fixture.Shapes);
        if (preview) CreatePreviewStatus(font);
        fixture.Root.SetActive(true);
        previous = scenario == 1 ? 0 : 100;
        scores.AddScore(previous);
        decimal factor = 1;
        if (scenario == 0) { scores.MultiplyRoundScore(1.5f); scores.MultiplyRoundScore(1.8f); factor = 2.7m; }
        if (scenario == 2) { for (int i = 0; i < 3; i++) scores.MultiplyRoundScore(1.5f); factor = 3.375m; }
        // Independent copy of the pre-change formula.
        int basis = fixture.Shapes.Shapes.Sum(s => s.Type switch
        {
            Shape.ShapeType.Triangle => 100, Shape.ShapeType.Star => 2000,
            Shape.ShapeType.SpiderWeb => 2000, Shape.ShapeType.Goat => 800, _ => 0
        });
        if (scenario == 2)
        {
            scores.AddIntersectionFever();
            basis += 20 * fixture.Root.GetComponent<IntersectionManager>().Intersections.Count;
        }
        expected = (int)decimal.Floor(basis * factor);
        sampleLine = fixture.Root.GetComponent<LineManager>().Lines.FirstOrDefault()?.GetComponent<LineRenderer>();
        if (sampleLine != null) originalLine = sampleLine.colorGradient;
        scored = 0; interrupted = resumed = false; seenRoles.Clear(); phases.Clear();
        scores.RoundScored += _ => scored++;
        if (scenario == 0) Time.timeScale = 0; // Presentation must continue during pause.
        rounds.EndCurrentRound();
        rounds.EndCurrentRound();
        RoundScoreVerification.Require(scores.CurrentScore == previous && scored == 0 && RoundManager.IsScoreInputBlocked,
            "Round start must freeze input and defer score, including repeated EndCurrentRound calls.");
        RoundScoreVerification.Require(!skills.TryAcquireDebugSkill(SkillTypeList.SkillType.AddScore),
            "Debug skill acquisition must be rejected while scoring.");
        deadline = EditorApplication.timeSinceStartup + 30;
    }

    private static void ConfigurePreviewBoard()
    {
        foreach (Node node in fixture.Root.GetComponent<NodeManager>().Nodes)
        {
            Vector3 p = node.transform.position;
            if (p.x < 4) p = new Vector3(-4 + p.x * 0.35f, 1.5f + p.y * 0.35f);
            else if (p.x < 14) p = new Vector3(-1.5f + (p.x - 10) * 0.35f, 1.5f + p.y * 0.35f);
            else if (p.x < 24) p = new Vector3(2 + (p.x - 20) * 0.35f, 1.5f + p.y * 0.35f);
            else if (p.x < 34) p = new Vector3(-2 + (p.x - 30) * 0.35f, -0.8f + p.y * 0.35f);
            else p = new Vector3(2 + (p.x - 40) * 0.35f, -0.8f + p.y * 0.35f);
            node.transform.position = p;
        }
        GameObject cameraObject = new("Score preview camera");
        cameraObject.transform.SetParent(fixture.Root.transform);
        cameraObject.transform.position = new Vector3(-0.5f, 0, -10);
        Camera camera = cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<AudioListener>();
        camera.orthographic = true;
        camera.orthographicSize = 4.8f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.025f, 0.035f, 0.065f);
        previewMaterial = new Material(Shader.Find("Sprites/Default"));
        foreach (Line line in fixture.Root.GetComponent<LineManager>().Lines)
        {
            LineRenderer renderer = line.GetComponent<LineRenderer>();
            renderer.sharedMaterial = previewMaterial;
            renderer.widthMultiplier = 0.035f;
        }
    }

    private static void CreatePreviewStatus(TMP_FontAsset font)
    {
        GameObject canvasObject = new("Score preview HUD", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        canvasObject.transform.SetParent(fixture.Root.transform);
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasObject.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        var text = new GameObject("Current score", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.transform.SetParent(canvasObject.transform, false);
        text.font = font;
        text.fontSize = 28;
        text.rectTransform.anchorMin = text.rectTransform.anchorMax = text.rectTransform.pivot = new Vector2(0, 1);
        text.rectTransform.anchoredPosition = new Vector2(30, -30);
        text.rectTransform.sizeDelta = new Vector2(350, 200);
        var ui = fixture.Root.AddComponent<UIManager>();
        RoundScoreVerification.Set(ui, "statusText", text);
        RoundScoreVerification.Set(ui, "scoreManager", scores);
        RoundScoreVerification.Set(ui, "roundManager", rounds);
        RoundScoreVerification.Set(ui, "moveManager", moves);
    }

    private static void Poll()
    {
        try
        {
            RoundScoreVerification.Require(EditorApplication.timeSinceStartup < deadline, "Presentation timed out.");
            phases.Add(view.Phase);
            if (view.ActiveRole.HasValue && !seenRoles.Contains(view.ActiveRole.Value)) seenRoles.Add(view.ActiveRole.Value);
            if (view.IsPlaying && view.Phase != "Transfer")
                RoundScoreVerification.Require(scores.CurrentScore == previous, "Actual score changed before final reveal.");
            if (scored == 0)
            {
                RoundScoreVerification.Require(!rounds.IsGameEnded, "Clear/fail must wait until the presentation ends.");
                if (scenario == 3 && !interrupted && view.Phase == "Role")
                {
                    interrupted = true;
                    view.enabled = false; // Must restore lines and still settle once.
                }
                if (scenario == 4 && !interrupted && view.Phase == "Transfer")
                {
                    interrupted = true;
                    scores.enabled = false;
                    resumeAt = EditorApplication.timeSinceStartup + 0.1;
                }
                if (scenario == 4 && interrupted && !resumed && EditorApplication.timeSinceStartup >= resumeAt)
                {
                    resumed = true;
                    scores.enabled = true;
                }
                return;
            }
            RoundScoreVerification.Require(scored == 1 && scores.CurrentScore == previous + expected &&
                scores.DisplayedScore == scores.CurrentScore && !view.IsPlaying && !RoundManager.IsScoreInputBlocked,
                "Final actual/display score, one-shot completion or cleanup failed.");
            if (scenario == 5)
            {
                RoundScoreVerification.Require(!rounds.IsGameEnded && rounds.CurrentRound == 1 && skillPanel.activeSelf,
                    "Normal rounds must show skills only after the score animation.");
                RoundScoreVerification.Set(skills, "offeredSkills", Array.AsReadOnly(new[] { SkillTypeList.SkillType.AddScore }));
                skills.SelectAddScore();
                RoundScoreVerification.Require(!skillPanel.activeSelf && moves.RemainingMoves == 3 &&
                    scores.CurrentScore == previous + expected + 100, "Normal reward and next-round moves must resume.");
            }
            else RoundScoreVerification.Require(rounds.IsGameEnded && rounds.CurrentRound == 9, "Final round must resolve after animation.");
            if (sampleLine != null)
                RoundScoreVerification.Require(sampleLine.colorGradient.colorKeys.Select(k => k.color)
                    .SequenceEqual(originalLine.colorKeys.Select(k => k.color)), "Original line gradient was not restored.");
            RoundScoreVerification.Require(fixture.Root.GetComponentsInChildren<MeshRenderer>()
                .All(renderer => !renderer.forceRenderingOff), "Normal shape fills must be visible again after cleanup.");
            if (scenario == 0)
            {
                RoundScoreVerification.Require(seenRoles.SequenceEqual(new[] { Shape.ShapeType.Triangle, Shape.ShapeType.Star,
                    Shape.ShapeType.SpiderWeb, Shape.ShapeType.Goat }), "Mixed roles must appear once in fixed order.");
                RoundScoreVerification.Require(new[] { "Multiplier", "Drumroll", "Final", "Transfer" }
                    .All(phases.Contains), "One or more presentation stages were skipped.");
            }
            if (scenario == 0 || scenario == 2)
                RoundScoreVerification.Require(phases.Contains("Intersections") == (scenario == 2),
                    "Show intersection scoring only when Intersection Fever is active.");
            if (scenario == 3 || scenario == 4) RoundScoreVerification.Require(interrupted, "Interruption scenario was not exercised.");
            if (scenario != 5) rounds.EndCurrentRound();
            RoundScoreVerification.Require(scored == 1, "Duplicate end request settled twice.");
            Debug.Log($"SCORE PLAY PASS {scenario}: before={previous}, award={expected}, after={scores.CurrentScore}");
            Time.timeScale = 1;
            fixture.Dispose(); fixture = null;
            if (++scenario == 6 || SessionState.GetBool(PreviewFlag, false)) Finish(null); else Setup();
        }
        catch (Exception e) { Finish(e); }
    }

    private static void Finish(Exception error)
    {
        bool preview = SessionState.GetBool(PreviewFlag, false);
        EditorApplication.update -= Poll;
        SessionState.SetBool(Flag, false);
        SessionState.SetBool(PreviewFlag, false);
        Time.timeScale = 1;
        if (error != null) Debug.LogException(error);
        else Debug.Log(preview ? "SCORE PREVIEW PASS" :
            "SCORE PLAY ALL PASS: mixed roles, zero, fractional stacking, input lock, normal/final rounds, restored fills, disabled view and scorer resume.");
        fixture?.Dispose();
        if (previewMaterial != null) UnityEngine.Object.DestroyImmediate(previewMaterial);
        Time.timeScale = originalTimeScale;
        if (Application.isBatchMode) EditorApplication.Exit(error == null ? 0 : 1);
        else EditorApplication.ExitPlaymode();
    }
}
#endif
