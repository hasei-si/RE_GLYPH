using UnityEngine;
using UnityEngine.UI;

public class MoveLightsUI : MonoBehaviour
{
    [SerializeField] private MoveManager moveManager;
    [Tooltip("Lights in the order they turn on as remaining moves increase.")]
    [SerializeField] private Image[] lights;

    private float[] originalAlphas;
    private int lastLitCount = -1;

    private void Awake()
    {
        originalAlphas = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i] != null)
                originalAlphas[i] = lights[i].color.a;
        }
    }

    private void LateUpdate()
    {
        if (moveManager == null) return;
        int litCount = Mathf.Clamp(moveManager.RemainingMoves, 0, lights.Length);
        if (litCount == lastLitCount) return;

        for (int i = 0; i < lights.Length; i++)
        {
            Image light = lights[i];
            if (light == null) continue;
            Color color = light.color;
            color.a = originalAlphas[i] * (i < litCount ? 1f : 0.08f);
            light.color = color;
        }
        lastLitCount = litCount;
    }
}
