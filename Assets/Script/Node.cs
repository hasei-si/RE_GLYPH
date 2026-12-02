using System.Collections.Generic;
using UnityEngine;

public class Node : MonoBehaviour
{
    public int Id { get; private set; }

    private readonly List<Node> connectedNodes = new();
    public IReadOnlyList<Node> ConnectedNodes => connectedNodes;

    private Vector3 originalScale;
    private Vector3 targetScale;

    [SerializeField] private float scaleSpeed = 8f;

    void Awake()
    {
        originalScale = transform.localScale;
        targetScale = originalScale;
    }

    void Update()
    {
        transform.localScale = Vector3.Lerp(
            transform.localScale,
            targetScale,
            Time.deltaTime * scaleSpeed
        );
    }

    void OnMouseDown()
    {
        if (RoleBookUI.BlocksBoardPress) return;
        targetScale = originalScale * 1.2f;
    }

    void OnMouseUp()
    {
        targetScale = originalScale;
    }

    internal void ResetBoardPosition(Vector2 position)
    {
        transform.position = position;
        targetScale = originalScale;
        transform.localScale = originalScale;
        GetComponent<DraggableNode>()?.ClearDrag();
    }

    public void Initialize(int id)
    {
        Id = id;
    }

    public void RemoveConnection(Node node) => connectedNodes.Remove(node);

    public void AddConnection(Node node)
    {
        if (!connectedNodes.Contains(node))
        {
            connectedNodes.Add(node);
        }
    }
}