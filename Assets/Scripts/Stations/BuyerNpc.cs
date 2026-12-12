using UnityEngine;

/// <summary>
/// Pembeli yang terlihat di dunia: kotak sederhana seperti karakter pemain.
/// Berjalan ke posisi antrean, menunggu dilayani, lalu pergi setelah membayar.
/// Tidak memakai fisika agar tidak mendorong pemain.
/// </summary>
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

    private Vector3 _targetPosition;
    private bool _hasTarget;
    private bool _leaving;

    public bool IsLeaving => _leaving;

    private void Start()
    {
        SnapToGround();
    }

    /// <summary>Berjalan menuju posisi antrean.</summary>
    public void MoveTo(Vector3 position)
    {
        _targetPosition = position;
        _hasTarget = true;
    }

    /// <summary>Pergi dari antrean; NPC hilang setelah sampai tujuan.</summary>
    public void Leave(Vector3 exitPosition)
    {
        _leaving = true;
        MoveTo(exitPosition);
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
            if (_leaving) Destroy(gameObject);
            return;
        }

        Vector3 direction = toTarget / distance;
        transform.position += direction * Mathf.Min(moveSpeed * Time.deltaTime, distance);

        Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.Slerp(
            transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
    }

    /// <summary>Menempelkan kotak ke permukaan tanah terdekat di bawahnya.</summary>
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

        transform.position = new Vector3(position.x, groundY + halfHeight, position.z);
    }
}
