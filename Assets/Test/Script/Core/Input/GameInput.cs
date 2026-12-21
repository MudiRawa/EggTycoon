
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-90)]
public class GameInput : MonoBehaviour
{
    [SerializeField] private DynamicJoystick joystick;

    public Vector2 Move { get; private set; }

    private void Update()
    {
        Vector2 keyboardInput = Vector2.zero;

        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.isPressed ||
                Keyboard.current.upArrowKey.isPressed)
                keyboardInput.y += 1;

            if (Keyboard.current.sKey.isPressed ||
                Keyboard.current.downArrowKey.isPressed)
                keyboardInput.y -= 1;

            if (Keyboard.current.aKey.isPressed ||
                Keyboard.current.leftArrowKey.isPressed)
                keyboardInput.x -= 1;

            if (Keyboard.current.dKey.isPressed ||
                Keyboard.current.rightArrowKey.isPressed)
                keyboardInput.x += 1;
        }

        // Mencegah gerakan diagonal lebih cepat.
        keyboardInput = Vector2.ClampMagnitude(keyboardInput, 1f);

        // Joystick diprioritaskan ketika sedang digunakan.
        if (joystick != null &&
            joystick.IsActive &&
            joystick.Value.sqrMagnitude > 0.0001f)
        {
            Move = joystick.Value;
        }
        else
        {
            Move = keyboardInput;
        }
    }
}
