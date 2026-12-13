
using System.Collections;
using UnityEngine;

public class ConveyorBuildAnimation : MonoBehaviour
{
    [Header("Animation Settings")]
    [SerializeField] private float buildDuration = 0.3f;
    [SerializeField] private float overshootScale = 1.12f;
    [SerializeField] private float squeezeAmount = 0.08f;
    [SerializeField] private float squeezeDuration = 0.12f;

    private Vector3 originalScale;
    private Coroutine animationCoroutine;

    private void Awake()
    {
        originalScale = transform.localScale;
    }

    private void Start()
    {
        PlayBuildAnimation();
    }

    public void PlayBuildAnimation()
    {
        if (animationCoroutine != null)
            StopCoroutine(animationCoroutine);

        animationCoroutine = StartCoroutine(BuildAnimation());
    }

    private IEnumerator BuildAnimation()
    {
        transform.localScale = Vector3.zero;

        // Animasi membesar.
        float timer = 0f;
        float duration = Mathf.Max(0.01f, buildDuration);

        while (timer < duration)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            float scale = Mathf.Lerp(0f, overshootScale, eased);
            transform.localScale = originalScale * scale;

            yield return null;
        }

        // Efek squeeze setelah conveyor terbentuk.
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

            transform.localScale = Vector3.Scale(
                originalScale,
                factor
            );

            yield return null;
        }

        transform.localScale = originalScale;
        animationCoroutine = null;
    }
}
