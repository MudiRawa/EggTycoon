
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PackagingStation : MonoBehaviour, IUpgradeable
{
    [Header("Kemasan")]
    [SerializeField] private int eggsPerPack = 4;
    [SerializeField] private float packDuration = 6f;
    [SerializeField] private int inputCapacity = 15;
    [SerializeField] private int outputCapacity = 15;

    [Header("Progress UI")]
    [SerializeField] private Slider progressSlider;
    [SerializeField] private TMP_Text eggCounterText;
    [SerializeField] private Camera targetCamera;

    [Header("Upgrade")]
    [SerializeField]
    private PackagingUpgradeLevel[] upgradeLevels =
    {
        new PackagingUpgradeLevel { cost = 15, packDuration = 4f },
        new PackagingUpgradeLevel { cost = 35, packDuration = 3f },
        new PackagingUpgradeLevel { cost = 70, packDuration = 2f },
    };

    [Header("Upgrade Visual")]
    [SerializeField] private StationUpgradeVisual upgradeVisual;

    [Header("Receive Feedback")]
    [SerializeField] private ItemReceiveFeedback receiveFeedback;

    [Header("Interaksi")]
    [SerializeField] private float interactRadius = 2.5f;
    [SerializeField] private float depositInterval = 0.08f;
    [SerializeField] private float pickupInterval = 0.08f;

    [Header("Titik Deposit Telur")]
    [SerializeField] private Transform eggDepositPoint;

    [Header("Visual")]
    [SerializeField] private Transform packVisualRoot;
    [SerializeField] private GameObject packPrefab;

    [Header("Pack Pop Animation")]
    [SerializeField] private float popDuration = 0.3f;
    [SerializeField] private float popOvershoot = 1.2f;
    [SerializeField] private float popSqueeze = 0.1f;

    private readonly List<GameObject> _packVisuals = new();

    private int _eggs;
    private int _packs;

    private float _packTimer;
    private float _depositTimer;
    private float _pickupTimer;

    private int _upgradeLevel;
    private bool _depositInProgress;

    public int EggBuffer => _eggs;
    public int PackBuffer => _packs;
    public int Level => _upgradeLevel + 1;

    public bool CanUpgrade =>
        upgradeLevels != null &&
        _upgradeLevel < upgradeLevels.Length;

    public int NextUpgradeCost =>
        CanUpgrade ? upgradeLevels[_upgradeLevel].cost : 0;

    public float PackDuration => packDuration;
    public bool HasPacks => _packs > 0;

    private void Awake()
    {
        if (upgradeVisual == null)
            upgradeVisual = GetComponent<StationUpgradeVisual>();

        if (receiveFeedback == null)
            receiveFeedback = GetComponent<ItemReceiveFeedback>();

        if (targetCamera == null)
            targetCamera = Camera.main;

        if (progressSlider != null)
        {
            progressSlider.minValue = 0f;
            progressSlider.maxValue = 1f;
            progressSlider.value = 0f;
            progressSlider.gameObject.SetActive(false);
        }

        if (eggCounterText != null)
        {
            eggCounterText.gameObject.SetActive(true);
            eggCounterText.text = $"0/{eggsPerPack}";
        }
    }

    private void Update()
    {
        TryDepositEggs();
        ProducePacks();
        TryGivePacksToPlayer();

        UpdateProgressUI();
        UpdateBillboard();
    }

    private void UpdateProgressUI()
    {
        bool isProducing =
            _eggs >= eggsPerPack &&
            _packs < outputCapacity;

        if (eggCounterText != null)
        {
            bool showCounter = !isProducing;

            eggCounterText.gameObject.SetActive(showCounter);

            if (showCounter)
                eggCounterText.text = $"{_eggs}/{eggsPerPack}";
        }

        if (progressSlider != null)
        {
            progressSlider.gameObject.SetActive(isProducing);

            if (!isProducing)
            {
                progressSlider.value = 0f;
                return;
            }

            progressSlider.value =
                Mathf.Clamp01(_packTimer / Mathf.Max(0.01f, packDuration));
        }
    }

    private void UpdateBillboard()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null)
            return;

        if (eggCounterText != null &&
            eggCounterText.gameObject.activeInHierarchy)
        {
            FaceCamera(eggCounterText.transform);
        }

        if (progressSlider != null &&
            progressSlider.gameObject.activeInHierarchy)
        {
            FaceCamera(progressSlider.transform);
        }
    }

    private void FaceCamera(Transform uiTransform)
    {
        Vector3 direction =
            uiTransform.position - targetCamera.transform.position;

        if (direction.sqrMagnitude > 0.001f)
            uiTransform.rotation = Quaternion.LookRotation(direction);
    }

    public bool TryTakePack()
    {
        if (_packs <= 0)
            return false;

        _packs--;
        DespawnPackVisual();

        return true;
    }

    private void TryDepositEggs()
    {
        if (_eggs >= inputCapacity) return;
        if (_depositInProgress) return;

        CarrySystem carry = CarrySystem.Instance;

        if (carry == null ||
            carry.CurrentType != ResourceType.Egg ||
            carry.Count <= 0)
            return;

        if (!InRange(carry.transform.position))
            return;

        _depositTimer += Time.deltaTime;

        if (_depositTimer < depositInterval)
            return;

        CarryVisual carryVisual = carry.GetComponent<CarryVisual>();

        if (carryVisual == null)
        {
            Debug.LogWarning(
                "PackagingStation: CarryVisual tidak ditemukan pada Player.",
                this
            );
            return;
        }

        Transform target = eggDepositPoint != null
            ? eggDepositPoint
            : packVisualRoot != null ? packVisualRoot : transform;

        _depositInProgress = true;
        _depositTimer = 0f;

        bool started = carryVisual.TrySendOneToStation(target, () =>
        {
            _eggs++;

            if (receiveFeedback != null)
                receiveFeedback.PlayFeedback();

            _depositInProgress = false;
        });

        if (!started)
            _depositInProgress = false;
    }

    private void ProducePacks()
    {
        if (_eggs < eggsPerPack || _packs >= outputCapacity)
            return;

        _packTimer += Time.deltaTime;

        if (_packTimer < packDuration)
            return;

        _packTimer = 0f;

        _eggs -= eggsPerPack;
        _packs++;

        SpawnPackVisual();
    }

    private void TryGivePacksToPlayer()
    {
        if (_packs <= 0) return;

        CarrySystem carry = CarrySystem.Instance;

        if (carry == null || carry.IsFull)
            return;

        if (carry.Count > 0 &&
            carry.CurrentType != ResourceType.EggPack)
            return;

        if (!InRange(carry.transform.position))
            return;

        _pickupTimer += Time.deltaTime;

        if (_pickupTimer < pickupInterval)
            return;

        _pickupTimer = 0f;

        int lastIndex = _packVisuals.Count - 1;

        Vector3 sourcePosition =
            lastIndex >= 0 && _packVisuals[lastIndex] != null
                ? _packVisuals[lastIndex].transform.position
                : transform.position + Vector3.up;

        if (carry.Add(ResourceType.EggPack, 1, sourcePosition) <= 0)
            return;

        _packs--;
        DespawnPackVisual();
    }

    private bool InRange(Vector3 point)
    {
        return Vector3.Distance(transform.position, point) <= interactRadius;
    }

    private void SpawnPackVisual()
    {
        if (packPrefab == null)
        {
            Debug.LogWarning(
                "PackagingStation: packPrefab belum diisi.",
                this
            );
            return;
        }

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
            (row - 1) * 0.24f
        );

        pack.transform.position = origin + offset;

        pack.transform.rotation =
            transform.rotation *
            Quaternion.Euler(0f, Random.Range(-8f, 8f), 0f);

        pack.transform.localScale = Vector3.one * 0.8f;

        _packVisuals.Add(pack);

        // Mainkan animasi pop.
        Vector3 originalScale = pack.transform.localScale;

        StartCoroutine(PlayPackPop(pack.transform, originalScale));
    }

    private IEnumerator PlayPackPop(Transform target, Vector3 originalScale)
    {
        if (target == null) yield break;

        float duration = Mathf.Max(0.01f, popDuration);
        float timer = 0f;

        Vector3 smallScale = originalScale * 0.01f;
        Vector3 bigScale = originalScale * popOvershoot;

        target.localScale = smallScale;

        // Pop.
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

    private void DespawnPackVisual()
    {
        int last = _packVisuals.Count - 1;

        if (last < 0) return;

        Destroy(_packVisuals[last]);
        _packVisuals.RemoveAt(last);
    }

    public void ApplyUpgrade()
    {
        if (!CanUpgrade) return;

        PackagingUpgradeLevel level = upgradeLevels[_upgradeLevel];

        packDuration = Mathf.Max(0.25f, level.packDuration);

        _upgradeLevel++;

        if (upgradeVisual != null)
        {
            bool animationStarted = upgradeVisual.PlayUpgrade(Level);

            if (!animationStarted)
            {
                Debug.LogWarning(
                    $"PackagingStation: Animasi upgrade Level {Level} gagal dimulai.",
                    this
                );
            }
        }
        else
        {
            Debug.LogWarning(
                "PackagingStation: StationUpgradeVisual belum dipasang.",
                this
            );
        }
    }

    [System.Serializable]
    public class PackagingUpgradeLevel
    {
        public int cost = 15;
        public float packDuration = 4f;
    }
}
