#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

/// <summary>Exercises the committed skill, real pointer selection and release-frame isolation.</summary>
public static class LineSkillVerification
{
    [MenuItem("Tools/Tests/Verify Line Skill")]
    public static void Run()
    {
        Require(!Application.isPlaying, "Run outside Play Mode.");
        VerifyScene();
        Mouse previousMouse = Mouse.current;
        Keyboard previousKeyboard = Keyboard.current;
        var previousMode = InputSystem.settings.updateMode;
        object manager = typeof(InputSystem).GetField("s_Manager", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        PropertyInfo playerUpdates = manager.GetType().GetProperty("runPlayerUpdatesInEditMode");
        bool previousPlayerUpdates = (bool)playerUpdates.GetValue(manager);
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            playerUpdates.SetValue(manager, true);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.Update();
            _ = mouse.leftButton.wasPressedThisFrame;
            VerifyBoardResets(mouse);
            VerifyMixedRewards(mouse);
            VerifyDeclutter(mouse);
            using (Fixture f = new())
            {
                var offers = f.Skills.OfferedSkills.ToArray();
                Require(f.Skills.TryAcquireDebugSkill(SkillTypeList.SkillType.AddLine), "Debug line acquisition failed.");
                Require(!f.Panel.activeSelf && f.Started == 0, "Debug targeting must suspend the normal panel.");
                Require(!f.Skills.TryAcquireDebugSkill(SkillTypeList.SkillType.AddScore), "Targeted acquisition must be committed.");
                f.Click(mouse, f.A);
                f.Click(mouse, f.C);
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.Update();
                Invoke(f.Selector, "Update");
                Require(f.Lines.Lines.Count == 1 && f.Started == 0 && f.Moves.RemainingMoves == 0 &&
                    f.Panel.activeSelf && offers.SequenceEqual(f.Skills.OfferedSkills),
                    "Debug completion must restore the unchanged normal choice without starting a round.");
                Set(f.Selector, "releaseFrame", -1);
                Require(f.Skills.TryAcquireDebugSkill(SkillTypeList.SkillType.AddLine), "The same debug skill must be reusable.");
                f.Click(mouse, f.B);
                f.Click(mouse, f.C);
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.Update();
                Invoke(f.Selector, "Update");
                Require(f.Lines.Lines.Count == 2 && f.Started == 0, "Repeated debug line acquisition must add another line.");
                f.Skills.SelectAddScore();
                Require(f.Started == 1 && f.Scores.CurrentScore == 200, "The original normal reward must remain selectable.");
            }

            using (Fixture f = new())
            {
                Require(f.Button.interactable, "A free pair must enable the skill.");
                var originalOffers = f.Skills.OfferedSkills.ToArray();
                f.Skills.Select_Show(1);
                Invoke(f.Skills, "Update");
                Require(originalOffers.SequenceEqual(f.Skills.OfferedSkills), "Repeated display/refresh must not reroll the offers.");
                f.Button.onClick.Invoke();
                Require(!f.Panel.activeSelf && f.Started == 0 && f.Moves.RemainingMoves == 0,
                    "Choosing the skill must hide the panel without starting the next round.");
                f.Skills.SelectAddScore();
                f.Skills.SelectAddMove();
                f.Skills.SelectAddLine();
                f.Skills.Select_Show(1);
                f.Selector.CancelDebugSelection();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape, Key.L));
                InputSystem.Update();
                Set(f.Selector, "beginFrame", -1);
                Invoke(f.Selector, "Update");
                Require(f.Scores.CurrentScore == 100 && f.Started == 0 && !f.Panel.activeSelf &&
                    SkillSelect.IsSkillInteractionActive && LineSelectionController.IsInputBlocked,
                    "Neither alternate skills nor Escape/debug cancellation may undo a committed skill.");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                InputSystem.Update();

                Require(f.Lines.AddLine(f.A, f.B), "Fixture connection failed.");
                f.Click(mouse, f.A);
                f.Click(mouse, f.B);
                Require(f.Lines.Lines.Count == 1 && f.Started == 0, "Duplicate pairs must allow retry without consuming the skill.");
                f.Click(mouse, f.A); // Change endpoint while keeping the chosen skill.
                f.Click(mouse, f.B);
                Invoke(f.Drag, "OnMouseDown");
                Invoke(f.Drag, "OnMouseDrag");
                Invoke(f.Drag, "OnMouseUp");
                Require(f.B.transform.position == new Vector3(0, -2, 0), "Selection must not drag a node.");
                Require(!(bool)Invoke(f.Nodes, "TryPlaceDebugNode", (Vector2)f.Camera.WorldToScreenPoint(new Vector2(0, 3))),
                    "Selection must block debug placement.");
                f.Click(mouse, f.C);
                Require(f.Lines.Lines.Count == 2 && f.Started == 0 && f.Moves.RemainingMoves == 0,
                    "The completed press must add exactly one line and still wait for release.");
                Require(f.B.ConnectedNodes.Contains(f.C) && f.C.ConnectedNodes.Contains(f.B),
                    "The managed line must register both endpoints.");
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.Update();
                Invoke(f.Selector, "Update");
                Require(f.Started == 1 && f.Moves.RemainingMoves == 3 && !SkillSelect.IsSkillInteractionActive,
                    "Release must start exactly one round with all moves intact.");
                Require(LineSelectionController.IsInputBlocked, "The release frame must remain protected.");
                Invoke(f.Drag, "OnMouseUp");
                Invoke(f.Selector, "Update");
                f.Skills.SelectAddScore();
                Require(f.Started == 1 && f.Moves.RemainingMoves == 3 && f.Scores.CurrentScore == 100,
                    "Repeated callbacks must not consume a move or apply another reward.");
                Require(!(bool)Invoke(f.Nodes, "TryPlaceDebugNode", (Vector2)f.Camera.WorldToScreenPoint(new Vector2(0, 3))),
                    "The release frame must not place a debug node.");
                Set(f.Selector, "releaseFrame", -1);
                Require(!LineSelectionController.IsInputBlocked, "The next input cycle must unlock normally.");
            }
            using (Fixture f = new())
            {
                f.Lines.AddLine(f.A, f.B);
                f.Lines.AddLine(f.A, f.C);
                f.Skills.SelectAddLine();
                f.Click(mouse, f.A); // Saturated endpoint must not trap the player.
                f.Click(mouse, f.B);
                f.Click(mouse, f.C);
                Require(f.Lines.Lines.Count == 3, "A saturated first node must be ignored so another free pair can be chosen.");
            }
            using (Fixture f = new())
            {
                f.Lines.AddLine(f.A, f.B);
                f.Lines.AddLine(f.A, f.C);
                f.Lines.AddLine(f.B, f.C);
                Invoke(f.Skills, "Update");
                Require(!f.Button.interactable, "A fully connected board must disable the line skill.");
                f.Skills.SelectAddLine();
                Require(f.Panel.activeSelf && f.Started == 0, "An unavailable skill must not commit or close the panel.");
                f.Skills.SelectAddScore();
                Require(f.Started == 1 && f.Scores.CurrentScore == 200, "Other rewards must still work on a fully connected board.");
            }
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            InputSystem.settings.updateMode = previousMode;
            playerUpdates.SetValue(manager, previousPlayerUpdates);
        }
        FinalRoundVerification.Run();
        Debug.Log("Line skill verification passed: scene wiring, committed choice, Escape immunity, duplicate retry, endpoint changes, saturated nodes, input isolation, exactly one line and next-round move reset.");
    }

    private static void VerifyBoardResets(Mouse mouse)
    {
        for (int round = 1; round <= 9; round++)
        {
            using Fixture f = new(round: round, priorScore: 550, contract: true);
            var rounds = f.Skills.GetComponent<RoundManager>();
            var shapeManager = f.Skills.GetComponent<ShapeManager>();
            var vertices = f.Skills.gameObject.AddComponent<VertexManager>();
            vertices.nodeManager = f.Nodes;
            vertices.lineManager = f.Lines;
            vertices.intersectionManager = f.Skills.gameObject.AddComponent<IntersectionManager>();
            Set(shapeManager, "vertexManager", vertices);

            // Model additions and removals before the final reward: 10 nodes and 14 lines.
            while (f.Nodes.Nodes.Count < 10)
            {
                int id = f.Nodes.Nodes.Count;
                f.AddNode(id, new Vector2(id, 3));
            }
            f.Lines.GetComponentInChildren<Line>(true).gameObject.SetActive(true);
            Invoke(f.Lines, "GenerateConnections", 15);
            f.Lines.RemoveLine(f.Lines.Lines[0]);
            var before = f.Nodes.Nodes.Select(n => n.transform.position).ToArray();
            var oldLines = f.Lines.Lines.ToArray();
            if (round == 9)
            {
                Require(rounds.IsGameEnded && f.Started == 0 && rounds.RemainingPicks == 0, "Final round must end immediately.");
                continue;
            }
            int picks = rounds.RemainingPicks;
            f.Moves.AddMovesForNextRound(2);
            for (int i = 1; i < picks; i++)
            {
                Set(f.Skills, "offeredSkills", Array.AsReadOnly(new[] { SkillTypeList.SkillType.AddMove }));
                f.Skills.SelectAddMove();
                Require(f.Started == 0 && oldLines.SequenceEqual(f.Lines.Lines), "Board changed during reward selection.");
            }
            var a = f.A;
            var b = f.Nodes.Nodes.First(n => n != a && !a.ConnectedNodes.Contains(n));
            Set(f.Skills, "offeredSkills", Array.AsReadOnly(new[] { SkillTypeList.SkillType.AddLine }));
            f.Skills.SelectAddLine();
            // Target through the selection handler: this fixture also has nodes outside its camera.
            Invoke(f.Selector, "SelectNode", a);
            Invoke(f.Selector, "SelectNode", b);
            Require(f.Lines.Lines.Count == 15 && rounds.CurrentRound == round, "Targeted reward reset before release.");
            Release(f, mouse);
            bool reset = round == 3 || round == 6;
            Require(f.Started == 1 && rounds.CurrentRound == round + 1 && f.Nodes.Nodes.Count == 10 &&
                f.Lines.Lines.Count == 15 && f.Scores.CurrentScore == 750 && f.Scores.RoundScoreMultiplier == 2 &&
                rounds.CurrentTargetScore == 300 && f.Moves.RemainingMoves == 3 + picks - 1 + 2,
                "Reset changed reward, score, contract, moves or board counts.");
            Require(before.SequenceEqual(f.Nodes.Nodes.Select(n => n.transform.position)) != reset &&
                oldLines.All(l => f.Lines.Lines.Contains(l)) != reset, "Wrong reset boundary.");
            if (!reset) continue;
            foreach (Node n in f.Nodes.Nodes)
            {
                Vector2 p = n.transform.position;
                Require(Mathf.Abs(p.x) <= 4 && Mathf.Abs(p.y) <= 4 && f.Nodes.Nodes.All(other =>
                    n == other || Vector2.Distance(p, other.transform.position) >= 1.4999f), "Invalid reset positions.");
                var endpoints = f.Lines.Lines.Where(l => l.StartNode == n || l.EndNode == n)
                    .Select(l => l.StartNode == n ? l.EndNode : l.StartNode).ToArray();
                Require(!endpoints.Contains(n) && endpoints.Length == endpoints.Distinct().Count() &&
                    endpoints.Length == n.ConnectedNodes.Count && endpoints.All(n.ConnectedNodes.Contains), "Invalid adjacency.");
            }
            Require(shapeManager.RefreshCurrent(double.PositiveInfinity) && shapeManager.CompletedRevision == vertices.Revision &&
                vertices.intersectionManager.Intersections.All(i => f.Lines.Lines.Contains(i.LineA) && f.Lines.Lines.Contains(i.LineB)) &&
                shapeManager.Shapes.All(s => s.Vertices.All(v => vertices.Vertices.Contains(v)) || s.Type != Shape.ShapeType.Triangle),
                "Detectors retained the previous graph.");
            Set(f.Selector, "releaseFrame", -1);
            Require(f.Skills.TryAcquireDebugSkill(SkillTypeList.SkillType.AddLine), "Post-reset targeting failed.");
            f.Click(mouse, f.A);
            f.Click(mouse, f.Nodes.Nodes.First(n => n != f.A && !f.A.ConnectedNodes.Contains(n)));
            Require(f.Lines.Lines.Count == 16, "Post-reset node selection failed.");
            Release(f, mouse);
            Set(f.Selector, "releaseFrame", -1);
            Set(f.Drag, "gameplayCamera", f.Camera);
            Set(f.Drag, "lineManager", f.Lines);
            Invoke(f.Drag, "OnMouseDown");
            Require((bool)typeof(DraggableNode).GetField("canDrag", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(f.Drag), "Drag did not unlock.");
            Require((bool)Invoke(f.Drag, "MoveToScreenPosition", (Vector2)f.Camera.WorldToScreenPoint(Vector2.zero)), "Reset node could not move.");
        }

        foreach (int round in new[] { 3, 6 })
        {
            using Fixture f = new(round: round, priorScore: -100);
            Require(f.Skills.GetComponent<RoundManager>().IsGameEnded && f.Started == 0 &&
                f.A.transform.position == new Vector3(-3, -2, 0), "Game over regenerated the board.");
        }
    }

    private static void VerifyDeclutter(Mouse mouse)
    {
        using (Fixture f = new())
        {
            Set(f.Skills, "offeredSkills", Array.AsReadOnly(new[] { SkillTypeList.SkillType.Declutter }));
            f.Skills.ApplySkill(SkillTypeList.SkillType.Declutter);
            Require(!f.Skills.IsChoosingSkillTarget && f.Panel.activeSelf,
                "Declutter without a removable line must not commit.");
            Require(f.Lines.AddLine(f.A, f.B), "Fixture line failed.");
            Line removed = f.Lines.Lines[0];
            removed.gameObject.SetActive(true);
            f.Skills.ApplySkill(SkillTypeList.SkillType.Declutter);
            Require(f.Skills.IsChoosingSkillTarget && !f.Panel.activeSelf,
                "Declutter must commit and wait for the chosen line.");
            f.Selector.CancelDebugSelection();
            f.Skills.SelectAddMove();
            f.Click(mouse, f.C); // Beyond the segment, on its infinite extension.
            Require(f.Lines.Lines.Count == 1 && f.Skills.IsChoosingSkillTarget && f.Started == 0,
                "Cancel, another skill and a click beyond the line must not complete Declutter.");
            ClickLine(f, mouse, f.A, f.B);
            Require(f.Lines.Lines.Count == 0 && !f.A.ConnectedNodes.Contains(f.B) &&
                !f.B.ConnectedNodes.Contains(f.A) && f.Moves.NextRoundBonusMoves == 0 && f.Started == 0,
                "Deletion must unlink both endpoints and wait for release before awarding moves.");
            Release(f, mouse);
            Require(f.Started == 1 && f.Moves.RemainingMoves == 5 && f.Moves.MovesPerRound == 3 &&
                f.Moves.NextRoundBonusMoves == 0 && LineSelectionController.IsInputBlocked,
                "Declutter must award exactly two temporary moves on the next round and protect the release.");
            Invoke(f.Selector, "Update");
            Require(f.Started == 1 && f.Moves.RemainingMoves == 5, "Completion must not run twice.");
            Require(f.Lines.AddLine(f.A, f.B), "A deleted pair must be reconnectable.");
            Invoke(f.Moves, "ResetMovesForNewRound", 3);
            Require(f.Moves.RemainingMoves == 3, "The bonus must expire on the following round.");
        }
        using (Fixture f = new())
        {
            var offers = f.Skills.OfferedSkills.ToArray();
            f.Lines.AddLine(f.A, f.B);
            f.Lines.AddLine(f.B, f.C);
            foreach (Line line in f.Lines.Lines) line.gameObject.SetActive(true);
            for (int i = 0; i < 2; i++)
            {
                Set(f.Selector, "releaseFrame", -1);
                Require(f.Skills.TryAcquireDebugSkill(SkillTypeList.SkillType.Declutter),
                    "Debug mode must allow repeated Declutter acquisition.");
                ClickLine(f, mouse, i == 0 ? f.A : f.B, i == 0 ? f.B : f.C);
                Release(f, mouse);
                Require(f.Moves.NextRoundBonusMoves == 2 * (i + 1) && f.Moves.RemainingMoves == 0 &&
                    f.Started == 0 && f.Panel.activeSelf && offers.SequenceEqual(f.Skills.OfferedSkills),
                    "Debug deletion must queue the bonus without consuming the normal choice or starting a round.");
            }
            Set(f.Selector, "releaseFrame", -1);
            Require(!f.Skills.TryAcquireDebugSkill(SkillTypeList.SkillType.Declutter),
                "No bonus may be obtained without deleting a line.");
            Set(f.Nodes, "debugMode", false);
            f.Skills.SelectAddScore();
            Require(f.Started == 1 && f.Moves.RemainingMoves == 7 && f.Moves.MovesPerRound == 3,
                "Queued bonuses must survive leaving debug mode and stack only for the next round.");
            Invoke(f.Moves, "ResetMovesForNewRound", 3);
            Require(f.Moves.RemainingMoves == 3, "Repeated bonuses must all expire after one round.");
        }
    }

    private static void VerifyMixedRewards(Mouse mouse)
    {
        // 550 prior points + a doubled triangle = 750 against a contract-adjusted target of 150.
        using Fixture f = new(round: 7, priorScore: 550, contract: true);
        var rounds = f.Skills.GetComponent<RoundManager>();
        Require(rounds.Reward.Percent == 500 && rounds.RemainingPicks == 5, "Freeze the cumulative score before choices.");
        void Choose(SkillTypeList.SkillType skill)
        {
            Set(f.Skills, "offeredSkills", Array.AsReadOnly(new[] { skill }));
            f.Skills.ApplySkill(skill);
        }
        Choose(SkillTypeList.SkillType.AddScore);
        Require(f.Scores.CurrentScore == 850 && rounds.RemainingPicks == 4 && f.Skills.OfferedSkills.Distinct().Count() == 3,
            "Immediate skill must redraw three distinct cards.");
        Choose(SkillTypeList.SkillType.Contract);
        Require(rounds.CurrentTargetScore == 225 && rounds.Reward.Percent == 500 && rounds.RemainingPicks == 3,
            "Changes to target and score must not recalculate the pending reward.");
        Choose(SkillTypeList.SkillType.AddLine);
        rounds.StartNextRound();
        rounds.EndCurrentRound();
        f.Skills.SelectAddMove();
        f.Click(mouse, f.A);
        f.Click(mouse, f.B);
        Require(f.Lines.Lines.Count == 1 && f.Skills.IsChoosingSkillTarget && !f.Panel.activeSelf &&
            rounds.RemainingPicks == 3 && f.Started == 0, "A target press must not advance the reward.");
        Release(f, mouse);
        Require(rounds.RemainingPicks == 2 && f.Panel.activeSelf && f.Moves.RemainingMoves == 0 &&
            f.Skills.OfferedSkills.Distinct().Count() == 3, "Release must redraw once without resetting moves.");
        Choose(SkillTypeList.SkillType.AddMove);
        Choose(SkillTypeList.SkillType.AddMove);
        rounds.StartNextRound();
        Require(rounds.CurrentRound == 8 && rounds.CurrentTargetScore == 450 && rounds.RemainingPicks == 0 &&
            f.Started == 1 && f.Moves.RemainingMoves == 5 && !f.Panel.activeSelf,
            "All five mixed rewards must complete before the single round transition.");
    }

    private static void ClickLine(Fixture f, Mouse mouse, Node a, Node b)
    {
        Vector3 midpoint = (a.transform.position + b.transform.position) * 0.5f;
        InputSystem.QueueStateEvent(mouse, new MouseState {
            position = f.Camera.WorldToScreenPoint(midpoint) }.WithButton(MouseButton.Left));
        InputSystem.Update();
        f.Selector.SelectNodeAtMousePosition();
    }

    private static void Release(Fixture f, Mouse mouse)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState());
        InputSystem.Update();
        Invoke(f.Selector, "Update");
    }

    private static void VerifyScene()
    {
        // Inspect the saved scene without replacing the user's open/unsaved scene.
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Game.unity");
        try
        {
            SkillSelect skills = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<SkillSelect>(true)).Single();
            SerializedObject settings = new(skills);
            SerializedProperty options = settings.FindProperty("skillOptions");
            Require(options.arraySize == 3, "The scene must have exactly three reusable skill slots.");
            for (int i = 0; i < options.arraySize; i++)
            {
                var option = options.GetArrayElementAtIndex(i).objectReferenceValue as SkillOptionUI;
                Require(option != null, "Missing skill slot.");
                SerializedObject slot = new(option);
                var button = slot.FindProperty("button").objectReferenceValue as Button;
                Require(button != null && button.onClick.GetPersistentEventCount() == 0 &&
                    slot.FindProperty("label").objectReferenceValue != null,
                    "Each slot needs a label and a button without old fixed skill callbacks.");
            }
            LineSelectionController selector = (LineSelectionController)settings.FindProperty("lineSelection").objectReferenceValue;
            Require(selector != null, "Missing line selection controller.");
            SerializedObject selection = new(selector);
            foreach (string field in new[] { "lineManager", "nodeManager", "gameplayCamera", "instructionText" })
                Require(selection.FindProperty(field).objectReferenceValue != null, "Missing selector reference: " + field);
            var text = (TMPro.TMP_Text)selection.FindProperty("instructionText").objectReferenceValue;
            Require(!text.raycastTarget && !text.gameObject.activeSelf, "Instructions must start hidden and not intercept node clicks.");
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object Invoke(object target, string name, params object[] args) => target.GetType()
        .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    private static void Set(object target, string name, object value) => target.GetType()
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    private sealed class Fixture : IDisposable
    {
        private readonly GameObject root = new("Line skill verification");
        public readonly SkillSelect Skills;
        public readonly LineSelectionController Selector;
        public readonly NodeManager Nodes;
        public readonly LineManager Lines;
        public readonly MoveManager Moves;
        public readonly ScoreManager Scores;
        public readonly Camera Camera;
        public readonly GameObject Panel;
        private readonly SkillOptionUI[] options = new SkillOptionUI[3];
        public Button Button => options.Single(option => option.Skill == SkillTypeList.SkillType.AddLine).GetComponent<Button>();
        public readonly Node A, B, C;
        public readonly DraggableNode Drag;
        private readonly RoundManager rounds;
        public int Started;

        public Fixture(int round = 1, int priorScore = 0, bool contract = false)
        {
            Nodes = root.AddComponent<NodeManager>();
            Lines = root.AddComponent<LineManager>();
            Selector = root.AddComponent<LineSelectionController>();
            Skills = root.AddComponent<SkillSelect>();
            Moves = root.AddComponent<MoveManager>();
            Scores = root.AddComponent<ScoreManager>();
            rounds = root.AddComponent<RoundManager>();
            ShapeManager shapes = root.AddComponent<ShapeManager>();
            var lineObject = new GameObject("Line template", typeof(LineRenderer), typeof(Line));
            lineObject.transform.SetParent(root.transform);
            lineObject.SetActive(false);
            Set(Lines, "linePrefab", lineObject.GetComponent<Line>());
            Set(Lines, "nodeManager", Nodes);
            Set(Nodes, "debugMode", true);
            A = AddNode(0, new Vector2(-3, -2));
            B = AddNode(1, new Vector2(0, -2));
            C = AddNode(2, new Vector2(3, -2));
            Drag = B.gameObject.AddComponent<DraggableNode>();
            var cameraObject = new GameObject("Selection camera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform);
            Camera = cameraObject.GetComponent<Camera>();
            Camera.transform.position = new Vector3(0, 0, -10);
            Camera.orthographic = true;
            Camera.orthographicSize = 5;
            Selector.Configure(Lines, Nodes, Camera, 40);
            Panel = new GameObject("Skills");
            Panel.transform.SetParent(root.transform);
            for (int i = 0; i < options.Length; i++)
            {
                var buttonObject = new GameObject("Skill slot", typeof(RectTransform), typeof(Button), typeof(SkillOptionUI));
                buttonObject.transform.SetParent(Panel.transform);
                var textObject = new GameObject("Label", typeof(RectTransform), typeof(TMPro.TextMeshProUGUI));
                textObject.transform.SetParent(buttonObject.transform);
                options[i] = buttonObject.GetComponent<SkillOptionUI>();
                Set(options[i], "button", buttonObject.GetComponent<Button>());
                Set(options[i], "label", textObject.GetComponent<TMPro.TextMeshProUGUI>());
            }
            Set(Skills, "skillSelectionPanel", Panel);
            Set(Skills, "lineSelection", Selector);
            Set(Skills, "nodeManager", Nodes);
            Set(Skills, "skillOptions", options);
            Set(Skills, "moveManager", Moves);
            Set(Skills, "scoreManager", Scores);
            Set(Skills, "roundManager", rounds);
            Set(rounds, "scoreManager", Scores);
            Set(rounds, "board", Lines);
            Set(Lines, "shapes", shapes);
            Set(rounds, "currentTargetScore", 100);
            Set(rounds, "currentRound", round);
            Scores.AddScore(priorScore);
            if (contract)
            {
                rounds.ApplyContractTarget();
                Scores.MultiplyRoundScore(2f);
            }
            Set(Scores, "roundManager", rounds);
            Set(Scores, "shapeManager", shapes);
            ((List<Shape>)shapes.Shapes).Add(new Shape { Type = Shape.ShapeType.Triangle });
            Set(Moves, "roundManager", rounds);
            Invoke(Moves, "Awake");
            Set(Moves, "remainingMoves", 1);
            foreach (object component in new object[] { rounds, Scores, Moves, Skills }) Invoke(component, "OnEnable");
            rounds.RoundStarted += _ => Started++;
            Moves.ConsumeMove();
            // Keep this line-specific suite deterministic after adding a fourth skill.
            var offers = new[] { SkillTypeList.SkillType.AddMove, SkillTypeList.SkillType.AddScore, SkillTypeList.SkillType.AddLine };
            Set(Skills, "offeredSkills", Array.AsReadOnly(offers));
            for (int i = 0; i < options.Length; i++) options[i].Bind(offers[i], Skills.ApplySkill);
            Invoke(Skills, "Update");
        }

        public Node AddNode(int id, Vector2 position)
        {
            var obj = new GameObject("Node " + id, typeof(Node));
            obj.transform.SetParent(root.transform);
            obj.transform.position = position;
            Node node = obj.GetComponent<Node>();
            Invoke(node, "Awake");
            node.Initialize(id);
            ((List<Node>)Nodes.Nodes).Add(node);
            return node;
        }

        public void Click(Mouse mouse, Node node)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = Camera.WorldToScreenPoint(node.transform.position) }.WithButton(MouseButton.Left));
            InputSystem.Update();
            Selector.SelectNodeAtMousePosition();
        }

        public void Dispose()
        {
            foreach (object component in new object[] { Skills, Selector, Moves, Scores, rounds }) Invoke(component, "OnDisable");
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
#endif
