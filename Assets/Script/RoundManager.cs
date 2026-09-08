using System;
using UnityEngine;

/// <summary>
/// Manages round progression and resolves a round after its moves are exhausted.
/// </summary>
public class RoundManager : MonoBehaviour
{
    // 最初のラウンドで達成する必要があるスコアです。
    private const int FirstRoundTargetScore = 600;

    [SerializeField, Min(1)] private int currentRound = 1;
    [SerializeField, Min(1)] private int currentTargetScore = FirstRoundTargetScore;
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private bool isGameOver;

    public int CurrentRound => currentRound;
    // UI など、ほかのスクリプトが現在の目標を読むためのプロパティです。
    public int CurrentTargetScore => currentTargetScore;

    // 引数は終了したラウンド番号です。
    public event Action<int> RoundEnded;
    public event Action<int> RoundCleared;
    public event Action<int> RoundStarted;
    // 目標スコアに届かなかったときに発行されます。引数は失敗したラウンド番号です。
    public event Action<int> GameOver;

    private void Awake()
    {
        // Inspector に参照を設定していない場合でも、シーンから必要な管理役を探します。
        scoreManager ??= FindAnyObjectByType<ScoreManager>();

        // 古いセーブデータなどで目標が 0 のときは、最初の目標値を設定します。
        if (currentTargetScore < 1)
        {
            currentTargetScore = FirstRoundTargetScore;
        }
    }

    private void OnEnable()
    {
        if (scoreManager != null)
        {
            scoreManager.RoundScored += HandleRoundScored;
        }
    }

    private void Start()
    {
        // シーン開始時に、最初のラウンドとその目標を表示します。
        Debug.Log($"Round {currentRound} Start (Target: {currentTargetScore})");
    }

    private void OnDisable()
    {
        if (scoreManager != null)
        {
            scoreManager.RoundScored -= HandleRoundScored;
        }
    }

    public void EndCurrentRound()
    {
        if (isGameOver)
        {
            return;
        }

        int endedRound = currentRound;
        Debug.Log($"Round {endedRound} ended.");
        RoundEnded?.Invoke(endedRound);
    }

    private void HandleRoundScored(int endedRound)
    {
        if (isGameOver || endedRound != currentRound)
        {
            return;
        }

        int currentScore = scoreManager != null ? scoreManager.CurrentScore : 0;
        if (currentScore < currentTargetScore)
        {
            isGameOver = true;
            Debug.Log($"Round {endedRound} Failed (Score: {currentScore} / Target: {currentTargetScore})");
            GameOver?.Invoke(endedRound);
            Debug.Log("Game Over");
            return;
        }

        Debug.Log($"Round {endedRound} Clear");

        currentRound++;
        currentTargetScore *= 2;
        Debug.Log($"Round {currentRound} Start (Target: {currentTargetScore})");
        RoundCleared?.Invoke(endedRound);
    }

    public void StartNextRound()
    {
        if (isGameOver)
        {
            return;
        }

        Debug.Log($"Round {currentRound} started.");
        RoundStarted?.Invoke(currentRound);
    }
}
