using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Displays the current game state using TextMeshPro.
/// </summary>
public class UIManager : MonoBehaviour
{
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private MoveManager moveManager;
    [SerializeField] private RoundManager roundManager;
    [SerializeField] private IntersectionManager intersectionManager;
    [SerializeField] private TextMeshProUGUI statusText;
    [SerializeField] private TextMeshProUGUI currentScoreText;
    [SerializeField] private TextMeshProUGUI targetScoreText;
    private int? lastScore;
    private int? lastTarget;
    public TMP_Text StatusText => statusText;

    private void Awake()
    {
        scoreManager ??= FindAnyObjectByType<ScoreManager>();
        moveManager ??= FindAnyObjectByType<MoveManager>();
        roundManager ??= FindAnyObjectByType<RoundManager>();
        intersectionManager ??= FindAnyObjectByType<IntersectionManager>();

    }

    private void Update()
    {
        int score = scoreManager != null ? scoreManager.DisplayedScore : 0;
        int targetScore = roundManager != null ? roundManager.CurrentTargetScore : 0;
        if (currentScoreText != null && score != lastScore)
        {
            currentScoreText.text = score.ToString();
            lastScore = score;
        }
        if (targetScoreText != null && targetScore != lastTarget)
        {
            targetScoreText.text = targetScore.ToString();
            lastTarget = targetScore;
        }

        if (statusText == null)
        {
            return;
        }

        int remainingMoves = moveManager != null ? moveManager.RemainingMoves : 0;
        int intersections = intersectionManager != null ? intersectionManager.CurrentIntersectionCount : 0;
        int round = roundManager != null ? roundManager.CurrentRound : 0;

        statusText.text =
            $"ラウンド: {round}\n目標スコア: {targetScore}\n" +
            $"残り移動回数: {remainingMoves}\nスコア: {score}\n";
    }

}
