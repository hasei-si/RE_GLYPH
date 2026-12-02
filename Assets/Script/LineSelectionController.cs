using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Shared node-pair/line targeting for committed skills and the debug shortcut.</summary>
public class LineSelectionController : MonoBehaviour
{
    [SerializeField] private LineManager lineManager;
    [SerializeField] private NodeManager nodeManager;
    [SerializeField] private Camera gameplayCamera;
    [SerializeField] private TMP_Text instructionText;
    [SerializeField, Min(1f)] private float selectionRadiusPixels = 40f;

    [SerializeField, Min(1f)] private float lineSelectionRadiusPixels = 12f;
    private enum TargetMode { NodePair, RemoveLine, SplitLine }
    private TargetMode targetMode;

    private static LineSelectionController inputOwner;
    private readonly List<RaycastResult> uiHits = new();
    private Node firstNode;
    private SpriteRenderer highlightedSprite;
    private Color originalColor;
    private Action completed;
    private bool selecting;
    private bool finishing;
    private bool debugSelection;
    private int beginFrame = -1;
    private int releaseFrame = -1;

    public static bool IsInputBlocked => inputOwner != null &&
        (inputOwner.selecting || inputOwner.finishing || inputOwner.releaseFrame == Time.frameCount);
    public bool IsDebugSelection => debugSelection && selecting;

    private void Awake() => ResolveReferences();

    private void ResolveReferences()
    {
        lineManager ??= FindAnyObjectByType<LineManager>();
        nodeManager ??= FindAnyObjectByType<NodeManager>();
        gameplayCamera ??= Camera.main;
    }

    public void Configure(LineManager lines, NodeManager nodes, Camera camera, float radius)
    {
        lineManager = lines;
        nodeManager = nodes;
        gameplayCamera = camera;
        selectionRadiusPixels = radius;
    }

    public bool CanBeginSelection()
    {
        ResolveReferences();
        return !RoundManager.IsScoreInputBlocked && !IsInputBlocked && !NodePlacementController.IsInputBlocked && lineManager != null && nodeManager != null &&
            gameplayCamera != null && lineManager.HasAvailableConnection();
    }

    public bool BeginSelection(bool forDebug, Action onCompleted = null)
    {
        if (!CanBeginSelection()) return false;
        inputOwner = this;
        selecting = true;
        debugSelection = forDebug;
        targetMode = TargetMode.NodePair;
        completed = onCompleted;
        beginFrame = Time.frameCount;
        ClearFirstNode();
        ShowMessage("線を追加：1つ目のノードを選んでください");
        return true;
    }

    public bool CanBeginRemoval()
    {
        ResolveReferences();
        return !RoundManager.IsScoreInputBlocked && !IsInputBlocked && !NodePlacementController.IsInputBlocked &&
            lineManager != null && gameplayCamera != null && lineManager.HasRemovableLine();
    }

    public bool BeginRemoval(Action onCompleted)
    {
        if (!CanBeginRemoval()) return false;
        return BeginLineTarget(TargetMode.RemoveLine, onCompleted);
    }

    public bool CanBeginSplit() => CanBeginRemoval() && nodeManager != null && nodeManager.CanPlaceNodes;

    public bool BeginSplit(Action onCompleted)
    {
        if (!CanBeginSplit()) return false;
        return BeginLineTarget(TargetMode.SplitLine, onCompleted);
    }

    private bool BeginLineTarget(TargetMode mode, Action onCompleted)
    {
        inputOwner = this;
        selecting = true;
        targetMode = mode;
        debugSelection = false;
        completed = onCompleted;
        beginFrame = Time.frameCount;
        ClearFirstNode();
        ShowMessage(mode == TargetMode.SplitLine ? "分裂：中点にノードを追加する線を選んでください" : "断捨離：削除する線を1本クリックしてください");
        return true;
    }

    private void Update()
    {
        if (RoundManager.IsScoreInputBlocked) return;
        // Keep the entire final click isolated, including its release frame.
        if (finishing)
        {
            if (Mouse.current != null && Mouse.current.leftButton.isPressed) return;
            finishing = false;
            releaseFrame = Time.frameCount;
            Action callback = completed;
            completed = null;
            HideMessage();
            callback?.Invoke();
            return;
        }
        if (!selecting || beginFrame == Time.frameCount) return;
        // Cancellation belongs only to the debug tool. Skills never enter this branch.
        if (debugSelection && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CancelDebugSelection();
            return;
        }
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            SelectNodeAtMousePosition();
    }

    public void SelectNodeAtMousePosition()
    {
        if (RoundManager.IsScoreInputBlocked || !selecting || Mouse.current == null || gameplayCamera == null) return;
        if (targetMode != TargetMode.NodePair)
        {
            SelectLineAtMousePosition();
            return;
        }
        Vector2 screen = Mouse.current.position.ReadValue();
        if (!gameplayCamera.pixelRect.Contains(screen) || IsOverUI(screen)) return;
        Node nearest = null;
        float nearestDistance = selectionRadiusPixels * selectionRadiusPixels;
        foreach (Node node in nodeManager.Nodes)
        {
            if (node == null || !node.gameObject.activeInHierarchy) continue;
            Vector3 projected = gameplayCamera.WorldToScreenPoint(node.transform.position);
            if (projected.z <= 0f) continue;
            float distance = ((Vector2)projected - screen).sqrMagnitude;
            if (distance > nearestDistance) continue;
            nearest = node;
            nearestDistance = distance;
        }
        SelectNode(nearest);
    }

    private void SelectLineAtMousePosition()
    {
        Vector2 screen = Mouse.current.position.ReadValue();
        if (!gameplayCamera.pixelRect.Contains(screen) || IsOverUI(screen)) return;
        Line nearest = null;
        float bestDistance = lineSelectionRadiusPixels * lineSelectionRadiusPixels;
        foreach (Line line in lineManager.Lines)
        {
            if (line == null || !line.gameObject.activeInHierarchy ||
                line.StartNode == null || line.EndNode == null) continue;
            Vector3 a = gameplayCamera.WorldToScreenPoint(line.StartNode.transform.position);
            Vector3 b = gameplayCamera.WorldToScreenPoint(line.EndNode.transform.position);
            if (a.z <= 0 || b.z <= 0) continue;
            Vector2 segment = (Vector2)(b - a);
            float t = segment.sqrMagnitude > 0
                ? Mathf.Clamp01(Vector2.Dot(screen - (Vector2)a, segment) / segment.sqrMagnitude) : 0;
            float distance = (screen - ((Vector2)a + segment * t)).sqrMagnitude;
            if (distance > bestDistance) continue;
            nearest = line;
            bestDistance = distance;
        }
        if (nearest == null) return;
        bool split = targetMode == TargetMode.SplitLine;
        bool succeeded = split ? nodeManager.AddMidpointNode(nearest) : lineManager.RemoveLine(nearest);
        if (!succeeded) return;
        selecting = false;
        finishing = true;
        ShowMessage(split ? "中点にノードを追加しました" : "線を削除しました。次のラウンドの移動回数+2");
    }

    private void SelectNode(Node selected)
    {
        if (RoundManager.IsScoreInputBlocked || !selecting || selected == null) return;
        if (selected == firstNode)
        {
            // Changing the endpoint does not undo the committed skill choice.
            ClearFirstNode();
            ShowMessage("線を追加：1つ目のノードを選び直してください");
            return;
        }
        if (firstNode == null)
        {
            if (!lineManager.HasAvailableConnection(selected))
            {
                ShowMessage("このノードには追加できません。他のノードを選んでください");
                return;
            }
            firstNode = selected;
            highlightedSprite = selected.GetComponent<SpriteRenderer>();
            if (highlightedSprite != null)
            {
                originalColor = highlightedSprite.color;
                highlightedSprite.color = new Color(1f, 0.75f, 0.2f, 1f);
            }
            ShowMessage("2つ目のノードを選んでください\n選択中のノードをもう一度押すと、始点を変更できます");
            return;
        }
        if (!lineManager.AddLine(firstNode, selected))
        {
            ShowMessage("すでに線があります。別のノードを選んでください\n選択中のノードをもう一度押すと、始点を変更できます");
            return;
        }
        selecting = false;
        finishing = true;
        ClearFirstNode();
        ShowMessage("線を追加しました");
    }

    public void CancelDebugSelection()
    {
        if (!IsDebugSelection) return;
        selecting = false;
        finishing = true;
        completed = null;
        ClearFirstNode();
        HideMessage();
    }

    public void ReleaseDebugInput()
    {
        if (debugSelection && inputOwner == this) OnDisable();
    }

    private bool IsOverUI(Vector2 screen)
    {
        if (EventSystem.current == null) return false;
        uiHits.Clear();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screen }, uiHits);
        foreach (RaycastResult hit in uiHits)
            if (hit.module is GraphicRaycaster) return true;
        return false;
    }

    private void ClearFirstNode()
    {
        if (highlightedSprite != null) highlightedSprite.color = originalColor;
        highlightedSprite = null;
        firstNode = null;
    }

    private void ShowMessage(string message)
    {
        if (instructionText == null) return;
        instructionText.text = message;
        instructionText.gameObject.SetActive(true);
    }

    private void HideMessage()
    {
        if (instructionText != null) instructionText.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        ClearFirstNode();
        HideMessage();
        selecting = finishing = false;
        targetMode = TargetMode.NodePair;
        completed = null;
        releaseFrame = -1;
        if (inputOwner == this) inputOwner = null;
    }
}
