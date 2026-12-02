using System;
using System.Collections.Generic;
using static SkillTypeList;

/// <summary>Add each new skill's ID, display information here, and effect in SkillSelect.</summary>
public static class SkillCatalog
{
    public sealed class Definition
    {
        public string Name { get; }
        public string Description { get; }
        public SkillRarity Rarity { get; }
        public Definition(string name, string description, SkillRarity rarity)
        {
            Name = name;
            Description = description;
            Rarity = rarity;
        }
    }

    private static readonly Dictionary<SkillType, Definition> definitions = new()
    {
        { SkillType.ThreePoints, new Definition("三点", "３つのノードをそれぞれ任意の位置に追加する。", SkillRarity.Rare) },
        { SkillType.Split, new Definition("分裂", "任意の線を1本選択し、その中点にノードを1つ追加する。既存の線は維持する。", SkillRarity.Rare) },
        { SkillType.Contract, new Definition("契約", "目標点数が1.5倍になる代わりに、獲得得点が2倍になる", SkillRarity.SuperRare) },
        { SkillType.IntersectionFever, new Definition("交差点フィーバー", "毎ラウンド、交差点1個につき追加で20点を獲得する。", SkillRarity.SuperRare) },
        { SkillType.Gamble, new Definition("博打", "毎ラウンド、獲得スコアにランダムで0.5倍〜3倍の倍率がかかる。", SkillRarity.Special) },
        { SkillType.Declutter, new Definition("断捨離", "線を1本削除し、次のラウンドの移動回数+2", SkillRarity.Rare) },
        { SkillType.Chaos, new Definition("混沌", "毎ラウンドの開始時ランダムな2つのノードの位置を変える・獲得点数+80%", SkillRarity.Special) },
        { SkillType.LastStand, new Definition("背水の陣", "移動回数-1、ラウンドクリア時の獲得点数×1.5", SkillRarity.SuperRare) },
        { SkillType.AddMove, new Definition("移動回数＋1", "毎ラウンドの移動回数が1回増える", SkillRarity.Normal) },
        { SkillType.AddScore, new Definition("スコア＋100", "スコアを100点獲得する", SkillRarity.Normal) },
        { SkillType.AddLine, new Definition("線を1本追加", "好きな2つのノードを線でつなぐ", SkillRarity.Normal) },
        { SkillType.AddNode, new Definition("ノードを1つ追加", "好きな位置にノードを1つ追加する", SkillRarity.Normal) }
    };

    public static IReadOnlyList<SkillType> AllTypes { get; } =
        Array.AsReadOnly((SkillType[])Enum.GetValues(typeof(SkillType)));

    static SkillCatalog()
    {
        // Fail explicitly rather than silently excluding a newly added skill from the draw.
        foreach (SkillType skill in AllTypes)
            if (!definitions.ContainsKey(skill))
                throw new InvalidOperationException("Missing skill display information: " + skill);
    }

    public static Definition Get(SkillType skill) => definitions[skill];
}
