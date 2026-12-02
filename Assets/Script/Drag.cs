using UnityEngine;

public class DraggableNode : MonoBehaviour
{
    private bool wasDragged;
    private bool canDrag;
    private Node node;
    [SerializeField] private LineManager lineManager;
    [SerializeField] private Camera gameplayCamera;

    private void Awake()
    {
        node = GetComponent<Node>();
        lineManager ??= FindAnyObjectByType<LineManager>();
        gameplayCamera ??= Camera.main;
    }

    internal void ClearDrag()
    {
        wasDragged = false;
        canDrag = false;
    }

    void OnMouseDown()
    {
        wasDragged = false;
        canDrag = false;
        if (RoleBookUI.BlocksBoardPress || RoundManager.IsScoreInputBlocked || DebugSkillUI.IsInputBlocked || LineSelectionController.IsInputBlocked || NodePlacementController.IsInputBlocked || SkillSelect.IsSkillInteractionActive)
        {
            wasDragged = false;
            return;
        }

        if (MoveManager.Instance == null || MoveManager.Instance.RemainingMoves <= 0)
        {
            return;
        }

        wasDragged = false;
        canDrag = true;
        Debug.Log("Node Clicked");
    }

    void OnMouseDrag()
    {
        if (RoleBookUI.BlocksBoard || RoundManager.IsScoreInputBlocked || DebugSkillUI.IsInputBlocked || LineSelectionController.IsInputBlocked || NodePlacementController.IsInputBlocked || SkillSelect.IsSkillInteractionActive)
        {
            canDrag = false;
            wasDragged = false;
            return;
        }

        if (!canDrag) return;

        if (MoveManager.Instance == null || MoveManager.Instance.RemainingMoves <= 0)
        {
            return;
        }

        wasDragged |= MoveToScreenPosition(Input.mousePosition);
    }

    private bool MoveToScreenPosition(Vector2 screenPosition)
    {
        if (gameplayCamera == null) gameplayCamera = Camera.main;
        if (gameplayCamera == null) return false;
        Ray ray = gameplayCamera.ScreenPointToRay(screenPosition);
        Plane board = new(Vector3.forward, Vector3.zero);
        if (!board.Raycast(ray, out float distance)) return false;

        Vector2 position = ray.GetPoint(distance);
        if (node == null) node = GetComponent<Node>();
        if (lineManager == null) lineManager = FindAnyObjectByType<LineManager>();
        if (node != null && lineManager != null)
            position = lineManager.SnapNodePosition(node, position, gameplayCamera);
        transform.position = new Vector3(position.x, position.y, 0f);
        return true;
    }

    void OnMouseUp()
    {
        bool consumeMove = canDrag && wasDragged;
        canDrag = false;
        wasDragged = false;
        if (RoleBookUI.BlocksBoard || RoundManager.IsScoreInputBlocked || DebugSkillUI.IsInputBlocked || LineSelectionController.IsInputBlocked || NodePlacementController.IsInputBlocked || SkillSelect.IsSkillInteractionActive)
        {
            wasDragged = false;
            return;
        }

        if (consumeMove)
        {
            MoveManager.Instance?.ConsumeMove();
        }
    }
}
