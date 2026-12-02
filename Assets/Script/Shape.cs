using System.Collections.Generic;

public class Shape
{
    public ShapeType Type;

    public List<VertexManager.Vertex> Vertices = new();

    public enum ShapeType
    {
        Triangle,
        Star,
        Butterfly,
        SpiderWeb,
        Goat
    }
}
