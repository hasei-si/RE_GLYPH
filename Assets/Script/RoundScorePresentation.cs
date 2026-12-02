using System;
using System.Collections;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Plays a receipt, then asks the scorer to commit it. Owns no scoring rules.</summary>
[DisallowMultipleComponent]
public sealed class RoundScorePresentation : MonoBehaviour
{
    [Header("UI / Japanese font")]
    [Tooltip("Optional. When empty, uses the existing status UI's font and material.")]
    [SerializeField] private TMP_FontAsset font;
    [Tooltip("Optional font for the central score during counting and confirmation.")]
    [SerializeField] private TMP_FontAsset finalFont;
    [SerializeField] private TMP_Text fontSource;
    [SerializeField] private Vector2 referenceResolution = new(1920, 1080);
    [SerializeField] private Vector2 roleAnchor = new(0.5f, 0.22f);
    [SerializeField] private Vector2 finalAnchor = new(0.5f, 0.5f);
    [SerializeField, Min(1)] private float roleFontSize = 46;
    [SerializeField, Min(1)] private float finalFontSize = 100;
    [SerializeField] private Color scoreColor = new(1f, 0.85f, 0.36f);
    [SerializeField] private Color finalColor = new(1f, 0.95f, 0.65f);
    [SerializeField, Range(0, 0.3f)] private float finalFlashOpacity = 0.12f;

    [Header("Fixed role order (omitted types are appended)")]
    [SerializeField] private Shape.ShapeType[] roleOrder =
        { Shape.ShapeType.Triangle, Shape.ShapeType.Star, Shape.ShapeType.SpiderWeb, Shape.ShapeType.Goat };
    [SerializeField] private Color triangleColor = new(0.15f, 0.85f, 1f);
    [SerializeField] private Color starColor = new(1f, 0.8f, 0.15f);
    [SerializeField] private Color spiderWebColor = new(0.75f, 0.4f, 1f);
    [SerializeField] private Color goatColor = new(1f, 0.45f, 0.15f);
    [SerializeField] private Color intersectionColor = new(0.4f, 1f, 0.8f);

    [Header("Timing (unscaled seconds)")]
    [SerializeField, Min(0)] private float openingDuration = 0.2f;
    [SerializeField, Min(0)] private float roleHoldDuration = 0.4f;
    [SerializeField, Min(0)] private float subtotalCountDuration = 0.32f;
    [SerializeField, Min(0)] private float roleGapDuration = 0.1f;
    [SerializeField, Min(0)] private float multiplierHoldDuration = 0.35f;
    [SerializeField, Min(0)] private float drumrollDuration = 0.9f;
    [SerializeField, Min(0)] private float finalHoldDuration = 0.65f;
    [SerializeField, Min(0)] private float scoreTransferDuration = 0.5f;
    [SerializeField, Min(0)] private float popDuration = 0.18f;
    [SerializeField, Min(1)] private float popScale = 1.22f;
    [SerializeField, Min(1)] private float finalPopScale = 1.4f;
    [SerializeField, Min(0)] private float drumrollShake = 5f;

    [Header("Board highlight (world units)")]
    [SerializeField, Range(0, 1)] private float backgroundLineBrightness = 0.28f;
    [SerializeField, Min(0.001f)] private float outlineWidth = 0.045f;
    [SerializeField, Range(0, 4)] private float glowStrength = 1.3f;
    [SerializeField, Min(0)] private float glowPulseSpeed = 9f;
    [SerializeField, Min(0.001f)] private float intersectionRadius = 0.12f;

    [Header("Optional audio clips")]
    [SerializeField] private AudioClip roleClip;
    [SerializeField] private AudioClip countClip;
    [SerializeField] private AudioClip drumrollClip;
    [SerializeField] private AudioClip finalClip;
    [SerializeField] private AudioClip transferClip;
    [SerializeField, Range(0, 1)] private float volume = 0.7f;

    [Header("Role symbol")]
    [SerializeField] private Canvas presentationCanvas;
    [SerializeField] private TMP_Text roleLabel;
    [SerializeField] private Image roleSymbol;
    [SerializeField] private Sprite triangleSymbol, starSymbol, spiderWebSymbol, goatSymbol;
    [SerializeField, Range(0, 1)] private float symbolStartScale = 0.85f;
    [SerializeField, Min(0)] private float symbolEnterDuration = 0.15f;
    [SerializeField, Min(0)] private float symbolExitDuration = 0.10f;

    [Header("Lower role display")]
    [SerializeField] private TMP_Text rolePoints;
    [SerializeField, Min(0)] private float nameFadeDuration = 0.16f;
    [SerializeField, Range(0, 1)] private float pointsStartScale = 0.72f;
    [SerializeField, Min(1)] private float pointsPeakScale = 1.12f;
    [SerializeField, Min(0)] private float symbolSettleDuration = 0.20f;
    [SerializeField, Range(0, 1)] private float symbolRestOpacity = 0.65f;

    [Header("Role sparks (canvas units)")]
    [SerializeField] private Sprite sparkSprite;
    [SerializeField] private Color sparkColor = new(1f, 0.94f, 0.78f, 0.85f);
    [SerializeField, Range(0, 16)] private int sparkCount = 7;
    [SerializeField, Min(0)] private float sparkLifetime = 0.32f;
    [SerializeField, Min(0)] private float sparkTravel = 46f;
    [SerializeField, Min(0)] private float sparkSpeed = 220f;
    [SerializeField] private Vector2 sparkOriginOffset;
    [SerializeField] private Vector2 sparkSpawnRadii = new(78f, 32f);

    [Header("Multiplier circle pulse")]
    [SerializeField] private SpriteRenderer magicCircle;
    [SerializeField, Min(1)] private float circlePeakScale = 1.045f;
    [SerializeField, Min(0)] private float circleBrightnessBoost = 0.28f;
    [SerializeField, Min(0)] private float circlePulseDuration = 0.20f;

    [Header("Score plates and seals")]
    [SerializeField] private bool showRolePlate = true;
    [SerializeField] private bool showFinalFrame = true;
    [SerializeField] private bool showOrnaments = true;
    [SerializeField] private Color plateColor = new(0.025f, 0.03f, 0.065f, 0.90f);
    [SerializeField] private Vector2 rolePlateSize = new(620, 252);
    [Tooltip("Minimum space on each side of the text, in canvas units.")]
    [SerializeField] private Vector2 platePadding = new(56, 24);
    [SerializeField] private Color ornamentColor = new(1f, 0.85f, 0.55f, 0.80f);
    [SerializeField, Range(0, 1)] private float frameOpacity = 0.90f;
    [SerializeField] private Vector2 finalFrameSize = new(680, 232);

    private ScorePlate rolePlate, finalFrame;
    private Color rolePointsColor;
    private Image[] sparks = Array.Empty<Image>();
    private MaterialPropertyBlock pulseTint;
    private MaterialPropertyBlock originalTint;
    private static readonly int TintId = Shader.PropertyToID("_Color");
    private Vector3 circleBaseScale;
    private Color circleBaseTint;
    private bool pulsing;
    private int burstIndex;

    private Vector3 pointsBaseScale;
    private Vector3 symbolBaseScale;
    private float roleElapsed;
    private GameObject uiRoot;
    private TMP_Text detail, final;
    private Image flash;
    private ScoreBoardHighlight board;
    private AudioSource effects, drum;
    private bool cancelled;
    private float nextTick;
    public bool IsPlaying { get; private set; }
    public int DisplayedSubtotal { get; private set; }
    public Shape.ShapeType? ActiveRole { get; private set; }
    public string Phase { get; private set; } = "Idle";

    private void Awake()
    {
        if (roleSymbol != null) symbolBaseScale = roleSymbol.rectTransform.localScale;
        if (presentationCanvas != null) presentationCanvas.gameObject.SetActive(false);
    }

    public void Begin()
    {
        cancelled = false;
        IsPlaying = true;
        EnsureUI();
        uiRoot.SetActive(true);
        HideSymbol();
        rolePlate.Hide();
        finalFrame.Hide();
        detail.canvasRenderer.SetAlpha(1f);
        detail.fontSize = roleFontSize;
        detail.rectTransform.anchoredPosition = Vector2.zero;
        roleLabel.text = rolePoints.text = string.Empty;
        DisplayedSubtotal = 0;
        detail.text = "ラウンド終了";
        detail.rectTransform.anchorMin = detail.rectTransform.anchorMax = roleAnchor;
        detail.rectTransform.localScale = Vector3.one;
        final.text = string.Empty;
        final.rectTransform.localScale = Vector3.one;
        final.rectTransform.anchoredPosition = Vector2.zero;
        flash.color = Color.clear;
        Phase = "WaitingForShapes";
    }

    public IEnumerator Play(RoundScoreResult result, Action commit, Action<int> showCurrentScore)
    {
        if (uiRoot == null || !IsPlaying) Begin();
        board ??= gameObject.AddComponent<ScoreBoardHighlight>();
        board.Begin(backgroundLineBrightness);
        yield return Animate(openingDuration, _ => { });
        int running = 0;
        foreach (RoundScoreResult.Group group in result.InOrder(roleOrder))
        {
            if (cancelled) yield break;
            Phase = "Role";
            ActiveRole = group.Type;
            detail.text = string.Empty;
            board.Show(group.Paths, ColorFor(group.Type), outlineWidth, glowStrength, glowPulseSpeed);
            roleLabel.color = Color.Lerp(ColorFor(group.Type), Color.white, 0.55f);
            roleLabel.text = $"{group.Name} \u00D7{group.Count}";
            rolePoints.text = $"+{group.Points:N0}";
            Vector3 amountPosition = rolePoints.rectTransform.localPosition;
            Vector3 namePosition = roleLabel.rectTransform.localPosition;
            Vector2 amountHalf = Vector2.Scale(rolePoints.GetPreferredValues(), pointsBaseScale) * (pointsPeakScale * 0.5f);
            Vector2 nameHalf = Vector2.Scale(roleLabel.GetPreferredValues(), roleLabel.rectTransform.localScale) * 0.5f;
            Vector2 bottomLeft = Vector2.Min((Vector2)amountPosition - amountHalf, (Vector2)namePosition - nameHalf);
            Vector2 topRight = Vector2.Max((Vector2)amountPosition + amountHalf, (Vector2)namePosition + nameHalf);
            rolePlate.Rect.localPosition = (bottomLeft + topRight) * 0.5f;
            Vector2 roleSize = Vector2.Max(rolePlateSize, topRight - bottomLeft + 2f * Vector2.Max(Vector2.zero, platePadding));
            rolePlate.Show(roleSize, plateColor, ornamentColor, showRolePlate, showOrnaments);
            PrepareSparks();
            ShowSymbol(group.Type);
            Sound(roleClip);
            yield return Animate(popDuration, _ => { });
            yield return Animate(roleHoldDuration, _ => { });
            yield return Count(running, running + group.Points, subtotalCountDuration, SetSubtotal);
            running += group.Points;
            yield return Animate(popDuration, _ => { });
            board.ClearPaths();
            roleLabel.text = rolePoints.text = string.Empty;
            rolePlate.Hide();
            HideSparks();
            HideSymbol();
            ActiveRole = null;
            yield return Animate(roleGapDuration, _ => { });
        }

        if (cancelled) yield break;
        if (result.PointsPerIntersection > 0)
        {
            Phase = "Intersections";
            board.ShowIntersections(result.Intersections, intersectionColor, intersectionRadius,
                outlineWidth, glowStrength, glowPulseSpeed);
            detail.color = intersectionColor;
            detail.text = $"交点 ×{result.Intersections.Count}\n+{result.IntersectionPoints:N0}点" +
                    $"\n<size=55%>{SkillCatalog.Get(SkillTypeList.SkillType.IntersectionFever).Name}：1個につき{result.PointsPerIntersection}点</size>";
            yield return Pop(detail, popScale);
            yield return Animate(roleHoldDuration, _ => { });
            yield return Count(running, result.BaseScore, subtotalCountDuration, SetSubtotal);
            board.ClearPaths();
        }

        Phase = "Multiplier";
        final.text = $"+{result.BaseScore:N0}";
        final.color = scoreColor;
        string confirmedText = $"+{result.AwardedScore:N0}!";
        Vector2 finalContent = Vector2.Max(final.GetPreferredValues(), final.GetPreferredValues(confirmedText));
        Vector2 frameSize = Vector2.Max(finalFrameSize, finalContent * finalPopScale
            + 2f * (Vector2.Max(Vector2.zero, platePadding) + Vector2.one * drumrollShake));
        finalFrame.Rect.anchorMin = finalFrame.Rect.anchorMax = finalAnchor;
        finalFrame.Show(frameSize, plateColor, ornamentColor, showFinalFrame, showOrnaments);
        finalFrame.Reveal(0f, 0.78f);

        detail.rectTransform.anchorMin = detail.rectTransform.anchorMax = finalAnchor;
        detail.rectTransform.anchoredPosition = new Vector2(0, frameSize.y * 0.5f + 24f);
        detail.fontSize = roleFontSize * 0.72f;
        detail.color = finalColor;
        string factor = result.Multiplier.ToString("0.0###########################", CultureInfo.InvariantCulture);
        detail.text = $"\u00D7{factor}";
        BeginCirclePulse();
        yield return Animate(popDuration, t =>
        {
            finalFrame.Reveal(frameOpacity * t, Mathf.Lerp(0.78f, 1f, t));
            detail.canvasRenderer.SetAlpha(t);
            UpdateCirclePulse(t * popDuration);
        });
        yield return Animate(multiplierHoldDuration, t =>
        {
            detail.canvasRenderer.SetAlpha(1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 1f, t)));
            UpdateCirclePulse(popDuration + t * multiplierHoldDuration);
        });
        detail.text = string.Empty;
        EndCirclePulse();
        if (cancelled) yield break;
        Phase = "Drumroll";
        if (drumrollClip != null)
        {
            drum.clip = drumrollClip;
            drum.volume = volume;
            drum.loop = true;
            drum.Play();
        }
        final.color = scoreColor;
        yield return Animate(drumrollDuration, t =>
        {
            int value = Interpolate(result.BaseScore, result.AwardedScore, t * t);
            final.text = $"+{value:N0}";
            final.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(t * 170f), Mathf.Cos(t * 130f)) * drumrollShake * t;
            final.color = Color.Lerp(scoreColor, Color.white, t * t);
            Tick(t);
        });
        drum.Stop();
        if (cancelled) yield break;
        Phase = "Final";
        final.rectTransform.anchoredPosition = Vector2.zero;
        final.color = finalColor;
        final.text = confirmedText;
        SetSubtotal(result.AwardedScore);
        Sound(finalClip);
        yield return Animate(popDuration, t =>
        {
            finalFrame.Reveal(frameOpacity, 1f + 0.035f * Mathf.Sin(Mathf.PI * t));
            final.color = Color.Lerp(Color.white, finalColor, t);
            const float impact = 0.24f;
            float size = t < impact ? Mathf.SmoothStep(0.90f, finalPopScale, t / impact)
                : Mathf.SmoothStep(finalPopScale, 1f, (t - impact) / (1f - impact));
            final.rectTransform.localScale = Vector3.one * size;
            flash.color = new Color(finalColor.r, finalColor.g, finalColor.b, finalFlashOpacity * (1 - t));
        });
        flash.color = Color.clear;
        yield return Animate(finalHoldDuration, _ => { });
        if (cancelled) yield break;
        Phase = "Transfer";
        commit();
        Sound(transferClip);
        yield return Count(result.PreviousScore, result.PreviousScore + result.AwardedScore,
            scoreTransferDuration, showCurrentScore);
        Cleanup();
    }

    private IEnumerator Count(int from, int to, float duration, Action<int> show)
    {
        yield return Animate(duration, t => { show(Interpolate(from, to, 1f - (1f - t) * (1f - t))); if (from != to) Tick(t); });
    }

    // Decimal interpolation preserves the exact endpoint even beyond float's integer precision.
    private static int Interpolate(int from, int to, float t) => t >= 1 ? to :
        (int)(from + ((decimal)to - from) * (decimal)Mathf.Clamp01(t));

    private IEnumerator Pop(TMP_Text text, float size) => Animate(popDuration,
        t => text.rectTransform.localScale = Vector3.one * Mathf.Lerp(size, 1f, t));

    private IEnumerator Animate(float duration, Action<float> update)
    {
        // Use the existing role stages as the symbol's clock, including zero-length stages.
        float stageStart = roleElapsed;
        float elapsed = 0;
        while (!cancelled && elapsed < duration)
        {
            if (ActiveRole.HasValue) UpdateRoleDisplay(stageStart + elapsed);
            update(elapsed / duration);
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }
        if (!cancelled)
        {
            if (ActiveRole.HasValue)
            {
                roleElapsed = stageStart + duration;
                UpdateRoleDisplay(roleElapsed);
            }
            update(1f);
        }
    }

    private void ShowSymbol(Shape.ShapeType type)
    {
        roleElapsed = 0;
        if (roleSymbol == null)
        {
            UpdateRoleDisplay(0);
            return;
        }
        roleSymbol.sprite = type switch
        {
            Shape.ShapeType.Triangle => triangleSymbol,
            Shape.ShapeType.Star => starSymbol,
            Shape.ShapeType.SpiderWeb => spiderWebSymbol,
            Shape.ShapeType.Goat => goatSymbol,
            _ => null
        };
        roleSymbol.enabled = roleSymbol.sprite != null;
        UpdateRoleDisplay(0);
    }

    private void UpdateRoleDisplay(float elapsed)
    {
        UpdateSparks(elapsed);
        float duration = 2 * popDuration + roleHoldDuration + subtotalCountDuration;
        float fit = Mathf.Min(1f, duration / Mathf.Max(0.0001f, symbolEnterDuration + symbolExitDuration));
        float enter = symbolEnterDuration * fit;
        float exit = symbolExitDuration * fit;
        float progress = enter > 0 ? Mathf.Clamp01(elapsed / enter) : 1f;
        float fade = exit > 0 ? Mathf.Clamp01((duration - elapsed) / exit) : 1f;
        float nameFade = nameFadeDuration > 0 ? Mathf.Clamp01(elapsed / nameFadeDuration) : 1f;
        float reveal = popDuration > 0 ? Mathf.Clamp01(elapsed / popDuration) : 1f;
        rolePlate.Reveal(reveal * fade, Mathf.SmoothStep(0.70f, 1f, reveal));
        rolePoints.color = Color.Lerp(Color.white, rolePointsColor, reveal);
        roleLabel.canvasRenderer.SetAlpha(nameFade * fade);
        rolePoints.canvasRenderer.SetAlpha(fade);
        float pop = popDuration > 0 ? Mathf.Clamp01(elapsed / popDuration) : 1f;
        const float peak = 0.58f;
        float scale = pop < peak
            ? Mathf.SmoothStep(pointsStartScale, pointsPeakScale, pop / peak)
            : Mathf.SmoothStep(pointsPeakScale, 1f, (pop - peak) / (1f - peak));
        rolePoints.rectTransform.localScale = pointsBaseScale * scale;

        if (roleSymbol == null || !roleSymbol.enabled) return;
        float settle = symbolSettleDuration > 0 ? Mathf.Clamp01((elapsed - enter) / symbolSettleDuration)
            : (elapsed > enter ? 1f : 0f);
        roleSymbol.rectTransform.localScale = symbolBaseScale * Mathf.Lerp(symbolStartScale, 1f, progress);
        roleSymbol.canvasRenderer.SetAlpha(progress * Mathf.Lerp(1f, symbolRestOpacity, settle) * fade);
    }

    private void PrepareSparks()
    {
        burstIndex = (burstIndex + 1) % 32;
        if (sparkSprite == null || sparkCount <= sparks.Length || sparkLifetime <= 0f) return;
        int previous = sparks.Length;
        Array.Resize(ref sparks, sparkCount);
        for (int i = previous; i < sparks.Length; i++)
        {
            var obj = new GameObject("Role spark", typeof(RectTransform), typeof(Image));
            Image spark = obj.GetComponent<Image>();
            spark.rectTransform.SetParent(rolePoints.transform.parent, false);
            int behindText = Mathf.Min(roleLabel.transform.GetSiblingIndex(), rolePoints.transform.GetSiblingIndex());
            spark.rectTransform.SetSiblingIndex(behindText);
            spark.raycastTarget = false;
            spark.preserveAspect = true;
            sparks[i] = spark;
        }
    }

    private void UpdateSparks(float elapsed)
    {
        RectTransform origin = rolePoints.rectTransform;
        for (int i = 0; i < sparks.Length; i++)
        {
            Image spark = sparks[i];
            bool visible = i < sparkCount && elapsed < sparkLifetime && sparkSprite != null;
            spark.enabled = visible;
            if (!visible) continue;
            float t = elapsed / sparkLifetime;
            // Deterministic variation keeps cosmetic effects independent of gameplay RNG.
            float angle = (i / (float)sparkCount + burstIndex * 0.071f) * Mathf.PI * 2f;
            Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
            float variation = Mathf.Repeat(i * 0.618f + burstIndex * 0.13f, 1f);
            float distance = Mathf.Min(sparkTravel, sparkSpeed * elapsed * (1f - 0.4f * t)) * (0.8f + 0.2f * variation);
            Vector2 offset = sparkOriginOffset + Vector2.Scale(direction, sparkSpawnRadii) + direction * distance;
            spark.rectTransform.localPosition = origin.localPosition + (Vector3)offset;
            spark.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(20f, 28f, variation) * (1f - 0.55f * t);
            spark.sprite = sparkSprite;
            Color tint = sparkColor;
            tint.a *= 1f - t * t;
            spark.color = tint;
        }
    }

    private void HideSparks()
    {
        foreach (Image spark in sparks)
            if (spark != null) spark.enabled = false;
    }

    private void BeginCirclePulse()
    {
        if (magicCircle == null || circlePulseDuration <= 0f) return;
        pulseTint ??= new MaterialPropertyBlock();
        originalTint ??= new MaterialPropertyBlock();
        magicCircle.GetPropertyBlock(originalTint);
        magicCircle.GetPropertyBlock(pulseTint);
        circleBaseTint = pulseTint.HasColor(TintId) ? pulseTint.GetColor(TintId) :
            magicCircle.sharedMaterial.GetColor(TintId);
        circleBaseScale = magicCircle.transform.localScale;
        pulsing = true;
    }

    private void UpdateCirclePulse(float elapsed)
    {
        if (!pulsing || magicCircle == null) return;
        float duration = Mathf.Min(circlePulseDuration, popDuration + multiplierHoldDuration);
        if (elapsed >= duration)
        {
            EndCirclePulse();
            return;
        }
        float wave = Mathf.Sin(Mathf.PI * elapsed / duration);
        magicCircle.transform.localScale = circleBaseScale * Mathf.Lerp(1f, circlePeakScale, wave);
        Color tint = circleBaseTint * (1f + circleBrightnessBoost * wave);
        tint.a = circleBaseTint.a;
        pulseTint.SetColor(TintId, tint);
        magicCircle.SetPropertyBlock(pulseTint);
    }

    private void EndCirclePulse()
    {
        if (!pulsing) return;
        pulsing = false;
        if (magicCircle == null) return;
        magicCircle.transform.localScale = circleBaseScale;
        magicCircle.SetPropertyBlock(originalTint.isEmpty ? null : originalTint);
    }

    private void HideSymbol()
    {
        if (roleSymbol == null) return;
        roleSymbol.enabled = false;
        roleSymbol.rectTransform.localScale = symbolBaseScale;
    }

    private void SetSubtotal(int value) => DisplayedSubtotal = value;
    private Color ColorFor(Shape.ShapeType type) => type switch
    {
        Shape.ShapeType.Triangle => triangleColor,
        Shape.ShapeType.Star => starColor,
        Shape.ShapeType.SpiderWeb => spiderWebColor,
        Shape.ShapeType.Goat => goatColor,
        _ => scoreColor
    };

    private void Sound(AudioClip clip)
    {
        if (clip == null || effects == null) return;
        effects.pitch = 1;
        effects.PlayOneShot(clip, volume);
    }
    private void Tick(float progress)
    {
        if (countClip == null || Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 0.055f;
        effects.pitch = Mathf.Lerp(0.95f, 1.4f, progress);
        effects.PlayOneShot(countClip, volume * 0.6f);
    }

    private void EnsureUI()
    {
        if (uiRoot != null) return;
        if (fontSource == null) fontSource = FindAnyObjectByType<UIManager>()?.StatusText;
        uiRoot = presentationCanvas != null ? presentationCanvas.gameObject :
            new GameObject("Round score presentation", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
        if (presentationCanvas == null) uiRoot.transform.SetParent(transform, false);
        Canvas canvas = uiRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = uiRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = referenceResolution;
        scaler.matchWidthOrHeight = 0.5f;
        var backdrop = new GameObject("Input blocker and flash", typeof(RectTransform), typeof(Image));
        backdrop.transform.SetParent(uiRoot.transform, false);
        backdrop.transform.SetAsFirstSibling();
        var rect = (RectTransform)backdrop.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        flash = backdrop.GetComponent<Image>();
        flash.color = Color.clear;
        flash.raycastTarget = true;
        if (roleLabel == null)
        {
            roleLabel = Label("Role name", roleAnchor, 34, new Vector2(1000, 55));
            roleLabel.rectTransform.anchoredPosition = new Vector2(0, 57);
        }
        if (rolePoints == null)
            rolePoints = Label("Role points", roleAnchor, 84, new Vector2(1200, 112));
        rolePointsColor = rolePoints.color;
        rolePlate = new ScorePlate("Role plate", rolePoints.transform.parent, false);
        rolePlate.Rect.SetSiblingIndex(1); // Immediately above the input blocker, behind the symbol.
        finalFrame = new ScorePlate("Final seal", uiRoot.transform, true);
        pointsBaseScale = rolePoints.rectTransform.localScale;
        // Use per-label material instances to keep a dark edge over bright board lines.
        foreach (var label in new[] { roleLabel, rolePoints })
        {
            label.outlineColor = new Color32(13, 17, 33, 255);
            label.outlineWidth = 0.15f;
        }
        detail = Label("Round details", roleAnchor, roleFontSize, new Vector2(1400, 210));
        final = Label("Final award", finalAnchor, finalFontSize, new Vector2(1500, 180));
        if (finalFont != null)
        {
            final.font = finalFont;
            final.fontSharedMaterial = finalFont.material;
        }
        effects = gameObject.AddComponent<AudioSource>();
        effects.playOnAwake = false;
        effects.spatialBlend = 0;
        drum = gameObject.AddComponent<AudioSource>();
        drum.playOnAwake = false;
        drum.spatialBlend = 0;
    }

    private TMP_Text Label(string name, Vector2 anchor, float size, Vector2 bounds)
    {
        var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        obj.transform.SetParent(uiRoot.transform, false);
        var text = obj.GetComponent<TextMeshProUGUI>();
        ConfigureLabel(text, size);
        text.rectTransform.anchorMin = text.rectTransform.anchorMax = anchor;
        text.rectTransform.sizeDelta = bounds;
        return text;
    }

    private void ConfigureLabel(TMP_Text text, float size)
    {
        // Share existing font assets, without modifying their settings or materials.
        if (font != null) text.font = font;
        else if (fontSource != null)
        {
            text.font = fontSource.font;
            text.fontSharedMaterial = fontSource.fontSharedMaterial;
        }
        text.fontSize = size;
        text.color = scoreColor;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
    }

    public void Cleanup()
    {
        EndCirclePulse();
        HideSparks();
        HideSymbol();
        cancelled = true;
        IsPlaying = false;
        ActiveRole = null;
        Phase = "Idle";
        if (uiRoot != null) uiRoot.SetActive(false);
        if (board != null) board.Restore();
        if (drum != null) drum.Stop();
        if (effects != null) { effects.Stop(); effects.pitch = 1; }
    }

    private void OnDisable() => Cleanup();

    // One set of uGUI elements per presentation. The seal uses clipped corners and cardinal stamps.
    private sealed class ScorePlate
    {
        public readonly RectTransform Rect;
        private readonly CanvasGroup group;
        private readonly Image fill;
        private readonly ScorePlateCorners corners;
        private readonly Image[] edges;
        private readonly Image[] stamps;
        private readonly bool seal;

        public ScorePlate(string name, Transform parent, bool seal)
        {
            this.seal = seal;
            var root = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
            Rect = (RectTransform)root.transform;
            Rect.SetParent(parent, false);
            group = root.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            fill = Part("Tinted plate");
            if (seal) corners = fill.gameObject.AddComponent<ScorePlateCorners>();
            edges = new Image[seal ? 8 : 4];
            stamps = new Image[seal ? 4 : 2];
            for (int i = 0; i < edges.Length; i++) edges[i] = Part("Filigree line");
            for (int i = 0; i < stamps.Length; i++) stamps[i] = Part("Diamond stamp");
            Hide();
        }

        private Image Part(string name)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(Image));
            obj.transform.SetParent(Rect, false);
            var image = obj.GetComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        public void Show(Vector2 size, Color background, Color accent, bool visible, bool ornaments)
        {
            Rect.gameObject.SetActive(visible);
            if (!visible) return;
            Rect.sizeDelta = size;
            float x = size.x * 0.5f;
            float y = size.y * 0.5f;
            float cut = seal ? Mathf.Min(23f, y * 0.3f) : 0f;
            fill.rectTransform.sizeDelta = size;
            if (corners != null) corners.SetCut(cut);
            fill.color = background;
            for (int i = 0; i < edges.Length; i++)
            {
                Image edge = edges[i];
                // The final seal always has its outline. The role plate's rules are optional.
                edge.enabled = seal || ornaments;
                Vector2 start, end;
                if (seal)
                {
                    start = Corner(i, x, y, cut);
                    end = Corner((i + 1) % 8, x, y, cut);
                }
                else
                {
                    start = Corner(2 * i, x, y, 0f);
                    end = Corner(2 * ((i + 1) % 4), x, y, 0f);
                }
                Vector2 delta = end - start;
                edge.color = accent;
                edge.rectTransform.anchoredPosition = (start + end) * 0.5f;
                edge.rectTransform.sizeDelta = new Vector2(delta.magnitude, seal ? 2f : 1.5f);
                edge.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            }
            for (int i = 0; i < stamps.Length; i++)
            {
                Image stamp = stamps[i];
                stamp.enabled = ornaments;
                stamp.color = accent;
                stamp.rectTransform.anchoredPosition = i switch
                {
                    0 => Vector2.left * x, 1 => Vector2.right * x,
                    2 => Vector2.up * y, _ => Vector2.down * y
                };
                stamp.rectTransform.sizeDelta = Vector2.one * (seal ? 9f : 6f);
                stamp.rectTransform.localRotation = Quaternion.Euler(0, 0, 45f);
            }
        }

        public static Vector2 Corner(int i, float x, float y, float cut) => i switch
        {
            0 => new(-x + cut, y), 1 => new(x - cut, y), 2 => new(x, y - cut),
            3 => new(x, -y + cut), 4 => new(x - cut, -y), 5 => new(-x + cut, -y),
            6 => new(-x, -y + cut), _ => new(-x, y - cut)
        };

        public void Reveal(float alpha, float widthScale)
        {
            group.alpha = alpha;
            Rect.localScale = new Vector3(widthScale, 1f, 1f);
        }

        public void Hide() => Rect.gameObject.SetActive(false);
    }

    // Fill the same eight-sided outline as the seal, including its side panels.
    private sealed class ScorePlateCorners : BaseMeshEffect
    {
        private float cut;

        public void SetCut(float value)
        {
            cut = value;
            graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper mesh)
        {
            Rect rect = graphic.rectTransform.rect;
            mesh.Clear();
            for (int i = 0; i < 8; i++)
            {
                Vector2 point = rect.center + ScorePlate.Corner(i, rect.width / 2f, rect.height / 2f, cut);
                mesh.AddVert(point, graphic.color, Vector2.zero);
            }
            for (int i = 1; i < 7; i++) mesh.AddTriangle(0, i, i + 1);
        }
    }
}
