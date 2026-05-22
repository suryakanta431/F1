using UnityEngine;
using System.Collections.Generic;
using TMPro;

public class LapCounter : MonoBehaviour
{
    [Header("Lap Settings")]
    public int totalLaps = 3; // Number of laps in total
    public GameObject playerCar;
    public List<GameObject> opponentCars = new List<GameObject>();

    [Header("UI (Optional)")]
    public TextMeshProUGUI playerLapText;

    private Dictionary<GameObject, int> currentLap = new Dictionary<GameObject, int>();
    private Dictionary<GameObject, float> lastTriggerTime = new Dictionary<GameObject, float>();
    public float triggerCooldown = 2f; // seconds before next valid trigger

    private void Start()
    {
        // Initialize all cars with lap = 0 (not started)
        if (playerCar != null)
            currentLap[playerCar] = 0;

        foreach (GameObject car in opponentCars)
        {
            if (car != null)
                currentLap[car] = 0;
        }

        // Initialize UI
        if (playerLapText != null && playerCar != null)
            playerLapText.text = "Lap: 0/" + totalLaps;
    }

    private void OnTriggerEnter(Collider other)
    {
        GameObject car = other.gameObject;

        // Only process for registered cars
        if (!currentLap.ContainsKey(car))
            return;

        // Prevent double-counting (if car stays in trigger)
        if (lastTriggerTime.ContainsKey(car) && Time.time - lastTriggerTime[car] < triggerCooldown)
            return;

        lastTriggerTime[car] = Time.time;

        // Increase lap counter
        currentLap[car]++;

        // If it's the first crossing, the race just started (Lap 1 begins)
        if (currentLap[car] == 1)
        {
            Debug.Log(car.name + " started Lap 1!");
            if (car == playerCar && playerLapText != null)
                playerLapText.text = "Lap: 1/" + totalLaps;
        }
        else if (currentLap[car] <= totalLaps)
        {
            // Normal lap transition
            Debug.Log(car.name + " completed Lap " + (currentLap[car] - 1) + " and started Lap " + currentLap[car] + ".");
            if (car == playerCar && playerLapText != null)
                playerLapText.text = "Lap: " + currentLap[car] + "/" + totalLaps;
        }

        // If the car has crossed finish line after final lap -> race finished
        if (currentLap[car] > totalLaps)
        {
            OnRaceFinish(car);
        }
    }

    private void OnRaceFinish(GameObject car)
    {
        if (car == playerCar)
        {
            Debug.Log("🏁 Player finished the race!");
            if (playerLapText != null)
                playerLapText.text = "Race Finished!";
        }
        else
        {
            Debug.Log("🏁 " + car.name + " finished the race!");
        }

        // Optionally disable controls/AI
        // Example:
        // var ai = car.GetComponent<RaceOpponentAI>();
        // if (ai != null) ai.enabled = false;
    }
    public int GetCurrentLap(GameObject car)
    {
        if (currentLap.ContainsKey(car))
            return currentLap[car];
        return 0;
    }
    public bool HasFinishedRace(Transform car)
    {
        // ✅ Checks if this car has completed more laps than totalLaps
        int currentLap = GetCurrentLap(car.gameObject);
        return currentLap > totalLaps;
    }



}
