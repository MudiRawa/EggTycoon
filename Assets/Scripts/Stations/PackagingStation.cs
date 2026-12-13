using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Meja kemasan: pemain menaruh telur, 3 telur diubah menjadi 1 paket telur,
/// lalu paket bisa diambil pemain untuk dijual.
/// </summary>
public class PackagingStation : MonoBehaviour, IUpgradeable
{
    [Header("Kemasan")]
    [SerializeField] private int eggsPerPack = 3;
    [SerializeField] private float packDuration = 6f;
    [SerializeField] private int inputCapacity = 15;
    [SerializeField] private int outputCapacity = 15;

    [Header("Upgrade")]
    [SerializeField]
    private PackagingUpgradeLevel[] upgradeLevels =
    {
        new PackagingUpgradeLevel { cost = 15, packDuration = 4f },
        new PackagingUpgradeLevel { cost = 35, packDuration = 3f },
        new PackagingUpgradeLevel { cost = 70, packDuration = 2f },
    };

    [Header("Interaksi")]
    [SerializeField] private float interactRadius = 2.5f;
    [SerializeField] private float depositInterval = 0.08f;
    [SerializeField] private float pickupInterval = 0.08f;

    [Header("Visual")]
    [SerializeField] private Transform packVisualRoot;
    [SerializeField] private GameObject packPrefab;

    private readonly List<GameObject> _packVisuals = new();
    private int _eggs;
    private int _packs;
    private float _packTimer;
    private float _depositTimer;
    private float _pickupTimer;
    private int _upgradeLevel;

    public int EggBuffer => _eggs;
    public int PackBuffer => _packs;
    public int Level => _upgradeLevel + 1;
    public bool CanUpgrade => upgradeLevels != null && _upgradeLevel < upgradeLevels.Length;
    public int NextUpgradeCost => CanUpgrade ? upgradeLevels[_upgradeLevel].cost : 0;
    public float PackDuration => packDuration;

    /// <summary>Ada paket telur yang siap diambil dari buffer hasil.</summary>
    public bool HasPacks => _packs > 0;

    /// <summary>
    /// Mengambil satu paket dari buffer hasil. Dipakai karyawan NPC.
    /// Mengembalikan true jika ada paket yang diambil.
    /// </summary>
    public bool TryTakePack()
    {
        if (_packs <= 0) return false;

        _packs--;
        DespawnPackVisual();
        return true;
    }

    private void Update()
    {
        TryDepositEggs();
        ProducePacks();
        TryGivePacksToPlayer();
    }

    /// <summary>Pemain menaruh telur ke buffer input secara otomatis saat dekat.</summary>
    private void TryDepositEggs()
    {
        if (_eggs >= inputCapacity) return;

        CarrySystem carry = CarrySystem.Instance;
        if (carry == null || carry.CurrentType != ResourceType.Egg || carry.Count <= 0) return;
        if (!InRange(carry.transform.position)) return;

        _depositTimer += Time.deltaTime;
        if (_depositTimer < depositInterval) return;
        _depositTimer = 0f;

        if (carry.Remove(1) <= 0) return;
        _eggs++;
    }

    /// <summary>3 telur dikemas menjadi 1 paket. Progress tidak hilang saat buffer penuh.</summary>
    private void ProducePacks()
    {
        if (_eggs < eggsPerPack || _packs >= outputCapacity) return;

        _packTimer += Time.deltaTime;
        if (_packTimer < packDuration) return;

        _packTimer = 0f;
        _eggs -= eggsPerPack;
        _packs++;
        SpawnPackVisual();
    }

    /// <summary>Paket telur diambil pemain secara otomatis saat dekat dan gendongan masih muat.</summary>
    private void TryGivePacksToPlayer()
    {
        if (_packs <= 0) return;

        CarrySystem carry = CarrySystem.Instance;
        if (carry == null || carry.IsFull) return;
        if (carry.Count > 0 && carry.CurrentType != ResourceType.EggPack) return;
        if (!InRange(carry.transform.position)) return;

        _pickupTimer += Time.deltaTime;
        if (_pickupTimer < pickupInterval) return;
        _pickupTimer = 0f;

        if (carry.Add(ResourceType.EggPack, 1) <= 0) return;
        _packs--;
        DespawnPackVisual();
    }

    private bool InRange(Vector3 point)
    {
        return Vector3.Distance(transform.position, point) <= interactRadius;
    }

    /// <summary>Menata paket yang sudah jadi di atas wadah hasil.</summary>
    private void SpawnPackVisual()
    {
        if (packPrefab == null)
        {
            Debug.LogWarning("PackagingStation: packPrefab belum diisi.", this);
            return;
        }

        // Paket ditempel ke stasiun (skalanya seragam) agar bentuknya tidak
        // gepeng mengikuti skala wadah hasil.
        GameObject pack = Instantiate(packPrefab, transform, false);
        pack.name = "PaketTelur";

        Vector3 origin = packVisualRoot != null
            ? packVisualRoot.position
            : transform.position + Vector3.up * 1.15f;

        const int columns = 3;
        int index = _packVisuals.Count;
        int column = index % columns;
        int row = (index / columns) % 3;
        int layer = index / (columns * 3);

        Vector3 offset = new(
            (column - 1) * 0.28f,
            0.22f + layer * 0.12f,
            (row - 1) * 0.24f);

        pack.transform.position = origin + offset;
        pack.transform.rotation = transform.rotation * Quaternion.Euler(0f, Random.Range(-8f, 8f), 0f);
        pack.transform.localScale = Vector3.one * 0.8f;

        _packVisuals.Add(pack);
    }

    private void DespawnPackVisual()
    {
        int last = _packVisuals.Count - 1;
        if (last < 0) return;

        Destroy(_packVisuals[last]);
        _packVisuals.RemoveAt(last);
    }

    /// <summary>Menerapkan parameter level berikutnya ke kecepatan pengemasan.</summary>
    public void ApplyUpgrade()
    {
        if (!CanUpgrade) return;

        PackagingUpgradeLevel level = upgradeLevels[_upgradeLevel];
        packDuration = Mathf.Max(0.25f, level.packDuration);
        _upgradeLevel++;
    }

    /// <summary>Parameter pengemasan setelah upgrade tertentu.</summary>
    [System.Serializable]
    public class PackagingUpgradeLevel
    {
        public int cost = 15;
        public float packDuration = 4f;
    }
}
