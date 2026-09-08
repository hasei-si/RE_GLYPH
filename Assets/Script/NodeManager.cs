using System.Collections.Generic;
using UnityEngine;

public class NodeManager : MonoBehaviour
{
    [Header("Prefab")]
    [SerializeField] private Node nodePrefab;

    [Header("Generate Settings")]
    [SerializeField] private int nodeCount = 10;

    [SerializeField] private float minX = -4f;
    [SerializeField] private float maxX = 4f;
    [SerializeField] private float minY = -4f;
    [SerializeField] private float maxY = 4f;

    [SerializeField] private float minimumDistance = 1.5f;

    private readonly List<Node> nodes = new();

    public IReadOnlyList<Node> Nodes => nodes;

    private void Start()
    {
        GenerateNodes();
    }

    private void GenerateNodes()
    {
        for (int i = 0; i < nodeCount; i++)
        {
            Vector2 position = GetRandomPosition();

            Node node = Instantiate(
                nodePrefab,
                position,
                Quaternion.identity,
                transform);

            node.Initialize(i);

            nodes.Add(node);
        }
    }

    private Vector2 GetRandomPosition()
    {
        const int maxAttempts = 100;

        for (int i = 0; i < maxAttempts; i++)
        {
            Vector2 candidate = new(
                Random.Range(minX, maxX),
                Random.Range(minY, maxY));

            bool valid = true;

            foreach (Node node in nodes)
            {
                if (Vector2.Distance(
                    candidate,
                    node.transform.position) < minimumDistance)
                {
                    valid = false;
                    break;
                }
            }

            if (valid)
            {
                return candidate;
            }
        }

        Debug.LogWarning("配置場所が見つかりませんでした");
        return Vector2.zero;
    }
}