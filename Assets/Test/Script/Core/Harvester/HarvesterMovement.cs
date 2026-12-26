
using UnityEngine;

[DefaultExecutionOrder(-80)]
public class HarvesterMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameInput gameInput;
    [SerializeField] private Transform hoseAnchor;
    [SerializeField] private Camera gameplayCamera;

    [Header("Movement - Meadow Haul")]
    [SerializeField] private float baseSpeed = 3.4f;
    [SerializeField] private float cuttingSpeed = 2.0f;
    [SerializeField] private float accelTau = 0.03f;
    [SerializeField] private float stopTau = 0.02f;

    private bool isCutting;

    [Header("Reach")]
    [SerializeField] private float reach = 6.5f;
    [SerializeField] private float sideStretch = 1.4f;
    [SerializeField] private float stretchMax = 0.5f;
    [SerializeField] private float springBack = 14f;
    [SerializeField] private float pullWhilePushing = 5f;

    [Header("Field Bounds")]
    [SerializeField] private float fieldX0 = -6f;
    [SerializeField] private float fieldWidth = 12f;
    [SerializeField] private float fieldZ0 = 0f;
    [SerializeField] private float fieldLength = 28.8f;
    [SerializeField] private float fieldMargin = 0.2f;
    [SerializeField] private float minZ = 0.25f;

    private float posX;
    private float posZ;

    private float velocityX;
    private float velocityZ;

    private float accumulator;

    private const float SIM_STEP = 1f / 60f;
    private const float MAX_FRAME_DT = 0.1f;
    private const int MAX_SIM_STEPS = 5;

    public Vector2 Velocity =>
        new Vector2(velocityX, velocityZ);

    public float CurrentSpeed =>
        Mathf.Sqrt(velocityX * velocityX +
                   velocityZ * velocityZ);

    public bool AtLimit { get; private set; }
    public bool PushingLimit { get; private set; }
    public float Stretch { get; private set; }
    public float Closeness { get; private set; }

    public void SetCuttingState(bool cutting)
    {
        isCutting = cutting;
    }

    private void Awake()
    {
        posX = transform.position.x;
        posZ = transform.position.z;
    }

    private void Update()
    {
        float dt = Mathf.Clamp(
            Time.deltaTime,
            0f,
            MAX_FRAME_DT
        );

        accumulator += dt;

        int steps = 0;

        while (accumulator >= SIM_STEP &&
               steps < MAX_SIM_STEPS)
        {
            Simulate(SIM_STEP);

            accumulator -= SIM_STEP;
            steps++;
        }

        if (steps >= MAX_SIM_STEPS)
            accumulator = 0f;
    }

    private void Simulate(float dt)
    {
        Vector2 input = GetWorldInput();

        float magnitude = input.magnitude;

        float currentBaseSpeed = isCutting
            ? cuttingSpeed
            : baseSpeed;

        float tau = magnitude > 0.01f
            ? accelTau
            : stopTau;

        float k = 1f - Mathf.Exp(-dt / tau);

        velocityX +=
            (input.x * currentBaseSpeed - velocityX) * k;

        velocityZ +=
            (input.y * currentBaseSpeed - velocityZ) * k;

        if (magnitude <= 0.01f &&
            CurrentSpeed < 0.05f)
        {
            velocityX = 0f;
            velocityZ = 0f;
        }

        float dx = posX - hoseAnchor.position.x;
        float dz = posZ - hoseAnchor.position.z;

        float distance = ReachMetric(dx, dz);

        if (distance > reach - 0.001f)
        {
            Vector2 normal = ReachNormal(dx, dz);

            float r = Mathf.Clamp01(
                (distance - reach) / stretchMax
            );

            float radialVelocity =
                velocityX * normal.x +
                velocityZ * normal.y;

            if (radialVelocity > 0f)
            {
                float keep = (1f - r) * (1f - r);

                velocityX -=
                    normal.x * radialVelocity * (1f - keep);

                velocityZ -=
                    normal.y * radialVelocity * (1f - keep);
            }
        }

        posX += velocityX * dt;
        posZ += velocityZ * dt;

        ClampToField();

        dx = posX - hoseAnchor.position.x;
        dz = posZ - hoseAnchor.position.z;

        distance = ReachMetric(dx, dz);

        PushingLimit = false;

        float over = 0f;

        if (distance > reach - 0.02f)
        {
            Vector2 normal = ReachNormal(dx, dz);

            if (magnitude > 0.2f)
            {
                float outwardInput =
                    (input.x * normal.x +
                     input.y * normal.y) / magnitude;

                PushingLimit = outwardInput > 0.35f;
            }
        }

        if (distance > reach)
        {
            over = Mathf.Min(
                stretchMax,
                distance - reach
            );

            float pullRate = PushingLimit
                ? pullWhilePushing
                : springBack;

            over *= Mathf.Exp(-pullRate * dt);

            float factor = (reach + over) / distance;

            posX =
                hoseAnchor.position.x + dx * factor;

            posZ =
                hoseAnchor.position.z + dz * factor;

            if (!PushingLimit)
            {
                Vector2 normal = ReachNormal(dx, dz);

                float radialVelocity =
                    velocityX * normal.x +
                    velocityZ * normal.y;

                if (radialVelocity > 0f)
                {
                    velocityX -= normal.x * radialVelocity;
                    velocityZ -= normal.y * radialVelocity;
                }
            }

            if (over < 0.001f)
                over = 0f;
        }

        if ((posX <= fieldX0 + fieldMargin &&
             velocityX < 0f) ||
            (posX >= fieldX0 + fieldWidth - fieldMargin &&
             velocityX > 0f))
        {
            velocityX = 0f;
        }

        if ((posZ <= minZ && velocityZ < 0f) ||
            (posZ >= fieldZ0 + fieldLength - fieldMargin &&
             velocityZ > 0f))
        {
            velocityZ = 0f;
        }

        float currentDistance = ReachMetric(
            posX - hoseAnchor.position.x,
            posZ - hoseAnchor.position.z
        );

        AtLimit = currentDistance >= reach - 0.02f;
        Stretch = over / stretchMax;
        Closeness = currentDistance / reach;

        transform.position = new Vector3(
            posX,
            transform.position.y,
            posZ
        );
    }

    private Vector2 GetWorldInput()
    {
        if (gameInput == null)
            return Vector2.zero;

        Vector2 screenInput = gameInput.Move;

        if (gameplayCamera == null)
        {
            return new Vector2(
                -screenInput.x,
                screenInput.y
            );
        }

        Vector3 right = gameplayCamera.transform.right;
        Vector3 up = gameplayCamera.transform.up;

        right.y = 0f;
        up.y = 0f;

        right.Normalize();
        up.Normalize();

        Vector3 worldDirection =
            right * screenInput.x +
            up * screenInput.y;

        return new Vector2(
            worldDirection.x,
            worldDirection.z
        );
    }

    private float ReachMetric(float dx, float dz)
    {
        float ax = Mathf.Abs(dx) / sideStretch;
        float az = Mathf.Abs(dz);

        return Mathf.Sqrt(ax * ax + az * az);
    }

    private Vector2 ReachNormal(float dx, float dz)
    {
        float gx = dx / (sideStretch * sideStretch);
        float gz = dz;

        Vector2 normal = new Vector2(gx, gz);

        return normal.sqrMagnitude > 0.000001f
            ? normal.normalized
            : Vector2.zero;
    }

    private void ClampToField()
    {
        posX = Mathf.Clamp(
            posX,
            fieldX0 + fieldMargin,
            fieldX0 + fieldWidth - fieldMargin
        );

        posZ = Mathf.Clamp(
            posZ,
            minZ,
            fieldZ0 + fieldLength - fieldMargin
        );
    }

    private void OnDrawGizmosSelected()
    {
        if (hoseAnchor == null)
            return;

        Gizmos.color = Color.yellow;

        Vector3 center = hoseAnchor.position;
        Vector3 previous = Vector3.zero;

        for (int i = 0; i <= 64; i++)
        {
            float angle = i / 64f * Mathf.PI * 2f;

            Vector3 point = center + new Vector3(
                Mathf.Cos(angle) * reach * sideStretch,
                0f,
                Mathf.Sin(angle) * reach
            );

            if (i > 0)
                Gizmos.DrawLine(previous, point);

            previous = point;
        }
    }


    private void OnDisable()
    {
        velocityX = 0f;
        velocityZ = 0f;

        accumulator = 0f;
        isCutting = false;
    }

}
