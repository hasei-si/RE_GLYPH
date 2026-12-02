using System;
using System.Collections.Generic;

/// <summary>Exhaustively checks equally likely RNG branches, rather than a flaky statistical sample.</summary>
public static class SkillOfferVerification
{
#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Tests/Verify Random Skill Offers")]
#endif
    public static void Run()
    {
        foreach (int size in new[] { 0, 1, 2, 3, 4, 6, 10 })
        {
            VerifyPool(size, false);
            VerifyPool(size, true);
        }
        SkillRarityVerification.Run();
        bool rejected = false;
        try { SkillOfferSampler.Draw(new[] { 1, 1, 2 }, 3, (min, max) => min); }
        catch (ArgumentException) { rejected = true; }
        Require(rejected, "Duplicate skill IDs must not silently increase their probability.");
#if UNITY_EDITOR
        UnityEngine.Debug.Log("Random skill offers passed: exhaustive pools of 0/1/2/3/4/6/10, equal slot and inclusion probabilities, all combinations, no duplicates and unchanged source.");
#endif
    }

    private static void VerifyPool(int size, bool weighted)
    {
        int[] source = new int[size];
        for (int i = 0; i < size; i++) source[i] = i;
        int take = Math.Min(3, size);
        int[] choices = new int[take];
        int[,] slotCounts = new int[take, size];
        Dictionary<string, int> combinations = new();
        HashSet<string> orders = new();
        int paths = 0;
        Enumerate(0);
        int expectedPaths = 1;
        int permutations = 1;
        for (int i = 0; i < take; i++) { expectedPaths *= size - i; permutations *= i + 1; }
        Require(paths == expectedPaths && orders.Count == expectedPaths, "Every ordered draw must occur exactly once.");
        Require(combinations.Count == expectedPaths / permutations, "Every possible unordered offer must be reachable.");
        foreach (int count in combinations.Values)
            Require(count == permutations, "Offer combinations must be equally likely.");
        for (int slot = 0; slot < take; slot++)
            for (int skill = 0; skill < size; skill++)
                Require(slotCounts[slot, skill] == paths / size, "Every skill must be equally likely in every slot.");
        for (int i = 0; i < size; i++) Require(source[i] == i, "Drawing must not mutate the catalog.");

        void Enumerate(int depth)
        {
            if (depth < take)
            {
                for (int choice = depth; choice < size; choice++)
                {
                    choices[depth] = choice;
                    Enumerate(depth + 1);
                }
                return;
            }
            int call = 0;
            int[] offer;
            if (weighted)
                offer = SkillOfferSampler.Draw(source, 3, _ => SkillRarity.Normal,
                    SkillRarityRates.ForRound(1, 9), () => 0.99,
                    (min, max) =>
                    {
                        int index = choices[call] - call;
                        call++;
                        return index;
                    });
            else
                offer = SkillOfferSampler.Draw(source, 3, (min, max) => choices[call++]);
            Require(offer.Length == take && new HashSet<int>(offer).Count == take, "Offers must contain up to three distinct skills.");
            Require(orders.Add(string.Join(",", offer)), "Duplicate ordered outcome.");
            for (int slot = 0; slot < take; slot++) slotCounts[slot, offer[slot]]++;
            Array.Sort(offer);
            string key = string.Join(",", offer);
            combinations.TryGetValue(key, out int previous);
            combinations[key] = previous + 1;
            paths++;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
