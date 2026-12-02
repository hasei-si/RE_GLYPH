using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using static SkillTypeList;

public class SkillSelect : MonoBehaviour
{
    [SerializeField] private GameObject skillSelectionPanel;
    [SerializeField] private RoundManager roundManager;
    [SerializeField] private MoveManager moveManager;
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private LineSelectionController lineSelection;
    [SerializeField] private NodePlacementController nodePlacement;
    [SerializeField] private NodeManager nodeManager;
    private int chaosStacks;
    private int lastChaosRound = -1;
    [SerializeField] private SkillOptionUI[] skillOptions = new SkillOptionUI[3];
    [SerializeField, Min(0)] private float cardConfirmDuration = 0.2f;
    [SerializeField] private TMP_Text remainingPicksText;
    [SerializeField] private BonusSkillPresentation bonusPresentation;
    private bool confirmingCard;
    private bool showingBonus;
    private int lastPickFrame = -1;
    private const int OfferCount = 3;
    private IReadOnlyList<SkillType> offeredSkills = Array.AsReadOnly(Array.Empty<SkillType>());
    public IReadOnlyList<SkillType> OfferedSkills => offeredSkills;

    private static SkillSelect activeSelection;
    private bool awaitingSelection;
    private bool awaitingTarget;
    private bool targetConsumesReward;
    public bool IsDebugSkillMode => nodeManager != null && nodeManager.IsDebugMode;
    public bool IsChoosingSkillTarget => awaitingTarget;
    public bool CanOpenDebugSkillList => !RoleBookUI.BlocksBoard && IsDebugSkillMode && roundManager != null &&
        !roundManager.IsGameEnded && !roundManager.IsResolvingScore && !awaitingTarget && !confirmingCard && !showingBonus &&
        !LineSelectionController.IsInputBlocked && !NodePlacementController.IsInputBlocked;
    public static bool IsSkillInteractionActive => activeSelection != null &&
        (activeSelection.awaitingSelection || activeSelection.awaitingTarget || activeSelection.showingBonus);

    private void Awake()
    {
        lineSelection ??= FindAnyObjectByType<LineSelectionController>();
        nodePlacement ??= FindAnyObjectByType<NodePlacementController>();
        nodeManager ??= FindAnyObjectByType<NodeManager>();
    }

    public void Select_Show(int clearedRound)
    {
        if (showingBonus || awaitingSelection || awaitingTarget || roundManager == null || roundManager.IsGameEnded ||
            roundManager.RemainingPicks == 0 || clearedRound != roundManager.Reward.Round) return;
        activeSelection = this;
        lineSelection?.CancelDebugSelection();
        if (roundManager.Reward.Bonus > 0 && bonusPresentation != null && Application.isPlaying)
        {
            showingBonus = true;
            StartCoroutine(ShowBonusThenOffer());
            return;
        }
        ShowOffer();
    }

    private IEnumerator ShowBonusThenOffer()
    {
        yield return bonusPresentation.Play(roundManager.Reward);
        showingBonus = false;
        ShowOffer();
    }

    private void ShowOffer()
    {
        awaitingSelection = true;
        if (remainingPicksText != null)
            remainingPicksText.text = $"残り選択回数：{roundManager.RemainingPicks} / {roundManager.Reward.Total}";
        SkillRarityRates rates = SkillRarityRates.ForRound(roundManager.Reward.Round, roundManager.FinalRoundNumber);
        offeredSkills = Array.AsReadOnly(SkillOfferSampler.Draw(
            SkillCatalog.AllTypes, OfferCount, skill => SkillCatalog.Get(skill).Rarity,
            rates, () => UnityEngine.Random.value, UnityEngine.Random.Range));
        for (int i = 0; i < skillOptions.Length; i++)
        {
            if (skillOptions[i] == null) continue;
            if (i < offeredSkills.Count)
            {
                SkillOptionUI option = skillOptions[i];
                option.Bind(offeredSkills[i], option.IsCard ? ChooseCard : ApplySkill);
            }
            else skillOptions[i].gameObject.SetActive(false);
        }
        skillSelectionPanel.SetActive(true);
        RefreshOptions();
    }

    private void Update()
    {
        if (!awaitingSelection || awaitingTarget || confirmingCard) return;
        bool allUnavailable = RefreshOptions();
        // A target controller still owns its release frame. Recheck on the following frame
        // before replacing a genuinely unusable hand through the same rarity sampler.
        if (allUnavailable && !LineSelectionController.IsInputBlocked && !NodePlacementController.IsInputBlocked &&
            !DebugSkillUI.IsListOpen && Application.isPlaying)
            ShowOffer();
    }

    private bool RefreshOptions()
    {
        int shown = 0, availableCount = 0;
        foreach (SkillOptionUI option in skillOptions)
        {
            if (option == null || !option.gameObject.activeSelf) continue;
            bool available = CanUseSkill(option.Skill, out string reason);
            shown++;
            if (available) availableCount++;
            option.SetAvailability(available, reason);
        }
        return shown > 0 && availableCount == 0;
    }

    private bool CanUseSkill(SkillType skill, out string reason)
    {
        reason = string.Empty;
        switch (skill)
        {
            case SkillType.AddMove: return moveManager != null;
            case SkillType.AddScore: return scoreManager != null;
            case SkillType.Gamble: return scoreManager != null;
            case SkillType.Contract: return scoreManager != null && roundManager != null;
            case SkillType.IntersectionFever: return scoreManager != null;
            case SkillType.Declutter:
                if (moveManager != null && lineSelection != null && lineSelection.CanBeginRemoval()) return true;
                reason = "削除できる線がありません";
                return false;
            case SkillType.Split:
                if (lineSelection != null && lineSelection.CanBeginSplit()) return true;
                reason = "選択できる線がありません";
                return false;
            case SkillType.Chaos:
                if (scoreManager == null) return false;
                if (nodeManager != null && nodeManager.CanRandomizeTwoNodes()) return true;
                reason = "位置を変更できるノードが2つ必要です";
                return false;
            case SkillType.LastStand:
                if (moveManager == null || scoreManager == null) return false;
                if (moveManager.MovesPerRound > 1) return true;
                reason = "移動回数が1回のため選択できません";
                return false;
            case SkillType.AddNode:
            case SkillType.ThreePoints:
                if (nodePlacement != null && nodePlacement.CanBeginPlacement()) return true;
                reason = "現在はノードを追加できません";
                return false;
            case SkillType.AddLine:
                if (lineSelection != null && lineSelection.CanBeginSelection()) return true;
                reason = "現在は線を追加できません";
                return false;
            default:
                reason = "このスキルは使用できません";
                return false;
        }
    }

    private bool IsOffered(SkillType skill)
    {
        foreach (SkillType offered in offeredSkills)
            if (offered == skill) return true;
        return false;
    }

    private void OnEnable()
    {
        if (roundManager != null)
        {
            roundManager.RoundCleared += Select_Show;
            roundManager.RoundStarted += ApplyRoundStartSkills;
        }
        if (awaitingSelection || awaitingTarget || showingBonus) activeSelection = this;
        if (showingBonus) StartCoroutine(ShowBonusThenOffer());
    }

    private void OnDisable()
    {
        if (showingBonus)
        {
            StopAllCoroutines();
            bonusPresentation.Hide();
        }
        if (confirmingCard)
        {
            StopAllCoroutines();
            confirmingCard = false;
            foreach (var option in skillOptions) option?.ResetChoice();
        }
        if (roundManager != null)
        {
            roundManager.RoundCleared -= Select_Show;
            roundManager.RoundStarted -= ApplyRoundStartSkills;
        }
        if (activeSelection == this) activeSelection = null;
    }

    public void SelectAddMove()
    {
        ApplySkill(SkillType.AddMove);
    }

    public void SelectAddScore()
    {
        ApplySkill(SkillType.AddScore);
    }

    public void SelectAddLine()
    {
        ApplySkill(SkillType.AddLine);
    }

    public void ApplySkill(SkillType skill)
    {
        // Normal rewards still require a committed choice from the unchanged random offer.
        if (!awaitingSelection || awaitingTarget || roundManager == null || roundManager.IsGameEnded || roundManager.IsResolvingScore) return;
        if (confirmingCard || PickedThisFrame || DebugSkillUI.IsListOpen || !IsOffered(skill)) return;
        TryAcquireSkill(skill, true);
    }

    private void ChooseCard(SkillType skill)
    {
        if (confirmingCard || PickedThisFrame || !awaitingSelection || awaitingTarget || DebugSkillUI.IsListOpen ||
            !IsOffered(skill) || !CanUseSkill(skill, out _)) return;
        StartCoroutine(ConfirmCard(skill));
    }

    private IEnumerator ConfirmCard(SkillType skill)
    {
        confirmingCard = true;
        for (float elapsed = 0; elapsed < cardConfirmDuration; elapsed += Time.unscaledDeltaTime)
        {
            foreach (var option in skillOptions)
                if (option != null && option.gameObject.activeSelf)
                    option.ShowChoice(option.Skill == skill, elapsed / cardConfirmDuration);
            yield return null;
        }
        confirmingCard = false;
        ApplySkill(skill);
        if (awaitingSelection)
        {
            foreach (var option in skillOptions) option?.ResetChoice();
            RefreshOptions();
        }
    }

    public bool CanAcquireDebugSkill(SkillType skill, out string reason)
    {
        reason = string.Empty;
        if (!IsDebugSkillMode) { reason = "デバッグモードが無効です"; return false; }
        if (!CanOpenDebugSkillList) { reason = "対象選択中、またはゲームが終了しています"; return false; }
        return CanUseSkill(skill, out reason);
    }

    public bool TryAcquireDebugSkill(SkillType skill)
    {
        if (!CanAcquireDebugSkill(skill, out _)) return false;
        return TryAcquireSkill(skill, false);
    }

    private bool PickedThisFrame => Application.isPlaying && lastPickFrame == Time.frameCount;

    // Normal and debug acquisitions share the same effect and target controllers.
    private bool TryAcquireSkill(SkillType skill, bool consumesReward)
    {
        if (!CanUseSkill(skill, out _)) return false;
        if (skill is SkillType.AddNode or SkillType.ThreePoints or SkillType.AddLine or SkillType.Declutter or SkillType.Split)
        {
            bool started = skill switch
            {
                SkillType.AddNode => nodePlacement.BeginPlacement(CompleteTargetedSkill),
                SkillType.ThreePoints => nodePlacement.BeginPlacement(CompleteTargetedSkill, 3),
                SkillType.AddLine => lineSelection.BeginSelection(false, CompleteTargetedSkill),
                SkillType.Declutter => lineSelection.BeginRemoval(CompleteDeclutter),
                SkillType.Split => lineSelection.BeginSplit(CompleteTargetedSkill),
                _ => false
            };
            if (!started) return false;
            activeSelection = this;
            if (consumesReward) awaitingSelection = false;
            awaitingTarget = true;
            targetConsumesReward = consumesReward;
            skillSelectionPanel.SetActive(false);
            return true;
        }

        switch (skill)
        {
            case SkillType.Gamble:
                scoreManager.AddGamble();
                break;
            case SkillType.Contract:
                roundManager.ApplyContractTarget();
                scoreManager.MultiplyRoundScore(2f, SkillCatalog.Get(skill).Name);
                break;
            case SkillType.IntersectionFever:
                scoreManager.AddIntersectionFever();
                break;
            case SkillType.Chaos:
                chaosStacks++;
                scoreManager.MultiplyRoundScore(1.8f, SkillCatalog.Get(skill).Name);
                break;
            case SkillType.LastStand:
                moveManager.AddMovesPerRound(-1);
                scoreManager.MultiplyRoundScore(1.5f, SkillCatalog.Get(skill).Name);
                break;
            case SkillType.AddMove:
                moveManager.AddMovesPerRound(1);
                break;
            case SkillType.AddScore:
                scoreManager.AddScore(100, SkillCatalog.Get(skill).Name);
                break;
            default:
                return false;
        }
        if (consumesReward)
        {
            awaitingSelection = false;
            skillSelectionPanel.SetActive(false);
            CompleteRewardPick();
        }
        return true;
    }

    private void ApplyRoundStartSkills(int round)
    {
        if (chaosStacks == 0 || nodeManager == null || roundManager.IsGameEnded ||
            round != roundManager.CurrentRound || lastChaosRound == round) return;
        lastChaosRound = round;
        // Each acquisition applies its position change once per round.
        for (int i = 0; i < chaosStacks; i++) nodeManager.RandomizeTwoNodePositions();
    }

    private void CompleteDeclutter()
    {
        if (!awaitingTarget) return;
        moveManager.AddMovesForNextRound(2);
        CompleteTargetedSkill();
    }

    private void CompleteTargetedSkill()
    {
        if (!awaitingTarget) return;
        awaitingTarget = false;
        bool consumesReward = targetConsumesReward;
        targetConsumesReward = false;
        if (consumesReward) CompleteRewardPick();
        else if (awaitingSelection) skillSelectionPanel.SetActive(true);
    }

    private void CompleteRewardPick()
    {
        lastPickFrame = Time.frameCount;
        roundManager.CompleteRewardPick();
        if (roundManager.RemainingPicks > 0) ShowOffer();
    }
}
