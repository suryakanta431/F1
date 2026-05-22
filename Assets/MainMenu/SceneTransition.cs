using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;

public class SceneTransition : MonoBehaviour
{
    [Header("Scene Name to Load")]
    public string sceneName;

    [Header("UI Buttons (Optional)")]
    public Button loadButton;
    public Button exitButton;

    [Header("Optional Loading UI")]
    public GameObject loadingPanel;  // assign a "Loading..." UI if you have one

    private void Start()
    {
        // Hook up buttons automatically if assigned
        if (loadButton != null)
            loadButton.onClick.AddListener(LoadSceneAsyncSmooth);

        if (exitButton != null)
            exitButton.onClick.AddListener(ExitGame);
    }

    // ✅ Smooth async loading version
    public void LoadSceneAsyncSmooth()
    {
        if (!string.IsNullOrEmpty(sceneName))
        {
            StartCoroutine(LoadSceneAsyncRoutine(sceneName));
        }
        else
        {
            Debug.LogError("Scene name not set in the inspector!");
        }
    }

    private IEnumerator LoadSceneAsyncRoutine(string scene)
    {
        if (loadingPanel != null)
            loadingPanel.SetActive(true); // show "Loading..." screen if available

        // Clean memory before loading
        System.GC.Collect();
        Resources.UnloadUnusedAssets();

        AsyncOperation operation = SceneManager.LoadSceneAsync(scene);
        operation.allowSceneActivation = false;

        // Wait for scene to finish loading
        while (operation.progress < 0.9f)
        {
            yield return null;
        }

        // Small delay or fade effect
        yield return new WaitForSeconds(0.3f);

        operation.allowSceneActivation = true;
    }

    // Exit the game
    public void ExitGame()
    {
        Debug.Log("Exit Game clicked!");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Optional: Load scene after delay
    public void LoadSceneAfterDelay(float delay)
    {
        StartCoroutine(LoadAfterDelay(delay));
    }

    private IEnumerator LoadAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        LoadSceneAsyncSmooth();
    }
}
