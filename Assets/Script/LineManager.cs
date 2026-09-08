using System.Collections.Generic;
using UnityEngine;
using System.Collections;

public class LineManager : MonoBehaviour
{
    [SerializeField] private NodeManager nodeManager;
    [SerializeField] private Line linePrefab;
    [SerializeField] private int lineCount = 15;

    private readonly List<Line> lines = new();

    private IEnumerator Start()
    {
        yield return null;

        GenerateLines();
    }

    private void GenerateLines()
    {
        Debug.Log($"Node Count = {nodeManager.Nodes.Count}");
        IReadOnlyList<Node> nodes = nodeManager.Nodes;

        int attempts = 0;

        while (lines.Count < lineCount && attempts < 1000)
        {
            attempts++;

            Node a = nodes[Random.Range(0, nodes.Count)];
            Node b = nodes[Random.Range(0, nodes.Count)];

            if (a == b)
                continue;

            bool alreadyExists = false;

            foreach (Line line in lines)
            {
                bool sameDirection =
                    line.StartNode == a &&
                    line.EndNode == b;

                bool reverseDirection =
                    line.StartNode == b &&
                    line.EndNode == a;

                if (sameDirection || reverseDirection)
                {
                    alreadyExists = true;
                    break;
                }
            }

            if (alreadyExists)
                continue;

            Line newLine =
                Instantiate(linePrefab, transform);

            newLine.Initialize(a, b);

            lines.Add(newLine);
        }
    }
}