
using System;
using UnityEngine;

[DisallowMultipleComponent]
public class UpgradeZone : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private MonoBehaviour upgradeTarget;

    [Header("Area")]
    [SerializeField] private Transform zoneCenter;
    [SerializeField] private float radius = 2.5f;

    [Header("Setoran")]
    [SerializeField] private float depositInterval = 0.08f;

    private int _deposited;
    private float _depositTimer;
    private bool _playerInside;
    private bool _depositInProgress;

    public event Action Changed;
    public event Action<bool> PresenceChanged;

    public int Deposited => _deposited;
    public int Cost => Target != null ? Target.NextUpgradeCost : 0;
    public int Remaining => Mathf.Max(0, Cost - _deposited);
    public int Level => Target != null ? Target.Level : 0;
    public bool IsMaxed => Target is { CanUpgrade: false };
    public bool CanUpgrade => Target is { CanUpgrade: true };
    public bool IsPlayerInside => _playerInside;

    public float Progress =>
        Cost > 0 ? Mathf.Clamp01((float)_deposited / Cost) : 0f;

    public Transform ZoneCenter =>
        zoneCenter != null ? zoneCenter : transform;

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

        if (zoneCenter == null)
            zoneCenter = transform;
    }

    private void Update()
    {
        UpdatePresence();
        TryDeposit();
    }

    private void UpdatePresence()
    {
        bool inside = false;

        CarrySystem carry = CarrySystem.Instance;

        if (carry != null)
        {
            Vector3 center = ZoneCenter.position;

            inside = Vector3.Distance(
                center,
                carry.transform.position
            ) <= radius;
        }

        if (inside == _playerInside) return;

        _playerInside = inside;
        _depositTimer = 0f;

        PresenceChanged?.Invoke(inside);
    }

    private void TryDeposit()
    {
        IUpgradeable target = Target;

        if (target == null || !target.CanUpgrade)
            return;

        if (!_playerInside || _depositInProgress)
            return;

        CarrySystem carry = CarrySystem.Instance;

        if (carry == null ||
            carry.CurrentType != ResourceType.Money ||
            carry.Count <= 0)
            return;

        _depositTimer += Time.deltaTime;

        if (_depositTimer < depositInterval)
            return;

        CarryVisual carryVisual = carry.GetComponent<CarryVisual>();

        if (carryVisual == null)
        {
            Debug.LogWarning(
                "UpgradeZone: CarryVisual tidak ditemukan pada Player.",
                this
            );
            return;
        }

        _depositTimer = 0f;
        _depositInProgress = true;

        bool started = carryVisual.TrySendOneStraightUp(() =>
        {
            _deposited++;

            Changed?.Invoke();

            if (_deposited >= target.NextUpgradeCost)
            {
                _deposited = 0;
                target.ApplyUpgrade();

                Changed?.Invoke();
            }

            _depositInProgress = false;
        });

        if (!started)
        {
            _depositInProgress = false;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center = ZoneCenter != null
            ? ZoneCenter.position
            : transform.position;

        Gizmos.color = Application.isPlaying && _playerInside
            ? new Color(0.36f, 0.85f, 0.38f, 0.35f)
            : new Color(1f, 0.85f, 0.35f, 0.25f);

        Gizmos.DrawSphere(center, radius);

        Gizmos.color = new Color(1f, 0.85f, 0.35f, 1f);
        Gizmos.DrawWireSphere(center, radius);
    }
}
