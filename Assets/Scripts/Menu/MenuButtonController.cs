using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

public class MenuButtonController : MonoBehaviour
{
    [Header("Кнопки")]
    public Button playButton;
    public Button optionsButton;
    public Button exitButton;

    [Header("Настройки сцены")]
    public string gameSceneName = "GameScene";

    [Header("Настройки опций")]
    public GameObject optionsPopup;
    public bool closeOptionsWithESC = true;

    private Button firstOptionsButton;

    void Start()
    {
        if (playButton == null || optionsButton == null || exitButton == null)
        {
            FindButtonsAutomatically();
        }

        SetupButtonListeners();
        MainMenuOptions.RestoreVolume();

        if (optionsPopup == null && optionsButton != null)
        {
            Canvas canvas = optionsButton.GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                TMP_Text label = optionsButton.GetComponentInChildren<TMP_Text>();
                var portrait = canvas.GetComponentInChildren<ChuckMenues>()?.defaultSprite;
                var options = new MainMenuOptions(canvas, label != null ? label.font : null, CloseOptions, portrait);
                optionsPopup = options.Panel;
                firstOptionsButton = options.FirstButton;
            }
        }

        if (optionsPopup != null)
        {
            optionsPopup.SetActive(false);
        }
    }

    void Update()
    {
        if (closeOptionsWithESC && Input.GetKeyDown(KeyCode.Escape))
        {
            CloseOptions();
        }
    }

    private void FindButtonsAutomatically()
    {
        Button[] childButtons = GetComponentsInChildren<Button>();

        foreach (Button button in childButtons)
        {
            string buttonName = button.gameObject.name.ToLower();

            if (buttonName.Contains("play"))
                playButton = button;
            else if (buttonName.Contains("options"))
                optionsButton = button;
            else if (buttonName.Contains("exit"))
                exitButton = button;
        }
    }

    private void SetupButtonListeners()
    {
        if (playButton != null)
        {
            playButton.onClick.RemoveAllListeners();
            playButton.onClick.AddListener(OnPlayButtonClicked);
        }
        else
        {
            Debug.LogError("Play button not found!");
        }

        if (optionsButton != null)
        {
            optionsButton.onClick.RemoveAllListeners();
            optionsButton.onClick.AddListener(OnOptionsButtonClicked);
        }
        else
        {
            Debug.LogError("Options button not found!");
        }

        if (exitButton != null)
        {
            exitButton.onClick.RemoveAllListeners();
            exitButton.onClick.AddListener(OnExitButtonClicked);
        }
        else
        {
            Debug.LogError("Exit button not found!");
        }
    }


    public void OnPlayButtonClicked()
    {
        Debug.Log("Play button clicked! Loading scene: " + gameSceneName);

        StartCoroutine(LoadGameScene());
    }

    private System.Collections.IEnumerator LoadGameScene()
    {

        yield return null;

        if (!string.IsNullOrEmpty(gameSceneName))
        {
            SceneManager.LoadScene(gameSceneName);
        }
        else
        {
            Debug.LogError("Game scene name is not set!");
        }
    }

    public void OnOptionsButtonClicked()
    {
        Debug.Log("Options button clicked!");

        if (optionsPopup != null)
        {
            optionsPopup.SetActive(true);
            SetMenuInteractable(false);
            if (firstOptionsButton != null) firstOptionsButton.Select();
        }
        else
        {
            Debug.LogWarning("Options popup is not assigned!");
        }
    }

    public void OnExitButtonClicked()
    {
        Debug.Log("Exit button clicked!");

        QuitGame();
    }

    public void CloseOptions()
    {
        if (optionsPopup != null && optionsPopup.activeSelf)
        {
            optionsPopup.SetActive(false);
            SetMenuInteractable(true);
            if (optionsButton != null) optionsButton.Select();
        }
    }


    private void SetMenuInteractable(bool interactable)
    {
        if (playButton != null) playButton.interactable = interactable;
        if (optionsButton != null) optionsButton.interactable = interactable;
        if (exitButton != null) exitButton.interactable = interactable;
    }

    public void LoadScene(string sceneName)
    {
        if (!string.IsNullOrEmpty(sceneName))
        {
            SceneManager.LoadScene(sceneName);
        }
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
    }

}
