using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class HHMMenuStyle
{
    private const string GameScene = "Assets/Scenes/SampleScene.unity";
    private const string TestKey = "HHMMenuStyleTesting";
    private static int stage;
    private static int stageFrame;

    static HHMMenuStyle()
    {
        EditorApplication.playModeStateChanged += status =>
        {
            if (status == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(TestKey, false))
                EditorApplication.update += Check;
        };
    }

    public static void Apply()
    {
        var scene = EditorSceneManager.OpenScene(GameScene);
        var pause = Object.FindFirstObjectByType<EscapeScript>();
        var fields = new SerializedObject(pause);
        var panel = (GameObject)fields.FindProperty("pausePanel").objectReferenceValue;
        var card = (RectTransform)panel.transform.Find("PauseCard");
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
            "Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/Roboto-Bold SDF.asset");
        var portrait = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Pictures/ChuckCalm.jpg");
        Require(panel && card && font && portrait, "Missing existing menu objects or style assets.");

        fields.FindProperty("font").objectReferenceValue = font;
        fields.FindProperty("chuckPortrait").objectReferenceValue = portrait;
        fields.ApplyModifiedPropertiesWithoutUndo();

        panel.GetComponent<Image>().color = Color.black;
        card.GetComponent<Image>().color = Color.clear;
        Place(card, new Vector2(0.06f, 0.13f), new Vector2(0.48f, 0.87f));
        var rule = card.Find("TitleRule");
        if (rule != null) Object.DestroyImmediate(rule.gameObject);

        var frame = new GameObject("Portrait frame", typeof(RectTransform)).GetComponent<RectTransform>();
        frame.SetParent(panel.transform, false);
        frame.SetAsFirstSibling();
        Place(frame, new Vector2(0.48f, 0.04f), new Vector2(0.98f, 0.96f));
        var image = new GameObject("Chuck", typeof(RawImage)).GetComponent<RawImage>();
        image.transform.SetParent(frame, false);
        image.texture = portrait;
        image.raycastTarget = false;
        var aspect = image.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectRatio = (float)portrait.width / portrait.height;
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        var title = card.Find("Title").GetComponent<TextMeshProUGUI>();
        Place(title.rectTransform, new Vector2(0f, 0.76f), new Vector2(1f, 1f));
        StyleText(title, font, 72f, true);
        title.color = Color.red;
        StyleButton(card, "ResumeButton", font, 42f, 0.54f, 0.72f);
        StyleButton(card, "OptionsButton", font, 42f, 0.30f, 0.48f);
        StyleButton(card, "ExitButton", font, 38f, 0.06f, 0.24f);

        Require(EditorSceneManager.SaveScene(scene), "Unable to save the styled menu.");
        Debug.Log("HHM pause styling saved.");
    }

    private static void StyleButton(RectTransform card, string name, TMP_FontAsset font, float size, float yMin, float yMax)
    {
        var button = card.Find(name).GetComponent<Button>();
        Place((RectTransform)button.transform, new Vector2(0f, yMin), new Vector2(1f, yMax));
        button.GetComponent<Image>().color = Color.clear;
        var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        StyleText(label, font, size);
        label.color = Color.white;
        button.targetGraphic = label;
        var colors = button.colors;
        colors.normalColor = Color.red;
        colors.highlightedColor = new Color(1f, 0.32f, 0.32f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.7f, 0.08f, 0.08f);
        button.colors = colors;
        var effect = button.gameObject.AddComponent<ButtonTextHighlight>();
        effect.buttonText = label;
        effect.highlightScale = 1.12f;
    }

    private static void StyleText(TextMeshProUGUI label, TMP_FontAsset font, float size, bool heading = false)
    {
        label.font = font;
        label.fontSharedMaterial = font.material;
        label.fontStyle = FontStyles.UpperCase | FontStyles.Italic;
        if (heading) label.fontStyle |= FontStyles.Bold;
        label.fontSize = size;
        label.fontSizeMax = size;
        label.fontSizeMin = 12f;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;
    }

    private static void Place(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    public static void Verify()
    {
        EditorSceneManager.OpenScene(GameScene);
        SessionState.SetBool(TestKey, true);
        EditorApplication.EnterPlaymode();
    }

    private static void Check()
    {
        try
        {
            if (Time.frameCount < 5 || Time.frameCount - stageFrame < 4) return;
            var pause = Object.FindFirstObjectByType<EscapeScript>();
            var menu = Object.FindFirstObjectByType<MenuButtonController>();
            var canvas = GameObject.Find("PauseUI")?.GetComponent<Canvas>();
            if (stage == 0) pause.Pause();
            if (stage == 1)
            {
                var panel = canvas.transform.Find("PausePanel");
                VerifyPanel(panel);
                Capture("Pause-1280x720", 1280, 720, canvas);
                Click(panel.Find("PauseCard/OptionsButton").GetComponent<Button>());
            }
            if (stage == 2)
            {
                var panel = canvas.transform.Find("Options popup");
                VerifyPanel(panel);
                Require(Time.timeScale == 0f, "Opening options resumed gameplay.");
                Capture("Settings-800x600", 800, 600, canvas);
                Click(panel.GetComponentsInChildren<Button>().Single(b => b.name == "Назад"));
            }
            if (stage == 3)
            {
                var panel = canvas.transform.Find("PausePanel");
                Click(panel.Find("PauseCard/ResumeButton").GetComponent<Button>());
                Require(Time.timeScale == 1f, "Resume button failed.");
                EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Menues/MainMenu.unity",
                    new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
            }
            if (stage == 4)
            {
                if (menu == null || menu.optionsPopup == null) return;
                menu.OnOptionsButtonClicked();
            }
            if (stage == 5)
            {
                VerifyPanel(menu.optionsPopup.transform);
                Capture("MainSettings-1280x720", 1280, 720, menu.optionsPopup.GetComponentInParent<Canvas>());
                Click(menu.optionsPopup.GetComponentsInChildren<Button>().Single(b => b.name == "Back"));
                Require(!menu.optionsPopup.activeSelf && menu.optionsButton.interactable, "Main menu options did not close.");
                Debug.Log("HHM styled pause, pause settings, main menu settings, and buttons verified.");
                Finish(0);
            }
            stage++;
            stageFrame = Time.frameCount;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }
    }

    private static void VerifyPanel(Transform panel)
    {
        Canvas.ForceUpdateCanvases();
        Require(panel.gameObject.activeInHierarchy && panel.GetComponentInChildren<RawImage>().texture != null, "Portrait or panel is missing.");
        foreach (var label in panel.GetComponentsInChildren<TMP_Text>())
        {
            label.ForceMeshUpdate();
            Require(!label.isTextOverflowing, "Overflow: " + label.text);
            foreach (char c in label.text.ToUpperInvariant())
                Require(label.font.HasCharacter(c, true, true), "Font lacks glyph: " + c);
        }
    }

    private static void Click(Button button)
    {
        Canvas.ForceUpdateCanvases();
        var pointer = new PointerEventData(EventSystem.current)
        {
            position = RectTransformUtility.WorldToScreenPoint(null, button.transform.position),
            button = PointerEventData.InputButton.Left
        };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(pointer, hits);
        Require(hits.Count > 0 && hits[0].gameObject == button.gameObject, "Button is covered: " + button.name);
        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler);
    }

    private static void Capture(string name, int width, int height, Canvas overlay)
    {
        var camera = Camera.main;
        var previousMode = overlay.renderMode;
        var previousCamera = overlay.worldCamera;
        var previousDistance = overlay.planeDistance;
        var previousTexture = camera.targetTexture;
        var target = new RenderTexture(width, height, 24);
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        var previousActive = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            overlay.renderMode = RenderMode.ScreenSpaceCamera;
            overlay.worldCamera = camera;
            overlay.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            Directory.CreateDirectory("Logs/MenuStyle");
            File.WriteAllBytes("Logs/MenuStyle/" + name + ".png", pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previousActive;
            camera.targetTexture = previousTexture;
            overlay.renderMode = previousMode;
            overlay.worldCamera = previousCamera;
            overlay.planeDistance = previousDistance;
            Object.Destroy(target);
            Object.Destroy(pixels);
            Canvas.ForceUpdateCanvases();
        }
    }

    private static void Require(bool good, string message)
    {
        if (!good) throw new InvalidOperationException(message);
    }

    private static void Finish(int code)
    {
        SessionState.EraseBool(TestKey);
        EditorApplication.update -= Check;
        EditorApplication.Exit(code);
    }
}
