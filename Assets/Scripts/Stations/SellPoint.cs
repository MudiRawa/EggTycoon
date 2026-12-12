using UnityEngine;

/// <summary>
/// Meja kasir / titik jual: paket telur yang digendong pemain ditukar menjadi uang.
/// </summary>
[RequireComponent(typeof(Collider))]
public class SellPoint : MonoBehaviour
{
    [Header("Penjualan")]
    [SerializeField] private int pricePerPack = 12;
    [SerializeField] private float sellRadius = 2.5f;
    [SerializeField] private float sellInterval = 0.1f;

    private Collider _collider;
    private float _sellTimer;

    private void Awake()
    {
        _collider = GetComponent<Collider>();
    }

    private void Update()
    {
        CarrySystem carry = CarrySystem.Instance;
        if (carry == null || carry.CurrentType != ResourceType.EggPack || carry.Count <= 0) return;
        if (!InRange(carry.transform.position)) return;

        _sellTimer += Time.deltaTime;
        if (_sellTimer < sellInterval) return;
        _sellTimer = 0f;

        if (carry.Remove(1) <= 0) return;
        Wallet.Add(pricePerPack);
    }

    private bool InRange(Vector3 point)
    {
        if (_collider == null) return Vector3.Distance(transform.position, point) <= sellRadius;

        Vector3 closest = _collider.ClosestPoint(point);
        return (closest - point).sqrMagnitude <= sellRadius * sellRadius;
    }
}
