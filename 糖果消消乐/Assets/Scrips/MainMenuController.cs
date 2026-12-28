using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    public GameObject helpPanel;
    public RectTransform mascot;
    public float bobAmplitude = 6f;
    public float bobSpeed = 2f;

    private Vector2 mascotBasePosition;

    private void Start()
    {
        Time.timeScale = 1f;
        if (helpPanel != null) helpPanel.SetActive(false);
        if (mascot != null) mascotBasePosition = mascot.anchoredPosition;
    }

    private void Update()
    {
        if (mascot != null)
        {
            Vector2 pos = mascotBasePosition;
            pos.y += Mathf.Sin(Time.unscaledTime * bobSpeed) * bobAmplitude;
            mascot.anchoredPosition = pos;
        }

        if (helpPanel != null && helpPanel.activeSelf && Input.GetKeyDown(KeyCode.Escape))
        {
            CloseHelp();
        }
    }

    public void StartGame()
    {
        SceneManager.LoadScene(1);
    }

    public void OpenHelp()
    {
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
