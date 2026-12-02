using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class NodeManager : MonoBehaviour
{
    [Header("Prefab")]
    [SerializeField] private Node nodePrefab;

    [Header("Debug Placement")]
    [Tooltip("Start without random nodes or lines; left-click empty space to place nodes.")]
    [SerializeField] private bool debugMode;
    [SerializeField] private Camera gameplayCamera;
    [SerializeField] private LineManager lineManager;

    [Header("Generate Settings")]
    [SerializeField] private int nodeCount = 5;

    [SerializeField] private float minX = -4f;
    [SerializeField] private float maxX = 4f;
    [SerializeField] private float minY = -4f;
    [SerializeField] private float maxY = 4f;

    [SerializeField] private float minimumDistance = 1.5f;

    private readonly List<Node> nodes = new();
    private readonly List<RaycastResult> uiHits = new();
    private int nextNodeId;

    public IReadOnlyList<Node> Nodes => nodes;
    public bool IsDebugMode => debugMode;
    public bool CanPlaceNodes => nodePrefab != null && GetGameplayCamera() != null;

    private Camera GetGameplayCamera()
    {
        if (gameplayCamera == null) gameplayCamera = Camera.main;
        return gameplayCamera;
    }


    private void Start()
    {
        if (!debugMode)
            GenerateNodes();
    }

    private void LateUpdate()
    {
        // Run after line selection, including its completion/release frame.
        if (debugMode && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            TryPlaceDebugNode(Mouse.current.position.ReadValue());
    }

    private bool TryPlaceDebugNode(Vector2 screenPosition)
    {
        if (!debugMode || RoleBookUI.BlocksBoardPress || DebugSkillUI.IsInputBlocked || LineSelectionController.IsInputBlocked || NodePlacementController.IsInputBlocked || SkillSelect.IsSkillInteractionActive)
            return false;

        return TryPlaceNode(screenPosition, true);
    }

    /// <summary>Shared placement; the skill uses the exact click, debug placement may snap.</summary>
    public bool TryPlaceNode(Vector2 screenPosition, bool snapToIntersections = false)
    {
        if (RoundManager.IsScoreInputBlocked || !CanPlaceNodes || !gameplayCamera.pixelRect.Contains(screenPosition) || IsOverUI(screenPosition))
            return false;

        Ray ray = gameplayCamera.ScreenPointToRay(screenPosition);
        Plane board = new(Vector3.forward, Vector3.zero);
        if (!board.Raycast(ray, out float distance))
            return false;
        Vector2 position = ray.GetPoint(distance);

        // Include every hit so an unrelated overlapping collider cannot hide a Node.
        // Synchronize newly placed or dragged nodes before querying their colliders.
        Physics2D.SyncTransforms();
        foreach (Collider2D hit in Physics2D.OverlapPointAll(position))
        {
            if (hit.GetComponentInParent<Node>() != null)
                return false;
        }

        if (snapToIntersections && lineManager == null)
            lineManager = FindAnyObjectByType<LineManager>();
        if (snapToIntersections && lineManager != null)
        {
            position = lineManager.SnapNodePosition(null, position, gameplayCamera);
            // An attraction must not bypass the existing Node/UI exclusion checks.
            if (IsOverUI(gameplayCamera.WorldToScreenPoint(position))) return false;
            foreach (Collider2D hit in Physics2D.OverlapPointAll(position))
            {
                if (hit.GetComponentInParent<Node>() != null) return false;
            }
        }

        // Skill placement also checks the footprint; keep the debug tool's existing spacing rules.
        CircleCollider2D circle = nodePrefab.GetComponent<CircleCollider2D>();
        if (!snapToIntersections && circle != null)
        {
            Vector3 scale = Vector3.Scale(nodePrefab.transform.localScale, transform.lossyScale);
            Vector2 center = position + Vector2.Scale(circle.offset, (Vector2)scale);
            float radius = circle.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y));
            foreach (Collider2D hit in Physics2D.OverlapCircleAll(center, radius))
                if (hit.GetComponentInParent<Node>() != null) return false;
        }

        return CreateNode(position) != null;
    }

    private bool IsOverUI(Vector2 screenPosition)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return false;

        // Raycast the current click, rather than relying on last frame's hover state.
        PointerEventData pointer = new(eventSystem) { position = screenPosition };
        uiHits.Clear();
        eventSystem.RaycastAll(pointer, uiHits);
        foreach (RaycastResult hit in uiHits)
        {
            if (hit.module is GraphicRaycaster)
                return true;
        }
        return false;
    }

    public bool AddMidpointNode(Line line)
    {
        if (line == null || line.StartNode == null || line.EndNode == null || RoundManager.IsScoreInputBlocked) return false;
        return CreateNode((line.StartNode.transform.position + line.EndNode.transform.position) * 0.5f) != null;
    }

    private Node CreateNode(Vector2 position)
    {
        if (nodePrefab == null)
        {
            Debug.LogError("ノード生成: Node Prefab を設定してください。", this);
            return null;
        }

        Node node = Instantiate(nodePrefab, position, Quaternion.identity, transform);
        node.Initialize(nextNodeId++);
        nodes.Add(node);
        return node;
    }

    public bool CanRandomizeTwoNodes()
    {
        if (minX >= maxX || minY >= maxY) return false;
        int activeCount = 0;
        foreach (Node node in nodes)
            if (node != null && node.gameObject.activeInHierarchy && ++activeCount >= 2) return true;
        return false;
    }

    /// <summary>Relocates two distinct random nodes atomically, preserving their IDs and connections.</summary>
    public bool RandomizeTwoNodePositions()
    {
        if (!CanRandomizeTwoNodes()) return false;
        List<Node> candidates = new();
        foreach (Node node in nodes)
            if (node != null && node.gameObject.activeInHierarchy) candidates.Add(node);

        int firstIndex = Random.Range(0, candidates.Count);
        Node first = candidates[firstIndex];
        candidates.RemoveAt(firstIndex);
        Node second = candidates[Random.Range(0, candidates.Count)];
        float spacingSquared = Mathf.Pow(Mathf.Max(minimumDistance, 0.01f), 2);

        // Find both destinations before changing either node; never fall back to overlapping at the origin.
        for (int attempt = 0; attempt < 1000; attempt++)
        {
            Vector2 firstPosition = new(Random.Range(minX, maxX), Random.Range(minY, maxY));
            Vector2 secondPosition = new(Random.Range(minX, maxX), Random.Range(minY, maxY));
            if (!IsValidDestination(firstPosition, first) || !IsValidDestination(secondPosition, second) ||
                (firstPosition - secondPosition).sqrMagnitude < spacingSquared) continue;

            first.transform.position = new Vector3(firstPosition.x, firstPosition.y, first.transform.position.z);
            second.transform.position = new Vector3(secondPosition.x, secondPosition.y, second.transform.position.z);
            Physics2D.SyncTransforms();
            return true;
        }
        Debug.LogWarning("混沌：ノードを配置できる空きが見つからなかったため、今回の位置変更を見送りました。", this);
        return false;

        bool IsValidDestination(Vector2 position, Node moving)
        {
            if ((position - (Vector2)moving.transform.position).sqrMagnitude < 0.0001f) return false;
            foreach (Node node in nodes)
            {
                if (node == null || !node.gameObject.activeInHierarchy || node == first || node == second) continue;
                if ((position - (Vector2)node.transform.position).sqrMagnitude < spacingSquared) return false;
            }
            return true;
        }
    }

    private void GenerateNodes()
    {
        if (!TryPlanPositions(nodeCount, out var positions))
        {
            Debug.LogError("Initial nodes do not fit the configured board.", this);
            return;
        }
        foreach (var position in positions) CreateNode(position);
    }

    internal bool TryPlanPositions(int count, out List<Vector2> positions)
    {
        positions = new List<Vector2>();
        if (count == 0) return true;
        if (minX > maxX || minY > maxY) return false;
        float spacing = Mathf.Max(0.01f, minimumDistance);
        var circle = nodePrefab != null ? nodePrefab.GetComponent<CircleCollider2D>() : null;
        if (circle != null)
        {
            var scale = Vector3.Scale(nodePrefab.transform.localScale, transform.lossyScale);
            spacing = Mathf.Max(spacing, 2f * circle.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        }

        // Random sequential placement for ordinary boards. Never insert a failed sample.
        int misses = 0;
        while (positions.Count < count && misses < 100)
        {
            var point = new Vector2(Random.Range(minX, maxX), Random.Range(minY, maxY));
            if (positions.Exists(other => (other - point).sqrMagnitude < spacing * spacing))
            {
                misses++;
                continue;
            }
            positions.Add(point);
            misses = 0;
        }
        if (positions.Count == count) return true;

        // A random subset of a staggered grid also fits densely populated boards.
        positions.Clear();
        float rowHeight = spacing * Mathf.Sqrt(3f) / 2f;
        int rows = Mathf.FloorToInt((maxY - minY) / rowHeight) + 1;
        float yOffset = Random.Range(0f, maxY - minY - (rows - 1) * rowHeight);
        for (int row = 0; row < rows; row++)
        {
            float left = minX + (row % 2) * spacing * 0.5f;
            int columns = Mathf.FloorToInt((maxX - left) / spacing) + 1;
            for (int col = 0; col < columns; col++)
                positions.Add(new Vector2(left + col * spacing, minY + yOffset + row * rowHeight));
        }
        if (positions.Count < count) return false;
        for (int i = 0; i < count; i++)
        {
            int j = Random.Range(i, positions.Count);
            (positions[i], positions[j]) = (positions[j], positions[i]);
        }
        positions.RemoveRange(count, positions.Count - count);
        return true;
    }
}
