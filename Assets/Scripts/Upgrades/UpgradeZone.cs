using System;
using UnityEngine;

/// <summary>
/// Area upgrade di dekat stasiun: selama pemain berdiri di area sambil membawa
/// uang, uang tersebut disetor sedikit demi sedikit ke kebutuhan upgrade.
/// Setoran tersimpan walau belum mencapai biaya, jadi pemain bisa mencicil.
/// UI world-space-nya disusun langsung di canvas dan diperbarui oleh
/// <see cref="UpgradeZoneUI"/> (tidak ada UI yang dibuat saat runtime).
/// </summary>
[DisallowMultipleComponent]
public class UpgradeZone : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("Komponen stasiun yang mengimplementasikan IUpgradeable.")]
    [SerializeField] private MonoBehaviour upgradeTarget;

    [Header("Area")]
    [Tooltip("Pusat area upgrade. Pemain harus masuk ke radius ini untuk bisa mengupgrade.")]
    [SerializeField] private Transform zoneCenter;
    [SerializeField] private float radius = 2.5f;

    [Header("Setoran")]
    [SerializeField] private float depositInterval = 0.08f;

    private int _deposited;
    private float _depositTimer;
    private bool _playerInside;

    /// <summary>Dipanggil setiap setoran atau level berubah.</summary>
    public event Action Changed;

    /// <summary>Dipanggil saat pemain masuk/keluar area.</summary>
    public event Action<bool> PresenceChanged;

    public int Deposited => _deposited;
    public int Cost => Target != null ? Target.NextUpgradeCost : 0;
    public int Remaining => Mathf.Max(0, Cost - _deposited);
    public int Level => Target != null ? Target.Level : 0;
    public bool IsMaxed => Target is { CanUpgrade: false };
    public bool CanUpgrade => Target is { CanUpgrade: true };
    public bool IsPlayerInside => _playerInside;

    /// <summary>Progres setoran menuju biaya upgrade berikutnya (0..1).</summary>
    public float Progress => Cost > 0 ? Mathf.Clamp01((float)_deposited / Cost) : 0f;

    public Transform ZoneCenter => zoneCenter != null ? zoneCenter : transform;
    public float Radius => radius;
    public IUpgradeable Target => upgradeTarget as IUpgradeable;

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
        UpdatePresence();
        TryDeposit();
    }

    /// <summary>Memeriksa apakah pemain sedang berada di dalam area.</summary>
    private void UpdatePresence()
    {
        bool inside = false;

        CarrySystem carry = CarrySystem.Instance;
        if (carry != null)
        {
            Vector3 center = ZoneCenter.position;
            inside = Vector3.Distance(center, carry.transform.position) <= radius;
        }

        if (inside == _playerInside) return;

        _playerInside = inside;
        _depositTimer = 0f;
        PresenceChanged?.Invoke(inside);
    }

    /// <summary>Mengambil uang dari gendongan pemain selama ia berada di area.</summary>
    private void TryDeposit()
    {
        IUpgradeable target = Target;
        if (target == null || !target.CanUpgrade) return;

        // Area adalah syarat utama: di luar area, UI hanya menampilkan info.
        if (!_playerInside) return;

        CarrySystem carry = CarrySystem.Instance;
        if (carry == null || carry.CurrentType != ResourceType.Money || carry.Count <= 0) return;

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

    private void OnDrawGizmosSelected()
    {
        Vector3 center = ZoneCenter != null ? ZoneCenter.position : transform.position;
        Gizmos.color = Application.isPlaying && _playerInside
            ? new Color(0.36f, 0.85f, 0.38f, 0.35f)
            : new Color(1f, 0.85f, 0.35f, 0.25f);
        Gizmos.DrawSphere(center, radius);
        Gizmos.color = new Color(1f, 0.85f, 0.35f, 1f);
        Gizmos.DrawWireSphere(center, radius);
    }
}
