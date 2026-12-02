using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System.Globalization;
using System.Text;
using UnityEngine;

public class ScoreManager : MonoBehaviour
{

    [SerializeField] private RoundManager roundManager;
    [SerializeField] private ShapeManager shapeManager;
    [SerializeField] private int currentScore;
    [SerializeField] private NodeManager nodeManager;
    [SerializeField] private IntersectionManager intersectionManager;
    [SerializeField] private RoundScorePresentation presentation;
    [SerializeField] private bool animateRoundScore = true;

    // Record provenance even while debug mode is off so enabling it later shows all active effects.
    // A null factor represents one Gamble acquisition, rolled only when freezing a receipt.
    private readonly List<(string Name, decimal? Factor)> scoreModifiers = new();
    private readonly List<(string Name, int Points)> directScoreAwards = new();
    private bool IsScoreDebugEnabled
    {
        get
        {
            if (nodeManager == null) nodeManager = FindAnyObjectByType<NodeManager>();
            return nodeManager != null && nodeManager.IsDebugMode;
        }
    }
    // Decimal keeps percentage bonuses exact (1.5 x 1.8 must award 270, not 269).
    private decimal roundScoreMultiplier = 1m;
    private int pointsPerIntersection;

    public int CurrentScore => currentScore;
    public int DisplayedScore => displayedScore ?? currentScore;
    public bool IsScoring => scoring;
    public RoundScoreResult LastResult { get; private set; }
    public float RoundScoreMultiplier => (float)roundScoreMultiplier;
    public event System.Action<int> RoundScored;
    private const int PointsPerTriangle = 100;
    private const int PointsPerStar = 2000;
    private const int PointsPerSpiderWeb = 2000;
    private const int PointsPerGoat = 800;
    private bool scoring;
    private Coroutine pendingScore;
    private int? displayedScore;
    private int pendingRound = -1;
    private int lastScoredRound = -1;
    private RoundScoreResult receipt;
    private bool committed;

    private void Awake()
    {
        roundManager ??= FindAnyObjectByType<RoundManager>();
        shapeManager ??= FindAnyObjectByType<ShapeManager>();
        nodeManager ??= FindAnyObjectByType<NodeManager>();
        intersectionManager ??= FindAnyObjectByType<IntersectionManager>();
        presentation ??= GetComponent<RoundScorePresentation>();
        if (presentation == null && Application.isPlaying)
            presentation = gameObject.AddComponent<RoundScorePresentation>();
    }

    private void OnEnable()
    {
        if (roundManager != null)
        {
            roundManager.RoundEnded += AddRoundEndScore;
        }
        // Re-enable resumes an interrupted settlement, never recalculates an existing receipt.
        if (scoring && Application.isPlaying) pendingScore = StartCoroutine(ResolveRound());
    }

    private void OnDisable()
    {
        if (pendingScore != null) StopCoroutine(pendingScore);
        pendingScore = null;
        presentation?.Cleanup();
        displayedScore = null;
        if (roundManager != null)
        {
            roundManager.RoundEnded -= AddRoundEndScore;
        }
    }

    private void AddRoundEndScore(int endedRound)
    {
        if (scoring || endedRound == lastScoredRound) return;
        scoring = true;
        pendingRound = endedRound;
        receipt = null;
        committed = false;
        if (Application.isPlaying)
            pendingScore = StartCoroutine(ResolveRound());
        else
        {
            shapeManager?.RefreshCurrent();
            PrepareReceipt();
            CommitReceipt();
            CompleteRound();
        }
    }

    private IEnumerator ResolveRound()
    {
        // Defer at least one frame so all RoundEnded listeners finish before RoundScored.
        bool animate = animateRoundScore && presentation != null && presentation.isActiveAndEnabled;
        if (animate && !committed) presentation.Begin();
        yield return null;
        if (receipt == null)
        {
            while (shapeManager != null && !shapeManager.RefreshCurrent()) yield return null;
            PrepareReceipt();
        }
        if (animate && !committed)
        {
            displayedScore = receipt.PreviousScore;
            // Flatten nested animation iterators so a presentation exception cannot strand a round.
            Stack<IEnumerator> steps = new();
            steps.Push(presentation.Play(receipt, CommitReceipt, value => displayedScore = value));
            while (steps.Count > 0 && presentation != null && presentation.isActiveAndEnabled)
            {
                IEnumerator step = steps.Peek();
                bool moved;
                object next = null;
                try { moved = step.MoveNext(); if (moved) next = step.Current; }
                catch (System.Exception error) { Debug.LogException(error, this); break; }
                if (!moved) { (steps.Pop() as System.IDisposable)?.Dispose(); continue; }
                if (next is IEnumerator nested) steps.Push(nested);
                else yield return next;
            }
            foreach (IEnumerator step in steps) (step as System.IDisposable)?.Dispose();
        }
        presentation?.Cleanup();
        CommitReceipt(); // Idempotent, including disabled/missing presentation fallback.
        displayedScore = null;
        pendingScore = null;
        CompleteRound();
    }

    private void PrepareReceipt()
    {
        var resolvedModifiers = new List<(string Name, decimal Factor)>();
        decimal multiplier = 1m;
        foreach (var modifier in scoreModifiers)
        {
            decimal factor = modifier.Factor ?? (decimal)UnityEngine.Random.Range(0.5f, 3f);
            resolvedModifiers.Add((modifier.Name, factor));
            multiplier *= factor;
        }
        if (shapeManager == null)
            Debug.LogWarning("ShapeManager が見つからないため、スコアを加算できません。");
        receipt = new RoundScoreResult(pendingRound, currentScore,
            shapeManager != null ? shapeManager.Shapes : System.Array.Empty<Shape>(),
            intersectionManager != null ? intersectionManager.Intersections.Select(i => (Vector3)i.Position) : System.Array.Empty<Vector3>(),
            multiplier, resolvedModifiers, pointsPerIntersection);
        LastResult = receipt;
    }

    private void CommitReceipt()
    {
        if (committed || receipt == null) return;
        committed = true;
        currentScore += receipt.AwardedScore;
        if (IsScoreDebugEnabled)
            LogRoundScore(receipt.Round, receipt.Count(Shape.ShapeType.Triangle), receipt.Count(Shape.ShapeType.Star),
                receipt.Count(Shape.ShapeType.SpiderWeb), receipt.Count(Shape.ShapeType.Goat),
                receipt.BaseScore, receipt.AwardedScore, receipt.PreviousScore,
                receipt.Modifiers, receipt.Multiplier, receipt.Intersections.Count, receipt.PointsPerIntersection);
        directScoreAwards.Clear();
    }

    private void CompleteRound()
    {
        int endedRound = pendingRound;
        lastScoredRound = endedRound;
        pendingRound = -1;
        try { RoundScored?.Invoke(endedRound); }
        finally { scoring = false; receipt = null; }
    }

    public static int PointsFor(Shape.ShapeType type) => type switch
    {
        Shape.ShapeType.Triangle => PointsPerTriangle,
        Shape.ShapeType.Star => PointsPerStar,
        Shape.ShapeType.SpiderWeb => PointsPerSpiderWeb,
        Shape.ShapeType.Goat => PointsPerGoat,
        _ => 0
    };

    public static string NameFor(Shape.ShapeType type) => type switch
    {
        Shape.ShapeType.Triangle => "三角形",
        Shape.ShapeType.Star => "五芒星",
        Shape.ShapeType.SpiderWeb => "蜘蛛の巣",
        Shape.ShapeType.Goat => "山羊",
        _ => type.ToString()
    };

    public void MultiplyRoundScore(float multiplier, string skillName = null)
    {
        if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier <= 0)
            throw new System.ArgumentOutOfRangeException(nameof(multiplier));
        roundScoreMultiplier *= (decimal)multiplier;
        scoreModifiers.Add((string.IsNullOrEmpty(skillName) ? "名前未指定の得点補正" : skillName, (decimal)multiplier));
    }

    public void AddGamble()
    {
        scoreModifiers.Add((SkillCatalog.Get(SkillTypeList.SkillType.Gamble).Name, null));
    }

    public void AddIntersectionFever()
    {
        pointsPerIntersection += 20;
    }

    public void AddScore(int score, string sourceName = null)
    {
        currentScore += score;
        directScoreAwards.Add((string.IsNullOrEmpty(sourceName) ? "直接加算" : sourceName, score));

    }


    private void LogRoundScore(int round, int triangles, int stars, int spiderWebs, int goats,
        int baseScore, int awardedScore, int previousScore,
        IReadOnlyList<(string Name, decimal Factor)> scoreModifiers, decimal roundScoreMultiplier,
        int intersectionCount, int pointsPerIntersection)
    {
        StringBuilder log = new();
        log.AppendLine($"[スコア内訳] ラウンド {round}");
        log.AppendLine($"交差点: {intersectionCount}個 × {pointsPerIntersection}点 = {intersectionCount * pointsPerIntersection}点" +
            (pointsPerIntersection > 0 ? $"（{SkillCatalog.Get(SkillTypeList.SkillType.IntersectionFever).Name}）" : "（加点スキルなし）"));
        log.AppendLine($"三角形: {triangles}個 × {PointsPerTriangle}点 = {triangles * PointsPerTriangle}点");
        log.AppendLine($"五芒星: {stars}個 × {PointsPerStar}点 = {stars * PointsPerStar}点");
        log.AppendLine($"蜘蛛の巣: {spiderWebs}個 × {PointsPerSpiderWeb}点 = {spiderWebs * PointsPerSpiderWeb}点");
        log.AppendLine($"山羊: {goats}個 × {PointsPerGoat}点 = {goats * PointsPerGoat}点");
        log.AppendLine($"倍率適用前の合計: {baseScore}点");
        log.AppendLine("得点補正（取得順に乗算。途中では切り捨てません）:");
        if (scoreModifiers.Count == 0) log.AppendLine("  なし（×1）");
        decimal subtotal = baseScore;
        decimal combined = 1m;
        for (int i = 0; i < scoreModifiers.Count; i++)
        {
            var modifier = scoreModifiers[i];
            decimal before = subtotal;
            subtotal *= modifier.Factor;
            combined *= modifier.Factor;
            decimal percent = (modifier.Factor - 1m) * 100m;
            string sign = percent >= 0 ? "+" : string.Empty;
            log.AppendLine($"  {i + 1}. {modifier.Name}: {sign}{Number(percent)}%（×{Number(modifier.Factor)}）");
            log.AppendLine($"     {Number(before)} × {Number(modifier.Factor)} = {Number(subtotal)}点 / 累積倍率 ×{Number(combined)}");
        }
        log.AppendLine($"最終計算: {baseScore} × {Number(roundScoreMultiplier)} = {Number(baseScore * roundScoreMultiplier)}点 → 小数点以下切り捨て");
        log.AppendLine($"スキル適用後のラウンド獲得得点: {awardedScore}点");
        if (directScoreAwards.Count > 0)
        {
            log.AppendLine("前回のラウンド精算以降の即時加算（加算済み・今回のラウンド倍率の対象外）:");
            foreach (var award in directScoreAwards)
                log.AppendLine($"  {award.Name}: {(award.Points >= 0 ? "+" : string.Empty)}{award.Points}点");
        }
        log.AppendLine($"累計得点: 精算直前 {previousScore}点 + 今回 {awardedScore}点 = {currentScore}点");
        Debug.Log(log.ToString(), this);
    }

    private static string Number(decimal value) => value.ToString("0.############################", CultureInfo.InvariantCulture);
}
