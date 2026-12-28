using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseMenuController : MonoBehaviour
{
    public GameObject pausePanel;
    public Text musicButtonText;
    public Text sfxButtonText;

    private bool paused;

    public bool IsPaused { get { return paused; } }

    private void Start()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (pausePanel != null) pausePanel.SetActive(false);
        ApplyMusicSetting();
        RefreshLabels();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            TogglePause();
        }
    }

    private void OnDestroy()
    {
        if (paused)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
    }

    public void TogglePause()
    {
        if (paused) Resume();
        else Pause();
    }

    public void Pause()
    {
        if (paused) return;
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.IsGameOver) return;
        paused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        if (pausePanel != null) pausePanel.SetActive(true);
        RefreshLabels();
    }

    public void Resume()
    {
        if (!paused) return;
        paused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (pausePanel != null) pausePanel.SetActive(false);
        ApplyMusicSetting();
    }

    public void RestartLevel()
    {
        Cleanup();
        SceneManager.LoadScene(1);
    }

    public void ReturnToMain()
    {
        Cleanup();
        SceneManager.LoadScene(0);
    }

    public void ToggleMusic()
    {
        GameSettings.MusicEnabled = !GameSettings.MusicEnabled;
        ApplyMusicSetting();
        RefreshLabels();
    }

    public void ToggleSfx()
    {
        GameSettings.SfxEnabled = !GameSettings.SfxEnabled;
        RefreshLabels();
    }

    public void ApplyMusicSetting()
    {
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.bgmSource != null)
        {
            gm.bgmSource.mute = !GameSettings.MusicEnabled;
        }
    }

    public void RefreshLabels()
    {
        if (musicButtonText != null)
        {
            musicButtonText.text = "音乐：" + (GameSettings.MusicEnabled ? "开" : "关");
        }
        if (sfxButtonText != null)
        {
            sfxButtonText.text = "音效：" + (GameSettings.SfxEnabled ? "开" : "关");
        }
    }

    private void Cleanup()
    {
        paused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (pausePanel != null) pausePanel.SetActive(false);
    }
}
