#if UNITY_EDITOR
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>Exercises snapping against the actual strict SpiderWeb detector.</summary>
public static class IntersectionSnapVerification
{
    private static readonly Vector2[] Hexagon =
    {
        new(3, 0), new(2, 3), new(-2, 3), new(-3, 0), new(-2, -3), new(2, -3)
    };

    [MenuItem("Tools/Tests/Verify Intersection Snap")]
    public static void Run()
    {
        Require(!Application.isPlaying, "Run verification outside Play Mode.");
        int passed = 0;
        // Include translated, rotated and scaled boards, not only exact integer coordinates.
        for (int sample = 0; sample < 8; sample++)
        {
            using SpiderWebVerification.Fixture f = new();
            Camera camera = CameraFor(f);
            LineManager lines = f.Root.GetComponent<LineManager>();
            float angle = sample * 0.17f;
            float scale = 0.7f + sample * 0.06f;
            Vector2 offset = new(0.03f * sample, -0.04f * sample);
            Vector2[] outline = Hexagon.Select(p => offset + scale * new Vector2(
                p.x * Mathf.Cos(angle) - p.y * Mathf.Sin(angle),
                p.x * Mathf.Sin(angle) + p.y * Mathf.Cos(angle))).ToArray();
            outline[5] += new Vector2(0.05f, 0.015f);
            f.Line(outline[0], outline[3]);
            f.Line(outline[1], outline[4]);
            f.Line(outline[2], outline[5]);
            f.Polygon(outline);
            Node moving = f.Node(outline[5]);
            f.AssertWebs(0);
            Node[] fixedNodes = f.Root.GetComponent<NodeManager>().Nodes.Where(node => node != moving).ToArray();
            Vector3[] positions = fixedNodes.Select(node => node.transform.position).ToArray();
            Vector2 snapped = lines.SnapNodePosition(moving, moving.transform.position, camera);
            Require(Vector2.Distance(snapped, moving.transform.position) > 0.00001f, "Near-miss node must actually move.");
            moving.transform.position = snapped;
            f.AssertWebs(1);
            Require(fixedNodes.Select(node => node.transform.position).SequenceEqual(positions), "Snap must not move other endpoints.");

            Vector2 requested = outline[5];
            Set(lines, "enableIntersectionSnap", false);
            Require(lines.SnapNodePosition(moving, requested, camera) == requested, "Disabled snapping must preserve free movement.");
            Set(lines, "enableIntersectionSnap", true);
            Set(lines, "snapDistancePixels", 0f);
            Require(lines.SnapNodePosition(moving, requested, camera) == requested, "A zero radius must disable attraction.");
            Set(lines, "snapDistancePixels", 18f);
            Vector2 far = new(50, 50);
            Require(lines.SnapNodePosition(moving, far, camera) == far, "Far-away positions must not attract.");

            // Exercise the actual drag helper and ensure the snapped point stays on release.
            moving.transform.position = requested;
            DraggableNode drag = moving.gameObject.AddComponent<DraggableNode>();
            Set(drag, "lineManager", lines);
            Set(drag, "gameplayCamera", camera);
            Require((bool)Invoke(drag, "MoveToScreenPosition", (Vector2)camera.WorldToScreenPoint(requested)), "Drag projection failed.");
            f.AssertWebs(1);
            Vector3 finalPosition = moving.transform.position;
            Invoke(drag, "OnMouseUp");
            Require(moving.transform.position == finalPosition, "Release must preserve the snapped coordinates.");
            passed++;
        }

        using (SpiderWebVerification.Fixture f = new())
        {
            Camera camera = CameraFor(f);
            LineManager lines = f.Root.GetComponent<LineManager>();
            f.Line(new Vector2(-3, 0), new Vector2(3, 0));
            f.Line(new Vector2(0, -3), new Vector2(0, 3));
            f.Line(new Vector2(-2, -3), new Vector2(2, 3));
            Node moving = f.Node(new Vector2(2, 3));
            Vector2 sameSide = new(-0.02f, -0.015f);
            Require(lines.SnapNodePosition(moving, sameSide, camera) == sameSide, "Third Line must pass beyond the center, not end before it.");
            Vector2 nearlyEndpoint = new(0.01f, 0);
            // Placement has no incident Line, so it may snap directly onto a crossing.
            Require(lines.SnapNodePosition(null, nearlyEndpoint, camera).sqrMagnitude < 1e-10f, "New-node placement must find the crossing.");
            Set(lines, "snapDistancePixels", 18f);
            Vector2 near = new(0.1f, 0.05f);
            camera.orthographicSize = 5;
            Vector2 zoomedOut = lines.SnapNodePosition(null, near, camera);
            camera.orthographicSize = 0.1f;
            Require(zoomedOut.sqrMagnitude < 1e-10f && lines.SnapNodePosition(null, near, camera) == near,
                "Attraction radius must be measured in screen pixels.");
            passed++;
        }

        using (SpiderWebVerification.Fixture f = new())
        {
            Camera camera = CameraFor(f);
            LineManager lines = f.Root.GetComponent<LineManager>();
            f.Line(new Vector2(-3, 0), Vector2.zero);
            f.Line(Vector2.zero, new Vector2(0, 3));
            Vector2 near = new(0.03f, 0.02f);
            Require(lines.SnapNodePosition(null, near, camera) == near, "Endpoint contacts are not through-Line centers.");
            passed++;
        }

        using (SpiderWebVerification.Fixture f = new())
        {
            Camera camera = CameraFor(f);
            LineManager lines = f.Root.GetComponent<LineManager>();
            f.Line(new Vector2(-3, 1), new Vector2(3, 1));
            f.Line(new Vector2(-3, 2), new Vector2(3, 2));
            Vector2 near = new(0, 1.9f);
            Require(lines.SnapNodePosition(null, near, camera) == near, "Parallel Lines must not produce a center.");
            passed++;
        }

        using (SpiderWebVerification.Fixture f = new())
        {
            Camera camera = CameraFor(f);
            LineManager lines = f.Root.GetComponent<LineManager>();
            NodeManager nodes = f.Root.GetComponent<NodeManager>();
            f.Line(new Vector2(-3, 0), new Vector2(3, 0));
            f.Line(new Vector2(0, -3), new Vector2(0, 3));
            GameObject template = new("Snap placement template");
            template.SetActive(false);
            Node prefab = template.AddComponent<Node>();
            template.AddComponent<CircleCollider2D>().radius = 0.05f;
            Set(nodes, "nodePrefab", prefab);
            Set(nodes, "debugMode", true);
            Set(nodes, "gameplayCamera", camera);
            Set(nodes, "lineManager", lines);
            try
            {
                Require((bool)Invoke(nodes, "TryPlaceDebugNode", (Vector2)camera.WorldToScreenPoint(new Vector2(0.08f, 0.04f))), "Snapped placement failed.");
                Node placed = nodes.Nodes.Last();
                Require(((Vector2)placed.transform.position).sqrMagnitude < 1e-10f, "Placed node must land on the intersection.");
                placed.gameObject.SetActive(true);
                Require(!(bool)Invoke(nodes, "TryPlaceDebugNode", (Vector2)camera.WorldToScreenPoint(new Vector2(0.08f, 0.04f))),
                    "Snapping must not stack a new Node on an existing Node.");
            }
            finally { UnityEngine.Object.DestroyImmediate(template); }
            passed++;
        }
        Debug.Log($"Intersection snap verification: {passed} cases passed, including near-miss SpiderWebs recognized by the unchanged detector.");
        DebugNodePlacementVerification.Run();
    }

    private static Camera CameraFor(SpiderWebVerification.Fixture fixture)
    {
        fixture.Root.SetActive(true);
        foreach (MonoBehaviour component in fixture.Root.GetComponents<MonoBehaviour>()) component.enabled = false;
        GameObject cameraObject = new("Snap verification camera", typeof(Camera));
        cameraObject.transform.SetParent(fixture.Root.transform);
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -10);
        camera.orthographic = true;
        camera.orthographicSize = 5;
        return camera;
    }

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object Invoke(object target, string method, params object[] args) => target.GetType()
        .GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(target, args);
    private static void Set(object target, string field, object value) => target.GetType()
        .GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
}
#endif
