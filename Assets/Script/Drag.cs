using UnityEngine;

public class DraggableNode : MonoBehaviour
{
    private bool wasDragged;

    void OnMouseDown()
    {
        if (MoveManager.Instance == null || MoveManager.Instance.RemainingMoves <= 0)
        {
            return;
        }

        wasDragged = false;
        Debug.Log("Node Clicked");
    }

    void OnMouseDrag()
    {
        if (MoveManager.Instance == null || MoveManager.Instance.RemainingMoves <= 0)
        {
            return;
        }

        Vector3 mousePos = Camera.main.ScreenToWorldPoint(Input.mousePosition);

        mousePos.z = 0;

        transform.position = mousePos;
        wasDragged = true;
    }

    void OnMouseUp()
    {
        if (wasDragged)
        {
            MoveManager.Instance?.ConsumeMove();
        }
    }
}
