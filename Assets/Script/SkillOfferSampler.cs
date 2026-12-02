using System;
using System.Collections.Generic;

/// <summary>Samples distinct skills, uniformly or by rarity followed by uniform selection within that rarity.</summary>
public static class SkillOfferSampler
{
    public static T[] Draw<T>(IReadOnlyList<T> all, int count, Func<T, SkillRarity> getRarity,
        SkillRarityRates rates, Func<double> randomValue, Func<int, int, int> randomRange)
    {
        if (all == null) throw new ArgumentNullException(nameof(all));
        if (getRarity == null) throw new ArgumentNullException(nameof(getRarity));
        if (rates == null) throw new ArgumentNullException(nameof(rates));
        if (randomValue == null) throw new ArgumentNullException(nameof(randomValue));
        if (randomRange == null) throw new ArgumentNullException(nameof(randomRange));
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));

        SkillRarity[] rarities = (SkillRarity[])Enum.GetValues(typeof(SkillRarity));
        List<T>[] groups = new List<T>[rarities.Length];
        for (int i = 0; i < groups.Length; i++) groups[i] = new List<T>();
        HashSet<T> unique = new();
        foreach (T skill in all)
        {
            if (!unique.Add(skill)) throw new ArgumentException("Skill IDs must be unique.", nameof(all));
            int group = Array.IndexOf(rarities, getRarity(skill));
            if (group < 0) throw new ArgumentException("Unknown skill rarity.", nameof(getRarity));
            groups[group].Add(skill);
        }

        T[] result = new T[Math.Min(count, all.Count)];
        for (int slot = 0; slot < result.Length; slot++)
        {
            // Recompute after each draw: empty or exhausted groups have no weight.
            double total = 0;
            int selectedGroup = -1;
            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i].Count == 0) continue;
                total += rates.GetWeight(rarities[i]);
                selectedGroup = i;
            }
            double value = randomValue();
            if (double.IsNaN(value) || value < 0 || value > 1)
                throw new ArgumentOutOfRangeException(nameof(randomValue));
            double threshold = value * total;
            double cumulative = 0;
            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i].Count == 0) continue;
                cumulative += rates.GetWeight(rarities[i]);
                if (threshold < cumulative) { selectedGroup = i; break; }
            }
            // Unity's random value can equal 1; then select the last nonempty group.
            List<T> pool = groups[selectedGroup];
            int index = randomRange(0, pool.Count);
            if (index < 0 || index >= pool.Count) throw new ArgumentOutOfRangeException(nameof(randomRange));
            result[slot] = pool[index];
            pool.RemoveAt(index);
        }
        return result;
    }

    public static T[] Draw<T>(IReadOnlyList<T> all, int count, Func<int, int, int> randomRange)
    {
        if (all == null) throw new ArgumentNullException(nameof(all));
        if (randomRange == null) throw new ArgumentNullException(nameof(randomRange));
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        T[] pool = new T[all.Count];
        HashSet<T> unique = new();
        for (int i = 0; i < all.Count; i++)
        {
            if (!unique.Add(all[i])) throw new ArgumentException("Skill IDs must be unique.", nameof(all));
            pool[i] = all[i];
        }
        int take = Math.Min(count, pool.Length);
        T[] result = new T[take];
        for (int i = 0; i < take; i++)
        {
            int next = randomRange(i, pool.Length); // Exclusive upper bound.
            if (next < i || next >= pool.Length) throw new ArgumentOutOfRangeException(nameof(randomRange));
            (pool[i], pool[next]) = (pool[next], pool[i]);
            result[i] = pool[i];
        }
        return result;
    }
}
