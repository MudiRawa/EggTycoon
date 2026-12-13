
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class BuyerNpc : MonoBehaviour
{
    [Header("Gerak")]
    [SerializeField] private float moveSpeed = 2f;
    [SerializeField] private float turnSpeed = 10f;
    [SerializeField] private float arriveDistance = 0.05f;

    [Header("Tanah")]
    [SerializeField] private float groundRayHeight = 5f;
    [SerializeField] private float groundRayLength = 20f;
    [SerializeField] private float halfHeight = 0.5f;

    [Header("Request Bubble")]
    [SerializeField] private Image bubbleImage;
    [SerializeField] private Image requestImage;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private Vector3 imageOffset = new Vector3(0f, 2f, 0f);

    [Header("Show Animation")]
    [SerializeField] private float popDuration = 0.3f;
    [SerializeField] private float overshootScale = 1.15f;
    [SerializeField] private float squeezeAmount = 0.08f;

    [Header("Hide Animation")]
    [SerializeField] private float shrinkDuration = 0.18f;

    private Vector3 _targetPosition;
    private bool _hasTarget;
    private bool _leaving;
    private bool _requestShown;
    private bool _hasMoveTarget;

    // Sistem antrean
    private bool _canShowRequest;
    private bool _hasArrived;

    private Vector3 _originalBubbleScale;
    private Coroutine _imageAnimation;
    private Canvas _bubbleCanvas;

    public bool IsLeaving => _leaving;

    private void Awake()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (bubbleImage != null)
        {
            _originalBubbleScale = bubbleImage.rectTransform.localScale;
            bubbleImage.rectTransform.localScale = Vector3.zero;
            bubbleImage.gameObject.SetActive(false);

            _bubbleCanvas = bubbleImage.GetComponentInParent<Canvas>();
        }

        if (requestImage != null)
            requestImage.gameObject.SetActive(true);
    }

    private void Start()
    {
        SnapToGround();
    }

    private void LateUpdate()
    {
        if (bubbleImage == null ||
            !bubbleImage.gameObject.activeSelf)
            return;

        if (targetCamera == null)
            targetCamera = Camera.main;

        Transform bubbleTransform = _bubbleCanvas != null
            ? _bubbleCanvas.transform
            : bubbleImage.transform;

        bubbleTransform.position = transform.position + imageOffset;

        if (targetCamera != null)
        {
            Vector3 direction =
                bubbleTransform.position - targetCamera.transform.position;

            bubbleTransform.rotation =
                Quaternion.LookRotation(direction);
        }
    }

    // Dipanggil SellPoint untuk menentukan pelanggan paling depan.
    public void SetAsFrontBuyer(bool isFront)
    {
        _canShowRequest = isFront;

        if (!isFront)
        {
            HideRequest();
            _requestShown = false;
        }
        else if (_hasArrived && !_leaving && !_requestShown)
        {
            ShowRequest();
            _requestShown = true;
        }
    }

    public void MoveTo(Vector3 position)
    {
        if (_hasMoveTarget &&
            (_targetPosition - position).sqrMagnitude < 0.0001f)
            return;

        _targetPosition = position;
        _hasTarget = true;
        _hasMoveTarget = true;
        _hasArrived = false;

        if (!_leaving)
        {
            HideRequest();
            _requestShown = false;
        }
    }

    public void Leave(Vector3 exitPosition)
    {
        _leaving = true;
        HideRequest();

        _targetPosition = exitPosition;
        _hasTarget = true;
        _hasMoveTarget = true;
    }

    private void Update()
    {
        if (!_hasTarget) return;

        Vector3 toTarget = _targetPosition - transform.position;
        toTarget.y = 0f;

        float distance = toTarget.magnitude;

        if (distance <= arriveDistance)
        {
            _hasTarget = false;
            _hasArrived = true;

            if (_leaving)
            {
                Destroy(gameObject);
                return;
            }

            if (_canShowRequest && !_requestShown)
            {
                ShowRequest();
                _requestShown = true;
            }

            return;
        }

        Vector3 direction = toTarget / distance;

        transform.position +=
            direction * Mathf.Min(moveSpeed * Time.deltaTime, distance);

        Quaternion targetRotation =
            Quaternion.LookRotation(direction, Vector3.up);

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            turnSpeed * Time.deltaTime
        );
    }

    private void ShowRequest()
    {
        if (bubbleImage == null) return;

        if (_imageAnimation != null)
            StopCoroutine(_imageAnimation);

        bubbleImage.gameObject.SetActive(true);
        _imageAnimation = StartCoroutine(ShowAnimation());
    }

    private void HideRequest()
    {
        if (bubbleImage == null ||
            !bubbleImage.gameObject.activeSelf)
            return;

        if (_imageAnimation != null)
            StopCoroutine(_imageAnimation);

        _imageAnimation = StartCoroutine(HideAnimation());
    }

    private IEnumerator ShowAnimation()
    {
        float duration = Mathf.Max(0.01f, popDuration);
        float timer = 0f;

        Vector3 targetScale = _originalBubbleScale * overshootScale;

        // Pop
        while (timer < duration * 0.7f)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / (duration * 0.7f));
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            bubbleImage.rectTransform.localScale =
                Vector3.Lerp(Vector3.zero, targetScale, eased);

            yield return null;
        }

        // Squeeze
        timer = 0f;

        while (timer < duration * 0.3f)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / (duration * 0.3f));
            float squeeze = Mathf.Sin(t * Mathf.PI);

            Vector3 scale = _originalBubbleScale;

            scale.x *= 1f + squeeze * squeezeAmount;
            scale.y *= 1f - squeeze * squeezeAmount;

            bubbleImage.rectTransform.localScale = scale;

            yield return null;
        }

        bubbleImage.rectTransform.localScale = _originalBubbleScale;
        _imageAnimation = null;
    }

    private IEnumerator HideAnimation()
    {
        float duration = Mathf.Max(0.01f, shrinkDuration);
        float timer = 0f;

        Vector3 startScale = bubbleImage.rectTransform.localScale;

        while (timer < duration)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);
            float eased = t * t * t;

            bubbleImage.rectTransform.localScale =
                Vector3.Lerp(startScale, Vector3.zero, eased);

            yield return null;
        }

        bubbleImage.rectTransform.localScale = Vector3.zero;
        bubbleImage.gameObject.SetActive(false);

        _imageAnimation = null;
    }

    private void SnapToGround()
    {
        Vector3 position = transform.position;
        float groundY = position.y;

        if (Physics.Raycast(
            position + Vector3.up * groundRayHeight,
            Vector3.down,
            out RaycastHit hit,
            groundRayLength))
        {
            groundY = hit.point.y;
        }

        transform.position = new Vector3(
            position.x,
            groundY + halfHeight,
            position.z
        );
    }
}
