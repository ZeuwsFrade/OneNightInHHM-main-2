using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public class EscapeScript : MonoBehaviour
{
    public string gameSceneName = "MainMenu";
    [SerializeField] private PlayerInteraction player;
    [SerializeField] private Canvas menuCanvas;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button exitButton;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Texture chuckPortrait;

    private MainMenuOptions options;
    private bool paused;
    private float previousTimeScale;
    private bool previousAudioPause;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisibility;

    private void Start()
    {
        if (menuCanvas == null || pausePanel == null) return;

        options = new MainMenuOptions(menuCanvas, font, CloseOptions, chuckPortrait, russian: true);
        resumeButton.onClick.AddListener(Resume);
        optionsButton.onClick.AddListener(OpenOptions);
        exitButton.onClick.AddListener(ExitToMenu);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) HandleEscape();
    }

    private void HandleEscape()
    {
        if (paused && options.Panel.activeSelf)
            CloseOptions();
        else if (paused)
            Resume();
        else
            Pause();
    }

    public void Pause()
    {
        if (paused || player == null || player.IsEndingRun || options == null) return;

        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        previousCursorLock = Cursor.lockState;
        previousCursorVisibility = Cursor.visible;
        paused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        pausePanel.SetActive(true);
        resumeButton.Select();
    }

    public void Resume()
    {
        if (!paused) return;

        RestoreGame();
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisibility;
    }

    public void OpenOptions()
    {
        if (!paused) return;

        pausePanel.SetActive(false);
        options.Show();
    }

    public void CloseOptions()
    {
        if (!paused) return;

        options.Panel.SetActive(false);
        pausePanel.SetActive(true);
        optionsButton.Select();
    }

    public void ExitToMenu()
    {
        if (!paused) return;
        if (!Application.CanStreamedLevelBeLoaded(gameSceneName))
        {
            Debug.LogError($"Scene is missing from the build: {gameSceneName}", this);
            return;
        }

        RestoreGame();
        player.ReturnToMenu(gameSceneName);
    }

    private void OnDisable()
    {
        Resume();
    }

    private void RestoreGame()
    {
        paused = false;
        Time.timeScale = previousTimeScale;
        AudioListener.pause = previousAudioPause;
        if (options.Panel != null) options.Panel.SetActive(false);
        if (pausePanel != null) pausePanel.SetActive(false);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }
}
