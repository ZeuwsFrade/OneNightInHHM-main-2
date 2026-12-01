using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

internal sealed class MainMenuOptions
{
    private const string VolumePreference = "MasterVolume";
    private static readonly Color MenuRed = Color.red;

    private readonly bool russian;
    private readonly TMP_Text volumeLabel;
    private readonly TMP_Text fullscreenLabel;
    public Button FirstButton { get; }
    public GameObject Panel { get; }

    public static void RestoreVolume()
    {
        AudioListener.volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePreference, 1f));
    }

    public MainMenuOptions(Canvas canvas, TMP_FontAsset font, UnityAction close, Texture portrait, bool russian = false)
    {
        this.russian = russian;
        Image backdrop = new GameObject("Options popup", typeof(Image)).GetComponent<Image>();
        Panel = backdrop.gameObject;
        Place(backdrop.rectTransform, (RectTransform)canvas.transform, Vector2.zero, Vector2.one);
        backdrop.color = Color.black;
        if (portrait != null)
            AddPortrait(backdrop.rectTransform, portrait);

        var content = new GameObject("Options content", typeof(RectTransform)).GetComponent<RectTransform>();
        Place(content, backdrop.rectTransform, new Vector2(0.06f, 0.13f), new Vector2(portrait != null ? 0.48f : 0.94f, 0.87f));
        CreateLabel(content, russian ? "Настройки" : "Options", font, 66, new Vector2(0f, 0.76f), new Vector2(1f, 1f), true);
        volumeLabel = CreateLabel(content, VolumeLabel(), font, 34, new Vector2(0.17f, 0.51f), new Vector2(0.83f, 0.70f));
        FirstButton = CreateButton(content, "-", font, 42, new Vector2(0f, 0.51f), new Vector2(0.16f, 0.70f), () => ChangeVolume(-0.1f));
        CreateButton(content, "+", font, 42, new Vector2(0.84f, 0.51f), new Vector2(1f, 0.70f), () => ChangeVolume(0.1f));

        Button fullscreen = CreateButton(content, FullscreenLabel(), font, 36, new Vector2(0f, 0.27f), new Vector2(1f, 0.46f), null);
        fullscreenLabel = fullscreen.GetComponentInChildren<TMP_Text>();
        fullscreen.onClick.AddListener(() =>
        {
            bool enableFullscreen = !Screen.fullScreen;
            Screen.fullScreen = enableFullscreen;
            fullscreenLabel.text = FullscreenLabel(enableFullscreen);
        });

        CreateButton(content, russian ? "Назад" : "Back", font, 38, new Vector2(0.16f, 0f), new Vector2(0.84f, 0.20f), close);
        Panel.SetActive(false);
    }

    public void Show()
    {
        volumeLabel.text = VolumeLabel();
        fullscreenLabel.text = FullscreenLabel();
        Panel.SetActive(true);
        FirstButton.Select();
    }

    private string VolumeLabel() => $"{(russian ? "Громкость" : "Volume")} {Mathf.RoundToInt(AudioListener.volume * 100)}%";
    private string FullscreenLabel() => FullscreenLabel(Screen.fullScreen);

    private string FullscreenLabel(bool enabled)
    {
        if (russian) return enabled ? "Полный экран" : "Оконный режим";
        return enabled ? "Fullscreen: On" : "Fullscreen: Off";
    }

    private void ChangeVolume(float change)
    {
        AudioListener.volume = Mathf.Clamp01(AudioListener.volume + change);
        PlayerPrefs.SetFloat(VolumePreference, AudioListener.volume);
        PlayerPrefs.Save();
        volumeLabel.text = VolumeLabel();
    }

    private static void AddPortrait(RectTransform parent, Texture portrait)
    {
        var frame = new GameObject("Portrait frame", typeof(RectTransform)).GetComponent<RectTransform>();
        Place(frame, parent, new Vector2(0.48f, 0.04f), new Vector2(0.98f, 0.96f));
        var image = new GameObject("Chuck", typeof(RawImage)).GetComponent<RawImage>();
        image.rectTransform.SetParent(frame, false);
        image.texture = portrait;
        image.raycastTarget = false;
        var aspect = image.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectRatio = (float)portrait.width / portrait.height;
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
    }

    private static Button CreateButton(RectTransform parent, string caption, TMP_FontAsset font, float size,
        Vector2 min, Vector2 max, UnityAction action)
    {
        Image hitArea = new GameObject(caption, typeof(Image)).GetComponent<Image>();
        Place(hitArea.rectTransform, parent, min, max);
        hitArea.color = Color.clear;
        var label = CreateLabel(hitArea.rectTransform, caption, font, size, Vector2.zero, Vector2.one);
        Button button = hitArea.gameObject.AddComponent<Button>();
        button.targetGraphic = label;
        var colors = button.colors;
        label.color = Color.white;
        colors.normalColor = MenuRed;
        colors.highlightedColor = new Color(1f, 0.32f, 0.32f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.7f, 0.08f, 0.08f);
        button.colors = colors;
        hitArea.gameObject.AddComponent<ButtonTextHighlight>().highlightScale = 1.12f;
        if (action != null) button.onClick.AddListener(action);
        return button;
    }

    private static TextMeshProUGUI CreateLabel(RectTransform parent, string caption, TMP_FontAsset font, float size,
        Vector2 min, Vector2 max, bool heading = false)
    {
        TextMeshProUGUI label = new GameObject(caption, typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        Place(label.rectTransform, parent, min, max);
        if (font != null) label.font = font;
        label.text = caption;
        label.color = MenuRed;
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.UpperCase | FontStyles.Italic;
        if (heading) label.fontStyle |= FontStyles.Bold;
        label.enableAutoSizing = true;
        label.fontSizeMin = 12;
        label.fontSizeMax = size;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        return label;
    }

    private static void Place(RectTransform rect, RectTransform parent, Vector2 min, Vector2 max)
    {
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
