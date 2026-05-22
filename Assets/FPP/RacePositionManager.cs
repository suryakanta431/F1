using UnityEngine;
using System.Collections.Generic;
using System.Linq;

public class RacePositionManager : MonoBehaviour
{
    [System.Serializable]
    public class CarData
    {
        public string carName;
        public Transform carTransform;   // Assign Player or AI car transform
        [HideInInspector] public int currentWaypointIndex;
        [HideInInspector] public float distanceToNextWaypoint;
        [HideInInspector] public int racePosition;
        [HideInInspector] public float totalProgress;
    }

    [Header("References")]
    public LapCounter lapCounter;  // Assign your LapCounter object here

    [Header("Track Waypoints")]
    public Transform[] waypoints;  // Assign all track waypoints in order

    [Header("Cars")]
    public List<CarData> cars = new List<CarData>();  // Add player and opponent cars

    [Header("UI Settings")]
    [Range(0.5f, 3f)] public float guiScale = 1f;

    private bool raceFinished = false; // 👈 Freeze control

    void Update()
    {
        if (lapCounter == null)
        {
            Debug.LogError("❌ RacePositionManager: LapCounter not assigned!");
            return;
        }

        if (cars == null || cars.Count == 0)
        {
            Debug.LogWarning("⚠️ RacePositionManager: No cars in the list!");
            return;
        }

        // ✅ Check if player finished the race
        if (PlayerHasFinished())
        {
            if (!raceFinished)
            {
                // Lock positions exactly when player finishes
                UpdateCarProgress();
                SortCarsByProgress();
                AssignPositions();

                raceFinished = true;

                // Stop LapCounter from counting any further laps
                lapCounter.enabled = false;

                Debug.Log("🏁 Race finished! Positions and lap count locked.");
            }

            return; // ✅ Freeze everything after race ends
        }

        // Normal update (while race is ongoing)
        UpdateCarProgress();
        SortCarsByProgress();
        AssignPositions();
    }

    bool PlayerHasFinished()
    {
        if (lapCounter == null || lapCounter.playerCar == null)
            return false;

        int playerLap = GetLapForCar(lapCounter.playerCar);
        int totalLaps = lapCounter.totalLaps;

        // ✅ Detect final lap complete (player crosses finish)
        return playerLap > totalLaps;
    }

    void UpdateCarProgress()
    {
        foreach (var car in cars)
        {
            if (car == null || car.carTransform == null)
                continue;

            float minDist = float.MaxValue;
            int nearestIndex = 0;

            for (int i = 0; i < waypoints.Length; i++)
            {
                if (waypoints[i] == null) continue;
                float dist = Vector3.Distance(car.carTransform.position, waypoints[i].position);
                if (dist < minDist)
                {
                    minDist = dist;
                    nearestIndex = i;
                }
            }

            car.currentWaypointIndex = nearestIndex;
            int nextIndex = (nearestIndex + 1) % waypoints.Length;
            car.distanceToNextWaypoint = Vector3.Distance(car.carTransform.position, waypoints[nextIndex].position);

            int lap = GetLapForCar(car.carTransform.gameObject);
            car.totalProgress = (lap * waypoints.Length) + nearestIndex + (1f - Mathf.Clamp01(car.distanceToNextWaypoint / 100f));
        }
    }

    int GetLapForCar(GameObject car)
    {
        var field = typeof(LapCounter).GetField("currentLap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (field == null) return 0;

        var dict = field.GetValue(lapCounter) as Dictionary<GameObject, int>;
        if (dict == null || !dict.ContainsKey(car))
            return 0;

        return dict[car];
    }

    void SortCarsByProgress()
    {
        cars = cars.OrderByDescending(c => c.totalProgress).ToList();
    }

    void AssignPositions()
    {
        for (int i = 0; i < cars.Count; i++)
        {
            cars[i].racePosition = i + 1;
        }
    }

    public int GetPlayerPosition(string playerName)
    {
        var car = cars.FirstOrDefault(c => c.carName == playerName);
        return car != null ? car.racePosition : -1;
    }

    void OnGUI()
    {
        if (cars == null || cars.Count == 0)
        {
            GUILayout.Label("⚠️ No cars registered!");
            return;
        }

        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, Vector3.one * guiScale);
        GUI.color = Color.white;

        GUILayout.BeginArea(new Rect(10, 10, 250, 500));
        GUILayout.Label("<b>🏁 Race Positions</b>");

        foreach (var car in cars)
        {
            if (car == null || car.carTransform == null)
                continue;

            int lap = GetLapForCar(car.carTransform.gameObject);
            GUILayout.Label($"{car.racePosition}. {car.carName} | Lap: {lap}");
        }

        GUILayout.EndArea();

        GUI.matrix = Matrix4x4.identity;
    }
}
