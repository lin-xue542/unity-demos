using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MainMenuController : MonoBehaviour
{
    public GameObject helpPanel;
    public GameObject levelPanel;
    public RectTransform mascot;
    public AudioSource bgmSource;
    public Button[] levelButtons;
    public Text[] levelLabels;
    public float bobAmplitude = 6f;
    public float bobSpeed = 2f;

    private Vector2 mascotBasePosition;

    private void Start()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (helpPanel != null) helpPanel.SetActive(false);
        if (levelPanel != null) levelPanel.SetActive(false);
        if (mascot != null) mascotBasePosition = mascot.anchoredPosition;

        if (bgmSource != null)
        {
            bgmSource.mute = !GameSettings.MusicEnabled;
            if (!bgmSource.isPlaying) bgmSource.Play();
        }

        if (levelButtons != null)
        {
            for (int i = 0; i < levelButtons.Length; i++)
            {
                int index = i;
                if (levelButtons[i] != null)
                {
                    levelButtons[i].onClick.AddListener(() => PlayLevel(index));
                }
            }
        }
        RefreshLevelButtons();
    }

    private void Update()
    {
        if (mascot != null)
        {
            Vector2 pos = mascotBasePosition;
            pos.y += Mathf.Sin(Time.unscaledTime * bobSpeed) * bobAmplitude;
            mascot.anchoredPosition = pos;
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (levelPanel != null && levelPanel.activeSelf)
            {
                CloseLevelSelect();
            }
            else if (helpPanel != null && helpPanel.activeSelf)
            {
                CloseHelp();
            }
        }
    }

    public void StartGame()
    {
        OpenLevelSelect();
    }

    public void OpenLevelSelect()
    {
        if (helpPanel != null) helpPanel.SetActive(false);
        RefreshLevelButtons();
        if (levelPanel != null) levelPanel.SetActive(true);
    }

    public void CloseLevelSelect()
    {
        if (levelPanel != null) levelPanel.SetActive(false);
    }

    public void RefreshLevelButtons()
    {
        if (levelButtons == null) return;
        for (int i = 0; i < levelButtons.Length; i++)
        {
            if (levelButtons[i] == null) continue;
            bool unlocked = GameProgress.IsLevelUnlocked(i);
            levelButtons[i].interactable = unlocked;
            Image img = levelButtons[i].targetGraphic as Image;
            if (img != null)
            {
                img.color = unlocked ? Color.white : new Color(0.72f, 0.72f, 0.72f, 0.85f);
            }
            if (levelLabels != null && i < levelLabels.Length && levelLabels[i] != null)
            {
                Outline outline = levelLabels[i].GetComponent<Outline>();
                if (outline != null) outline.enabled = unlocked;
                if (!unlocked)
                {
                    levelLabels[i].text = "第" + (i + 1) + "关\n未解锁";
                    levelLabels[i].color = new Color(0.42f, 0.34f, 0.3f, 1f);
                }
                else
                {
                    int stars = GameProgress.GetBestStars(i);
                    string starStr = new string('★', stars) + new string('☆', 3 - stars);
                    levelLabels[i].text = "第" + (i + 1) + "关\n" + starStr;
                    levelLabels[i].color = Color.white;
                }
            }
        }
    }

    public void PlayLevel(int index)
    {
        if (!GameProgress.IsLevelUnlocked(index)) return;
        GameProgress.SelectedLevelIndex = index;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        SceneManager.LoadScene(1);
    }

    public void OpenHelp()
    {
        if (levelPanel != null) levelPanel.SetActive(false);
        if (helpPanel != null) helpPanel.SetActive(true);
    }

    public void CloseHelp()
    {
        if (helpPanel != null) helpPanel.SetActive(false);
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
