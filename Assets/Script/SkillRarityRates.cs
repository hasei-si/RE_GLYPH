using System;

/// <summary>Per-slot rarity weights, before excluding empty rarity groups.</summary>
public sealed class SkillRarityRates
{
    public double Normal { get; }
    public double Rare { get; }
    public double SuperRare { get; }
    public double Special { get; }

    private SkillRarityRates(double progress)
    {
        Normal = 90 + (40 - 90) * progress;
        Rare = 7 + (30 - 7) * progress;
        SuperRare = 2 + (20 - 2) * progress;
        Special = 1 + (10 - 1) * progress;
    }

    public static SkillRarityRates ForRound(int clearedRound, int finalRound)
    {
        if (finalRound < 2) throw new ArgumentOutOfRangeException(nameof(finalRound), "There is no skill selection before round 2.");
        // A two-round game has only one selection, so use the initial rates.
        double progress = finalRound == 2 ? 0 : (clearedRound - 1.0) / (finalRound - 2.0);
        return new SkillRarityRates(Math.Max(0, Math.Min(1, progress)));
    }

    public double GetWeight(SkillRarity rarity) => rarity switch
    {
        SkillRarity.Normal => Normal,
        SkillRarity.Rare => Rare,
        SkillRarity.SuperRare => SuperRare,
        SkillRarity.Special => Special,
        _ => throw new ArgumentOutOfRangeException(nameof(rarity))
    };
}
