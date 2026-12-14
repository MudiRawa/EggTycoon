using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

/// <summary>
/// Gerak karakter third person dengan kamera sudut tetap (rasa isometrik).
/// Desktop: WASD / panah / left stick. Mobile: sentuh & geser di mana saja (floating joystick).
/// Gerakan relatif terhadap arah kamera, di bidang XZ.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    [Header("Gerak")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float acceleration = 30f;
    [SerializeField] private float rotationSpeed = 12f;

    [Header("Kontrol Sentuh")]
    [SerializeField] private float touchRadius = 120f;
    [SerializeField] private float touchDeadzone = 0.15f;
    [SerializeField] private bool showTouchIndicator = true;

    private static Texture2D _circleTexture;

    [Header("Gambar Joystick (kosong = otomatis dari Resources/2D/HUD)")]
    [SerializeField] private Texture2D joystickDasar;
    [SerializeField] private Texture2D joystickTombol;

    private Rigidbody _rb;
    private Camera _camera;
    private Vector2 _moveInput;
    private Vector2 _touchStart;
    private Vector2 _touchCurrent;
    private bool _touchActive;
    private bool _touchOnUI;

    private static readonly List<RaycastResult> _uiHits = new();

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _rb.freezeRotation = true;
        _rb.interpolation = RigidbodyInterpolation.Interpolate;
        _camera = Camera.main;
    }

    private void Update()
    {
        _moveInput = ReadMoveInput();
    }

    private void FixedUpdate()
    {
        Vector3 direction = CameraRelativeDirection(_moveInput);
        Vector3 targetVelocity = direction * moveSpeed;

        Vector3 velocity = _rb.linearVelocity;
        Vector3 horizontal = Vector3.MoveTowards(
            new Vector3(velocity.x, 0f, velocity.z),
            targetVelocity,
            acceleration * Time.fixedDeltaTime);

        _rb.linearVelocity = new Vector3(horizontal.x, velocity.y, horizontal.z);

        if (direction.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
            _rb.MoveRotation(Quaternion.Slerp(_rb.rotation, targetRotation, rotationSpeed * Time.fixedDeltaTime));
        }
    }

    private Vector2 ReadMoveInput()
    {
        Vector2 touch = ReadTouchInput();
        if (touch.sqrMagnitude > 0.0001f) return touch;

        Vector2 input = Vector2.zero;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) input.y += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) input.y -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) input.x += 1f;
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) input.x -= 1f;
        }

        Gamepad gamepad = Gamepad.current;
        if (gamepad != null)
        {
            Vector2 stick = gamepad.leftStick.ReadValue();
            if (stick.sqrMagnitude > input.sqrMagnitude)
                input = stick;
        }

        return Vector2.ClampMagnitude(input, 1f);
    }

    /// <summary>
    /// Floating joystick: titik sentuh pertama jadi pusat, arah geser jadi input.
    /// Mouse drag dipakai saat testing di editor.
    /// </summary>
    private Vector2 ReadTouchInput()
    {
        Vector2 pointer;
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            pointer = Touchscreen.current.primaryTouch.position.ReadValue();
        else if (Mouse.current != null && Mouse.current.leftButton.isPressed)
            pointer = Mouse.current.position.ReadValue();
        else
        {
            _touchActive = false;
            _touchOnUI = false;
            return Vector2.zero;
        }

        // Sentuhan yang dimulai di atas tombol UI (pause, dll.) tidak menggerakkan karakter
        // sampai jari diangkat. Saat game di-pause, joystick juga dimatikan.
        if (_touchOnUI) return Vector2.zero;
        if (Time.timeScale <= 0f)
        {
            _touchActive = false;
            return Vector2.zero;
        }

        if (!_touchActive)
        {
            if (IsPointerOverUI(pointer))
            {
                _touchOnUI = true;
                return Vector2.zero;
            }
            _touchActive = true;
            _touchStart = pointer;
        }
        _touchCurrent = pointer;

        Vector2 delta = (_touchCurrent - _touchStart) / Mathf.Max(1f, touchRadius);
        if (delta.magnitude < touchDeadzone) return Vector2.zero;
        return Vector2.ClampMagnitude(delta, 1f);
    }

    private static bool IsPointerOverUI(Vector2 screenPosition)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null) return false;

        PointerEventData data = new(eventSystem) { position = screenPosition };
        _uiHits.Clear();
        eventSystem.RaycastAll(data, _uiHits);
        return _uiHits.Count > 0;
    }

    private Vector3 CameraRelativeDirection(Vector2 input)
    {
        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return new Vector3(input.x, 0f, input.y);

        Vector3 forward = _camera.transform.forward;
        Vector3 right = _camera.transform.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 direction = forward * input.y + right * input.x;
        return Vector3.ClampMagnitude(direction, 1f);
    }

    private void OnGUI()
    {
        if (!showTouchIndicator || !_touchActive) return;

        if (joystickDasar == null) joystickDasar = Resources.Load<Texture2D>("2D/HUD/Joystick Dasar");
        if (joystickTombol == null) joystickTombol = Resources.Load<Texture2D>("2D/HUD/Joystick Tombol");

        Texture2D dasar = joystickDasar != null ? joystickDasar : CircleTexture;
        Texture2D tombol = joystickTombol != null ? joystickTombol : CircleTexture;
        float guiStartY = Screen.height - _touchStart.y;

        // Tombol tidak keluar dari cincin dasar.
        Vector2 offset = Vector2.ClampMagnitude(_touchCurrent - _touchStart, touchRadius * 0.6f);
        Vector2 knob = _touchStart + offset;
        float guiKnobY = Screen.height - knob.y;

        GUI.color = new Color(1f, 1f, 1f, 0.85f);
        GUI.DrawTexture(new Rect(
            _touchStart.x - touchRadius,
            guiStartY - touchRadius,
            touchRadius * 2f,
            touchRadius * 2f), dasar);

        GUI.color = new Color(1f, 1f, 1f, 1f);
        GUI.DrawTexture(new Rect(
            knob.x - touchRadius * 0.5f,
            guiKnobY - touchRadius * 0.5f,
            touchRadius,
            touchRadius), tombol);

        GUI.color = Color.white;
    }

    private static Texture2D CircleTexture
    {
        get
        {
            if (_circleTexture != null) return _circleTexture;

            const int size = 64;
            _circleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float radius = size * 0.5f;
            Vector2 center = new(radius, radius);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), center);
                    float alpha = Mathf.Clamp01(radius - distance) * 0.35f;
                    _circleTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }

            _circleTexture.Apply();
            return _circleTexture;
        }
    }
}
