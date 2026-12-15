
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CornField : MonoBehaviour, IUpgradeable
{
    [Header("Produksi")]
    [SerializeField] private float productionInterval = 3f;
    [SerializeField] private int cornPerSpawn = 3;

    [Tooltip("Spawn jagung otomatis dari atas station. Dimatikan CornHarvestBlade saat jagung datang dari panen pohon.")]
    [SerializeField] private bool autoProductionEnabled = true;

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

    [Header("Spawn Pop Animation")]
    [SerializeField] private float popDuration = 0.25f;
    [SerializeField] private float popOvershoot = 1.2f;
    [SerializeField] private float popSqueeze = 0.1f;

    [Header("Pengambilan")]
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

    public Transform PileAnchor =>
        pileAnchor != null ? pileAnchor : transform;

    public bool PlayerPickupEnabled
    {
        get => playerPickupEnabled;
        set => playerPickupEnabled = value;
    }

    public bool AutoProductionEnabled
    {
        get => autoProductionEnabled;
        set => autoProductionEnabled = value;
    }

    public Transform PileRoot =>
        pileRoot != null ? pileRoot : transform;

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
        if (!autoProductionEnabled) return;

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

    private void SpawnKernel(Vector3? spawnPosition = null)
    {
        if (cornPrefab == null)
        {
            Debug.LogWarning("CornField: cornPrefab belum diisi.", this);
            return;
        }

        Transform parent = pileRoot != null
            ? pileRoot
            : transform;

        GameObject kernel = Instantiate(cornPrefab, parent, false);

        kernel.name = "CornKernel";

        Vector2 offset = Random.insideUnitCircle * 0.5f;

        Vector3 center = spawnPosition ?? _spawnCenter;

        kernel.transform.position = center + new Vector3(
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
            spawnPosition.HasValue ? -0.2f : -initialDownSpeed,
            Random.Range(-0.2f, 0.2f)
        );

        rb.angularVelocity = Random.insideUnitSphere * 4f;

        EnsureCollider(kernel);

        _kernels.Add(kernel);

        // Mainkan animasi pop.
        Vector3 originalScale = kernel.transform.localScale;
        StartCoroutine(PlayPopAnimation(kernel.transform, originalScale));
    }

    // Dipanggil CornHarvestBlade ketika jagung hasil panennya hilang
    // terserap di atas station ini: station mengeluarkan satu jagung
    // tumpukan biasa supaya tetap bisa diambil player.
    public void SpawnKernelAtPile()
    {
        // Muncul tepat di permukaan tumpukan, bukan jatuh dari atas.
        SpawnKernel(PileAnchor.position + Vector3.up * 0.35f);
    }

    // Dipanggil CornHarvestBlade ketika jagung hasil panen mendarat
    // di atas station ini. Jagung tersebut menjadi bagian tumpukan
    // yang bisa diambil player seperti jagung spawn biasa.
    public void RegisterLandedCorn(GameObject kernel)
    {
        if (kernel == null) return;
        if (_kernels.Contains(kernel)) return;

        EnsureCollider(kernel);

        Rigidbody rb = kernel.GetComponent<Rigidbody>();

        if (rb == null)
            rb = kernel.AddComponent<Rigidbody>();

        rb.isKinematic = false;
        rb.useGravity = true;
        rb.mass = 0.05f;
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.8f;
        rb.linearVelocity = new Vector3(0f, -0.4f, 0f);
        rb.angularVelocity = Vector3.zero;

        _kernels.Add(kernel);

        // Sengaja tanpa pop animation: jagung ini baru mendarat dari
        // penerbangan, cukup fisiknya yang menyelesaikan ke tumpukan.
    }

    private IEnumerator PlayPopAnimation(Transform target, Vector3 originalScale)
    {
        if (target == null) yield break;

        float duration = Mathf.Max(0.01f, popDuration);
        float timer = 0f;

        Vector3 smallScale = originalScale * 0.01f;
        Vector3 bigScale = originalScale * popOvershoot;

        target.localScale = smallScale;

        // Membesar.
        while (timer < duration * 0.7f)
        {
            if (target == null) yield break;

            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / (duration * 0.7f));
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            target.localScale = Vector3.Lerp(
                smallScale,
                bigScale,
                eased
            );

            yield return null;
        }

        // Squeeze.
        timer = 0f;

        while (timer < duration * 0.3f)
        {
            if (target == null) yield break;

            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / (duration * 0.3f));
            float squeeze = Mathf.Sin(t * Mathf.PI);

            Vector3 scale = originalScale;

            scale.x *= 1f - squeeze * popSqueeze;
            scale.y *= 1f + squeeze * popSqueeze;
            scale.z *= 1f - squeeze * popSqueeze;

            target.localScale = scale;

            yield return null;
        }

        if (target != null)
            target.localScale = originalScale;
    }

    private static void EnsureCollider(GameObject target)
    {
        if (target.GetComponentInChildren<Collider>() != null)
            return;

        CapsuleCollider collider = target.AddComponent<CapsuleCollider>();

        collider.radius = 0.5f;
        collider.height = 2f;
        collider.direction = 1;
    }

    public GameObject TakeKernel()
    {
        for (int i = _kernels.Count - 1; i >= 0; i--)
        {
            GameObject kernel = _kernels[i];
            _kernels.RemoveAt(i);

            if (kernel != null)
                return kernel;
        }

        return null;
    }

    private void DestroyKernel(int index)
    {
        Destroy(_kernels[index]);
        _kernels.RemoveAt(index);
    }

    public void ApplyUpgrade()
    {
        if (!CanUpgrade) return;

        CornUpgradeLevel level = upgradeLevels[_upgradeLevel];

        productionInterval = Mathf.Max(0.1f, level.productionInterval);
        cornPerSpawn = Mathf.Max(1, level.cornPerSpawn);

        _upgradeLevel++;

        if (upgradeVisual != null)
        {
            bool animationStarted = upgradeVisual.PlayUpgrade(Level);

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
