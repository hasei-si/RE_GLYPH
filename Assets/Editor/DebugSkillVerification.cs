#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static SkillTypeList;

public static class DebugSkillVerification
{
    [MenuItem("Tools/Tests/Verify Debug Skills")]
    public static void Run()
    {
        Require(!Application.isPlaying, "Run outside Play Mode.");
        NodeSkillVerification.Run(); // Includes targeted debug acquisition and normal line/round regressions.
        VerifyAcquisitionAndMenu();
        VerifyScene();
        Debug.Log("Debug skills passed: catalog UI, repeated grants, normal-offer isolation, input blocking, mode exit persistence and target flows.");
    }

    private static void VerifyAcquisitionAndMenu()
    {
        GameObject board = new("Debug skills board");
        GameObject canvasObject = new("Debug skills canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        UnityEngine.Random.State randomState = UnityEngine.Random.state;
        try
        {
            NodeManager nodes = board.AddComponent<NodeManager>();
            List<Node> nodeList = (List<Node>)nodes.Nodes;
            for (int i = 0; i < 2; i++)
            {
                GameObject obj = new("Debug node " + i, typeof(Node));
                obj.transform.SetParent(board.transform);
                obj.transform.position = new Vector3(i == 0 ? -3 : 3, 0, 0);
                nodeList.Add(obj.GetComponent<Node>());
            }
            using (var f = new FinalRoundVerification.Fixture(1, 100))
            {
                f.UseSinglePickRules();
                Set(f.Skills, "nodeManager", nodes);
                Require(!f.Skills.TryAcquireDebugSkill(SkillType.AddScore), "Normal play must reject debug grants.");
                Set(nodes, "debugMode", true);
                Require(f.Skills.TryAcquireDebugSkill(SkillType.AddScore) &&
                    f.Skills.TryAcquireDebugSkill(SkillType.AddScore) && f.Scores.CurrentScore == 200,
                    "Debug grants must work repeatedly without an offer.");
                Require(f.Skills.TryAcquireDebugSkill(SkillType.AddMove) && f.Moves.MovesPerRound == 4 &&
                    f.Moves.RemainingMoves == 1, "Per-round moves must change without resetting the current round.");
                Require(f.Skills.TryAcquireDebugSkill(SkillType.LastStand) &&
                    f.Skills.TryAcquireDebugSkill(SkillType.LastStand) &&
                    f.Skills.TryAcquireDebugSkill(SkillType.LastStand), "Super Rare skills must be freely repeatable.");
                Require(!f.Skills.TryAcquireDebugSkill(SkillType.LastStand) &&
                    f.Moves.MovesPerRound == 1, "The real skill's minimum move rule must still apply.");
                Require(f.Skills.TryAcquireDebugSkill(SkillType.Chaos), "Special skills must be freely selectable.");
                Require(f.Rounds.CurrentRound == 1 && f.Started == 0 && f.Skills.OfferedSkills.Count == 0,
                    "Debug acquisition must not roll offers, consume rewards or advance rounds.");
                Require(Math.Abs(f.Scores.RoundScoreMultiplier - 6.075f) < 0.00001f, "Debug must use the normal effects.");

                Canvas canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                DebugSkillUI menu = board.AddComponent<DebugSkillUI>();
                Set(menu, "skills", f.Skills);
                Set(menu, "canvas", canvas);
                Set(menu, "font", f.ResultText.font);
                Invoke(menu, "Update");
                menu.OpenList();
                Require(DebugSkillUI.IsInputBlocked, "The open menu must block board interactions.");
                var scroll = canvasObject.GetComponentInChildren<ScrollRect>(true);
                Require(scroll != null && scroll.vertical && !scroll.horizontal &&
                    scroll.content.childCount == SkillCatalog.AllTypes.Count,
                    "All catalog entries must appear in a vertical scroll list.");
                Require(canvasObject.GetComponentsInChildren<TMP_Text>(true).Any(label =>
                    label.text.Contains("混沌") && label.text.Contains("スペシャル")),
                    "Skill labels must show names and rarities.");
                Require(canvasObject.GetComponentsInChildren<TMP_Text>(true).Any(label =>
                    label.text.Contains("背水の陣") && label.text.Contains("スーパーレア")),
                    "Super Rare skills must also be listed.");

                f.AddShape(Shape.ShapeType.Triangle);
                f.FinishRound();
                var offers = f.Skills.OfferedSkills.ToArray();
                Require(f.Skills.TryAcquireDebugSkill(SkillType.AddScore) &&
                    offers.SequenceEqual(f.Skills.OfferedSkills) && f.SkillPanel.activeSelf && f.Started == 0,
                    "Debug grants during a normal choice must preserve that choice.");
                Require(f.Scores.CurrentScore == 907, "Percentage skills must use the real round scoring path.");

                Set(nodes, "debugMode", false);
                Invoke(menu, "Update");
                Require(!canvasObject.GetComponentInChildren<ScrollRect>(true).gameObject.activeInHierarchy &&
                    !f.Skills.TryAcquireDebugSkill(SkillType.AddScore),
                    "Disabling the existing debug flag must hide the UI and disable debug grants.");
                Require(f.Scores.CurrentScore == 907 && f.Moves.MovesPerRound == 1 &&
                    Math.Abs(f.Scores.RoundScoreMultiplier - 6.075f) < 0.00001f,
                    "Leaving debug mode must preserve acquired effects.");
                Vector3 before = nodeList[0].transform.position;
                f.Skills.SelectAddScore();
                Require(f.Started == 1 && f.Moves.RemainingMoves == 1 && f.Scores.CurrentScore == 1007 &&
                    nodeList[0].transform.position != before,
                    "The pending normal reward and acquired Chaos must still work outside debug mode.");
                Set(nodes, "debugMode", true);
                Invoke(menu, "Update");
                menu.OpenList();
                Require(canvasObject.GetComponentsInChildren<ScrollRect>(true).Length == 1,
                    "Toggling debug mode must not duplicate UI or grant effects.");
                menu.CloseList();
                Require(DebugSkillUI.IsInputBlocked, "Closing-frame clicks must stay isolated.");
                // Outside Play Mode Destroy is deferred, so explicitly clean the generated test UI.
                var root = (RectTransform)Get(menu, "root");
                Set(menu, "root", null);
                UnityEngine.Object.DestroyImmediate(root.gameObject);
                UnityEngine.Object.DestroyImmediate(menu);
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(canvasObject);
            UnityEngine.Object.DestroyImmediate(board);
            UnityEngine.Random.state = randomState;
        }
    }

    private static void VerifyScene()
    {
        var scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Game.unity");
        try
        {
            DebugSkillUI menu = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<DebugSkillUI>(true)).Single();
            SerializedObject settings = new(menu);
            foreach (string name in new[] { "skills", "canvas", "font" })
                Require(settings.FindProperty(name).objectReferenceValue != null, "Missing debug menu reference: " + name);
            var skills = (SkillSelect)settings.FindProperty("skills").objectReferenceValue;
            Require(new SerializedObject(skills).FindProperty("nodeManager").objectReferenceValue != null,
                "Debug skills must use the existing NodeManager debug flag.");
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    private static object Get(object target, string field) => target.GetType()
        .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
    private static void Set(object target, string field, object value) => target.GetType()
        .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static object Invoke(object target, string method) => target.GetType()
        .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
#endif
