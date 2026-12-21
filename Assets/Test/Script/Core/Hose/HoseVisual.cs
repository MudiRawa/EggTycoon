
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class HoseVisual : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform hoseAnchor;
    [SerializeField] private Transform toolHead;
    [SerializeField] private HarvesterMovement movement;

    [Header("Hose Settings")]
    [SerializeField] private int segmentCount = 18;
    [SerializeField] private int constraintIterations = 14;
    [SerializeField] private float hoseRadius = 0.085f;
    [SerializeField] private float gravity = 14f;
    [SerializeField] private float groundHeight = 0.08f;

    [Header("Hose Appearance")]
    [SerializeField] private float hoseWidth = 0.17f;
    [SerializeField] private Color hoseColor = new Color(0.16f, 0.19f, 0.20f);

    private LineRenderer line;
    private Vector3[] positions;
    private Vector3[] previousPositions;

    private float restLength = 2f;
    private float accumulatedTime;
    private float taut;

    private const float SimulationStep = 1f / 60f;

    private void Awake()
    {
        line = GetComponent<LineRenderer>();

        segmentCount = Mathf.Max(3, segmentCount);

        positions = new Vector3[segmentCount];
        previousPositions = new Vector3[segmentCount];

        line.positionCount = segmentCount;
        line.useWorldSpace = true;
        line.startWidth = hoseWidth;
        line.endWidth = hoseWidth;
        line.numCornerVertices = 4;
        line.numCapVertices = 4;

        line.material = new Material(Shader.Find("Sprites/Default"));
        line.startColor = hoseColor;
        line.endColor = hoseColor;
    }

    private void Start()
    {
        if (hoseAnchor == null || toolHead == null)
        {
            Debug.LogError("HoseVisual: Hose Anchor atau Tool Head belum diisi.");
            enabled = false;
            return;
        }

        ResetHose();
    }

    private void LateUpdate()
    {
        if (hoseAnchor == null || toolHead == null)
            return;

        Vector3 anchor = hoseAnchor.position;
        Vector3 end = toolHead.position;

        float distance = Vector3.Distance(anchor, end);

        float closeness = movement != null
            ? movement.Closeness
            : 0f;

        float stretch = movement != null
            ? movement.Stretch
            : 0f;

        float t = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(0.8f, 0.985f, closeness));

        float slack = 1f - t;

        float targetRest;

        if (slack > 0.001f)
        {
            targetRest = distance * (1f + 0.09f * slack)
                       + 0.35f * slack;
        }
        else
        {
            targetRest = distance * (0.995f - 0.02f * stretch);
        }

        float rate = targetRest > restLength
            ? 30f
            : closeness > 0.85f ? 22f : 6f;

        restLength = Mathf.Lerp(
            restLength,
            targetRest,
            1f - Mathf.Exp(-Time.deltaTime * rate)
        );

        restLength = Mathf.Max(restLength, distance * 0.97f);

        taut = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(0.9f, 0.995f, closeness));

        accumulatedTime += Mathf.Min(Time.deltaTime, 0.05f);

        while (accumulatedTime >= SimulationStep)
        {
            Simulate(SimulationStep, anchor, end);
            accumulatedTime -= SimulationStep;
        }

        line.SetPositions(positions);
    }

    private void ResetHose()
    {
        Vector3 anchor = hoseAnchor.position;
        Vector3 end = toolHead.position;

        for (int i = 0; i < segmentCount; i++)
        {
            float t = i / (float)(segmentCount - 1);

            Vector3 point = Vector3.Lerp(anchor, end, t);
            point.y = Mathf.Max(groundHeight, point.y);

            positions[i] = point;
            previousPositions[i] = point;
        }
    }

    private void Simulate(float dt, Vector3 anchor, Vector3 end)
    {
        float gravityStep = -gravity * dt * dt * (1f - 0.95f * taut);

        // Verlet integration
        for (int i = 1; i < segmentCount - 1; i++)
        {
            Vector3 current = positions[i];
            Vector3 previous = previousPositions[i];

            bool onGround = current.y <= groundHeight + 0.01f;
            float damping = onGround ? 0.72f : 0.985f;

            Vector3 velocity = current - previous;

            previousPositions[i] = current;

            positions[i] += new Vector3(
                velocity.x * damping,
                velocity.y * 0.985f + gravityStep,
                velocity.z * damping
            );
        }

        float segmentLength = restLength / (segmentCount - 1);

        // Distance constraints
        for (int iteration = 0; iteration < constraintIterations; iteration++)
        {
            positions[0] = anchor;
            positions[segmentCount - 1] = end;

            for (int i = 0; i < segmentCount - 1; i++)
            {
                Vector3 delta = positions[i + 1] - positions[i];

                float distance = delta.magnitude;
                if (distance < 0.0001f)
                    continue;

                float difference = (distance - segmentLength) / distance;

                float weightA = i == 0 ? 0f : 0.5f;
                float weightB = i + 1 == segmentCount - 1 ? 0f : 0.5f;

                float totalWeight = weightA + weightB;
                if (totalWeight <= 0f)
                    continue;

                positions[i] += delta * difference * (weightA / totalWeight);
                positions[i + 1] -= delta * difference * (weightB / totalWeight);
            }

            // Ground collision
            for (int i = 1; i < segmentCount - 1; i++)
            {
                if (positions[i].y < groundHeight)
                {
                    positions[i].y = groundHeight;
                }
            }
        }

        // Hose becomes straighter when stretched
        if (taut > 0.001f)
        {
            float strength = taut * taut * 0.45f;

            for (int i = 1; i < segmentCount - 1; i++)
            {
                float t = i / (float)(segmentCount - 1);

                Vector3 straightPosition = Vector3.Lerp(anchor, end, t);

                positions[i] = Vector3.Lerp(
                    positions[i],
                    straightPosition,
                    strength
                );

                previousPositions[i] = Vector3.Lerp(
                    previousPositions[i],
                    positions[i],
                    taut
                );
            }
        }
    }
}
