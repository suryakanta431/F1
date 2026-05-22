using UnityEngine;
using UnityEngine.SceneManagement;  // For restart and exit

public class PauseMenu : MonoBehaviour
{
    [Header("UI Panel")]
    public GameObject pausePanel; // Assign your Pause Panel here

    private bool isPaused = false;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.P))
        {
            if (isPaused)
                ResumeGame();
            else
                PauseGame();
        }
    }

    public void PauseGame()
    {
        pausePanel.SetActive(true);
        Time.timeScale = 0f; // Freeze the game
        isPaused = true;
    }

    public void ResumeGame()
    {
        pausePanel.SetActive(false);
        Time.timeScale = 1f; // Resume the game
        isPaused = false;
    }

    public void RestartGame()
    {
        Time.timeScale = 1f; // Reset time
        Scene currentScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(currentScene.name);
    }

    public void ExitGame()
    {
        Time.timeScale = 1f; // Ensure normal time before exit
        SceneManager.LoadScene("MainMenu"); // Replace with your main menu scene name
    }
}
