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

    private void Awake()
    {
        scoreManager ??= FindAnyObjectByType<ScoreManager>();
        moveManager ??= FindAnyObjectByType<MoveManager>();
        roundManager ??= FindAnyObjectByType<RoundManager>();
        intersectionManager ??= FindAnyObjectByType<IntersectionManager>();

    }

    private void Update()
    {
        if (statusText == null)
        {
            return;
        }

        int score = scoreManager != null ? scoreManager.CurrentScore : 0;
        int remainingMoves = moveManager != null ? moveManager.RemainingMoves : 0;
        int intersections = intersectionManager != null ? intersectionManager.CurrentIntersectionCount : 0;
        int round = roundManager != null ? roundManager.CurrentRound : 0;
        int targetScore = roundManager != null ? roundManager.CurrentTargetScore : 0;

        statusText.text =
            $"ラウンド: {round}\n目標スコア: {targetScore}\n" +
            $"残り移動回数: {remainingMoves}\nスコア: {score}\n交差数: {intersections}";
    }

}
