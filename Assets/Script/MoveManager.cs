using UnityEngine;

/// <summary>
/// Tracks the number of node moves available in the current round.
/// </summary>
public class MoveManager : MonoBehaviour
{
    public static MoveManager Instance { get; private set; }

    [SerializeField] private int remainingMoves;
    [SerializeField, Min(1)] private int movesPerRound = 3;
    [SerializeField] private RoundManager roundManager;

    public int RemainingMoves => remainingMoves;
    private void Awake()
    {
        Instance = this;

        roundManager ??= FindAnyObjectByType<RoundManager>();
        ResetMoves();
    }

    private void OnEnable()
    {
        if (roundManager != null)
        {
            roundManager.RoundStarted += ResetMovesForNewRound;
        }
    }

    private void OnDisable()
    {
        if (roundManager != null)
        {
            roundManager.RoundStarted -= ResetMovesForNewRound;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public bool ConsumeMove()
    {
        if (remainingMoves <= 0)
        {
            return false;
        }

        remainingMoves--;
        Debug.Log($"残り移動回数: {remainingMoves}");

        if (remainingMoves == 0)
        {
            if (roundManager == null)
            {
                Debug.LogWarning("RoundManager が見つからないため、ラウンドを終了できません。");
                return false;
            }

            roundManager.EndCurrentRound();
        }

        return true;
    }

    private void ResetMovesForNewRound(int _)
    {
        ResetMoves();
    }

    private void ResetMoves()
    {
        remainingMoves = movesPerRound;
        Debug.Log($"ResetMoves : remaining={remainingMoves}");
    }

    public void AddMovesPerRound(int amount)
    {
        movesPerRound += amount;
        Debug.Log($"AddMove : movesPerRound={movesPerRound}");
    }
}
