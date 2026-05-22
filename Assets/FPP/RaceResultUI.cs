using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class RaceResultUI : MonoBehaviour
{
    [Header("References")]
    public LapCounter lapCounter;
    public RacePositionManager positionManager;

    [Header("Car Assignments (Manual)")]
    public Transform playerCar;
    public List<Transform> aiCars = new List<Transform>();

    [Header("GUI Settings")]
    public int fontSize = 20;
    public bool showOnFinish = true;

    [Header("Team Icons (Assign in Inspector)")]
    public Texture2D mercedesIcon;
    public Texture2D ferrariIcon;
    public Texture2D redBullIcon;
    public Texture2D mclarenIcon;
    public Texture2D alpineIcon;
    public Texture2D defaultIcon;

    [Header("Audio Settings")]
    public AudioSource finishAudioSource;

    [Header("Animation Settings")]
    public float fadeDuration = 2f;
    public float revealDelay = 1.5f;
    public float slideSpeed = 800f;

    private bool playerFinished = false;
    private bool showResult = false;
    private float fadeAlpha = 0f;

    private List<RacePositionManager.CarData> finalResults = new List<RacePositionManager.CarData>();
    private HashSet<RacePositionManager.CarData> shownCars = new HashSet<RacePositionManager.CarData>();
    private float nextRevealTime = 0f;
    private Dictionary<RacePositionManager.CarData, float> carSlidePos = new Dictionary<RacePositionManager.CarData, float>();

    void Update()
    {
        if (lapCounter == null || positionManager == null)
            return;

        var playerData = positionManager.cars.FirstOrDefault(c => c.carTransform == playerCar);
        if (playerData == null)
            return;

        int playerLap = lapCounter.GetCurrentLap(playerCar.gameObject);

        if (!playerFinished && playerLap > lapCounter.totalLaps && showOnFinish)
        {
            playerFinished = true;
            showResult = true;

            finalResults = positionManager.cars.OrderBy(c => c.racePosition).ToList();
            shownCars.Add(playerData);
            nextRevealTime = Time.time + revealDelay;
            fadeAlpha = 0f;

            carSlidePos.Clear();
            foreach (var car in finalResults)
                carSlidePos[car] = -Screen.width;

            // Stop all audio except finish sound
            AudioSource[] allSources = FindObjectsOfType<AudioSource>();
            foreach (AudioSource src in allSources)
            {
                if (src != finishAudioSource) src.Stop();
            }

            if (finishAudioSource != null)
                finishAudioSource.Play();

            // Freeze player physics & controls
            Rigidbody rb = playerCar.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }

            MonoBehaviour[] scripts = playerCar.GetComponents<MonoBehaviour>();
            foreach (var script in scripts)
            {
                if (script != this && script.enabled)
                    script.enabled = false;
            }
        }

        if (showResult && fadeAlpha < 1f)
            fadeAlpha += Time.deltaTime / fadeDuration;

        if (playerFinished && Time.time > nextRevealTime)
        {
            var nextFinished = finalResults
                .Where(c => !shownCars.Contains(c) && HasCarFinished(c))
                .OrderBy(c => c.racePosition)
                .FirstOrDefault();

            if (nextFinished != null)
            {
                shownCars.Add(nextFinished);
                nextRevealTime = Time.time + revealDelay;
            }
        }

        foreach (var car in shownCars)
        {
            if (carSlidePos.ContainsKey(car))
                carSlidePos[car] = Mathf.MoveTowards(carSlidePos[car], 0f, slideSpeed * Time.deltaTime);
        }
    }

    bool HasCarFinished(RacePositionManager.CarData car)
    {
        int laps = lapCounter.GetCurrentLap(car.carTransform.gameObject);
        return laps > lapCounter.totalLaps;
    }

    void OnGUI()
    {
        if (!showResult || fadeAlpha <= 0f) return;

        // ✅ Force this UI above everything
        GUI.depth = -9999999;
        GUI.color = new Color(1f, 1f, 1f, fadeAlpha);

        // ✅ Fullscreen responsive layout
        float panelWidth = Screen.width * 0.9f;
        float panelHeight = Screen.height * 0.9f;
        float panelX = (Screen.width - panelWidth) / 2f;
        float panelY = (Screen.height - panelHeight) / 2f;

        // Background overlay
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), MakeTex(1, 1, new Color(0f, 0f, 0f, 0.6f)));
        GUI.DrawTexture(new Rect(panelX - 5, panelY - 5, panelWidth + 10, panelHeight + 10), MakeTex(1, 1, new Color(0, 0.8f, 1f, 0.2f)));
        GUI.Box(new Rect(panelX, panelY, panelWidth, panelHeight), GUIContent.none, GUIStyle.none);

        // Header
        GUIStyle titleStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.UpperCenter,
            fontSize = fontSize + 8,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.7f, 0.9f, 1f) }
        };
        GUI.Label(new Rect(0, panelY + 10, Screen.width, 40), "🏎️ RACE RESULTS 🏎️", titleStyle);

        GUIStyle subHeader = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.UpperCenter,
            fontSize = fontSize - 2,
            normal = { textColor = new Color(0.6f, 0.8f, 1f, 0.7f) }
        };
        GUI.Label(new Rect(0, panelY + 50, Screen.width, 30), "FINAL LAP: 01:23:456", subHeader);

        // Table headers
        float tableStartY = panelY + 90f;
        float rowHeight = 40f;
        float col1 = panelX + 60f;
        float col2 = panelX + panelWidth * 0.22f;
        float col3 = panelX + panelWidth * 0.52f;
        float col4 = panelX + panelWidth * 0.70f;
        float col5 = panelX + panelWidth * 0.85f;

        GUIStyle headerStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = fontSize,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(0.4f, 0.9f, 1f) }
        };

        GUI.Label(new Rect(col1, tableStartY, 60, rowHeight), "POS", headerStyle);
        GUI.Label(new Rect(col2, tableStartY, 150, rowHeight), "DRIVER", headerStyle);
        GUI.Label(new Rect(col3, tableStartY, 80, rowHeight), "TEAM", headerStyle);
        GUI.Label(new Rect(col4, tableStartY, 100, rowHeight), "TIME", headerStyle);
        GUI.Label(new Rect(col5, tableStartY, 80, rowHeight), "PTS", headerStyle);

        DrawLine(panelX + 20, tableStartY + rowHeight, panelX + panelWidth - 20, tableStartY + rowHeight, new Color(0.4f, 0.9f, 1f), 1f);

        int index = 0;
        foreach (var car in finalResults.OrderBy(c => c.racePosition))
        {
            if (!shownCars.Contains(car))
                continue;

            float posY = tableStartY + (index + 1) * (rowHeight + 8);
            float slideX = carSlidePos.ContainsKey(car) ? carSlidePos[car] : -Screen.width;

            // Alternate row background
            Color rowColor = (index % 2 == 0) ? new Color(0.05f, 0.15f, 0.3f, 0.6f) : new Color(0.08f, 0.18f, 0.35f, 0.6f);
            if (car.racePosition == 1) rowColor = new Color(0.8f, 0.7f, 0.2f, 0.7f);
            GUI.DrawTexture(new Rect(slideX + panelX + 15, posY, panelWidth - 30, rowHeight), MakeTex(1, 1, rowColor));

            GUIStyle textStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                normal = { textColor = (car.carTransform == playerCar) ? new Color(0.3f, 1f, 1f) : Color.white }
            };

            GUI.Label(new Rect(slideX + col1, posY, 50, rowHeight), car.racePosition.ToString(), textStyle);
            GUI.Label(new Rect(slideX + col2, posY, 200, rowHeight), car.carName, textStyle);

            Texture2D teamIcon = GetTeamIcon(car.carName);
            if (teamIcon != null)
                GUI.DrawTexture(new Rect(slideX + col3, posY + 4, 28, 28), teamIcon, ScaleMode.ScaleToFit, true);

            GUI.Label(new Rect(slideX + col4, posY, 100, rowHeight), "+0." + (index * 123).ToString("000"), textStyle);
            GUI.Label(new Rect(slideX + col5, posY, 60, rowHeight), (25 - (index * 2)).ToString(), textStyle);

            index++;
        }

        GUI.color = Color.white;
    }

    Texture2D GetTeamIcon(string driver)
    {
        driver = driver.ToLower();
        if (driver.Contains("hamilton") || driver.Contains("russell")) return mercedesIcon;
        if (driver.Contains("lecreck") || driver.Contains("sain")) return ferrariIcon;
        if (driver.Contains("max") || driver.Contains("vert")) return redBullIcon;
        if (driver.Contains("noris")) return mclarenIcon;
        if (driver.Contains("alonso") || driver.Contains("ocon")) return alpineIcon;
        return defaultIcon;
    }

    private void DrawLine(float x1, float y1, float x2, float y2, Color color, float width)
    {
        Matrix4x4 matrix = GUI.matrix;
        Color savedColor = GUI.color;
        GUI.color = color;
        float angle = Mathf.Rad2Deg * Mathf.Atan2(y2 - y1, x2 - x1);
        float length = Vector2.Distance(new Vector2(x1, y1), new Vector2(x2, y2));
        GUIUtility.RotateAroundPivot(angle, new Vector2(x1, y1));
        GUI.DrawTexture(new Rect(x1, y1, length, width), MakeTex(1, 1, color));
        GUI.matrix = matrix;
        GUI.color = savedColor;
    }

    private Texture2D MakeTex(int width, int height, Color col)
    {
        Color[] pix = new Color[width * height];
        for (int i = 0; i < pix.Length; i++)
            pix[i] = col;
        Texture2D tex = new Texture2D(width, height);
        tex.SetPixels(pix);
        tex.Apply();
        return tex;
    }
}
