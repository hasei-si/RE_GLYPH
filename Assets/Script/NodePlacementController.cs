using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Places one node per valid click and completes after the last click is released.</summary>
public class NodePlacementController : MonoBehaviour
{
    [SerializeField] private NodeManager nodeManager;
    [SerializeField] private TMP_Text instructionText;

    private static NodePlacementController inputOwner;
    private bool placing;
    private int remainingNodes;
    private bool finishing;
    private int beginFrame = -1;
    private int releaseFrame = -1;
    private Action completed;

    public static bool IsInputBlocked => inputOwner != null &&
        (inputOwner.placing || inputOwner.finishing || inputOwner.releaseFrame == Time.frameCount);

    private void Awake()
    {
        nodeManager ??= FindAnyObjectByType<NodeManager>();
    }

    public bool CanBeginPlacement()
    {
        nodeManager ??= FindAnyObjectByType<NodeManager>();
        return !RoundManager.IsScoreInputBlocked && !IsInputBlocked && !LineSelectionController.IsInputBlocked &&
            nodeManager != null && nodeManager.CanPlaceNodes;
    }

    public bool BeginPlacement(Action onCompleted, int count = 1)
    {
        if (count < 1 || !CanBeginPlacement()) return false;
        inputOwner = this;
        placing = true;
        remainingNodes = count;
        completed = onCompleted;
        beginFrame = Time.frameCount;
        ShowPlacementPrompt();
        return true;
    }

    private void Update()
    {
        if (RoundManager.IsScoreInputBlocked) return;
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
        // Do not treat the skill button click as a board click, even if Update runs later.
        if (!placing || Time.frameCount == beginFrame || Mouse.current == null ||
            !Mouse.current.leftButton.wasPressedThisFrame) return;

        if (!nodeManager.TryPlaceNode(Mouse.current.position.ReadValue()))
        {
            ShowPlacementPrompt("ここには追加できません。盤面の空いている位置を選んでください");
            return;
        }
        remainingNodes--;
        if (remainingNodes > 0)
        {
            ShowPlacementPrompt();
            return;
        }
        placing = false;
        finishing = true;
        ShowMessage("ノードを追加しました");
    }

    private void ShowMessage(string message)
    {
        if (instructionText == null) return;
        instructionText.text = message;
        instructionText.gameObject.SetActive(true);
    }

    private void ShowPlacementPrompt(string message = "ノードを追加する位置をクリックしてください")
    {
        ShowMessage($"{message}（残り{remainingNodes}個）");
    }

    private void HideMessage()
    {
        if (instructionText != null) instructionText.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        // Only the owner may hide its instruction text.
        if (inputOwner == this)
        {
            HideMessage();
            inputOwner = null;
        }
        placing = finishing = false;
        completed = null;
        releaseFrame = -1;
    }
}
