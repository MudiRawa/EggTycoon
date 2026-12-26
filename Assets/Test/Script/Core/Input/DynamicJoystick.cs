using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class DynamicJoystick : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private RectTransform canvasRect;
    [SerializeField] private RectTransform baseRect;
    [SerializeField] private RectTransform handleRect;

    [Header("Joystick Settings")]
    [SerializeField] private float radiusPixels = 52f;
    [SerializeField] private float deadZone = 0.12f;

    public Vector2 Value { get; private set; }
    public bool IsActive { get; private set; }

    private enum InputSource
    {
        None,
        Touch,
        Mouse
    }

    private InputSource source = InputSource.None;

    private Vector2 origin;
    private Vector2 current;
    private float radius;

    private void Awake()
    {
        baseRect.gameObject.SetActive(false);
        UpdateRadius();
    }

    private void Update()
    {
        if (!IsActive)
        {
            CheckStart();
        }

        if (!IsActive)
            return;

        if (source == InputSource.Touch)
        {
            if (Touchscreen.current == null ||
                !Touchscreen.current.primaryTouch.press.isPressed)
            {
                Release();
                return;
            }

            current = Touchscreen.current.primaryTouch.position.ReadValue();
        }
        else if (source == InputSource.Mouse)
        {
            if (Mouse.current == null ||
                !Mouse.current.leftButton.isPressed)
            {
                Release();
                return;
            }

            current = Mouse.current.position.ReadValue();
        }

        UpdateJoystick();
    }

    private void CheckStart()
    {
        // Touchscreen.
        if (Touchscreen.current != null &&
            Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            Vector2 touchPosition =
                Touchscreen.current.primaryTouch.position.ReadValue();

            // Abaikan sentuhan jika berada di atas UI.
            if (EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject(
                    Touchscreen.current.primaryTouch.touchId.ReadValue()))
            {
                return;
            }

            source = InputSource.Touch;

            origin = current = touchPosition;

            Begin();
            return;
        }

        // Mouse untuk testing desktop.
        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame)
        {
            Vector2 mousePosition =
                Mouse.current.position.ReadValue();

            // Abaikan klik jika berada di atas UI.
            if (EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            source = InputSource.Mouse;

            origin = current = mousePosition;

            Begin();
        }
    }

    private void Begin()
    {
        IsActive = true;
        Value = Vector2.zero;

        UpdateRadius();

        baseRect.gameObject.SetActive(true);
        baseRect.SetAsLastSibling();

        UpdateBasePosition();
        UpdateJoystick();
    }

    private void UpdateRadius()
    {
        float scale = Mathf.Max(0.01f,
            GetComponentInParent<Canvas>().scaleFactor);

        radius = radiusPixels / scale;

        baseRect.sizeDelta = Vector2.one * radius * 2f;

        handleRect.sizeDelta =
            Vector2.one * (radius * 0.8f);
    }

    private void UpdateBasePosition()
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            origin,
            null,
            out Vector2 localPoint
        );

        baseRect.anchoredPosition = localPoint;
    }

    private void UpdateJoystick()
    {
        Vector2 delta = current - origin;
        float distance = delta.magnitude;

        // Batasi pergerakan handle agar tidak keluar dari lingkaran luar
        float normalizedDistance = Mathf.Min(1f, distance / radius);

        Vector2 direction = distance > 0.001f
            ? delta / distance
            : Vector2.zero;

        float magnitude = 0f;

        if (normalizedDistance > deadZone)
        {
            float t = (normalizedDistance - deadZone) / (1f - deadZone);
            magnitude = Mathf.Min(1f, 0.12f + 0.88f * Mathf.Pow(t, 1.25f));
        }

        Value = direction * magnitude;

        // Hanya handle yang bergerak
        handleRect.anchoredPosition = direction * normalizedDistance * radius;
    }

    public void Release()
    {
        IsActive = false;
        source = InputSource.None;

        Value = Vector2.zero;

        if (baseRect != null)
            baseRect.gameObject.SetActive(false);
    }
}
