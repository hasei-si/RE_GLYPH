using TMPro;
using UnityEngine;

public class GameOverUI : MonoBehaviour
{
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private RoundManager roundManager;
    [SerializeField] private TextMeshProUGUI GameOverText;
    [SerializeField] private ScoreManager scoreManager;

    public void Show(int _)
    {
        ShowResult("GAME OVER");
    }

    private void ShowClear(int _)
    {
        ShowResult("GAME CLEAR");
    }

    private void ShowResult(string title)
    {
        int score = scoreManager != null ? scoreManager.CurrentScore : 0;
        gameOverPanel.SetActive(true);
        GameOverText.text =
            $"{title}\n最終スコア: {score}";
    }

    private void OnEnable()
    {
        if (roundManager != null)
        {
            roundManager.GameOver += Show;
            roundManager.GameCleared += ShowClear;
        }
    }

    private void OnDisable()
    {
        if (roundManager != null)
        {
            roundManager.GameOver -= Show;
            roundManager.GameCleared -= ShowClear;
        }
    }
}
