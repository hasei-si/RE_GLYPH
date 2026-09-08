using UnityEngine;
using UnityEngine.SceneManagement;
using static SkillTypeList;

public class SkillSelect : MonoBehaviour
{
    [SerializeField] private GameObject skillSelectionPanel;
    [SerializeField] private RoundManager roundManager;
    [SerializeField] private MoveManager moveManager;
    [SerializeField] private ScoreManager scoreManager;

    public void Select_Show(int _)
    {
        skillSelectionPanel.SetActive(true);

    }

    private void OnEnable()
    {
        if (roundManager != null)
        {
            roundManager.RoundCleared += Select_Show;
        }
    }

    private void OnDisable()
    {
        if (roundManager != null)
        roundManager.RoundCleared -= Select_Show;
    }

    public void SelectAddMove()
    {
        ApplySkill(SkillType.AddMove);
    }

    public void SelectAddScore()
    {
        ApplySkill(SkillType.AddScore);
    }

    public void ApplySkill(SkillType skill)
    {
        switch (skill)
        {
            case SkillType.AddMove:
                moveManager.AddMovesPerRound(1);
                break;

            case SkillType.AddScore:
                scoreManager.AddScore(100);
                break;
        }
        skillSelectionPanel.SetActive(false);
        roundManager.StartNextRound();
    }
}
