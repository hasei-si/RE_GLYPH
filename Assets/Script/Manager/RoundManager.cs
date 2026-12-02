using System;
using UnityEngine;

/// <summary>
/// Manages round progression and resolves a round after its moves are exhausted.
/// </summary>
public class RoundManager : MonoBehaviour
{
    // 最初のラウンドで達成する必要があるスコアです。
    private const int FirstRoundTargetScore = 600;
    private const int FinalRound = 9;

    [SerializeField, Min(1)] private int currentRound = 1;
    [SerializeField, Min(1)] private int currentTargetScore = FirstRoundTargetScore;
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private LineManager board;
    [SerializeField] private SkillRewardRules skillRewards = new();
    [SerializeField] private bool isGameOver;
    private bool isGameCleared;
    private bool awaitingScore;
    private bool awaitingRewards;
    public SkillReward Reward { get; private set; }
    public int RemainingPicks { get; private set; }
    private static RoundManager active;
    public bool IsResolvingScore => awaitingScore;
    public static bool IsScoreInputBlocked => active != null && active.awaitingScore;

    public int CurrentRound => currentRound;
    public int FinalRoundNumber => FinalRound;
    // UI など、ほかのスクリプトが現在の目標を読むためのプロパティです。
    private decimal targetMultiplier = 1m;
    public int CurrentTargetScore => (int)decimal.Ceiling(currentTargetScore * targetMultiplier);
    public void ApplyContractTarget() => targetMultiplier *= 1.5m;
    public bool IsGameEnded => isGameOver || isGameCleared;

    // 引数は終了したラウンド番号です。
    public event Action<int> RoundEnded;
    public event Action<int> RoundCleared;
    public event Action<int> RoundStarted;
    // 目標スコアに届かなかったときに発行されます。引数は失敗したラウンド番号です。
    public event Action<int> GameOver;
    // 最終ラウンドの採点後、目標を達成した場合に発行します。
    public event Action<int> GameCleared;

    private void Awake()
    {
        // Inspector に参照を設定していない場合でも、シーンから必要な管理役を探します。
        board ??= FindAnyObjectByType<LineManager>();
        scoreManager ??= FindAnyObjectByType<ScoreManager>();

        // 古いセーブデータなどで目標が 0 のときは、最初の目標値を設定します。
        if (currentTargetScore < 1)
        {
            currentTargetScore = FirstRoundTargetScore;
        }
    }

    private void OnEnable()
    {
        active = this;
        if (scoreManager != null)
        {
            scoreManager.RoundScored += HandleRoundScored;
        }
    }

    private void Start()
    {
        // シーン開始時に、最初のラウンドとその目標を表示します。
        Debug.Log($"Round {currentRound} Start (Target: {CurrentTargetScore})");
    }

    private void OnDisable()
    {
        if (active == this) active = null;
        if (scoreManager != null)
        {
            scoreManager.RoundScored -= HandleRoundScored;
        }
    }

    public void EndCurrentRound()
    {
        if (IsGameEnded || awaitingScore || awaitingRewards)
        {
            return;
        }

        int endedRound = currentRound;
        awaitingScore = true;
        Debug.Log($"Round {endedRound} ended.");
        RoundEnded?.Invoke(endedRound);
    }

    private void HandleRoundScored(int endedRound)
    {
        if (IsGameEnded || !awaitingScore || endedRound != currentRound)
        {
            return;
        }

        int currentScore = scoreManager != null ? scoreManager.CurrentScore : 0;
        awaitingScore = false;
        Reward = default;
        if (currentScore < CurrentTargetScore)
        {
            isGameOver = true;
            Debug.Log($"Round {endedRound} Failed (Score: {currentScore} / Target: {CurrentTargetScore})");
            GameOver?.Invoke(endedRound);
            Debug.Log("Game Over");
            return;
        }

        Debug.Log($"Round {endedRound} Clear");

        // 最終ラウンドの得点を含めて判定し、次ラウンドやスキル選択には進みません。
        if (currentRound >= FinalRound)
        {
            isGameCleared = true;
            Debug.Log($"Game Clear (Round: {endedRound}, Score: {currentScore})");
            GameCleared?.Invoke(endedRound);
            return;
        }

        Reward = skillRewards.Calculate(endedRound, currentScore, CurrentTargetScore);
        RemainingPicks = Reward.Total;
        awaitingRewards = true;
        RoundCleared?.Invoke(endedRound);
    }

    internal void CompleteRewardPick()
    {
        if (!awaitingRewards || RemainingPicks == 0) return;
        RemainingPicks--;
        if (RemainingPicks == 0) StartNextRound();
    }

    public void StartNextRound()
    {
        if (IsGameEnded || !awaitingRewards || RemainingPicks != 0)
        {
            return;
        }

        awaitingRewards = false;
        if (currentRound == 3 || currentRound == 6)
        {
            if (board == null || !board.TryResetBoard())
                Debug.LogWarning("Could not regenerate the board within its placement constraints. Keeping the previous board.", this);
        }
        currentRound++;
        currentTargetScore *= 2;
        Debug.Log($"Round {currentRound} Start (Target: {CurrentTargetScore})");
        RoundStarted?.Invoke(currentRound);
    }
}
