using UnityEngine;

public class Line : MonoBehaviour
{
    private Node startNode;
    private Node endNode;

    private LineRenderer lineRenderer;

    private void Awake()
    {
        lineRenderer = GetComponent<LineRenderer>();
        lineRenderer.positionCount = 2;
    }

    public void Initialize(Node start, Node end)
    {
        startNode = start;
        endNode = end;
        if (lineRenderer != null) UpdatePositions();
    }

    private void Update() => UpdatePositions();

    private void UpdatePositions()
    {
        if (startNode == null || endNode == null)
            return;

        lineRenderer.SetPosition(0, startNode.transform.position);
        lineRenderer.SetPosition(1, endNode.transform.position);
    }

    public Node StartNode => startNode;
    public Node EndNode => endNode;
}