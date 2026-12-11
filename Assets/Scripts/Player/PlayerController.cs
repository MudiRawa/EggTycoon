using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gerak karakter third person dengan kamera sudut tetap (rasa isometrik).
/// Input: WASD / panah (keyboard) atau left stick (gamepad).
/// Gerakan relatif terhadap arah kamera, di bidang XZ.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class PlayerController : MonoBehaviour
{
    [Header("Gerak")]
    [SerializeField] private float moveSpeed = 3f;
    [SerializeField] private float acceleration = 30f;
    [SerializeField] private float rotationSpeed = 12f;

    private Rigidbody _rb;
    private Camera _camera;
    private Vector2 _moveInput;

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

    private static Vector2 ReadMoveInput()
    {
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
}
