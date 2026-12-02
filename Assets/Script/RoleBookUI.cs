using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class RoleBookUI : MonoBehaviour
{
    [Serializable]
    private sealed class Entry
    {
        public Shape.ShapeType role;
        [TextArea] public string description;
        public List<Sprite> examples = new();
        public Button tab;
    }

    [SerializeField] private Entry[] roles;
    [SerializeField] private Color selectedColor;
    [SerializeField] private RoundManager rounds;
    [SerializeField] private Button openButton, closeButton, closePreview;
    [SerializeField] private GameObject overlay, preview;
    [SerializeField] private TMP_Text roleName, points, description, emptyMessage;
    [SerializeField] private ScrollRect gallery;
    [SerializeField] private GridLayoutGroup grid;
    [SerializeField] private Button thumbnail;
    [SerializeField] private Image enlargedImage;

    private static RoleBookUI active;
    private int releaseFrame = -1;
    private Color[] tabColors;
    private readonly List<Button> thumbnails = new();

    public static bool BlocksBoard => active != null &&
        (active.overlay.activeSelf || active.releaseFrame == Time.frameCount);

    // Test the rect on press, before Button.onClick (which runs on release).
    public static bool BlocksBoardPress => BlocksBoard || (active != null &&
        active.openButton.gameObject.activeInHierarchy && active.CanOpen &&
        Mouse.current != null && RectTransformUtility.RectangleContainsScreenPoint(
            (RectTransform)active.openButton.transform, Mouse.current.position.ReadValue(), null));

    private bool CanOpen => rounds != null && !rounds.IsGameEnded && !rounds.IsResolvingScore &&
        !SkillSelect.IsSkillInteractionActive && !DebugSkillUI.IsListOpen &&
        !LineSelectionController.IsInputBlocked && !NodePlacementController.IsInputBlocked;

    private void Awake()
    {
        overlay.SetActive(false);
        preview.SetActive(false);
        thumbnail.gameObject.SetActive(false);
        openButton.onClick.AddListener(Open);
        closeButton.onClick.AddListener(Back);
        closePreview.onClick.AddListener(Back);
        tabColors = new Color[roles.Length];
        for (int i = 0; i < roles.Length; i++)
        {
            int index = i;
            var entry = roles[i];
            entry.tab.GetComponentInChildren<TMP_Text>().text = ScoreManager.NameFor(entry.role);
            tabColors[i] = entry.tab.image.color;
            entry.tab.onClick.AddListener(() => SelectRole(index));
        }
    }

    private void OnEnable() => active = this;

    private void OnDisable()
    {
        if (active == this) active = null;
    }

    private void Update()
    {
        bool available = CanOpen;
        openButton.gameObject.SetActive(available && !overlay.activeSelf);
        if (!overlay.activeSelf) return;
        if (!available) CloseBook();
        else if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Back();
    }

    private void Open()
    {
        if (!CanOpen || overlay.activeSelf) return;
        openButton.gameObject.SetActive(false);
        overlay.SetActive(true);
        SelectRole(0);
        roles[0].tab.Select();
    }

    private void Back()
    {
        if (preview.activeSelf)
        {
            preview.SetActive(false);
            enlargedImage.sprite = null;
            return;
        }
        CloseBook();
    }

    private void CloseBook()
    {
        releaseFrame = Time.frameCount;
        preview.SetActive(false);
        enlargedImage.sprite = null;
        overlay.SetActive(false);
        openButton.gameObject.SetActive(CanOpen);
    }

    private void SelectRole(int index)
    {
        if (preview.activeSelf) return;
        Entry entry = roles[index];
        for (int i = 0; i < roles.Length; i++)
            roles[i].tab.image.color = i == index ? selectedColor : tabColors[i];

        roleName.text = ScoreManager.NameFor(entry.role);
        points.text = $"基本点　{ScoreManager.PointsFor(entry.role):N0} 点";
        description.text = entry.description;
        foreach (Button item in thumbnails)
        {
            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }
        thumbnails.Clear();
        foreach (Sprite sprite in entry.examples)
        {
            if (sprite == null) continue;
            Button item = Instantiate(thumbnail, gallery.content);
            Image picture = item.transform.GetChild(0).GetComponent<Image>();
            picture.sprite = sprite;
            item.onClick.AddListener(() =>
            {
                enlargedImage.sprite = sprite;
                preview.SetActive(true);
                closePreview.Select();
            });
            item.gameObject.SetActive(true);
            thumbnails.Add(item);
        }
        emptyMessage.gameObject.SetActive(thumbnails.Count == 0);
        gallery.StopMovement();
        ResizeCells();
        LayoutRebuilder.ForceRebuildLayoutImmediate(gallery.content);
        gallery.verticalNormalizedPosition = 1;
    }

    private void LateUpdate()
    {
        if (overlay.activeSelf) ResizeCells();
    }

    private void ResizeCells()
    {
        float available = gallery.viewport.rect.width - grid.padding.horizontal - grid.spacing.x;
        Vector2 size = grid.cellSize;
        float width = Mathf.Max(1, available * 0.5f);
        if (!Mathf.Approximately(size.x, width))
            grid.cellSize = new Vector2(width, size.y);
    }
}
