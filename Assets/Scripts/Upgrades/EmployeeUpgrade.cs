using System;
using UnityEngine;

/// <summary>
/// Target upgrade untuk merekrut karyawan. Setiap level membeli satu karyawan
/// yang langsung dimunculkan dari prefab. Saat tidak ada level tersisa,
/// UI upgrade (pad) disembunyikan.
/// </summary>
[DisallowMultipleComponent]
public class EmployeeUpgrade : MonoBehaviour, IUpgradeable
{
    [Serializable]
    public struct HireLevel
    {
        public int cost;

        [Tooltip("Titik muncul karyawan untuk level ini. Kosong = Spawn Point utama.")]
        public Transform spawnPoint;
    }

    [Header("Karyawan")]
    [Tooltip("Prefab karyawan yang dimunculkan saat upgrade.")]
    [SerializeField] private GameObject employeePrefab;

    [Tooltip("Titik muncul default jika level tidak punya titik sendiri.")]
    [SerializeField] private Transform spawnPoint;

    [Tooltip("Parent hasil spawn. Kosong = tidak diberi parent.")]
    [SerializeField] private Transform employeesParent;

    [Header("Biaya Upgrade")]
    [Tooltip("Level 1 = belum ada karyawan. Tiap entri membeli satu karyawan.")]
    [SerializeField] private HireLevel[] levels =
    {
        new HireLevel { cost = 100 },
    };

    [Header("UI Upgrade")]
    [Tooltip("Panel UI yang disembunyikan saat semua level sudah dibeli.")]
    [SerializeField] private RectTransform upgradePad;

    private int _hired;

    /// <summary>Level saat ini; 1 berarti kondisi awal (belum ada karyawan).</summary>
    public int Level => _hired + 1;

    /// <summary>Jumlah karyawan yang sudah direkrut.</summary>
    public int EmployeeCount => _hired;

    public bool CanUpgrade => levels != null && _hired < levels.Length;

    public int NextUpgradeCost => CanUpgrade ? levels[_hired].cost : 0;

    public int MaxEmployees => levels != null ? levels.Length : 0;

    private void Awake()
    {
        if (employeePrefab == null)
        {
            Debug.LogWarning(
                "EmployeeUpgrade: employeePrefab belum diisi.",
                this
            );
        }

        UpdatePad();
    }

    public void ApplyUpgrade()
    {
        if (!CanUpgrade) return;

        HireLevel level = levels[_hired];

        SpawnEmployee(
            level.spawnPoint != null ? level.spawnPoint : spawnPoint
        );

        _hired++;

        UpdatePad();
    }

    private void SpawnEmployee(Transform point)
    {
        if (employeePrefab == null) return;

        Vector3 position = point != null ? point.position : transform.position;
        Quaternion rotation = point != null
            ? point.rotation
            : Quaternion.identity;

        GameObject employee = employeesParent != null
            ? Instantiate(employeePrefab, position, rotation, employeesParent)
            : Instantiate(employeePrefab, position, rotation);

        employee.name = $"Employee_{_hired + 1}";
    }

    private void UpdatePad()
    {
        if (upgradePad == null) return;

        upgradePad.gameObject.SetActive(CanUpgrade);
    }
}
