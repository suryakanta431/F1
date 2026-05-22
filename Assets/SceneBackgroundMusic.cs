using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneBackgroundMusic : MonoBehaviour
{
    public AudioSource musicSource;  // Assign your AudioSource in the Inspector

    private string currentSceneName;

    void Start()
    {
        // Store the current scene name
        currentSceneName = SceneManager.GetActiveScene().name;

        // Play the background music
        if (musicSource != null && !musicSource.isPlaying)
        {
            musicSource.loop = true;
            musicSource.Play();
        }

        // Listen for scene change
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // If we leave this scene, stop the music
        if (scene.name != currentSceneName)
        {
            if (musicSource != null)
            {
                musicSource.Stop();
            }

            // Unsubscribe so it doesn’t stay active
            SceneManager.sceneLoaded -= OnSceneLoaded;

            // Destroy this GameObject when leaving the scene
            Destroy(gameObject);
        }
    }

    void OnDestroy()
    {
        // Clean up the listener
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
}
