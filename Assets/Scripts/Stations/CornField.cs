
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kebun jagung: menjatuhkan biji jagung dengan fisika sehingga menumpuk tidak beraturan
/// di atas tray, lalu pemain mengambilnya otomatis saat berada dalam jangkauan.
/// </summary>
public class CornField : MonoBehaviour, IUpgradeable
{
    [Header("Produksi")]
    [SerializeField] private float productionInterval = 3f;
    [SerializeField] private int cornPerSpawn = 3;

    [Header("Upgrade")]
    [SerializeField]
    private CornUpgradeLevel[] upgradeLevels =
    {
        new CornUpgradeLevel { cost = 10, productionInterval = 2f, cornPerSpawn = 1 },
        new CornUpgradeLevel { cost = 25, productionInterval = 1.5f, cornPerSpawn = 1 },
        new CornUpgradeLevel { cost = 50, productionInterval = 1f, cornPerSpawn = 2 },
    };

    [Header("Upgrade Visual")]
    [SerializeField] private StationUpgradeVisual upgradeVisual;

    [Header("Prefab")]
    [SerializeField] private GameObject cornPrefab;

    [Header("Jatuh & Tumpukan")]
    [SerializeField] private Transform pileAnchor;
    [SerializeField] private Transform pileRoot;
    [SerializeField] private float spawnHeight = 1.4f;
    [SerializeField] private Vector2 spawnArea = new(2f, 1.5f);
    [SerializeField] private float initialDownSpeed = 1.2f;

    [Header("Pengambilan")]
    [Tooltip("Izinkan player mengambil jagung dari tumpukan. Dimatikan otomatis saat conveyor sudah dibeli.")]
    [SerializeField] private bool playerPickupEnabled = true;
    [SerializeField] private float pickupRadius = 2.5f;
    [SerializeField] private float pickupInterval = 0.08f;

    private readonly List<GameObject> _kernels = new();

    private Vector3 _pickupPoint;
    private Vector3 _spawnCenter;

    private float _spawnTimer;
    private float _pickupTimer;

    private int _upgradeLevel;

    public int Stored => _kernels.Count;
    public int Level => _upgradeLevel + 1;

    public bool CanUpgrade =>
        upgradeLevels != null &&
        _upgradeLevel < upgradeLevels.Length;

    public int NextUpgradeCost =>
        CanUpgrade ? upgradeLevels[_upgradeLevel].cost : 0;

    public float ProductionInterval => productionInterval;
    public int CornPerSpawn => cornPerSpawn;

    /// <summary>Titik tumpukan jagung (ujung awal conveyor).</summary>
    public Transform PileAnchor => pileAnchor != null ? pileAnchor : transform;

    /// <summary>Apakah player masih boleh memungut jagung dari tumpukan.</summary>
    public bool PlayerPickupEnabled
    {
        get => playerPickupEnabled;
        set => playerPickupEnabled = value;
    }

    private void Awake()
    {
        if (upgradeVisual == null)
            upgradeVisual = GetComponent<StationUpgradeVisual>();
    }

    private void Start()
    {
        Vector3 anchor = pileAnchor != null
            ? pileAnchor.position
            : transform.position;

        _pickupPoint = anchor;
        _spawnCenter = anchor + Vector3.up * spawnHeight;
    }

    private void Update()
    {
        Produce();
        TryGiveToPlayer();
    }

    private void Produce()
    {
        _spawnTimer += Time.deltaTime;

        while (_spawnTimer >= productionInterval)
        {
            _spawnTimer -= productionInterval;

            for (int i = 0; i < cornPerSpawn; i++)
                SpawnKernel();
        }
    }

    private void TryGiveToPlayer()
    {
        if (!playerPickupEnabled) return;
        if (_kernels.Count == 0) return;

        CarrySystem carry = CarrySystem.Instance;

        if (carry == null || carry.IsFull) return;

        if (Vector3.Distance(
            _pickupPoint,
            carry.transform.position
        ) > pickupRadius) return;

        _pickupTimer += Time.deltaTime;

        if (_pickupTimer < pickupInterval) return;

        _pickupTimer = 0f;

        GameObject kernel = _kernels[_kernels.Count - 1];

        Vector3 sourcePosition = kernel.transform.position;

        if (carry.Add(ResourceType.Corn, 1, sourcePosition) <= 0)
            return;

        DestroyKernel(_kernels.Count - 1);
    }

    private void SpawnKernel()
    {
        if (cornPrefab == null)
        {
            Debug.LogWarning(
                "CornField: cornPrefab belum diisi.",
                this
            );
            return;
        }

        Transform parent = pileRoot != null
            ? pileRoot
            : transform;

        GameObject kernel = Instantiate(
            cornPrefab,
            parent,
            false
        );

        kernel.name = "CornKernel";

        Vector2 offset = Random.insideUnitCircle * 0.5f;

        kernel.transform.position = _spawnCenter + new Vector3(
            offset.x * spawnArea.x,
            Random.Range(-0.05f, 0.05f),
            offset.y * spawnArea.y
        );

        kernel.transform.rotation = Random.rotation;

        Rigidbody rb = kernel.GetComponent<Rigidbody>();

        if (rb == null)
            rb = kernel.AddComponent<Rigidbody>();

        rb.mass = 0.05f;
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.8f;

        rb.linearVelocity = new Vector3(
            Random.Range(-0.2f, 0.2f),
            -initialDownSpeed,
            Random.Range(-0.2f, 0.2f)
        );

        rb.angularVelocity = Random.insideUnitSphere * 4f;

        EnsureCollider(kernel);

        _kernels.Add(kernel);
    }

    private static void EnsureCollider(GameObject target)
    {
        if (target.GetComponentInChildren<Collider>() != null)
            return;

        CapsuleCollider collider =
            target.AddComponent<CapsuleCollider>();

        collider.radius = 0.5f;
        collider.height = 2f;
        collider.direction = 1;
    }

    /// <summary>
    /// Mengambil satu biji jagung dari tumpukan (mis. untuk conveyor).
    /// Biji yang diambil tetap ada sebagai GameObject dan dilepas dari daftar,
    /// jadi pemanggil bertanggung jawab menghancurkannya.
    /// Mengembalikan null bila tumpukan kosong.
    /// </summary>
    public GameObject TakeKernel()
    {
        for (int i = _kernels.Count - 1; i >= 0; i--)
        {
            GameObject kernel = _kernels[i];
            _kernels.RemoveAt(i);

            if (kernel != null) return kernel;
        }

        return null;
    }

    private void DestroyKernel(int index)
    {
        Destroy(_kernels[index]);
        _kernels.RemoveAt(index);
    }

    /// <summary>
    /// Menerapkan parameter produksi dan memainkan animasi
    /// visual ketika upgrade berhasil.
    /// </summary>
    public void ApplyUpgrade()
    {
        if (!CanUpgrade) return;

        CornUpgradeLevel level = upgradeLevels[_upgradeLevel];

        // Perbarui produksi jagung.
        productionInterval = Mathf.Max(
            0.1f,
            level.productionInterval
        );

        cornPerSpawn = Mathf.Max(
            1,
            level.cornPerSpawn
        );

        // Naikkan level terlebih dahulu.
        _upgradeLevel++;

        // Mainkan animasi model sesuai level baru.
        if (upgradeVisual != null)
        {
            bool animationStarted =
                upgradeVisual.PlayUpgrade(Level);

            if (!animationStarted)
            {
                Debug.LogWarning(
                    $"CornField: Animasi visual untuk Level {Level} gagal dimulai.",
                    this
                );
            }
        }
        else
        {
            Debug.LogWarning(
                "CornField: StationUpgradeVisual belum dipasang.",
                this
            );
        }
    }

    [System.Serializable]
    public class CornUpgradeLevel
    {
        public int cost = 10;
        public float productionInterval = 2f;
        public int cornPerSpawn = 1;
    }
}
