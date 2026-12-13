
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChickenUpgradeAnimation : MonoBehaviour
{
    [Header("Chicken Prefab")]
    [SerializeField] private GameObject chickenPrefab;
    [SerializeField] private Transform chickenParent;

    [Header("Spawn Position")]
    [SerializeField] private Vector3 spawnOffset = new Vector3(1.5f, 0f, 0f);

    [Header("Animation Settings")]
    [SerializeField] private float growDuration = 0.25f;
    [SerializeField] private float overshootScale = 1.12f;
    [SerializeField] private float squeezeAmount = 0.08f;
    [SerializeField] private float squeezeDuration = 0.12f;

    private readonly List<Transform> spawnedChickens = new List<Transform>();

    public void SpawnChicken()
    {
        if (chickenPrefab == null)
        {
            Debug.LogWarning("Chicken Prefab belum diatur!");
            return;
        }

        if (chickenParent == null)
            chickenParent = transform;

        Vector3 spawnPosition;

        if (spawnedChickens.Count == 0)
        {
            spawnPosition = chickenParent.TransformPoint(spawnOffset);
        }
        else
        {
            Transform lastChicken = spawnedChickens[spawnedChickens.Count - 1];

            spawnPosition = lastChicken.position +
                lastChicken.TransformDirection(spawnOffset);
        }

        GameObject newChicken = Instantiate(
            chickenPrefab,
            spawnPosition,
            chickenParent.rotation,
            chickenParent
        );

        spawnedChickens.Add(newChicken.transform);

        StartCoroutine(PlayAnimation(newChicken.transform));
    }

    private IEnumerator PlayAnimation(Transform target)
    {
        Vector3 originalScale = target.localScale;

        target.localScale = Vector3.zero;

        // Grow animation
        float timer = 0f;
        float growTime = Mathf.Max(0.01f, growDuration);

        while (timer < growTime)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / growTime);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            float scale = Mathf.Lerp(0f, overshootScale, eased);

            target.localScale = originalScale * scale;

            yield return null;
        }

        // Squeeze animation
        timer = 0f;
        float squeezeTime = Mathf.Max(0.01f, squeezeDuration);

        while (timer < squeezeTime)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / squeezeTime);
            float squeeze = Mathf.Sin(t * Mathf.PI);

            Vector3 factor = new Vector3(
                1f - squeeze * squeezeAmount,
                1f + squeeze * squeezeAmount,
                1f - squeeze * squeezeAmount
            );

            target.localScale = Vector3.Scale(originalScale, factor);

            yield return null;
        }

        target.localScale = originalScale;
    }
}
