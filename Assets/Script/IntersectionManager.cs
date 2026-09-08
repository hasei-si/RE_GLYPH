using UnityEngine;

public class IntersectionManager : MonoBehaviour
{
    private int previousCount = -1;
    public int CurrentIntersectionCount { get; private set; }

    void Update()
    {
        int count = GetIntersectionCount();
        CurrentIntersectionCount = count;

        if (count != previousCount)
        {
            Debug.Log("交差数: " + count);
            previousCount = count;
        }
    }

    public int GetIntersectionCount()
    {
        Line[] lines = FindObjectsByType<Line>(FindObjectsSortMode.None);

        //Line[] lines = FindObjectsByType<Line>();
        int count = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            for (int j = i + 1; j < lines.Length; j++)
            {
                if (IsIntersecting(
                    lines[i].StartNode.transform.position, lines[i].EndNode.transform.position,
                    lines[j].StartNode.transform.position, lines[j].EndNode.transform.position))
                {
                    count++;
                }
            }
        }

        return count;
    }

    bool IsIntersecting(Vector2 a1, Vector2 a2,
                        Vector2 b1, Vector2 b2)
    {
        float denominator =
            (a2.x - a1.x) * (b2.y - b1.y) -
            (a2.y - a1.y) * (b2.x - b1.x);

        if (Mathf.Abs(denominator) < 0.0001f)
            return false;

        float ua =
            ((b2.x - b1.x) * (a1.y - b1.y) -
             (b2.y - b1.y) * (a1.x - b1.x))
            / denominator;

        float ub =
            ((a2.x - a1.x) * (a1.y - b1.y) -
             (a2.y - a1.y) * (a1.x - b1.x))
            / denominator;

        return ua >= 0 && ua <= 1 &&
               ub >= 0 && ub <= 1;
    }
}
