#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>Verifies the actual move -> score -> round -> skill/result event chain.</summary>
public static class FinalRoundVerification
{
    [MenuItem("Tools/Tests/Verify Final Round")]
    public static void Run()
    {
        Require(!Application.isPlaying, "Run verification outside Play Mode.");
        VerifyLastStand();
        VerifyChaos();
        VerifyGamble();
        VerifyIntersectionFever();
        int passed = 0;
        using (Fixture f = new(1, 100))
        {
            f.AddShape(Shape.ShapeType.Triangle);
            f.FinishRound();
            Require(!f.Rounds.IsGameEnded && f.Rounds.CurrentRound == 1 && f.Rounds.CurrentTargetScore == 100,
                "Keep the cleared round and target until the reward is complete.");
            Require(f.SkillPanel.activeSelf && !f.ResultPanel.activeSelf, "Early clears must show the skill panel.");
            Require(f.Moves.RemainingMoves == 0 && f.Started == 0, "Moves must wait for skill selection.");
            f.Skills.SelectAddScore();
            Require(f.Scores.CurrentScore == 200 && f.Moves.RemainingMoves == 3 && f.Started == 1,
                "Existing score skills and next-round move resets must still work.");
            passed++;
        }
        using (Fixture f = new(8, 100))
        {
            f.AddShape(Shape.ShapeType.Triangle);
            f.FinishRound();
            Require(f.Rounds.CurrentRound == 8 && f.Rounds.RemainingPicks == 3 && !f.Rounds.IsGameEnded && f.SkillPanel.activeSelf,
                "Round 8 must lead to a playable round 9.");
            f.Skills.SelectAddMove();
            f.PickScoreUntilDone();
            Require(f.Moves.RemainingMoves == 4 && f.Started == 1, "Move skills must still reset round 9's moves.");
            passed++;
        }
        using (Fixture f = new(9, 2100))
        {
            f.AddShape(Shape.ShapeType.Triangle);
            f.AddShape(Shape.ShapeType.SpiderWeb);
            f.Rounds.GameCleared += round =>
            {
                Require(round == 9 && f.Scores.CurrentScore == 2100 && f.Rounds.IsGameEnded,
                    "The final round must be scored and marked ended before publishing the clear.");
                // A result callback must not be able to start or score another round.
                f.Rounds.EndCurrentRound();
                f.Rounds.StartNextRound();
            };
            f.FinishRound();
            f.AssertResult(true, 2100, 2100);
            f.Rounds.EndCurrentRound();
            f.Rounds.StartNextRound();
            Invoke(f.Rounds, "HandleRoundScored", 9);
            Require(!f.Moves.ConsumeMove(), "Moves must stay exhausted after the final round.");
            Require(f.Ended == 1 && f.ClearedGame == 1 && f.Scores.CurrentScore == 2100,
                "Repeated/reentrant calls must not repeat scoring or the result event.");
            passed++;
        }
        using (Fixture f = new(9, 100))
        {
            Set(f.Scores, "currentScore", 1000);
            f.AddShape(Shape.ShapeType.Triangle);
            f.FinishRound();
            f.AssertResult(true, 1100, 100);
            passed++;
        }
        using (Fixture f = new(9, 2101))
        {
            f.AddShape(Shape.ShapeType.Triangle);
            f.AddShape(Shape.ShapeType.Star);
            f.FinishRound();
            f.AssertResult(false, 2100, 2101);
            f.Rounds.EndCurrentRound();
            f.Rounds.StartNextRound();
            Require(f.Ended == 1 && f.Failed == 1 && f.Scores.CurrentScore == 2100, "Final failure must be terminal too.");
            passed++;
        }
        using (Fixture f = new(4, 101))
        {
            f.AddShape(Shape.ShapeType.Triangle);
            f.FinishRound();
            Require(f.Rounds.IsGameEnded && f.Rounds.CurrentRound == 4 && f.Failed == 1 && f.ClearedGame == 0,
                "Failing before round 9 must preserve existing game-over behavior.");
            Require(f.ResultText.text == "GAME OVER\n最終スコア: 100" && !f.SkillPanel.activeSelf,
                "Early failure must use the existing result panel.");
            f.Rounds.StartNextRound();
            Require(f.Started == 0 && f.Moves.RemainingMoves == 0, "A failed game must not restart its moves.");
            passed++;
        }
        using (Fixture f = new(9, 100))
        {
            f.AddShape(Shape.ShapeType.Triangle);
            Invoke(f.Rounds, "HandleRoundScored", 8);
            Require(!f.Rounds.IsGameEnded && !f.ResultPanel.activeSelf, "Stale round callbacks must be ignored.");
            f.FinishRound();
            f.AssertResult(true, 100, 100);
            passed++;
        }
        using (Fixture f = new(1, 100))
        {
            f.AddShape(Shape.ShapeType.Star);
            f.AddShape(Shape.ShapeType.SpiderWeb);
            for (int round = 1; round <= 9; round++)
            {
                Require(f.Rounds.CurrentRound == round && !f.Rounds.IsGameEnded, "Playable rounds must run from 1 to 9.");
                f.FinishRound();
                if (round < 9) f.PickScoreUntilDone();
            }
            Require(f.Ended == 9 && f.ClearedRound == 8 && f.Started == 8 && f.ClearedGame == 1 && f.Failed == 0,
                "A full game must have nine scores, eight reward phases and one game clear.");
            Require(f.Rounds.CurrentRound == 9 && f.Rounds.CurrentTargetScore == 25600 && f.Scores.CurrentScore == 38900,
                "The final score must include nine rounds and all selected score skills.");
            Require(f.ResultText.text == "GAME CLEAR\n最終スコア: 38900" && !f.SkillPanel.activeSelf,
                "The final result must replace the skill-selection flow.");
            passed++;
        }
        Debug.Log($"Final round verification: {passed} cases passed, including a complete nine-round game and final result UI.");
    }

    private static void VerifyChaos()
    {
        var definition = SkillCatalog.Get(SkillTypeList.SkillType.Chaos);
        Require(definition.Rarity == SkillRarity.Special && definition.Name == "混沌" &&
            definition.Description == "毎ラウンドの開始時ランダムな2つのノードの位置を変える・獲得点数+80%",
            "Chaos metadata must match the special skill.");
        var offer = SkillOfferSampler.Draw(SkillCatalog.AllTypes, 3, skill => SkillCatalog.Get(skill).Rarity,
            SkillRarityRates.ForRound(1, 9), () => 1, (min, max) => min);
        Require(offer[0] == SkillTypeList.SkillType.Chaos && new HashSet<SkillTypeList.SkillType>(offer).Count == 3,
            "Chaos must participate in special rarity offers without duplicates.");

        var randomState = UnityEngine.Random.state;
        GameObject board = new("Chaos verification board");
        try
        {
            UnityEngine.Random.InitState(731);
            NodeManager nodes = board.AddComponent<NodeManager>();
            List<Node> registered = (List<Node>)nodes.Nodes;
            for (int i = 0; i < 4; i++)
            {
                GameObject obj = new("Chaos node " + i);
                obj.transform.SetParent(board.transform);
                obj.transform.position = new Vector3(i % 2 == 0 ? -3 : 3, i < 2 ? -3 : 3, 0);
                Node node = obj.AddComponent<Node>();
                node.Initialize(i);
                registered.Add(node);
            }
            registered[0].AddConnection(registered[1]);
            registered[1].AddConnection(registered[0]);
            Vector3[] Snapshot()
            {
                Vector3[] positions = new Vector3[registered.Count];
                for (int i = 0; i < positions.Length; i++) positions[i] = registered[i].transform.position;
                return positions;
            }
            void CheckBoard(Vector3[] before, int expectedChanges)
            {
                int changed = 0;
                for (int i = 0; i < registered.Count; i++)
                {
                    Vector3 position = registered[i].transform.position;
                    if (position != before[i]) changed++;
                    Require(position.x >= -4 && position.x <= 4 && position.y >= -4 && position.y <= 4 &&
                        position.z == 0 && registered[i].Id == i, "Chaos must preserve IDs and stay on the board.");
                    for (int j = i + 1; j < registered.Count; j++)
                        Require(Vector3.Distance(position, registered[j].transform.position) >= 1.5f,
                            "Chaos must respect node spacing.");
                }
                Require(changed == expectedChanges, "Wrong number of relocated nodes.");
                Require(registered[0].ConnectedNodes[0] == registered[1] &&
                    registered[1].ConnectedNodes[0] == registered[0], "Chaos must preserve connections.");
            }
            using (Fixture f = new(1, 100))
            {
                f.UseSinglePickRules();
                Set(f.Skills, "nodeManager", nodes);
                f.AddShape(Shape.ShapeType.Triangle);
                Vector3[] before = Snapshot();
                f.FinishRound();
                CheckBoard(before, 0);
                Set(f.Skills, "offeredSkills", Array.AsReadOnly(new[] { SkillTypeList.SkillType.Chaos }));
                f.Skills.ApplySkill(SkillTypeList.SkillType.Chaos);
                CheckBoard(before, 2);
                Require(f.Moves.RemainingMoves == 3 && f.Started == 1 && f.Scores.CurrentScore == 100 &&
                    Math.Abs(f.Scores.RoundScoreMultiplier - 1.8f) < 0.00001f,
                    "Acquisition must immediately affect the next round without consuming moves or changing past scores.");
                before = Snapshot();
                f.Skills.ApplySkill(SkillTypeList.SkillType.Chaos);
                Invoke(f.Skills, "ApplyRoundStartSkills", f.Rounds.CurrentRound);
                CheckBoard(before, 0);
                f.FinishRound();
                CheckBoard(before, 0);
                Require(f.Scores.CurrentScore == 280, "A 100 point round must award 180 points.");
                f.Skills.SelectAddScore();
                CheckBoard(before, 2);
                Require(f.Scores.CurrentScore == 380 && f.Moves.RemainingMoves == 3,
                    "Direct score bonuses stay fixed; chaos persists after choosing another skill.");
                f.FinishRound();
                Require(f.Scores.CurrentScore == 560, "The scoring bonus must persist.");
                OfferLastStand(f);
                f.Skills.ApplySkill(SkillTypeList.SkillType.LastStand);
                f.FinishRound();
                Require(f.Scores.CurrentScore == 830 && !f.Rounds.IsGameEnded,
                    "Chaos and Last Stand must combine into exactly 270 points for a 100 point round.");

                // A second acquisition repeats the two-node shuffle twice each round.
                before = Snapshot();
                UnityEngine.Random.InitState(812);
                nodes.RandomizeTwoNodePositions();
                nodes.RandomizeTwoNodePositions();
                Vector3[] expected = Snapshot();
                for (int i = 0; i < registered.Count; i++) registered[i].transform.position = before[i];
                UnityEngine.Random.InitState(812);
                Set(f.Skills, "offeredSkills", Array.AsReadOnly(new[] { SkillTypeList.SkillType.Chaos }));
                f.Skills.ApplySkill(SkillTypeList.SkillType.Chaos);
                for (int i = 0; i < registered.Count; i++)
                    Require(registered[i].transform.position == expected[i], "Each acquired Chaos must shuffle one pair.");
                Require(Math.Abs(f.Scores.RoundScoreMultiplier - 4.86f) < 0.00001f && f.Moves.RemainingMoves == 2,
                    "Repeated Chaos bonuses must stack without spending moves.");
            }

            for (int i = 1; i < registered.Count; i++) registered[i].gameObject.SetActive(false);
            Vector3 unchanged = registered[0].transform.position;
            Require(!nodes.CanRandomizeTwoNodes() && !nodes.RandomizeTwoNodePositions() &&
                registered[0].transform.position == unchanged, "Fewer than two active nodes must not be moved.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(board);
            UnityEngine.Random.state = randomState;
        }
        Debug.Log("Chaos verification passed: rarity, two-node relocation, persistent round triggers, stacking, spacing, links and scoring.");
    }

    private static void VerifyLastStand()
    {
        var definition = SkillCatalog.Get(SkillTypeList.SkillType.LastStand);
        Require(definition.Rarity == SkillRarity.SuperRare && definition.Name == "背水の陣" &&
            definition.Description == "移動回数-1、ラウンドクリア時の獲得点数×1.5", "Last Stand metadata is incorrect.");
        var offer = SkillOfferSampler.Draw(SkillCatalog.AllTypes, 3, skill => SkillCatalog.Get(skill).Rarity,
            SkillRarityRates.ForRound(1, 9), () => 1, (min, max) => min);
        Require(Array.IndexOf(offer, SkillTypeList.SkillType.LastStand) >= 0 && new HashSet<SkillTypeList.SkillType>(offer).Count == 3,
            "Last Stand must be offered through the rarity sampler without duplicates.");

        using (Fixture f = new(1, 100))
        {
            f.UseSinglePickRules();
            f.AddShape(Shape.ShapeType.Triangle);
            f.FinishRound();
            OfferLastStand(f);
            f.Skills.ApplySkill(SkillTypeList.SkillType.LastStand);
            Require(f.Moves.MovesPerRound == 2 && f.Moves.RemainingMoves == 2 && f.Started == 1 &&
                f.Scores.RoundScoreMultiplier == 1.5f && f.Scores.CurrentScore == 100 && !f.SkillPanel.activeSelf,
                "Last Stand must reduce subsequent moves and enable scoring without multiplying past earnings.");
            f.Skills.ApplySkill(SkillTypeList.SkillType.LastStand);
            Require(f.Scores.RoundScoreMultiplier == 1.5f && f.Moves.MovesPerRound == 2 && f.Started == 1,
                "Repeated selection must not apply the skill twice.");
            f.Scores.AddScore(100);
            Require(f.Scores.CurrentScore == 200, "Direct score bonuses must not be multiplied.");
            f.FinishRound();
            Require(f.Scores.CurrentScore == 350, "Round shape earnings must be multiplied by 1.5.");
            OfferLastStand(f);
            f.Skills.ApplySkill(SkillTypeList.SkillType.LastStand);
            Require(f.Moves.RemainingMoves == 1 && f.Scores.RoundScoreMultiplier == 2.25f,
                "Repeated acquisitions must stack multiplicatively and reduce moves each time.");
            f.FinishRound();
            Require(f.Scores.CurrentScore == 575 && !f.Rounds.IsGameEnded, "The stacked multiplier must affect clear checks.");
            OfferLastStand(f);
            int started = f.Started;
            f.Skills.ApplySkill(SkillTypeList.SkillType.LastStand);
            Require(f.SkillPanel.activeSelf && f.Started == started && f.Moves.MovesPerRound == 1 &&
                f.Scores.RoundScoreMultiplier == 2.25f, "Last Stand must be unavailable when it would leave zero moves.");
            f.Skills.SelectAddMove();
            Require(f.Moves.RemainingMoves == 2 && f.Scores.RoundScoreMultiplier == 2.25f,
                "Another skill must remain selectable, and the multiplier must persist.");
            f.FinishRound();
            Require(f.Scores.CurrentScore == 800 && !f.Rounds.IsGameEnded, "Persistent scoring must clear the next target.");
            OfferLastStand(f);
            f.Skills.ApplySkill(SkillTypeList.SkillType.LastStand);
            f.FinishRound();
            Require(f.Scores.CurrentScore == 1137 && f.Rounds.IsGameEnded && f.Failed == 1,
                "Fractional round earnings must round down, and insufficient boosted scores must still fail.");
        }
        using (Fixture f = new(9, 150))
        {
            f.Scores.MultiplyRoundScore(1.5f);
            f.AddShape(Shape.ShapeType.Triangle);
            f.FinishRound();
            f.AssertResult(true, 150, 150);
        }
        using (Fixture f = new(1, 100))
        {
            GameObject optionObject = new("Last Stand option", typeof(RectTransform));
            optionObject.transform.SetParent(f.SkillPanel.transform);
            var button = optionObject.AddComponent<UnityEngine.UI.Button>();
            var option = optionObject.AddComponent<SkillOptionUI>();
            GameObject labelObject = new("Label", typeof(RectTransform));
            labelObject.transform.SetParent(optionObject.transform);
            var label = labelObject.AddComponent<TextMeshProUGUI>();
            Set(option, "button", button);
            Set(option, "label", label);
            option.Bind(SkillTypeList.SkillType.LastStand, _ => { });
            option.SetAvailability(true, string.Empty);
            Require(label.text.Contains(definition.Name) && label.text.Contains("\n<size=60%>" + definition.Description),
                "The Super Rare skill must display its description below its name.");
            var rareDefinition = SkillCatalog.Get(SkillTypeList.SkillType.Declutter);
            Require(rareDefinition.Rarity == SkillRarity.Rare, "Declutter must be Rare.");
            option.Bind(SkillTypeList.SkillType.Declutter, _ => { });
            option.SetAvailability(true, string.Empty);
            Require(label.text.Contains("\n<size=60%>" + rareDefinition.Description),
                "Rare skills must also display their descriptions.");
            option.Bind(SkillTypeList.SkillType.AddMove, _ => { });
            option.SetAvailability(true, string.Empty);
            Require(!label.text.Contains("\n"), "Reusing the slot for a Normal skill must remove the description.");
        }
        Debug.Log("Last Stand verification passed: acquisition, stacking, minimum moves, round scoring, final clear, rarity and description.");
    }

    [MenuItem("Tools/Tests/Verify Gamble")]
    public static void VerifyGamble()
    {
        Require(!Application.isPlaying, "Run verification outside Play Mode.");
        var definition = SkillCatalog.Get(SkillTypeList.SkillType.Gamble);
        Require(definition.Rarity == SkillRarity.Special && definition.Name == "博打" &&
            definition.Description == "毎ラウンド、獲得スコアにランダムで0.5倍〜3倍の倍率がかかる。", "Gamble metadata is incorrect.");
        var offer = SkillOfferSampler.Draw(SkillCatalog.AllTypes, 3, skill => SkillCatalog.Get(skill).Rarity,
            SkillRarityRates.ForRound(1, 9), () => 1, (min, max) => max - 1);
        Require(Array.IndexOf(offer, SkillTypeList.SkillType.Gamble) >= 0, "Gamble must be offered as a Special skill.");
        var randomState = UnityEngine.Random.state;
        try
        {
            using (Fixture f = new(1, 1))
            {
                f.UseSinglePickRules();
                f.AddShape(Shape.ShapeType.Triangle);
                f.FinishRound();
                Set(f.Skills, "offeredSkills", Array.AsReadOnly(new[] { SkillTypeList.SkillType.Gamble }));
                f.Skills.ApplySkill(SkillTypeList.SkillType.Gamble);
                f.Skills.ApplySkill(SkillTypeList.SkillType.Gamble); // Duplicate click must not add another stack.
                Require(f.Started == 1 && f.Scores.CurrentScore == 100 && f.Scores.LastResult.Multiplier == 1m &&
                    !f.SkillPanel.activeSelf && f.Moves.RemainingMoves == 3, "Acquisition must only affect subsequent scoring.");
                f.Scores.AddScore(100);
                Require(f.Scores.CurrentScore == 200, "Gamble must not multiply direct awards or past earnings.");
                UnityEngine.Random.InitState(357);
                decimal first = (decimal)UnityEngine.Random.Range(0.5f, 3f);
                UnityEngine.Random.InitState(357);
                f.FinishRound();
                var receipt = f.Scores.LastResult;
                Require(receipt.Modifiers.Count == 1 && receipt.Modifiers[0].Factor == first &&
                    receipt.Multiplier == first && receipt.AwardedScore == (int)decimal.Floor(100 * first) &&
                    f.Scores.CurrentScore == 200 + receipt.AwardedScore, "Gamble must roll once and apply the final floor.");
                int score = f.Scores.CurrentScore;
                var stateAfterScore = UnityEngine.Random.state;
                Invoke(f.Scores, "AddRoundEndScore", receipt.Round);
                Invoke(f.Scores, "OnDisable");
                Invoke(f.Scores, "OnEnable");
                Require(ReferenceEquals(f.Scores.LastResult, receipt) && f.Scores.CurrentScore == score &&
                    UnityEngine.Random.state.Equals(stateAfterScore), "Repeated settlement or re-enable must not reroll or re-award.");

                Set(f.Skills, "offeredSkills", Array.AsReadOnly(new[] { SkillTypeList.SkillType.Gamble }));
                f.Skills.ApplySkill(SkillTypeList.SkillType.Gamble);
                f.Scores.MultiplyRoundScore(1.5f, "Last Stand");
                f.Scores.MultiplyRoundScore(1.8f, "Chaos");
                for (int round = 0; round < 2; round++)
                {
                    int seed = 914 + round;
                    UnityEngine.Random.InitState(seed);
                    decimal a = (decimal)UnityEngine.Random.Range(0.5f, 3f);
                    decimal b = (decimal)UnityEngine.Random.Range(0.5f, 3f);
                    UnityEngine.Random.InitState(seed);
                    f.FinishRound();
                    var next = f.Scores.LastResult;
                    Require(next.Modifiers.Count == 4 && next.Modifiers[0].Factor == a && next.Modifiers[1].Factor == b &&
                        next.Multiplier == a * b * 2.7m && next.AwardedScore == (int)decimal.Floor(100 * a * b * 2.7m),
                        "Each stack must reroll each round and combine with fixed bonuses without accumulating old rolls.");
                    Require(receipt.Multiplier == first, "Later rounds must not change an earlier receipt.");
                    if (round == 0) f.Skills.SelectAddScore();
                }
            }
            using (Fixture f = new(9, 1))
            {
                // Debug acquisition uses the same effect and must allow repeated grants without advancing rounds.
                GameObject board = new("Gamble debug verification");
                board.SetActive(false);
                try
                {
                    NodeManager nodes = board.AddComponent<NodeManager>();
                    Set(nodes, "debugMode", true);
                    Set(f.Skills, "nodeManager", nodes);
                    Require(f.Skills.TryAcquireDebugSkill(SkillTypeList.SkillType.Gamble) &&
                        f.Skills.TryAcquireDebugSkill(SkillTypeList.SkillType.Gamble) && f.Started == 0,
                        "Gamble must support repeated debug acquisition.");
                    f.FinishRound();
                    Require(f.Scores.LastResult.Modifiers.Count == 2 && f.Scores.CurrentScore == 0 && f.Failed == 1,
                        "An empty board must still score zero and resolve failure.");
                    foreach (var modifier in f.Scores.LastResult.Modifiers)
                        Require(modifier.Factor >= 0.5m && modifier.Factor <= 3m, "Gamble factor is outside the allowed range.");
                }
                finally { UnityEngine.Object.DestroyImmediate(board); }
            }
        }
        finally { UnityEngine.Random.state = randomState; }
        Debug.Log("Gamble verification passed: offers, acquisition, per-round rolls, stacking, fixed bonuses, frozen receipts, direct awards, debug grants and empty boards.");
    }

    [MenuItem("Tools/Tests/Verify Intersection Fever")]
    public static void VerifyIntersectionFever()
    {
        Require(!Application.isPlaying, "Run verification outside Play Mode.");
        var definition = SkillCatalog.Get(SkillTypeList.SkillType.IntersectionFever);
        Require(definition.Rarity == SkillRarity.SuperRare && definition.Name == "交差点フィーバー",
            "Intersection Fever must be SR and use the requested name.");
        var randomState = UnityEngine.Random.state;
        GameObject board = new("Intersection Fever verification");
        board.SetActive(false);
        try
        {
            var intersections = board.AddComponent<IntersectionManager>();
            var points = (List<IntersectionData>)intersections.Intersections;
            points.Add(new IntersectionData { Position = Vector2.zero });
            points.Add(new IntersectionData { Position = Vector2.right });
            points.Add(new IntersectionData { Position = Vector2.up });
            using (Fixture f = new(1, 1))
            {
                f.UseSinglePickRules();
                Set(f.Scores, "intersectionManager", intersections);
                f.AddShape(Shape.ShapeType.Triangle);
                f.FinishRound();
                Require(f.Scores.CurrentScore == 100 && f.Scores.LastResult.IntersectionPoints == 0,
                    "Intersections must remain unscored before acquisition.");
                Set(f.Skills, "offeredSkills", Array.AsReadOnly(new[] { SkillTypeList.SkillType.IntersectionFever }));
                f.Skills.ApplySkill(SkillTypeList.SkillType.IntersectionFever);
                f.Skills.ApplySkill(SkillTypeList.SkillType.IntersectionFever);
                Require(f.Scores.CurrentScore == 100 && f.Started == 1 && f.Moves.RemainingMoves == 3,
                    "Acquisition must preserve past scores and start the next round once.");
                f.FinishRound();
                var receipt = f.Scores.LastResult;
                Require(receipt.PointsPerIntersection == 20 && receipt.IntersectionPoints == 60 &&
                    receipt.AwardedScore == 160 && f.Scores.CurrentScore == 260,
                    "Three intersections must add 60 points each round; duplicate selection must not stack.");
                Set(f.Skills, "offeredSkills", Array.AsReadOnly(new[] { SkillTypeList.SkillType.IntersectionFever }));
                f.Skills.ApplySkill(SkillTypeList.SkillType.IntersectionFever);
                points.RemoveRange(1, 2);
                f.Scores.MultiplyRoundScore(1.5f, "Last Stand");
                f.Scores.MultiplyRoundScore(1.8f, "Chaos");
                f.FinishRound();
                Require(f.Scores.LastResult.PointsPerIntersection == 40 && f.Scores.LastResult.IntersectionPoints == 40 &&
                    f.Scores.LastResult.AwardedScore == 378 && receipt.IntersectionPoints == 60,
                    "Repeated acquisition must stack, use current intersections, apply multipliers and preserve old receipts.");
                f.Skills.SelectAddScore();
                points.Clear();
                f.FinishRound();
                Require(f.Scores.LastResult.IntersectionPoints == 0 && f.Scores.LastResult.PointsPerIntersection == 40 &&
                    f.Scores.LastResult.AwardedScore == 270, "The skill must persist but award no bonus without intersections.");
            }
            using (Fixture f = new(9, 1))
            {
                var nodes = board.AddComponent<NodeManager>();
                Set(nodes, "debugMode", true);
                Set(f.Skills, "nodeManager", nodes);
                Set(f.Scores, "intersectionManager", intersections);
                points.Add(new IntersectionData());
                Require(f.Skills.TryAcquireDebugSkill(SkillTypeList.SkillType.IntersectionFever) &&
                    f.Skills.TryAcquireDebugSkill(SkillTypeList.SkillType.IntersectionFever) && f.Started == 0,
                    "Debug acquisition must use the same stackable effect.");
                f.FinishRound();
                Require(f.Scores.CurrentScore == 40 && f.ClearedGame == 1,
                    "Intersection-only points must count toward final-round clearing.");
                Invoke(f.Scores, "AddRoundEndScore", 9);
                Require(f.Scores.CurrentScore == 40, "Repeated settlement must not duplicate intersection points.");
            }
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(board);
            UnityEngine.Random.state = randomState;
        }
        Debug.Log("Intersection Fever verification passed: acquisition, persistence, stacks, current counts, multipliers, snapshots, zero crossings, debug grants and final clear.");
    }

    private static void OfferLastStand(Fixture f) => Set(f.Skills, "offeredSkills", Array.AsReadOnly(new[] {
        SkillTypeList.SkillType.LastStand, SkillTypeList.SkillType.AddMove, SkillTypeList.SkillType.AddScore }));

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static object Invoke(object target, string method, params object[] args) => target.GetType()
        .GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    private static void Set(object target, string field, object value) => target.GetType()
        .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    internal sealed class Fixture : IDisposable
    {
        private readonly GameObject root = new("Final round verification");
        public readonly RoundManager Rounds;
        public readonly ScoreManager Scores;
        public readonly MoveManager Moves;
        public readonly SkillSelect Skills;
        public readonly GameObject SkillPanel;
        public readonly GameObject ResultPanel;
        public readonly TextMeshProUGUI ResultText;
        private readonly ShapeManager shapes;
        private readonly GameOverUI resultUI;
        public int Ended, ClearedRound, Started, ClearedGame, Failed;

        public Fixture(int round, int target)
        {
            // Explicitly drive events without running random board generation or frame updates.
            root.SetActive(false);
            Rounds = root.AddComponent<RoundManager>();
            Scores = root.AddComponent<ScoreManager>();
            Moves = root.AddComponent<MoveManager>();
            Skills = root.AddComponent<SkillSelect>();
            shapes = root.AddComponent<ShapeManager>();
            resultUI = root.AddComponent<GameOverUI>();
            SkillPanel = new GameObject("Skills");
            SkillPanel.transform.SetParent(root.transform);
            SkillPanel.SetActive(false);
            ResultPanel = new GameObject("Result");
            ResultPanel.transform.SetParent(root.transform);
            ResultPanel.SetActive(false);
            GameObject textObject = new("Result text", typeof(RectTransform));
            textObject.transform.SetParent(ResultPanel.transform);
            ResultText = textObject.AddComponent<TextMeshProUGUI>();
            Set(Rounds, "scoreManager", Scores);
            Set(Rounds, "currentRound", round);
            Set(Rounds, "currentTargetScore", target);
            Set(Scores, "roundManager", Rounds);
            Set(Scores, "shapeManager", shapes);
            Set(Moves, "roundManager", Rounds);
            Set(Moves, "remainingMoves", 1);
            Set(Skills, "roundManager", Rounds);
            Set(Skills, "scoreManager", Scores);
            Set(Skills, "moveManager", Moves);
            Set(Skills, "skillSelectionPanel", SkillPanel);
            Set(resultUI, "roundManager", Rounds);
            Set(resultUI, "scoreManager", Scores);
            Set(resultUI, "gameOverPanel", ResultPanel);
            Set(resultUI, "GameOverText", ResultText);
            foreach (object component in new object[] { Rounds, Scores, Moves, Skills, resultUI }) Invoke(component, "OnEnable");
            Rounds.RoundEnded += _ => Ended++;
            Rounds.RoundCleared += _ => ClearedRound++;
            Rounds.RoundStarted += _ => Started++;
            Rounds.GameCleared += _ => ClearedGame++;
            Rounds.GameOver += _ => Failed++;
        }

        public void AddShape(Shape.ShapeType type) => ((List<Shape>)shapes.Shapes).Add(new Shape { Type = type });
        public void PickScoreUntilDone()
        {
            for (int remaining = Rounds.RemainingPicks; remaining > 0; remaining--)
            {
                Set(Skills, "offeredSkills", Array.AsReadOnly(new[] { SkillTypeList.SkillType.AddScore }));
                Skills.SelectAddScore();
                Require(Rounds.RemainingPicks == remaining - 1, "Each choice must spend exactly one pick.");
            }
        }

        // Keep isolated skill-effect tests deterministic while the progression tests use production rules.
        public void UseSinglePickRules()
        {
            var rules = new SkillRewardRules();
            Set(rules, "maximumBasePicks", 1);
            Set(rules, "oneBonusPercent", int.MaxValue);
            Set(rules, "twoBonusPercent", int.MaxValue);
            Set(Rounds, "skillRewards", rules);
        }
        public void FinishRound()
        {
            while (Moves.RemainingMoves > 0) Require(Moves.ConsumeMove(), "Move consumption failed.");
            // This suite tests round progression, independently of random reward offers.
            if (!Rounds.IsGameEnded)
                Set(Skills, "offeredSkills", Array.AsReadOnly(new[] {
                    SkillTypeList.SkillType.AddMove, SkillTypeList.SkillType.AddScore, SkillTypeList.SkillType.AddLine }));
        }
        public void AssertResult(bool clear, int score, int target)
        {
            Require(Rounds.IsGameEnded && Rounds.CurrentRound == 9 && Rounds.CurrentTargetScore == target,
                "Final resolution must keep round 9 and its target.");
            Require(Scores.CurrentScore == score && ResultPanel.activeSelf && !SkillPanel.activeSelf,
                "The final score/result panel must be correct and skills must stay hidden.");
            Require(ResultText.text == $"{(clear ? "GAME CLEAR" : "GAME OVER")}\n最終スコア: {score}", "Wrong result text.");
            Require(Ended == 1 && ClearedRound == 0 && Started == 0 && Moves.RemainingMoves == 0,
                "Final resolution must not select skills, start another round or replenish moves.");
            Require(ClearedGame == (clear ? 1 : 0) && Failed == (clear ? 0 : 1), "Success and failure events must be exclusive.");
        }
        public void Dispose()
        {
            foreach (object component in new object[] { resultUI, Skills, Moves, Scores, Rounds }) Invoke(component, "OnDisable");
            UnityEngine.Object.DestroyImmediate(root);
        }
    }
}
#endif
