
using UnityEngine;

public class GrassCutter : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform toolHead;
    [SerializeField] private GrassField grassField;
    [SerializeField] private HarvesterMovement harvesterMovement;

    [Header("Cutting Settings")]
    [SerializeField] private float cuttingRadius = 0.45f;
    [SerializeField] private float sweepStep = 0.12f;

    [Header("ToolHead Rotation")]
    [SerializeField] private Vector3 rotationAxis = Vector3.up;
    [SerializeField] private float rotationSpeed = 720f;

    private Vector3 previousPosition;
    private bool initialized;

    private void Start()
    {
        if (toolHead == null ||
            grassField == null ||
            harvesterMovement == null)
        {
            Debug.LogError("GrassCutter: Reference belum lengkap.");
            enabled = false;
            return;
        }

        previousPosition = toolHead.position;
        initialized = true;
    }

    private void Update()
    {
        if (toolHead == null)
            return;

        // ToolHead selalu berputar.
        toolHead.Rotate(
            rotationAxis.normalized,
            rotationSpeed * Time.deltaTime,
            Space.Self
        );
    }

    private void LateUpdate()
    {
        if (!initialized)
            return;

        Vector3 currentPosition = toolHead.position;

        Vector3 movement = currentPosition - previousPosition;
        movement.y = 0f;

        float distance = movement.magnitude;

        int steps = Mathf.Max(
            1,
            Mathf.CeilToInt(distance / sweepStep)
        );

        bool cutSomething = false;

        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;

            Vector3 samplePosition = Vector3.Lerp(
                previousPosition,
                currentPosition,
                t
            );

            if (grassField.CutAt(samplePosition, cuttingRadius))
            {
                cutSomething = true;
            }
        }

        harvesterMovement.SetCuttingState(cutSomething);

        previousPosition = currentPosition;
    }

    private void OnDisable()
    {
        if (harvesterMovement != null)
        {
            harvesterMovement.SetCuttingState(false);
        }
    }
}
