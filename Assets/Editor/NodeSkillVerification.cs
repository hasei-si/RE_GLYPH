#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public static class NodeSkillVerification
{
    [MenuItem("Tools/Tests/Verify Node Skill")]
    public static void Run()
    {
        Require(!Application.isPlaying, "Run outside Play Mode.");
        VerifyScene();
        Mouse previousMouse = Mouse.current;
        Keyboard previousKeyboard = Keyboard.current;
        var previousMode = InputSystem.settings.updateMode;
        object manager = typeof(InputSystem).GetField("s_Manager", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        PropertyInfo playerUpdates = manager.GetType().GetProperty("runPlayerUpdatesInEditMode");
        bool previousUpdates = (bool)playerUpdates.GetValue(manager);
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            playerUpdates.SetValue(manager, true);
            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.Update();
            _ = mouse.leftButton.wasPressedThisFrame;
            using (Fixture debug = new())
            {
                Set(debug.Nodes, "debugMode", true);
                Set(debug.Skills, "nodeManager", debug.Nodes);
                var offers = debug.Skills.OfferedSkills.ToArray();
                Require(debug.Skills.TryAcquireDebugSkill(SkillTypeList.SkillType.AddNode), "Debug node acquisition failed.");
                Set(debug.Placement, "beginFrame", -1);
                InputSystem.QueueStateEvent(mouse, new MouseState { position = debug.Camera.WorldToScreenPoint(Vector2.zero) }
                    .WithButton(MouseButton.Left));
                InputSystem.Update();
                Invoke(debug.Placement, "Update");
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.Update();
                Invoke(debug.Placement, "Update");
                Require(debug.Nodes.Nodes.Count == 1 && debug.Started == 0 && debug.Moves.RemainingMoves == 0 &&
                    debug.Panel.activeSelf && offers.SequenceEqual(debug.Skills.OfferedSkills),
                    "Debug node placement must add one node and preserve the normal reward and round.");
            }

            using Fixture f = new();
            Require(SkillCatalog.AllTypes.Contains(SkillTypeList.SkillType.AddNode),
                "The node skill must be included in the skill catalog.");
            f.Skills.ApplySkill(SkillTypeList.SkillType.AddNode);
            Require(!f.Panel.activeSelf && NodePlacementController.IsInputBlocked && f.Started == 0,
                "Selecting the skill must wait for placement without starting a round.");
            Click(Vector2.zero); // This is still the skill-selection frame.
            Require(f.Nodes.Nodes.Count == 0, "The skill-selection click must not place a node.");
            Set(f.Placement, "beginFrame", -1);
            Click(new Vector2(-100, -100));
            Require(f.Nodes.Nodes.Count == 0 && SkillSelect.IsSkillInteractionActive, "Outside clicks must keep placement pending.");
            Release();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape, Key.L));
            InputSystem.Update();
            Invoke(f.Placement, "Update");
            f.Skills.SelectAddScore();
            f.Skills.SelectAddMove();
            f.Skills.Select_Show(1);
            Require(NodePlacementController.IsInputBlocked && !f.Panel.activeSelf && f.Started == 0,
                "Escape and other skills must not cancel or replace the committed skill.");

            Vector2 target = new(5.2f, -2f); // Outside the initial random generation range.
            Vector2 screen = f.Camera.WorldToScreenPoint(target);
            Click(screen);
            Require(f.Nodes.Nodes.Count == 1 && f.Started == 0, "A valid press must create exactly one node and wait for release.");
            Node node = f.Nodes.Nodes[0];
            Require(Vector2.Distance(node.transform.position, target) < 0.0001f && node.Id == 0 && node.ConnectedNodes.Count == 0,
                "The node must use the exact click, a registered ID and no automatic connections.");
            // A held click and the debug path must not create extra nodes.
            Invoke(f.Placement, "Update");
            Set(f.Nodes, "debugMode", true);
            Require(!(bool)Invoke(f.Nodes, "TryPlaceDebugNode", (Vector2)f.Camera.WorldToScreenPoint(new Vector2(-3, 2))),
                "Debug placement must remain blocked while the skill is active.");
            var drag = node.GetComponent<DraggableNode>();
            Invoke(drag, "Awake");
            Invoke(drag, "OnMouseDown");
            Invoke(drag, "OnMouseDrag");
            Require(Vector2.Distance(node.transform.position, target) < 0.0001f, "The placement click must not drag the new node.");
            Release();
            Invoke(f.Placement, "Update");
            Invoke(drag, "OnMouseUp");
            Invoke(f.Placement, "Update");
            Require(f.Started == 1 && f.Moves.RemainingMoves == 3 && f.Nodes.Nodes.Count == 1,
                "Completion must start one round with all moves intact.");
            Require(NodePlacementController.IsInputBlocked &&
                !(bool)Invoke(f.Nodes, "TryPlaceDebugNode", (Vector2)f.Camera.WorldToScreenPoint(new Vector2(-3, 2))),
                "The release frame must remain isolated from board input.");
            Set(f.Placement, "releaseFrame", -1);
            Require(!NodePlacementController.IsInputBlocked, "Later frames must unlock input.");

            Require(!f.Nodes.TryPlaceNode(screen), "Existing-node overlap must be rejected.");
            Require(!f.Nodes.TryPlaceNode(f.Camera.WorldToScreenPoint(target + new Vector2(0.1f, 0))),
                "Partial footprint overlap must be rejected too.");
            Require(f.Nodes.TryPlaceNode(f.Camera.WorldToScreenPoint(new Vector2(-3, -2))) && f.Nodes.Nodes[1].Id == 1,
                "Later placement must register a new unique ID.");
            // UI overlap is allowed by the game design; it is not a placement rejection test.
            Debug.Log("Node skill verification passed: scene wiring, fourth catalog entry, committed selection, exact placement, one node, unique IDs, node overlap exclusion and release-frame isolation.");

            void Release()
            {
                InputSystem.QueueStateEvent(mouse, new MouseState());
                InputSystem.Update();
                _ = mouse.leftButton.wasPressedThisFrame;
            }
            void Click(Vector2 position)
            {
                Release();
                InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
                InputSystem.Update();
                Invoke(f.Placement, "Update");
            }
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            InputSystem.settings.updateMode = previousMode;
            playerUpdates.SetValue(manager, previousUpdates);
        }
        SkillOfferVerification.Run();
        LineSkillVerification.Run();
    }

    private static void VerifyScene()
    {
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Game.unity");
        try
        {
            SkillSelect skills = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SkillSelect>(true)).Single();
            var controller = new SerializedObject(skills).FindProperty("nodePlacement").objectReferenceValue as NodePlacementController;
            Require(controller != null, "Missing node placement controller in Game.unity.");
            var fields = new SerializedObject(controller);
            Require(fields.FindProperty("nodeManager").objectReferenceValue != null, "Missing NodeManager reference.");
            var text = fields.FindProperty("instructionText").objectReferenceValue as TMPro.TMP_Text;
            Require(text != null && !text.raycastTarget && !text.gameObject.activeSelf, "Instructions must be hidden initially and allow clicks through.");
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static object Invoke(object target, string method, params object[] args) => target.GetType()
        .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    private static void Set(object target, string field, object value) => target.GetType()
        .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    private sealed class Fixture : IDisposable
    {
        private readonly GameObject root = new("Node skill verification");
        public readonly NodeManager Nodes;
        public readonly NodePlacementController Placement;
        public readonly SkillSelect Skills;
        public readonly MoveManager Moves;
        public readonly Camera Camera;
        public readonly GameObject Panel;
        public int Started;

        public Fixture()
        {
            Nodes = root.AddComponent<NodeManager>();
            Placement = root.AddComponent<NodePlacementController>();
            Skills = root.AddComponent<SkillSelect>();
            Moves = root.AddComponent<MoveManager>();
            var rounds = root.AddComponent<RoundManager>();
            var scores = root.AddComponent<ScoreManager>();
            Set(rounds, "scoreManager", scores);
            Set(rounds, "currentTargetScore", 100);
            scores.AddScore(100);
            Set(Moves, "roundManager", rounds);
            Invoke(Moves, "Awake");
            Set(Moves, "remainingMoves", 0);
            Invoke(Moves, "OnEnable");
            var cameraObject = new GameObject("Placement camera", typeof(Camera));
            cameraObject.transform.SetParent(root.transform);
            Camera = cameraObject.GetComponent<Camera>();
            Camera.transform.position = new Vector3(0, 0, -10);
            Camera.orthographic = true;
            Camera.orthographicSize = 5;
            Camera.pixelRect = new Rect(0, 0, 800, 600);
            Set(Nodes, "gameplayCamera", Camera);
            Set(Nodes, "nodePrefab", AssetDatabase.LoadAssetAtPath<Node>("Assets/Prefab/Node.prefab"));
            Set(Placement, "nodeManager", Nodes);
            Panel = new GameObject("Skills");
            Panel.transform.SetParent(root.transform);
            Set(Skills, "skillSelectionPanel", Panel);
            Set(Skills, "roundManager", rounds);
            Set(Skills, "moveManager", Moves);
            Set(Skills, "nodePlacement", Placement);
            Set(rounds, "awaitingScore", true);
            rounds.RoundCleared += Skills.Select_Show;
            Invoke(rounds, "HandleRoundScored", 1);
            Set(Skills, "offeredSkills", Array.AsReadOnly(new[] { SkillTypeList.SkillType.AddMove, SkillTypeList.SkillType.AddScore, SkillTypeList.SkillType.AddNode }));
            rounds.RoundStarted += _ => Started++;
        }

        public void Dispose()
        {
            Invoke(Skills, "OnDisable");
            Invoke(Placement, "OnDisable");
            Invoke(Moves, "OnDisable");
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
#endif
