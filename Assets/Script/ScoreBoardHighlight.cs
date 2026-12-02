using System.Collections.Generic;
using UnityEngine;

/// <summary>Temporary overlay geometry with exact restoration of existing render state.</summary>
public sealed class ScoreBoardHighlight : MonoBehaviour
{
    private readonly Dictionary<LineRenderer, Gradient> lines = new();
    private readonly Dictionary<Renderer, bool> fills = new();
    private readonly List<LineRenderer> overlays = new();
    private TriangleVisualizer triangles;
    private StarVisualizer stars;
    private Material material;
    private float width, glow, pulse;
    private Color color;
    private bool showing;

    public void Begin(float dim)
    {
        Restore();
        showing = true;
        foreach (Line line in FindObjectsByType<Line>())
        {
            var renderer = line.GetComponent<LineRenderer>();
            if (renderer == null) continue;
            Gradient original = renderer.colorGradient;
            lines.Add(renderer, original);
            var keys = original.colorKeys;
            for (int i = 0; i < keys.Length; i++) keys[i].color *= dim;
            Gradient dark = new();
            dark.SetKeys(keys, original.alphaKeys);
            dark.mode = original.mode;
            renderer.colorGradient = dark;
        }
        triangles = FindAnyObjectByType<TriangleVisualizer>();
        stars = FindAnyObjectByType<StarVisualizer>();
        HideFills();
    }

    private void HideFills()
    {
        Hide(triangles);
        Hide(stars);
    }

    private void Hide(Component source)
    {
        if (source == null) return;
        foreach (MeshRenderer renderer in source.GetComponentsInChildren<MeshRenderer>())
        {
            if (!fills.ContainsKey(renderer)) fills.Add(renderer, renderer.forceRenderingOff);
            renderer.forceRenderingOff = true;
        }
    }

    public void Show(IEnumerable<Vector3[]> paths, Color tint, float lineWidth, float glowStrength, float pulseSpeed)
    {
        ClearPaths();
        color = tint;
        width = lineWidth;
        glow = glowStrength;
        pulse = pulseSpeed;
        if (material == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) return;
            material = new Material(shader) { name = "Score outline (temporary)", hideFlags = HideFlags.DontSave };
        }
        foreach (Vector3[] path in paths)
        {
            // Three translucent wide strokes give a soft halo without requiring Bloom.
            for (int layer = 0; layer < 4; layer++)
            {
                GameObject obj = new("Score outline layer");
                obj.transform.SetParent(transform, false);
                LineRenderer line = obj.AddComponent<LineRenderer>();
                line.sharedMaterial = material;
                line.useWorldSpace = true;
                line.numCapVertices = 6;
                line.numCornerVertices = 6;
                line.sortingOrder = 40 + (3 - layer);
                line.positionCount = path.Length;
                line.SetPositions(path);
                overlays.Add(line);
            }
        }
        AnimatePaths();
    }

    public void ShowIntersections(IReadOnlyList<Vector3> points, Color tint, float radius,
        float lineWidth, float glowStrength, float pulseSpeed)
    {
        List<Vector3[]> rings = new();
        foreach (Vector3 point in points)
        {
            Vector3[] ring = new Vector3[25];
            for (int i = 0; i < ring.Length; i++)
            {
                float angle = i * Mathf.PI * 2f / (ring.Length - 1);
                ring[i] = point + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            rings.Add(ring);
        }
        Show(rings, tint, lineWidth, glowStrength, pulseSpeed);
    }

    private void LateUpdate()
    {
        if (!showing) return;
        // Normal visualizers can finish their budgeted mesh creation during this frame.
        HideFills();
        AnimatePaths();
    }

    private void AnimatePaths()
    {
        float breathing = 1f + 0.16f * Mathf.Sin(Time.unscaledTime * pulse);
        for (int i = 0; i < overlays.Count; i++)
        {
            int layer = i % 4;
            LineRenderer line = overlays[i];
            line.widthMultiplier = width * (1 + layer * 1.5f) * breathing;
            Color tint = layer == 0 ? Color.Lerp(color, Color.white, 0.55f) : color;
            tint.a = layer == 0 ? color.a : Mathf.Clamp01(0.12f * glow * breathing / layer);
            line.startColor = line.endColor = tint;
        }
    }

    public void ClearPaths()
    {
        foreach (LineRenderer line in overlays)
            if (line != null) { line.gameObject.SetActive(false); Destroy(line.gameObject); }
        overlays.Clear();
    }

    public void Restore()
    {
        showing = false;
        ClearPaths();
        foreach (var entry in lines)
            if (entry.Key != null) entry.Key.colorGradient = entry.Value;
        foreach (var entry in fills)
            if (entry.Key != null) entry.Key.forceRenderingOff = entry.Value;
        lines.Clear();
        fills.Clear();
    }

    private void OnDisable() => Restore();
    private void OnDestroy() { Restore(); if (material != null) Destroy(material); }
}
