using System;
using UnityEngine;

[Serializable]
public sealed class SkillRewardRules
{
    [SerializeField, Min(1)] private int roundsPerIncrease = 3;
    [SerializeField, Min(1)] private int maximumBasePicks = 3;
    [SerializeField, Min(100)] private int oneBonusPercent = 200;
    [SerializeField, Min(100)] private int twoBonusPercent = 500;

    public SkillReward Calculate(int round, int cumulativeScore, int target)
    {
        if (round < 1 || target < 1) throw new ArgumentOutOfRangeException();
        // Truncating only the displayed percentage also gives exact inclusive integer thresholds.
        long percent = cumulativeScore * 100L / target;
        if (percent < 100) return new SkillReward(round, percent, 0, 0);
        int basePicks = Math.Min(1 + (round - 1) / Math.Max(1, roundsPerIncrease), Math.Max(1, maximumBasePicks));
        int bonus = percent >= twoBonusPercent ? 2 : percent >= oneBonusPercent ? 1 : 0;
        return new SkillReward(round, percent, basePicks, bonus);
    }
}

public readonly struct SkillReward
{
    public readonly int Round;
    public readonly long Percent;
    public readonly int Total;
    public readonly int Bonus;

    public SkillReward(int round, long percent, int basePicks, int bonus)
    {
        Round = round;
        Percent = percent;
        Total = basePicks + bonus;
        Bonus = bonus;
    }
}
