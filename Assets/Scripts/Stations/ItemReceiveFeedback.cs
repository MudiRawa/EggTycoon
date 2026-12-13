
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ItemReceiveFeedback : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform visualRoot;

    [Header("Squeeze Settings")]
    [SerializeField] private float squeezeAmount = 0.08f;
    [SerializeField] private float squeezeDuration = 0.12f;

    private readonly Dictionary<Transform, Vector3> originalScales = new();
    private Coroutine feedbackCoroutine;

    public void PlayFeedback()
    {
        if (visualRoot == null)
            return;

        if (feedbackCoroutine != null)
            StopCoroutine(feedbackCoroutine);

        feedbackCoroutine = StartCoroutine(SqueezeAnimation());
    }

    private IEnumerator SqueezeAnimation()
    {
        List<Transform> targets = new();
        List<Vector3> scales = new();

        foreach (Transform child in visualRoot)
        {
            if (!child.gameObject.activeInHierarchy)
                continue;

            targets.Add(child);

            Vector3 originalScale = child.localScale;
            scales.Add(originalScale);
        }

        float duration = Mathf.Max(0.01f, squeezeDuration);
        float timer = 0f;

        while (timer < duration)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);
            float squeeze = Mathf.Sin(t * Mathf.PI);

            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i] == null)
                    continue;

                Vector3 factor = new Vector3(
                    1f - squeeze * squeezeAmount,
                    1f + squeeze * squeezeAmount,
                    1f - squeeze * squeezeAmount
                );

                targets[i].localScale =
                    Vector3.Scale(scales[i], factor);
            }

            yield return null;
        }

        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] != null)
                targets[i].localScale = scales[i];
        }

        feedbackCoroutine = null;
    }
}
