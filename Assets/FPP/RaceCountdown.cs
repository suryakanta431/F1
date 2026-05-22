using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class RaceCountdown : MonoBehaviour
{
    [Header("Countdown Settings")]
    public float countdownTime = 3f;      // Countdown starts from this number
    public AudioSource countdownBeep;     // Optional beep for 3,2,1
    public AudioSource startSound;        // Optional "GO!" sound
    public bool startOnAwake = true;

    public static bool raceStarted = false; // ✅ Flag used by other scripts

    private TextMeshProUGUI countdownText;
    private CanvasGroup canvasGroup;
    private bool countdownRunning = false;

    void Awake()
    {
        // Auto-create UI Canvas and Text
        CreateCountdownUI();
    }

    void Start()
    {
        raceStarted = false;
        if (startOnAwake)
            StartCountdown();
    }

    private void CreateCountdownUI()
    {
        // Create Canvas
        GameObject canvasObj = new GameObject("CountdownCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        canvasObj.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        canvasObj.AddComponent<GraphicRaycaster>();

        // Add CanvasGroup for fade
        canvasGroup = canvasObj.AddComponent<CanvasGroup>();
        canvasGroup.alpha = 1f;

        // Create Text
        GameObject textObj = new GameObject("CountdownText");
        textObj.transform.SetParent(canvasObj.transform, false);
        countdownText = textObj.AddComponent<TextMeshProUGUI>();

        // Style the text
        countdownText.alignment = TextAlignmentOptions.Center;
        countdownText.fontSize = 200;
        countdownText.color = Color.white;
        countdownText.text = "";

        // Stretch text to screen center
        RectTransform rect = countdownText.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    public void StartCountdown()
    {
        if (!countdownRunning)
            StartCoroutine(CountdownRoutine());
    }

    private System.Collections.IEnumerator CountdownRoutine()
    {
        countdownRunning = true;
        canvasGroup.alpha = 1f;
        float currentTime = countdownTime;

        // ✅ Automatically find all player car controllers
        FPPCarController[] allCars = FindObjectsOfType<FPPCarController>(true);

        // ✅ Freeze only keyboard input (keep mouse active)
        foreach (FPPCarController car in allCars)
        {
            if (car != null)
                car.enabled = false; // disable movement logic
        }

        while (currentTime > 0)
        {
            countdownText.text = Mathf.Ceil(currentTime).ToString();
            if (countdownBeep != null) countdownBeep.Play();
            yield return new WaitForSeconds(1f);
            currentTime--;
        }

        // Final "RACE!"
        countdownText.text = "RACE!";
        if (startSound != null) startSound.Play();

        yield return new WaitForSeconds(1f);

        // Hide UI
        canvasGroup.alpha = 0f;
        countdownText.text = "";

        countdownRunning = false;
        OnRaceStart(allCars);
    }

    private void OnRaceStart(FPPCarController[] allCars)
    {
        Debug.Log("Race Started!");
        raceStarted = true; // ✅ Flag active now

        // ✅ Unfreeze all car controllers (enable again)
        foreach (FPPCarController car in allCars)
        {
            if (car != null)
                car.enabled = true;
        }
    }
}
