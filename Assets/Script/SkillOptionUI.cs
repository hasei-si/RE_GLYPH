using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static SkillTypeList;

/// <summary>One reusable slot; its label and click always refer to the same offered skill.</summary>
public class SkillOptionUI : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    [SerializeField] private Button button;
    [SerializeField] private TMP_Text label;
    [SerializeField] private TMP_Text rarityLabel, description;
    [SerializeField] private Image symbol, face;
    [SerializeField] private CanvasGroup cardGroup;
    [SerializeField] private Sprite normalSeal, rareSeal, srSeal, specialSeal;
    [SerializeField] private Color normalAccent = new(0.84f, 0.87f, 0.96f);
    [SerializeField] private Color rareAccent = new(0.45f, 0.93f, 1f);
    [SerializeField] private Color srAccent = new(0.79f, 0.61f, 1f);
    [SerializeField] private Color specialAccent = new(1f, 0.83f, 0.43f);
    [SerializeField, Min(1)] private float hoverScale = 1.035f;
    private Color accent, baseFace;
    private Vector3 baseScale;
    private bool hovered, confirming;
    private float hover;
    public bool IsCard => cardGroup != null;
    private Action<SkillType> selected;
    private string displayText;
    public SkillType Skill { get; private set; }

    public void Bind(SkillType skill, Action<SkillType> onSelected)
    {
        Skill = skill;
        selected = onSelected;
        SkillCatalog.Definition definition = SkillCatalog.Get(skill);
        if (IsCard)
        {
            (accent, symbol.sprite, rarityLabel.text) = definition.Rarity switch
            {
                SkillRarity.Rare => (rareAccent, rareSeal, "Rare"),
                SkillRarity.SuperRare => (srAccent, srSeal, "SR"),
                SkillRarity.Special => (specialAccent, specialSeal, "Special"),
                _ => (normalAccent, normalSeal, "Normal")
            };
            label.text = definition.Name;
            rarityLabel.color = accent;
            displayText = definition.Description;
            description.text = displayText;
        }
        else
        {
            displayText = $"<b>{definition.Name}</b>";
            if (definition.Rarity >= SkillRarity.Rare && !string.IsNullOrWhiteSpace(definition.Description))
                displayText += $"\n<size=60%>{definition.Description}</size>";
        }
        button.onClick.RemoveListener(Choose);
        button.onClick.AddListener(Choose);
        gameObject.SetActive(true);
    }

    public void SetAvailability(bool available, string reason)
    {
        if (confirming) return;
        button.interactable = available;
        buttonWasAvailable = available;
        if (IsCard) cardGroup.alpha = available ? 1f : 0.65f;
        string text = available || string.IsNullOrEmpty(reason)
            ? displayText : $"{displayText}\n<size={(IsCard ? 85 : 45)}%>{reason}</size>";
        TMP_Text target = IsCard ? description : label;
        if (target.text != text) target.text = text;
    }

    private void Awake()
    {
        baseScale = transform.localScale;
        if (IsCard) baseFace = face.color;
    }

    public void OnPointerEnter(PointerEventData data) => hovered = true;
    public void OnPointerExit(PointerEventData data) => hovered = false;

    private void Update()
    {
        if (!IsCard || confirming) return;
        hover = Mathf.MoveTowards(hover, hovered && button.interactable ? 1f : 0f, Time.unscaledDeltaTime * 9f);
        transform.localScale = baseScale * Mathf.Lerp(1f, hoverScale, hover);
        button.image.color = Color.Lerp(accent * new Color(0.68f, 0.68f, 0.68f, 1), Color.white, hover * 0.75f);
        symbol.color = Color.Lerp(accent, Color.white, hover * 0.65f);
    }

    public void ShowChoice(bool picked, float progress)
    {
        if (!IsCard) return;
        confirming = true;
        button.interactable = false;
        if (picked)
        {
            float pulse = Mathf.Sin(progress * Mathf.PI);
            face.color = Color.Lerp(baseFace, accent, pulse * 0.48f);
            symbol.color = Color.Lerp(accent, Color.white, pulse);
        }
        else cardGroup.alpha = Mathf.Lerp(1f, 0.18f, progress) * (buttonWasAvailable ? 1f : 0.65f);
    }

    private bool buttonWasAvailable;

    public void ResetChoice()
    {
        confirming = hovered = false;
        hover = 0f;
        if (!IsCard) return;
        transform.localScale = baseScale;
        face.color = baseFace;
        cardGroup.alpha = 1f;
    }

    private void OnDisable() => ResetChoice();

    private void Choose()
    {
        if (button.interactable) selected?.Invoke(Skill);
    }

    private void OnDestroy()
    {
        if (button != null) button.onClick.RemoveListener(Choose);
    }
}
