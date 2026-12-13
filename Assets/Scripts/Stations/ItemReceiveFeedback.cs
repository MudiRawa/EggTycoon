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

    // Skala awal disimpan saat animasi baru dimulai (bukan saat animasi
    // sedang berjalan) supaya efek squeeze tidak menumpuk.
    private readonly List<Transform> targets = new();
    private readonly List<Vector3> baseScales = new();

    private Coroutine feedbackCoroutine;
    private float timer;

    public void PlayFeedback()
    {
        if (visualRoot == null)
            return;

        // Jika animasi sebelumnya belum selesai, jangan ambil skala yang
        // sedang "diperas" sebagai skala awal baru. Pakai skala awal yang
        // sudah tersimpan, lalu mulai ulang animasinya.
        if (feedbackCoroutine == null)
            CaptureBaseScales();

        timer = 0f;

        if (feedbackCoroutine != null)
            StopCoroutine(feedbackCoroutine);

        feedbackCoroutine = StartCoroutine(SqueezeAnimation());
    }

    private void CaptureBaseScales()
    {
        targets.Clear();
        baseScales.Clear();

        foreach (Transform child in visualRoot)
        {
            if (!child.gameObject.activeInHierarchy)
                continue;

            targets.Add(child);
            baseScales.Add(child.localScale);
        }
    }

    private IEnumerator SqueezeAnimation()
    {
        float duration = Mathf.Max(0.01f, squeezeDuration);

        while (timer < duration)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);
            float squeeze = Mathf.Sin(t * Mathf.PI);

            Vector3 factor = new Vector3(
                1f - squeeze * squeezeAmount,
                1f + squeeze * squeezeAmount,
                1f - squeeze * squeezeAmount
            );

            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i] == null)
                    continue;

                targets[i].localScale =
                    Vector3.Scale(baseScales[i], factor);
            }

            yield return null;
        }

        RestoreScales();

        feedbackCoroutine = null;
    }

    private void RestoreScales()
    {
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] != null)
                targets[i].localScale = baseScales[i];
        }
    }

    private void OnDisable()
    {
        // Jangan tinggalkan model dalam kondisi setengah diperas.
        if (feedbackCoroutine != null)
        {
            StopCoroutine(feedbackCoroutine);
            feedbackCoroutine = null;
        }

        RestoreScales();
    }
}
