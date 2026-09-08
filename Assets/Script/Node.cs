using UnityEngine;

public class Node : MonoBehaviour
{
    public int Id { get; private set; }

    public void Initialize(int id)
    {
        Id = id;
    }
}