using UnityEngine;
using UnityEngine.SceneManagement;

public class RaceEndButtons : MonoBehaviour
{
    [Header("References")]
    public LapCounter lapCounter;
    public Transform playerCar;

    private bool raceFinished = false;

    private void Update()
    {
        if (lapCounter == null || playerCar == null)
            return;

        // Check if race is finished for player
        if (!raceFinished && lapCounter.HasFinishedRace(playerCar))
        {
            raceFinished = true;
            Debug.Log("🏁 Race Finished! Press 'R' to Restart or 'H' for Home.");
        }

        // Listen for inputs after race ends
        if (raceFinished)
        {
            if (Input.GetKeyDown(KeyCode.R))
            {
                RestartRace();
            }
            else if (Input.GetKeyDown(KeyCode.H))
            {
                GoToHome();
            }
        }
    }

    private void RestartRace()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void GoToHome()
    {
        SceneManager.LoadScene("MainMenu"); // 🔹 Change this to your actual main menu scene name
    }
}
