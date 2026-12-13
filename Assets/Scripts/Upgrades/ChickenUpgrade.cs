using System;
using UnityEngine;

/// <summary>
/// Target upgrade kandang ayam: setiap level mengaktifkan satu ayam tambahan
/// (level 1 = 1 ayam, level 2 = 2 ayam, level 3 = 3 ayam) dan memindahkan UI
/// upgrade ke ayam yang baru aktif. Saat semua ayam sudah aktif UI disembunyikan.
/// </summary>
[DisallowMultipleComponent]
public class ChickenUpgrade : MonoBehaviour, IUpgradeable
{
    [Serializable]
    public struct UpgradeLevel
    {
        public int cost;
    }

    [Header("Ayam per Level")]
    [Tooltip("Ayam untuk level 1, 2, 3, ... Level 1 hanya mengaktifkan ayam pertama.")]
    [SerializeField] private Transform[] chickens;

    [Header("Biaya Upgrade")]
    [Tooltip("Biaya upgrade level 1 -> 2, lalu 2 -> 3, dst.")]
    [SerializeField] private UpgradeLevel[] upgradeLevels =
    {
        new UpgradeLevel { cost = 25 },
        new UpgradeLevel { cost = 50 },
    };

    [Header("UI Upgrade")]
    [Tooltip("Panel UI yang ikut berpindah mengikuti ayam aktif.")]
    [SerializeField] private RectTransform upgradePad;
    [Tooltip("Posisi panel relatif terhadap ayam (world space).")]
    [SerializeField] private Vector3 padOffset = new(0f, 0.3f, -1.2f);

    private int _level = 1;

    /// <summary>Dipanggil setiap jumlah ayam aktif berubah (termasuk saat Awake).</summary>
    public event Action<int> LevelChanged;

    public int Level => _level;

    /// <summary>Jumlah ayam yang sedang aktif (level 1 = 1 ayam).</summary>
    public int ChickenCount => _level;

    public int MaxLevel => Mathf.Min(
        chickens != null ? chickens.Length : 1,
        upgradeLevels != null ? upgradeLevels.Length + 1 : 1);

    public bool CanUpgrade => _level < MaxLevel;

    /// <summary>Transform ayam ke-index (0 = ayam pertama). Null jika di luar daftar.</summary>
    public Transform GetChicken(int index)
    {
        if (chickens == null || index < 0 || index >= chickens.Length)
            return null;

        return chickens[index];
    }

    public int NextUpgradeCost =>
        CanUpgrade && upgradeLevels != null ? upgradeLevels[_level - 1].cost : 0;

    private void Awake()
    {
        if (chickens == null || chickens.Length == 0)
        {
            Debug.LogWarning(
                "ChickenUpgrade: daftar ayam belum diisi.",
                this
            );
        }

        ApplyLevel();
    }

    public void ApplyUpgrade()
    {
        if (!CanUpgrade) return;

        _level++;
        ApplyLevel();
    }

    private void ApplyLevel()
    {
        if (chickens != null)
        {
            for (int i = 0; i < chickens.Length; i++)
            {
                if (chickens[i] == null) continue;

                chickens[i].gameObject.SetActive(i < _level);
            }
        }

        MoveUpgradePad();
        LevelChanged?.Invoke(_level);
    }

    private void MoveUpgradePad()
    {
        if (upgradePad == null) return;

        bool maxed = !CanUpgrade;

        upgradePad.gameObject.SetActive(!maxed);

        if (maxed) return;

        Transform anchor = chickens != null && chickens.Length > 0
            ? chickens[Mathf.Clamp(_level - 1, 0, chickens.Length - 1)]
            : null;

        if (anchor != null)
            upgradePad.position = anchor.position + padOffset;
    }
}
