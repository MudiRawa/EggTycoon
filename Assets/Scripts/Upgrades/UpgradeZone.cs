using System;
using UnityEngine;

/// <summary>
/// Area upgrade di dekat stasiun: selama pemain berdiri di area sambil membawa
/// uang, uang tersebut disetor sedikit demi sedikit ke kebutuhan upgrade.
/// Setoran tersimpan walau belum mencapai biaya, jadi pemain bisa mencicil.
/// </summary>
public class UpgradeZone : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("Komponen stasiun yang mengimplementasikan IUpgradeable.")]
    [SerializeField] private MonoBehaviour upgradeTarget;

    [Header("Area")]
    [SerializeField] private Transform zoneCenter;
    [SerializeField] private float radius = 2.5f;

    [Header("Setoran")]
    [SerializeField] private float depositInterval = 0.08f;

    private int _deposited;
    private float _depositTimer;

    /// <summary>Dipanggil setiap setoran atau level berubah, siap dipakai UI nanti.</summary>
    public event Action Changed;

    public int Deposited => _deposited;
    public int Cost => Target != null ? Target.NextUpgradeCost : 0;
    public int Remaining => Mathf.Max(0, Cost - _deposited);
    public int Level => Target != null ? Target.Level : 0;
    public bool IsMaxed => Target is { CanUpgrade: false };

    private IUpgradeable Target
    {
        get
        {
            if (upgradeTarget == null) return null;
            return upgradeTarget as IUpgradeable;
        }
    }

    private void Awake()
    {
        if (upgradeTarget == null)
        {
            foreach (MonoBehaviour behaviour in GetComponents<MonoBehaviour>())
            {
                if (behaviour is not IUpgradeable) continue;
                upgradeTarget = behaviour;
                break;
            }
        }

        if (zoneCenter == null) zoneCenter = transform;
    }

    private void Update()
    {
        TryDeposit();
    }

    /// <summary>Mengambil uang dari gendongan pemain selama ia berada di area.</summary>
    private void TryDeposit()
    {
        IUpgradeable target = Target;
        if (target == null || !target.CanUpgrade) return;

        CarrySystem carry = CarrySystem.Instance;
        if (carry == null || carry.CurrentType != ResourceType.Money || carry.Count <= 0) return;

        Vector3 center = zoneCenter != null ? zoneCenter.position : transform.position;
        if (Vector3.Distance(center, carry.transform.position) > radius) return;

        _depositTimer += Time.deltaTime;
        if (_depositTimer < depositInterval) return;
        _depositTimer = 0f;

        if (carry.Remove(1) <= 0) return;
        _deposited++;
        Changed?.Invoke();

        if (_deposited < target.NextUpgradeCost) return;

        _deposited = 0;
        target.ApplyUpgrade();
        Changed?.Invoke();
    }
}
