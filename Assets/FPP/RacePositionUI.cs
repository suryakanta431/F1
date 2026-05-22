using UnityEngine;
using TMPro;
using System.Collections.Generic;

public class RacePositionUI : MonoBehaviour
{
    [Header("References")]
    public Transform playerCar;
    public List<Transform> opponentCars = new List<Transform>();
    public TextMeshProUGUI positionText;

    private int playerPosition;
    private int totalCars;

    void Start()
    {
        totalCars = 1 + opponentCars.Count;

        if (positionText == null)
            Debug.LogError("❌ RacePositionUI: 'positionText' is not assigned in the Inspector!");

        if (playerCar == null)
            Debug.LogError("❌ RacePositionUI: 'playerCar' is not assigned!");

        if (opponentCars.Count == 0)
            Debug.LogWarning("⚠️ RacePositionUI: No opponent cars assigned!");
    }

    void Update()
    {
        if (playerCar == null)
        {
            Debug.LogError("❌ RacePositionUI: Player car is missing!");
            return;
        }

        playerPosition = 1; // Default: 1st place

        foreach (Transform car in opponentCars)
        {
            if (car == null)
            {
                Debug.LogWarning("⚠️ RacePositionUI: One opponent car is missing or destroyed!");
                continue;
            }

            // Basic comparison on z-axis
            if (car.position.z > playerCar.position.z)
                playerPosition++;
        }

        if (positionText != null)
        {
            positionText.text = $"Position: {playerPosition}/{totalCars}";
        }
        else
        {
            Debug.LogWarning("⚠️ RacePositionUI: positionText is null — please assign it in Inspector.");
        }
    }
    public int GetCurrentPosition()
    {
        return playerPosition;
    }

    public int GetTotalCars()
    {
        return totalCars;
    }

}
