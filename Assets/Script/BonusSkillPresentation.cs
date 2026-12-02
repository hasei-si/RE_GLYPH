using System.Collections;
using TMPro;
using UnityEngine;

public sealed class BonusSkillPresentation : MonoBehaviour
{
    [SerializeField] private CanvasGroup overlay;
    [SerializeField] private RectTransform seal;
    [SerializeField] private TMP_Text achievement;
    [SerializeField] private TMP_Text bonus;
    [SerializeField, Min(0.1f)] private float duration = 1.45f;

    public IEnumerator Play(SkillReward reward)
    {
        achievement.text = $"目標達成率：{reward.Percent}%";
        bonus.text = $"BONUS SKILL +{reward.Bonus}";
        overlay.alpha = 0f;
        overlay.gameObject.SetActive(true);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = elapsed / duration;
            float reveal = Mathf.SmoothStep(0f, 1f, t / 0.16f);
            overlay.alpha = reveal * Mathf.Clamp01((1f - t) / 0.16f);
            seal.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-16f, 12f, t));
            seal.localScale = Vector3.one * Mathf.Lerp(0.86f, 1f, reveal);
            yield return null;
        }
        Hide();
    }

    public void Hide() => overlay.gameObject.SetActive(false);
}
