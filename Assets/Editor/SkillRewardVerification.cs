using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SkillRewardVerification
{
    [MenuItem("Tools/Tests/Verify Skill Rewards")]
    public static void Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Run outside Play Mode.");
        SkillRewardRules rules = new();
        foreach (var (round, score, target, expected) in new[] {
            (1, 100, 100, 1), (3, 200, 100, 2), (3, 500, 100, 3), (4, 100, 100, 2),
            (6, 500, 100, 4), (7, 100, 100, 3), (7, 200, 100, 4), (7, 500, 100, 5),
            (10, 600, 100, 5), (1, 99, 100, 0), (7, 99, 100, 0), (7, 199, 100, 3),
            (7, 499, 100, 4), (7, 19999, 10000, 3), (7, 49999, 10000, 4),
            (7, int.MaxValue, int.MaxValue, 3) })
        {
            if (rules.Calculate(round, score, target).Total != expected)
                throw new Exception($"Round {round}, score {score}/{target}: expected {expected} picks.");
        }
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Game.unity");
        try
        {
            var skills = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SkillSelect>(true)).Single();
            var serialized = new SerializedObject(skills);
            var counter = (TMP_Text)serialized.FindProperty("remainingPicksText").objectReferenceValue;
            var view = (BonusSkillPresentation)serialized.FindProperty("bonusPresentation").objectReferenceValue;
            if (counter == null || counter.font == null || view == null || view.gameObject.activeSelf)
                throw new Exception("Missing counter, font or initially hidden bonus overlay.");
            var animation = view.Play(rules.Calculate(7, 528, 100));
            if (!animation.MoveNext() || !view.gameObject.activeSelf ||
                !view.GetComponentsInChildren<TMP_Text>().Any(label => label.text == "目標達成率：528%") ||
                !view.GetComponentsInChildren<TMP_Text>().Any(label => label.text == "BONUS SKILL +2"))
                throw new Exception("Bonus overlay must display the frozen award.");
            view.Hide();
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
        Debug.Log("Skill reward thresholds: 16 passed. Game scene counter and bonus display passed.");
        LineSkillVerification.Run();
        Debug.Log("Skill rewards passed: thresholds, UI, five mixed picks, input isolation and final round.");
    }
}
