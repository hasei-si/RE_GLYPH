using UnityEngine;

/// <summary>
/// Awards 50 points for every intersection when a round ends.
/// </summary>
public class ScoreManager : MonoBehaviour
{
    private const int PointsPerIntersection = 50;

    [SerializeField] private RoundManager roundManager;
    [SerializeField] private IntersectionManager intersectionManager;
    [SerializeField] private int currentScore;

    public int CurrentScore => currentScore;
    public event System.Action<int> RoundScored;

    private void Awake()
    {
        roundManager ??= FindAnyObjectByType<RoundManager>();
        intersectionManager ??= FindAnyObjectByType<IntersectionManager>();
    }

    private void OnEnable()
    {
        if (roundManager != null)
        {
            roundManager.RoundEnded += AddRoundEndScore;
        }
    }

    private void OnDisable()
    {
        if (roundManager != null)
        {
            roundManager.RoundEnded -= AddRoundEndScore;
        }
    }

    private void AddRoundEndScore(int endedRound)
    {
        if (intersectionManager == null)
        {
            Debug.LogWarning("IntersectionManager が見つからないため、スコアを加算できません。");
            RoundScored?.Invoke(endedRound);
            return;
        }

        int intersections = intersectionManager.GetIntersectionCount();
        int addedScore = intersections * PointsPerIntersection;
        currentScore += addedScore;

        Debug.Log($"交差数 {intersections} × {PointsPerIntersection} 点 = {addedScore} 点。現在のスコア: {currentScore} 点");
        RoundScored?.Invoke(endedRound);
    }

    public void AddScore(int score)
    {
        currentScore += score;
        Debug.Log($" 増加点: {score} 点。現在のスコア: {currentScore} 点");
    }


}
