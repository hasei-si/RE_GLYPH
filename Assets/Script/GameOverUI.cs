using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.SocialPlatforms.Impl;

public class GameOverUI : MonoBehaviour
{
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private RoundManager roundManager;
    [SerializeField] private TextMeshProUGUI GameOverText;
    [SerializeField] private ScoreManager scoreManager;

    public void Show(int _)
    {
        Debug.Log($"panel = {gameOverPanel}");
        Debug.Log($"text = {GameOverText}");
        Debug.Log($"score = {scoreManager}");

        int score = scoreManager != null ? scoreManager.CurrentScore : 0;
        gameOverPanel.SetActive(true);
        GameOverText.text =
            $"GAME OVER\n最終スコア: {score}";
    }

    private void OnEnable()
    {
        roundManager.GameOver += Show;
    }

    private void OnDisable()
    {
        roundManager.GameOver -= Show;
    }
}