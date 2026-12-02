#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>Run from Tools/Tests or -executeMethod DebugNodePlacementVerification.Run.</summary>
public static class DebugNodePlacementVerification
{
    [MenuItem("Tools/Tests/Verify Debug Node Placement")]
    public static void Run()
    {
        Require(!Application.isPlaying, "Run this verification outside Play Mode.");
        using (Fixture normal = new(false))
        {
            Invoke(normal.Nodes, "Start");
            Require(normal.Nodes.Nodes.Count == 5, "Normal mode must generate its configured nodes.");
            Require(normal.Nodes.Nodes.Select(n => n.Id).SequenceEqual(Enumerable.Range(0, 5)), "Normal node IDs must remain unchanged.");
            Require(!normal.Place(Vector2.zero), "Normal mode must ignore debug placement.");
            normal.GenerateInitialLines();
            Require(normal.Lines.Lines.Count == 9, "Normal mode must still generate random lines.");
        }

        Mouse previousMouse = Mouse.current;
        Keyboard previousKeyboard = Keyboard.current;
        var previousUpdateMode = InputSystem.settings.updateMode;
        object inputManager = typeof(InputSystem).GetField("s_Manager", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
        PropertyInfo playerUpdates = inputManager.GetType().GetProperty("runPlayerUpdatesInEditMode");
        bool previousPlayerUpdates = (bool)playerUpdates.GetValue(inputManager);
        Mouse mouse = InputSystem.AddDevice<Mouse>();
        Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
        try
        {
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            playerUpdates.SetValue(inputManager, true);
            // Prime button-edge tracking before the first synthetic click, just as the
            // normal player loop polls the idle mouse before a user clicks.
            InputSystem.QueueStateEvent(mouse, new MouseState());
            InputSystem.Update();
            _ = mouse.leftButton.wasPressedThisFrame;
            using Fixture f = new(true);
            Invoke(f.Nodes, "Start");
            f.GenerateInitialLines();
            Require(f.Nodes.Nodes.Count == 0 && f.Lines.Lines.Count == 0, "Debug startup must be empty.");

            // Exercise the actual Input System polling entry point, including button edges.
            Vector2 click = f.Camera.WorldToScreenPoint(new Vector2(-3, -2));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = click }.WithButton(MouseButton.Left));
            InputSystem.Update();
            Require(mouse.leftButton.wasPressedThisFrame, "Synthetic mouse press was not delivered to player input state.");
            Invoke(f.Nodes, "LateUpdate");
            Require(f.Nodes.Nodes.Count == 1, "Left click should add one node.");
            Require(Vector2.Distance(f.Nodes.Nodes[0].transform.position, new Vector2(-3, -2)) < 0.0001f, "Screen-to-world placement is incorrect.");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = click });
            InputSystem.Update();
            Invoke(f.Nodes, "LateUpdate");
            Require(f.Nodes.Nodes.Count == 1, "Mouse release must not create a node.");
            Require(!f.Place(new Vector2(-3, -2)), "Clicking an existing Node must not duplicate it.");
            Require(!f.PlaceScreen(new Vector2(-100, -100)), "Clicks outside the camera must be ignored.");

            Require(f.Place(new Vector2(3, -2)), "Second node placement failed.");
            Invoke(f.Lines, "GenerateLines");
            Require(f.Lines.Lines.Count == 0, "Random lines must remain disabled after manual placement.");

            DebugLineAdder adder = f.Root.AddComponent<DebugLineAdder>();
            adder.enabled = false;
            Set(adder, "nodeManager", f.Nodes);
            Set(adder, "lineManager", f.Lines);
            Set(adder, "gameplayCamera", f.Camera);
            Set(adder, "debugMode", true);
            Invoke(adder, "BeginLineAddMode");
            Require(!f.Place(new Vector2(0, 3)), "Empty clicks during line selection must not place nodes.");
            Select(adder, mouse, f.Camera.WorldToScreenPoint(f.Nodes.Nodes[0].transform.position));
            Select(adder, mouse, f.Camera.WorldToScreenPoint(f.Nodes.Nodes[1].transform.position));
            Require(f.Lines.Lines.Count == 1, "Existing debug operation must connect manually placed nodes.");
            Require(f.Nodes.Nodes[0].ConnectedNodes.Contains(f.Nodes.Nodes[1]), "Node connection references must be updated.");
            Require(!f.Place(new Vector2(0, 3)), "The line-completion click must remain isolated from placement.");
            Invoke(adder, "OnDisable");

            // UI overlap is allowed by the game design; do not require UI to block placement.
            Require(f.Place(Vector2.zero), "Empty space must allow placement.");

            // There is no nodeCount cap or minimumDistance constraint in debug placement.
            for (int i = 0; i < 12; i++)
                Require(f.Place(new Vector2(-5.5f + i * 0.9f, 3)), "Debug placement must exceed the random node count.");
            Require(f.Nodes.Nodes.Select(n => n.Id).Distinct().Count() == f.Nodes.Nodes.Count, "Every node needs a unique ID.");
            Node removed = f.Nodes.Nodes[0];
            int lastId = f.Nodes.Nodes.Max(n => n.Id);
            ((System.Collections.Generic.List<Node>)f.Nodes.Nodes).Remove(removed);
            UnityEngine.Object.DestroyImmediate(removed.gameObject);
            Require(f.Place(new Vector2(-3, -2)) && f.Nodes.Nodes.Last().Id > lastId, "Removed IDs must not be reused.");

            Set(f.Nodes, "debugMode", false);
            Require(!f.Place(new Vector2(3, 0)), "Turning debug mode off must stop placement.");
            Debug.Log("Debug node placement verification passed: normal generation, empty startup, Input System clicks, unique IDs, collider exclusion, line-mode isolation, manual connections and uncapped placement.");
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
            if (previousMouse != null && previousMouse.added) previousMouse.MakeCurrent();
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            InputSystem.settings.updateMode = previousUpdateMode;
            playerUpdates.SetValue(inputManager, previousPlayerUpdates);
        }
        SpiderWebGlowVerification.Run();
    }

    private static void Select(DebugLineAdder adder, Mouse mouse, Vector2 position)
    {
        InputSystem.QueueStateEvent(mouse, new MouseState { position = position }.WithButton(MouseButton.Left));
        InputSystem.Update();
        Invoke(adder, "SelectNodeAtMousePosition");
    }

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object Invoke(object target, string method, params object[] args) => target.GetType()
        .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, args);
    private static void Set(object target, string field, object value) => target.GetType()
        .GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);

    private sealed class Fixture : IDisposable
    {
        public readonly GameObject Root = new("Debug placement verification");
        public readonly NodeManager Nodes;
        public readonly LineManager Lines;
        public readonly Camera Camera;
        private readonly GameObject templates = new("Debug placement templates");
        public Fixture(bool debug)
        {
            templates.SetActive(false);
            GameObject nodeObject = new("Node template", typeof(CircleCollider2D), typeof(Node));
            nodeObject.transform.SetParent(templates.transform);
            nodeObject.GetComponent<CircleCollider2D>().radius = 0.12f;
            GameObject lineObject = new("Line template", typeof(LineRenderer), typeof(Line));
            lineObject.transform.SetParent(templates.transform);
            Nodes = Root.AddComponent<NodeManager>();
            Nodes.enabled = false;
            Set(Nodes, "debugMode", debug);
            Set(Nodes, "nodePrefab", nodeObject.GetComponent<Node>());
            Lines = Root.AddComponent<LineManager>();
            Lines.enabled = false;
            Set(Lines, "nodeManager", Nodes);
            Set(Lines, "linePrefab", lineObject.GetComponent<Line>());
            GameObject cameraObject = new("Debug placement camera", typeof(Camera));
            cameraObject.transform.SetParent(Root.transform);
            Camera = cameraObject.GetComponent<Camera>();
            Camera.transform.position = new Vector3(0, 0, -10);
            Camera.orthographic = true;
            Camera.orthographicSize = 5;
            Set(Nodes, "gameplayCamera", Camera);
        }
        public bool Place(Vector2 position) => PlaceScreen(Camera.WorldToScreenPoint(position));
        public bool PlaceScreen(Vector2 position) => (bool)Invoke(Nodes, "TryPlaceDebugNode", position);
        public void GenerateInitialLines()
        {
            IEnumerator start = (IEnumerator)Invoke(Lines, "Start");
            Require(start.MoveNext(), "Line startup should retain its one-frame delay.");
            Require(!start.MoveNext(), "Line startup did not finish.");
        }
        public void Dispose()
        {
            UnityEngine.Object.DestroyImmediate(Root);
            UnityEngine.Object.DestroyImmediate(templates);
        }
    }
}
#endif
