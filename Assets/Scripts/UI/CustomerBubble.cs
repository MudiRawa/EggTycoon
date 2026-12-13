
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class CustomerBubble : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform bubbleVisual;
    [SerializeField] private Image requestImage;
    [SerializeField] private Camera targetCamera;

    [Header("Show Animation")]
    [SerializeField] private float showDuration = 0.3f;
    [SerializeField] private float overshootScale = 1.15f;
    [SerializeField] private float squeezeAmount = 0.08f;

    [Header("Hide Animation")]
    [SerializeField] private float hideDuration = 0.18f;

    private Vector3 originalScale;
    private Coroutine animationCoroutine;

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (bubbleVisual == null)
            return;

        originalScale = bubbleVisual.localScale;

        // Bubble disembunyikan ketika Buyer dibuat.
        bubbleVisual.localScale = Vector3.zero;
        bubbleVisual.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        if (bubbleVisual == null ||
            !bubbleVisual.gameObject.activeSelf)
            return;

        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null)
            return;

        Vector3 direction =
            bubbleVisual.position - targetCamera.transform.position;

        bubbleVisual.rotation =
            Quaternion.LookRotation(direction);
    }

    public void Show(Sprite requestSprite)
    {
        if (bubbleVisual == null)
            return;

        if (requestImage != null)
            requestImage.sprite = requestSprite;

        if (animationCoroutine != null)
            StopCoroutine(animationCoroutine);

        bubbleVisual.gameObject.SetActive(true);

        animationCoroutine = StartCoroutine(ShowAnimation());
    }

    public void Hide()
    {
        if (bubbleVisual == null ||
            !bubbleVisual.gameObject.activeSelf)
            return;

        if (animationCoroutine != null)
            StopCoroutine(animationCoroutine);

        animationCoroutine = StartCoroutine(HideAnimation());
    }

    private IEnumerator ShowAnimation()
    {
        float duration = Mathf.Max(0.01f, showDuration);
        float timer = 0f;

        Vector3 targetScale = originalScale * overshootScale;

        // Pop.
        while (timer < duration * 0.7f)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(
                timer / (duration * 0.7f));

            float eased = 1f - Mathf.Pow(1f - t, 3f);

            bubbleVisual.localScale =
                Vector3.Lerp(Vector3.zero, targetScale, eased);

            yield return null;
        }

        // Squeeze.
        timer = 0f;

        while (timer < duration * 0.3f)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(
                timer / (duration * 0.3f));

            float squeeze = Mathf.Sin(t * Mathf.PI);

            bubbleVisual.localScale =
                originalScale * (1f - squeeze * squeezeAmount);

            yield return null;
        }

        bubbleVisual.localScale = originalScale;
        animationCoroutine = null;
    }

    private IEnumerator HideAnimation()
    {
        float duration = Mathf.Max(0.01f, hideDuration);
        float timer = 0f;

        Vector3 startScale = bubbleVisual.localScale;

        while (timer < duration)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);
            float eased = t * t * t;

            bubbleVisual.localScale =
                Vector3.Lerp(startScale, Vector3.zero, eased);

            yield return null;
        }

        bubbleVisual.localScale = Vector3.zero;
        bubbleVisual.gameObject.SetActive(false);

        animationCoroutine = null;
    }
}
