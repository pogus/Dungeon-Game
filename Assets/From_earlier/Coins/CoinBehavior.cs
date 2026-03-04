using UnityEngine;
using PurrNet;
using System;

public class CoinBehavior : NetworkBehaviour
{
    [Header("Floating and Rotation Settings")]
    public float floatAmplitude = 0.5f;
    public float floatSpeed = 2f;
    public float rotationSpeed = 100f;
    public int coinValue = 5;

    private Vector3 startPosition;
    public AudioClip pickupSound;

    private void Start()
    {
        startPosition = transform.position;
    }

    private void Update()
    {
        // Floating effect
        float newY = startPosition.y + Mathf.Sin(Time.time * floatSpeed) * floatAmplitude;
        transform.position = new Vector3(transform.position.x, newY, transform.position.z);

        // Rotation effect
        transform.Rotate(Vector3.up, rotationSpeed * Time.deltaTime, Space.World);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!isServer) return; // Only server handles coin pickup

        if (other.CompareTag("Player"))
        {
            //var scoreManager = other.GetComponentInChildren<ScoreManager>();
            //if (scoreManager != null)
            //{
            //    scoreManager.AddCoinsServerRpc(coinValue);
            //}

            // 🔥 Play pickup sound at this position
            if (pickupSound != null)
            {
                AudioSource.PlayClipAtPoint(pickupSound, transform.position);
            }

            Despawn(); // Correct network despawn in PurrNet
        }
    }
}
