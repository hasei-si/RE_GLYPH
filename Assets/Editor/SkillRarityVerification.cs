using System;
using System.Collections.Generic;

/// <summary>Deterministic probability checks; no statistical tolerance or random seed required.</summary>
public static class SkillRarityVerification
{
#if UNITY_EDITOR
    [UnityEditor.MenuItem("Tools/Tests/Verify Skill Rarity")]
#endif
    public static void Run()
    {
        VerifyRates();
        // Unequal group sizes must not change rarity probabilities.
        foreach (int normalCount in new[] { 1, 7 })
        {
            VerifyDistribution(normalCount, 1, new[] { 900, 70, 20, 10 });
            VerifyDistribution(normalCount, 8, new[] { 400, 300, 200, 100 });
        }
        VerifyEmptyAndExhaustedGroups();
        VerifyWithinRarity();
#if UNITY_EDITOR
        foreach (SkillTypeList.SkillType skill in new[] {
            SkillTypeList.SkillType.AddMove, SkillTypeList.SkillType.AddScore,
            SkillTypeList.SkillType.AddLine, SkillTypeList.SkillType.AddNode })
            Require(SkillCatalog.Get(skill).Rarity == SkillRarity.Normal, "Existing skills must be Normal.");
        UnityEngine.Debug.Log("Skill rarity passed: round endpoints/progression, rarity weights independent of group size, equal skills within rarity, empty/exhausted groups and no duplicates.");
#endif
    }

    private static void VerifyRates()
    {
        SkillRarityRates start = SkillRarityRates.ForRound(1, 9);
        SkillRarityRates end = SkillRarityRates.ForRound(8, 9);
        double[] first = { 90, 7, 2, 1 };
        double[] last = { 40, 30, 20, 10 };
        for (int i = 0; i < 4; i++)
        {
            Near(start.GetWeight((SkillRarity)i), first[i]);
            Near(end.GetWeight((SkillRarity)i), last[i]);
        }
        foreach (int finalRound in new[] { 3, 9, 15 })
        {
            SkillRarityRates previous = SkillRarityRates.ForRound(1, finalRound);
            for (int round = 1; round < finalRound; round++)
            {
                SkillRarityRates current = SkillRarityRates.ForRound(round, finalRound);
                Near(current.Normal + current.Rare + current.SuperRare + current.Special, 100);
                Require(current.Normal <= previous.Normal && current.Rare >= previous.Rare &&
                    current.SuperRare >= previous.SuperRare && current.Special >= previous.Special,
                    "Rates must change monotonically.");
                for (int i = 0; i < 4; i++)
                    Near(current.GetWeight((SkillRarity)i), first[i] +
                        (last[i] - first[i]) * (round - 1.0) / (finalRound - 2));
                previous = current;
            }
        }
        Near(SkillRarityRates.ForRound(1, 2).Normal, 90);
        Near(SkillRarityRates.ForRound(0, 9).Normal, 90);
        Near(SkillRarityRates.ForRound(100, 9).Normal, 40);
    }

    private static void VerifyDistribution(int normalCount, int round, int[] expected)
    {
        List<int> skills = new();
        for (int i = 0; i < normalCount + 3; i++) skills.Add(i);
        SkillRarity Rarity(int skill) => skill < normalCount ? SkillRarity.Normal : (SkillRarity)(skill - normalCount + 1);
        int[] counts = new int[4];
        for (int sample = 0; sample < 1000; sample++)
        {
            int[] offer = SkillOfferSampler.Draw(skills, 1, Rarity, SkillRarityRates.ForRound(round, 9),
                () => (sample + 0.5) / 1000, (min, max) => min);
            counts[(int)Rarity(offer[0])]++;
        }
        for (int i = 0; i < 4; i++) Require(counts[i] == expected[i], "Incorrect rarity interval width.");
    }

    private static void VerifyEmptyAndExhaustedGroups()
    {
        SkillRarityRates rates = SkillRarityRates.ForRound(8, 9);
        SkillRarity Rarity(int skill) => skill == 0 ? SkillRarity.Normal : SkillRarity.Rare;
        // Normal/Rare become 40/70 and 30/70 when the other two groups are empty.
        int normals = 0;
        for (int sample = 0; sample < 700; sample++)
        {
            int[] offer = SkillOfferSampler.Draw(new[] { 0, 1 }, 1, Rarity, rates,
                () => (sample + 0.5) / 700, (min, max) => min);
            if (offer[0] == 0) normals++;
        }
        Require(normals == 400, "Empty groups must redistribute weights proportionally.");
        foreach (double value in new[] { 0.0, 0.4, 0.9, 1.0 })
        {
            int[] offer = SkillOfferSampler.Draw(new[] { 0, 1, 2, 3 }, 10,
                skill => (SkillRarity)skill, rates, () => value, (min, max) => min);
            Require(offer.Length == 4 && new HashSet<int>(offer).Count == 4,
                "Exhausted groups must be skipped, including random endpoints.");
        }
        bool rejected = false;
        try { SkillOfferSampler.Draw(new[] { 0, 0 }, 3, Rarity, rates, () => 0, (min, max) => min); }
        catch (ArgumentException) { rejected = true; }
        Require(rejected, "Duplicate IDs must be rejected in weighted draws.");
    }

    private static void VerifyWithinRarity()
    {
        int[] source = { 0, 1, 2, 3, 4, 5 };
        for (int rarity = 0; rarity < 4; rarity++)
        {
            // At final rates these points land in Normal, Rare, SuperRare, Special.
            double value = new[] { 0.2, 0.55, 0.8, 0.95 }[rarity];
            int groupSize = rarity == 0 ? 3 : 1;
            for (int choice = 0; choice < groupSize; choice++)
            {
                int[] offer = SkillOfferSampler.Draw(source, 1,
                    skill => skill < 3 ? SkillRarity.Normal : (SkillRarity)(skill - 2),
                    SkillRarityRates.ForRound(8, 9), () => value, (min, max) =>
                    {
                        Require(min == 0 && max == groupSize, "Uniform choice must cover exactly the selected rarity.");
                        return choice;
                    });
                Require(offer[0] == (rarity == 0 ? choice : rarity + 2), "Wrong skill within rarity.");
            }
        }
    }

    private static void Near(double actual, double expected) => Require(Math.Abs(actual - expected) < 1e-9, "Incorrect rate.");
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
