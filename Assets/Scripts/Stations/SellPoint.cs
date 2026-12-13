
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Meja kasir / titik jual.
/// Pembeli datang, mengantre, memesan kemasan telur,
/// menerima pesanan, membayar, lalu pergi.
/// Uang pembayaran tersusun rapi dan memiliki animasi pop-squeeze.
/// </summary>
[RequireComponent(typeof(Collider))]
public class SellPoint : MonoBehaviour
{
    [Header("Penjualan")]
    [SerializeField] private int pricePerPack = 12;
    [SerializeField] private float sellRadius = 2.5f;
    [SerializeField] private float sellInterval = 0.1f;

    [Header("Antrean Pembeli")]
    [SerializeField] private int buyerRequestMin = 1;
    [SerializeField] private int buyerRequestMax = 3;
    [SerializeField] private int maxQueue = 3;
    [SerializeField] private float buyerArriveInterval = 8f;
    [SerializeField] private bool logEvents = true;

    [Header("Pembeli (NPC)")]
    [SerializeField] private GameObject buyerPrefab;
    [SerializeField] private Transform buyerWaitPoint;
    [SerializeField] private float buyerSpawnDistance = 9f;
    [SerializeField] private float buyerSpawnSideOffset;
    [SerializeField] private float queueSideOffset;
    [SerializeField] private float queueSpacing = 1.2f;
    [SerializeField] private float serveDistance = 0.6f;

    [Header("Uang")]
    [SerializeField] private GameObject moneyPrefab;

    [Tooltip("Titik awal tumpukan uang.")]
    [SerializeField] private Transform moneySpawnPoint;

    [Tooltip("Root untuk mengatur tumpukan uang. Kosong = menggunakan Money Spawn Point.")]
    [SerializeField] private Transform moneyStackRoot;

    [Tooltip("Jarak antar uang dalam tumpukan.")]
    [SerializeField] private float moneyStackSpacing = 0.12f;

    [Header("Money Pop Animation")]
    [SerializeField] private float moneyPopDuration = 0.3f;

    [Tooltip("Ukuran maksimal saat uang membesar sebelum kembali normal.")]
    [SerializeField] private float moneyPopOvershoot = 1.2f;

    [Tooltip("Kekuatan efek squeeze.")]
    [SerializeField] private float moneyPopSqueeze = 0.1f;

    [Tooltip("Jeda animasi setiap uang yang muncul.")]
    [SerializeField] private float moneyPopDelay = 0.04f;

    private sealed class Buyer
    {
        public int Id;
        public int Requested;
        public int Received;
        public BuyerNpc Npc;

        public bool IsSatisfied => Received >= Requested;
    }

    private readonly List<Buyer> _buyers = new();

    // Menyimpan uang yang masih ada di dunia.
    private readonly List<Transform> _spawnedMoney = new();

    private Collider _collider;
    private float _sellTimer;
    private float _buyerTimer;
    private int _buyerCounter;
    private bool _deliveryInProgress;

    public int QueueCount => _buyers.Count;

    public int CurrentRequested =>
        _buyers.Count > 0 ? _buyers[0].Requested : 0;

    public int CurrentReceived =>
        _buyers.Count > 0 ? _buyers[0].Received : 0;

    private void Awake()
    {
        _collider = GetComponent<Collider>();

        if (moneyStackRoot == null)
            moneyStackRoot = moneySpawnPoint;
    }

    private void Start()
    {
        SpawnBuyer();
    }

    private void Update()
    {
        UpdateBuyerArrivals();
        UpdateQueuePositions();
        TryServeCurrentBuyer();
        CleanupMoneyStack();
    }

    // ---------------------------------------------------------
    // ANTREAN PEMBELI
    // ---------------------------------------------------------

    private void UpdateBuyerArrivals()
    {
        if (_buyers.Count >= maxQueue)
            return;

        _buyerTimer += Time.deltaTime;

        if (_buyerTimer < buyerArriveInterval)
            return;

        _buyerTimer = 0f;

        SpawnBuyer();
    }

    private void SpawnBuyer()
    {
        if (_buyers.Count >= maxQueue)
            return;

        int min = Mathf.Max(1, buyerRequestMin);
        int max = Mathf.Max(min, buyerRequestMax);

        Buyer buyer = new()
        {
            Id = ++_buyerCounter,
            Requested = Random.Range(min, max + 1),
        };

        buyer.Npc = SpawnBuyerNpc(buyer);

        _buyers.Add(buyer);

        Log(
            $"Pembeli #{buyer.Id} datang: minta " +
            $"{buyer.Requested} kemasan telur. " +
            $"(antrean: {_buyers.Count})"
        );
    }

    private BuyerNpc SpawnBuyerNpc(Buyer buyer)
    {
        if (buyerPrefab == null)
        {
            Debug.LogWarning(
                "SellPoint: buyerPrefab belum diisi.",
                this
            );

            return null;
        }

        Vector3 spawnPosition = BuyerSpawnPosition();
        Vector3 lookTarget = QueueSlotPosition(_buyers.Count);

        Vector3 lookDirection = lookTarget - spawnPosition;
        lookDirection.y = 0f;

        Quaternion rotation =
            lookDirection.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(
                lookDirection.normalized,
                Vector3.up
            )
            : transform.rotation;

        GameObject npcObject = Instantiate(
            buyerPrefab,
            spawnPosition,
            rotation
        );

        npcObject.name = $"Pembeli #{buyer.Id}";

        BuyerNpc npc = npcObject.GetComponent<BuyerNpc>();

        if (npc == null)
            npc = npcObject.AddComponent<BuyerNpc>();

        return npc;
    }


    private void UpdateQueuePositions()
    {
        for (int i = 0; i < _buyers.Count; i++)
        {
            BuyerNpc npc = _buyers[i].Npc;

            if (npc == null || npc.IsLeaving)
                continue;

            // Hanya pembeli paling depan yang boleh menampilkan bubble.
            npc.SetAsFrontBuyer(i == 0);

            // Atur posisi antrean.
            npc.MoveTo(QueueSlotPosition(i));
        }
    }


    // ---------------------------------------------------------
    // PELAYANAN PEMBELI
    // ---------------------------------------------------------

    private void TryServeCurrentBuyer()
    {
        if (!HasBuyerWaiting)
            return;

        if (_deliveryInProgress)
            return;

        CarrySystem carry = CarrySystem.Instance;

        if (carry == null ||
            carry.CurrentType != ResourceType.EggPack ||
            carry.Count <= 0)
            return;

        if (!InRange(carry.transform.position))
            return;

        _sellTimer += Time.deltaTime;

        if (_sellTimer < sellInterval)
            return;

        CarryVisual carryVisual =
            carry.GetComponent<CarryVisual>();

        if (carryVisual == null)
        {
            Debug.LogWarning(
                "SellPoint: CarryVisual tidak ditemukan."
            );

            return;
        }

        Buyer front = _buyers[0];

        Transform target = front.Npc != null
            ? front.Npc.transform
            : transform;

        _sellTimer = 0f;
        _deliveryInProgress = true;

        bool started = carryVisual.TrySendOneToStation(
            target,
            () =>
            {
                DeliverPackToFrontBuyer();
                _deliveryInProgress = false;
            }
        );

        if (!started)
            _deliveryInProgress = false;
    }

    public bool HasBuyerWaiting
    {
        get
        {
            if (_buyers.Count == 0)
                return false;

            Buyer front = _buyers[0];

            return front.Npc == null ||
                   IsNpcAtSlot(front.Npc, 0);
        }
    }

    public bool TryReceivePack()
    {
        if (!HasBuyerWaiting)
            return false;

        DeliverPackToFrontBuyer();

        return true;
    }

    private void DeliverPackToFrontBuyer()
    {
        if (_buyers.Count == 0)
            return;

        Buyer front = _buyers[0];

        front.Received++;

        if (front.Npc != null)
        {
            ItemReceiveFeedback feedback =
                front.Npc.GetComponentInChildren<ItemReceiveFeedback>();

            if (feedback != null)
                feedback.PlayFeedback();
        }

        Log(
            $"Pembeli #{front.Id} menerima kemasan " +
            $"{front.Received}/{front.Requested}."
        );

        if (front.IsSatisfied)
            CompleteCurrentBuyer();
    }

    // ---------------------------------------------------------
    // TRANSAKSI PEMBAYARAN
    // ---------------------------------------------------------

    private void CompleteCurrentBuyer()
    {
        Buyer buyer = _buyers[0];

        _buyers.RemoveAt(0);

        int payment = buyer.Requested * pricePerPack;

        // Satu objek uang untuk setiap kemasan yang dibeli.
        for (int i = 0; i < buyer.Requested; i++)
            SpawnMoney();

        if (buyer.Npc != null)
            buyer.Npc.Leave(BuyerSpawnPosition());

        Log(
            $"Pembeli #{buyer.Id} puas, membayar " +
            $"{payment} uang dan pergi. " +
            $"(sisa antrean: {_buyers.Count})"
        );

        if (_buyers.Count > 0)
        {
            Log(
                $"Pembeli berikutnya #{_buyers[0].Id}: " +
                $"minta {_buyers[0].Requested} kemasan."
            );
        }
    }

    // ---------------------------------------------------------
    // SPAWN DAN STACK UANG
    // ---------------------------------------------------------

    private void SpawnMoney()
    {
        if (moneyPrefab == null)
        {
            Debug.LogWarning(
                "SellPoint: moneyPrefab belum diisi.",
                this
            );

            return;
        }

        CleanupMoneyStack();

        Transform stackRoot = moneyStackRoot != null
            ? moneyStackRoot
            : transform;

        // Posisi berdasarkan jumlah uang yang masih ada.
        int stackIndex = _spawnedMoney.Count;

        Vector3 spawnPosition =
            stackRoot.position +
            stackRoot.up * (moneyStackSpacing * stackIndex);

        Quaternion spawnRotation = stackRoot.rotation;

        GameObject money = Instantiate(
            moneyPrefab,
            spawnPosition,
            spawnRotation,
            stackRoot
        );

        money.name = "Uang";

        // Nonaktifkan fisika agar uang tidak jatuh atau terpental.
        Rigidbody rb = money.GetComponent<Rigidbody>();

        if (rb == null)
            rb = money.AddComponent<Rigidbody>();

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.useGravity = false;
        rb.isKinematic = true;

        // Collider tetap aktif agar uang masih bisa diambil.
        Collider[] colliders =
            money.GetComponentsInChildren<Collider>();

        foreach (Collider moneyCollider in colliders)
            moneyCollider.enabled = true;

        Money moneyPickup = money.GetComponent<Money>();

        if (moneyPickup == null)
            moneyPickup = money.AddComponent<Money>();

        moneyPickup.SetValue(pricePerPack);

        _spawnedMoney.Add(money.transform);

        // Simpan ukuran normal sebelum animasi.
        Vector3 originalScale = money.transform.localScale;

        money.transform.localScale = originalScale * 0.01f;

        StartCoroutine(
            AnimateMoneyPop(
                money.transform,
                originalScale,
                (stackIndex * moneyPopDelay)
            )
        );
    }

    private IEnumerator AnimateMoneyPop(Transform money, Vector3 originalScale, float delay)
    {
        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        float duration = Mathf.Max(0.01f, moneyPopDuration);
        float timer = 0f;

        Vector3 startScale = Vector3.zero;
        Vector3 popScale = originalScale * moneyPopOvershoot;

        while (timer < duration)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            money.localScale = Vector3.Lerp(
                startScale,
                popScale,
                eased
            );

            yield return null;
        }

        // Kembalikan ke ukuran asli prefab.
        money.localScale = originalScale;
    }

    /// <summary>
    /// Membersihkan referensi uang yang sudah diambil pemain,
    /// lalu merapatkan kembali tumpukan jika ada celah.
    /// </summary>
    private void CleanupMoneyStack()
    {
        for (int i = _spawnedMoney.Count - 1; i >= 0; i--)
        {
            if (_spawnedMoney[i] == null)
                _spawnedMoney.RemoveAt(i);
        }

        Transform stackRoot = moneyStackRoot != null
            ? moneyStackRoot
            : transform;

        for (int i = 0; i < _spawnedMoney.Count; i++)
        {
            Transform money = _spawnedMoney[i];

            if (money == null)
                continue;

            Vector3 targetPosition =
                stackRoot.position +
                stackRoot.up * (moneyStackSpacing * i);

            money.position = targetPosition;
        }
    }

    // ---------------------------------------------------------
    // POSISI ANTREAN
    // ---------------------------------------------------------

    private Vector3 QueueDirection
    {
        get
        {
            Vector3 direction = buyerWaitPoint != null
                ? buyerWaitPoint.position - transform.position
                : transform.forward;

            direction.x = 0f;
            direction.y = 0f;

            return direction.sqrMagnitude > 0.0001f
                ? direction.normalized
                : transform.forward;
        }
    }

    private Vector3 BuyerSpawnPosition()
    {
        return QueueSlotPosition(0)
            + QueueDirection * buyerSpawnDistance
            + transform.right * buyerSpawnSideOffset;
    }

    private Vector3 QueueSlotPosition(int index)
    {
        Vector3 front = buyerWaitPoint != null
            ? buyerWaitPoint.position
            : transform.position;

        return front
            + QueueDirection * (index * queueSpacing)
            + transform.right * queueSideOffset;
    }

    private bool IsNpcAtSlot(BuyerNpc npc, int index)
    {
        Vector3 slot = QueueSlotPosition(index);
        Vector3 position = npc.transform.position;

        float dx = position.x - slot.x;
        float dz = position.z - slot.z;

        return dx * dx + dz * dz <=
               serveDistance * serveDistance;
    }

    // ---------------------------------------------------------
    // UTILITAS
    // ---------------------------------------------------------

    private bool InRange(Vector3 point)
    {
        if (_collider == null)
        {
            return Vector3.Distance(
                transform.position,
                point
            ) <= sellRadius;
        }

        Vector3 closest = _collider.ClosestPoint(point);

        return (closest - point).sqrMagnitude <=
               sellRadius * sellRadius;
    }

    private void Log(string message)
    {
        if (!logEvents)
            return;

        Debug.Log($"[SellPoint] {message}", this);
    }
}
