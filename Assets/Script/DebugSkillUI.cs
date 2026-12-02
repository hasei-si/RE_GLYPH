using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static SkillTypeList;

/// <summary>A catalog-driven debug menu using NodeManager's existing debug flag.</summary>
public class DebugSkillUI : MonoBehaviour
{
    [SerializeField] private SkillSelect skills;
    [SerializeField] private Canvas canvas;
    [SerializeField] private TMP_FontAsset font;
    private static DebugSkillUI active;
    private static int releaseFrame = -1;
    private RectTransform root;
    private GameObject overlay;
    private Button openButton;
    private TMP_Text message;
    private ScrollRect scroll;
    private bool listOpen;
    private readonly List<Row> rows = new();

    private sealed class Row
    {
        public SkillType Skill;
        public Button Button;
        public TMP_Text Label;
    }

    public static bool IsListOpen => active != null && active.listOpen;

    public static bool IsInputBlocked => releaseFrame == Time.frameCount ||
        (active != null && active.isActiveAndEnabled &&
            (active.listOpen || active.IsPointerOverOpenButton()));

    private void Awake()
    {
        skills ??= GetComponent<SkillSelect>();
        if (canvas == null) canvas = FindAnyObjectByType<Canvas>();
    }

    private void Update()
    {
        bool debug = skills != null && skills.IsDebugSkillMode;
        if (!debug)
        {
            HideInterface();
            return;
        }
        if (root == null)
        {
            if (canvas == null) return;
            BuildInterface();
        }
        active = this;
        root.gameObject.SetActive(true);
        bool canOpen = skills.CanOpenDebugSkillList;
        openButton.interactable = canOpen;
        openButton.gameObject.SetActive(!skills.IsChoosingSkillTarget);
        if (listOpen && !canOpen) CloseList();
        if (listOpen)
        {
            RefreshRows();
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) CloseList();
        }
    }

    public void OpenList()
    {
        if (skills == null || !skills.CanOpenDebugSkillList) return;
        if (root == null)
        {
            if (canvas == null) return;
            BuildInterface();
        }
        active = this;
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        listOpen = true;
        overlay.SetActive(true);
        message.text = "何度でも取得できます。移動回数の変更・ラウンド開始時の効果は次ラウンドから反映されます。";
        RefreshRows();
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 1;
    }

    public void CloseList()
    {
        if (listOpen) releaseFrame = Time.frameCount;
        listOpen = false;
        if (overlay != null) overlay.SetActive(false);
    }

    private void Acquire(SkillType skill)
    {
        if (!skills.TryAcquireDebugSkill(skill))
        {
            skills.CanAcquireDebugSkill(skill, out string reason);
            message.text = string.IsNullOrEmpty(reason) ? "現在は取得できません。" : reason;
            RefreshRows();
            return;
        }
        if (skills.IsChoosingSkillTarget) CloseList();
        else
        {
            message.text = SkillCatalog.Get(skill).Name + " を取得しました。";
            RefreshRows();
        }
    }

    private void RefreshRows()
    {
        foreach (Row row in rows)
        {
            SkillCatalog.Definition definition = SkillCatalog.Get(row.Skill);
            bool available = skills.CanAcquireDebugSkill(row.Skill, out string reason);
            row.Button.interactable = available;
            row.Label.text = definition.Name + "  [" + RarityName(definition.Rarity) + "]" +
                (available ? string.Empty : "\n<size=70%>" +
                    (string.IsNullOrEmpty(reason) ? "現在は取得できません" : reason) + "</size>");
        }
    }

    private static string RarityName(SkillRarity rarity) => rarity switch
    {
        SkillRarity.Normal => "ノーマル",
        SkillRarity.Rare => "レア",
        SkillRarity.SuperRare => "スーパーレア",
        SkillRarity.Special => "スペシャル",
        _ => rarity.ToString()
    };

    private bool IsPointerOverOpenButton()
    {
        if (openButton == null || !openButton.gameObject.activeInHierarchy || Mouse.current == null) return false;
        return RectTransformUtility.RectangleContainsScreenPoint(
            (RectTransform)openButton.transform, Mouse.current.position.ReadValue(),
            canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera);
    }

    private void BuildInterface()
    {
        root = Rect("Debug skill interface", canvas.transform);
        Stretch(root, Vector2.zero, Vector2.zero);
        openButton = MakeButton("Open skills", root, "スキル一覧（デバッグ）", OpenList);
        RectTransform openRect = (RectTransform)openButton.transform;
        openRect.anchorMin = openRect.anchorMax = openRect.pivot = Vector2.one;
        openRect.sizeDelta = new Vector2(360, 72);
        openRect.anchoredPosition = new Vector2(-24, -24);

        RectTransform backdrop = Rect("Skill list overlay", root);
        overlay = backdrop.gameObject;
        Stretch(backdrop, Vector2.zero, Vector2.zero);
        backdrop.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.7f);

        RectTransform panel = Rect("Panel", backdrop);
        panel.anchorMin = new Vector2(0.18f, 0.1f);
        panel.anchorMax = new Vector2(0.82f, 0.9f);
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        panel.gameObject.AddComponent<Image>().color = new Color(0.12f, 0.13f, 0.18f, 1);
        TMP_Text title = Label("Title", panel, "デバッグ：スキル取得", 34);
        RectTransform titleRect = (RectTransform)title.transform;
        titleRect.anchorMin = new Vector2(0, 1);
        titleRect.anchorMax = new Vector2(1, 1);
        titleRect.pivot = new Vector2(0.5f, 1);
        titleRect.sizeDelta = new Vector2(-228, 60);
        titleRect.anchoredPosition = new Vector2(-86, -20);
        Button close = MakeButton("Close", panel, "閉じる", CloseList);
        RectTransform closeRect = (RectTransform)close.transform;
        closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = Vector2.one;
        closeRect.sizeDelta = new Vector2(150, 60);
        closeRect.anchoredPosition = new Vector2(-24, -20);

        message = Label("Message", panel, string.Empty, 24);
        RectTransform messageRect = (RectTransform)message.transform;
        messageRect.anchorMin = new Vector2(0, 0);
        messageRect.anchorMax = new Vector2(1, 0);
        messageRect.pivot = new Vector2(0.5f, 0);
        messageRect.sizeDelta = new Vector2(-56, 86);
        messageRect.anchoredPosition = new Vector2(0, 12);

        RectTransform scrollArea = Rect("Skill scroll view", panel);
        Stretch(scrollArea, new Vector2(28, 110), new Vector2(-28, -100));
        scrollArea.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.09f, 0.13f, 1);
        scroll = scrollArea.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45;
        RectTransform viewport = Rect("Viewport", scrollArea);
        Stretch(viewport, Vector2.zero, new Vector2(-24, 0));
        viewport.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.01f);
        viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform content = Rect("Content", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(8, 8, 8, 8);
        layout.spacing = 10;
        layout.childControlHeight = layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = content;

        RectTransform barRect = Rect("Scrollbar", scrollArea);
        barRect.anchorMin = new Vector2(1, 0);
        barRect.anchorMax = new Vector2(1, 1);
        barRect.pivot = new Vector2(1, 0.5f);
        barRect.sizeDelta = new Vector2(18, 0);
        barRect.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.22f, 0.28f);
        RectTransform handle = Rect("Handle", barRect);
        Stretch(handle, Vector2.zero, Vector2.zero);
        Image handleImage = handle.gameObject.AddComponent<Image>();
        handleImage.color = new Color(0.65f, 0.7f, 0.8f);
        Scrollbar scrollbar = barRect.gameObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handleImage;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scroll.verticalScrollbar = scrollbar;

        foreach (SkillType skill in SkillCatalog.AllTypes)
        {
            RectTransform row = Rect(skill.ToString(), content);
            row.gameObject.AddComponent<Image>().color = new Color(0.2f, 0.22f, 0.29f);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 110;
            TMP_Text label = Label("Skill name and rarity", row, string.Empty, 28);
            Stretch((RectTransform)label.transform, new Vector2(20, 8), new Vector2(-170, -8));
            SkillType captured = skill;
            Button acquire = MakeButton("Acquire", row, "取得", () => Acquire(captured));
            RectTransform acquireRect = (RectTransform)acquire.transform;
            acquireRect.anchorMin = acquireRect.anchorMax = new Vector2(1, 0.5f);
            acquireRect.pivot = new Vector2(1, 0.5f);
            acquireRect.sizeDelta = new Vector2(130, 70);
            acquireRect.anchoredPosition = new Vector2(-16, 0);
            rows.Add(new Row { Skill = skill, Button = acquire, Label = label });
        }
        overlay.SetActive(false);
    }

    private TMP_Text Label(string name, Transform parent, string text, float size)
    {
        RectTransform rect = Rect(name, parent);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) label.font = font;
        label.text = text;
        label.fontSize = size;
        label.color = Color.white;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.raycastTarget = false;
        return label;
    }

    private Button MakeButton(string name, Transform parent, string text, UnityEngine.Events.UnityAction click)
    {
        RectTransform rect = Rect(name, parent);
        Image background = rect.gameObject.AddComponent<Image>();
        background.color = new Color(0.25f, 0.34f, 0.48f);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(click);
        TMP_Text label = Label("Label", rect, text, 26);
        label.alignment = TextAlignmentOptions.Center;
        Stretch((RectTransform)label.transform, new Vector2(8, 4), new Vector2(-8, -4));
        return button;
    }

    private static RectTransform Rect(string name, Transform parent)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }

    private void HideInterface()
    {
        CloseList();
        if (root != null && root.gameObject.activeSelf)
        {
            releaseFrame = Time.frameCount;
            root.gameObject.SetActive(false);
        }
    }

    private void OnDisable() => HideInterface();

    private void OnDestroy()
    {
        if (active == this) active = null;
        if (root != null) Destroy(root.gameObject);
    }
}