using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Debug-only shortcut for the same selection controller used by the line skill.</summary>
public class DebugLineAdder : MonoBehaviour
{
    [SerializeField] private bool debugMode;
    [SerializeField] private Key activationKey = Key.L;
    [SerializeField] private LineManager lineManager;
    [SerializeField] private Camera gameplayCamera;
    [SerializeField] private NodeManager nodeManager;
    [SerializeField, Min(1f)] private float selectionRadiusPixels = 40f;
    [SerializeField] private LineSelectionController lineSelection;

    // Retained for existing debug tools that query this property.
    public static bool IsLineAddModeActive => LineSelectionController.IsInputBlocked;

    private void Awake()
    {
        lineManager ??= FindAnyObjectByType<LineManager>();
        gameplayCamera ??= Camera.main;
        nodeManager ??= FindAnyObjectByType<NodeManager>();
    }

    private void Update()
    {
        if (RoleBookUI.BlocksBoard || RoundManager.IsScoreInputBlocked || !debugMode || DebugSkillUI.IsInputBlocked || SkillSelect.IsSkillInteractionActive)
        {
            CancelLineAddMode();
            return;
        }
        if (Keyboard.current != null && Keyboard.current[activationKey].wasPressedThisFrame)
        {
            if (lineSelection != null && lineSelection.IsDebugSelection) CancelLineAddMode();
            else BeginLineAddMode();
        }
    }

    private void BeginLineAddMode()
    {
        if (RoleBookUI.BlocksBoard || RoundManager.IsScoreInputBlocked || DebugSkillUI.IsInputBlocked || SkillSelect.IsSkillInteractionActive) return;
        lineSelection ??= FindAnyObjectByType<LineSelectionController>();
        if (lineSelection == null) lineSelection = gameObject.AddComponent<LineSelectionController>();
        if (LineSelectionController.IsInputBlocked || NodePlacementController.IsInputBlocked) return;
        lineSelection.Configure(lineManager, nodeManager, gameplayCamera, selectionRadiusPixels);
        lineSelection.BeginSelection(true);
    }

    private void CancelLineAddMode() => lineSelection?.CancelDebugSelection();

    // Kept as an entry point for the existing editor input verification.
    private void SelectNodeAtMousePosition() => lineSelection?.SelectNodeAtMousePosition();

    private void OnDisable() => lineSelection?.ReleaseDebugInput();
}
