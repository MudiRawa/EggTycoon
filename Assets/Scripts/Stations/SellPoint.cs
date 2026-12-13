using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Meja kasir / titik jual.
/// Pembeli (NPC kotak) datang dan mengantre dengan pesanan (jumlah kemasan telur).
/// Pemain menyerahkan kemasan satu per satu; setelah pesanan terpenuhi pembeli
/// membayar uang, pergi, lalu pembeli berikutnya maju dilayani.
/// </summary>
[RequireComponent(typeof(Collider))]
public class SellPoint : MonoBehaviour
{
    [Header("Penjualan")]
    [SerializeField] private int pricePerPack = 12;
    [SerializeField] private float sellRadius = 2.5f;
    [SerializeField] private float sellInterval = 0.1f;

    [Header("Antrean Pembeli")]
    [Tooltip("Jumlah kemasan paling sedikit yang diminta satu pembeli.")]
    [SerializeField] private int buyerRequestMin = 1;
    [Tooltip("Jumlah kemasan paling banyak yang diminta satu pembeli.")]
    [SerializeField] private int buyerRequestMax = 3;
    [Tooltip("Batas pembeli yang boleh menunggu dalam antrean.")]
    [SerializeField] private int maxQueue = 3;
    [Tooltip("Jeda antar pembeli datang (detik).")]
    [SerializeField] private float buyerArriveInterval = 8f;
    [Tooltip("Tampilkan kejadian pembeli di Console.")]
    [SerializeField] private bool logEvents = true;

    [Header("Pembeli (NPC)")]
    [Tooltip("Prefab kotak pembeli. Kalau kosong, transaksi tetap jalan tanpa NPC.")]
    [SerializeField] private GameObject buyerPrefab;
    [Tooltip("Titik tunggu pembeli paling depan. Antrean memanjang menjauhi meja dari titik ini.")]
    [SerializeField] private Transform buyerWaitPoint;
    [Tooltip("Jarak munculnya pembeli di belakang antrean.")]
    [SerializeField] private float buyerSpawnDistance = 9f;
    [Tooltip("Geseran samping titik munculnya pembeli.")]
    [SerializeField] private float buyerSpawnSideOffset;
    [Tooltip("Geseran samping barisan antrean.")]
    [SerializeField] private float queueSideOffset;
    [Tooltip("Jarak antar pembeli dalam antrean.")]
    [SerializeField] private float queueSpacing = 1.2f;
    [Tooltip("Jarak maksimal NPC dari posisi antreannya agar bisa dilayani.")]
    [SerializeField] private float serveDistance = 0.6f;

    [Header("Uang")]
    [SerializeField] private GameObject moneyPrefab;
    [SerializeField] private Transform moneySpawnPoint;
    [SerializeField] private float moneyScatterRadius = 0.12f;
    [SerializeField] private Vector3 moneyTossVelocity = new(0.5f, 1.5f, 0f);

    /// <summary>Satu orang pembeli beserta pesanan dan NPC-nya di dunia.</summary>
    private sealed class Buyer
    {
        public int Id;
        public int Requested;
        public int Received;
        public BuyerNpc Npc;

        public bool IsSatisfied => Received >= Requested;
    }

    private readonly List<Buyer> _buyers = new();

    private Collider _collider;
    private float _sellTimer;
    private float _buyerTimer;
    private int _buyerCounter;

    public int QueueCount => _buyers.Count;
    public int CurrentRequested => _buyers.Count > 0 ? _buyers[0].Requested : 0;
    public int CurrentReceived => _buyers.Count > 0 ? _buyers[0].Received : 0;

    private void Awake()
    {
        _collider = GetComponent<Collider>();
    }

    private void Start()
    {
        // Pembeli pertama langsung datang.
        SpawnBuyer();
    }

    private void Update()
    {
        UpdateBuyerArrivals();
        UpdateQueuePositions();
        TryServeCurrentBuyer();
    }

    /// <summary>Pembeli baru datang berkala selama antrean belum penuh.</summary>
    private void UpdateBuyerArrivals()
    {
        if (_buyers.Count >= maxQueue) return;

        _buyerTimer += Time.deltaTime;
        if (_buyerTimer < buyerArriveInterval) return;
        _buyerTimer = 0f;

        SpawnBuyer();
    }

    private void SpawnBuyer()
    {
        if (_buyers.Count >= maxQueue) return;

        int min = Mathf.Max(1, buyerRequestMin);
        int max = Mathf.Max(min, buyerRequestMax);

        Buyer buyer = new()
        {
            Id = ++_buyerCounter,
            Requested = Random.Range(min, max + 1),
        };

        buyer.Npc = SpawnBuyerNpc(buyer);
        _buyers.Add(buyer);

        Log($"Pembeli #{buyer.Id} datang: minta {buyer.Requested} kemasan telur. " +
            $"(antrean: {_buyers.Count})");
    }

    private BuyerNpc SpawnBuyerNpc(Buyer buyer)
    {
        if (buyerPrefab == null)
        {
            Debug.LogWarning("SellPoint: buyerPrefab belum diisi.", this);
            return null;
        }

        Vector3 spawnPosition = BuyerSpawnPosition();
        Vector3 lookTarget = QueueSlotPosition(_buyers.Count);
        Vector3 lookDirection = lookTarget - spawnPosition;
        lookDirection.y = 0f;

        Quaternion rotation = lookDirection.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(lookDirection.normalized, Vector3.up)
            : transform.rotation;

        GameObject npcObject = Instantiate(buyerPrefab, spawnPosition, rotation);
        npcObject.name = $"Pembeli #{buyer.Id}";

        BuyerNpc npc = npcObject.GetComponent<BuyerNpc>();
        if (npc == null) npc = npcObject.AddComponent<BuyerNpc>();
        return npc;
    }

    /// <summary>Pembeli berjalan ke posisi antreannya masing-masing.</summary>
    private void UpdateQueuePositions()
    {
        for (int i = 0; i < _buyers.Count; i++)
        {
            BuyerNpc npc = _buyers[i].Npc;
            if (npc == null || npc.IsLeaving) continue;
            npc.MoveTo(QueueSlotPosition(i));
        }
    }

    /// <summary>
    /// Pemain menyerahkan kemasan yang digendong ke pembeli paling depan.
    /// Penyerahan bertahap mengikuti interval supaya terlihat seperti transaksi.
    /// </summary>
    private bool _deliveryInProgress;

    private void TryServeCurrentBuyer()
    {
        if (!HasBuyerWaiting) return;
        if (_deliveryInProgress) return;

        CarrySystem carry = CarrySystem.Instance;

        if (carry == null ||
            carry.CurrentType != ResourceType.EggPack ||
            carry.Count <= 0)
            return;

        if (!InRange(carry.transform.position))
            return;

        _sellTimer += Time.deltaTime;

        if (_sellTimer < sellInterval) return;

        CarryVisual carryVisual = carry.GetComponent<CarryVisual>();

        if (carryVisual == null)
        {
            Debug.LogWarning("SellPoint: CarryVisual tidak ditemukan.");
            return;
        }

        // Ambil posisi pembeli paling depan sebagai tujuan animasi.
        Buyer front = _buyers[0];

        Transform target = front.Npc != null
            ? front.Npc.transform
            : transform;

        _sellTimer = 0f;
        _deliveryInProgress = true;

        bool started = carryVisual.TrySendOneToStation(target, () =>
        {
            DeliverPackToFrontBuyer();
            _deliveryInProgress = false;
        });

        if (!started)
            _deliveryInProgress = false;
    }

    /// <summary>Pembeli paling depan sudah tiba di posisi antrean dan siap dilayani.</summary>
    public bool HasBuyerWaiting
    {
        get
        {
            if (_buyers.Count == 0) return false;

            Buyer front = _buyers[0];
            return front.Npc == null || IsNpcAtSlot(front.Npc, 0);
        }
    }

    /// <summary>
    /// Menerima satu kemasan telur dari karyawan NPC dan memberikannya ke
    /// pembeli paling depan. Mengembalikan true jika kemasan diterima.
    /// </summary>
    public bool TryReceivePack()
    {
        if (!HasBuyerWaiting) return false;

        DeliverPackToFrontBuyer();
        return true;
    }

    private void DeliverPackToFrontBuyer()
    {
        if (_buyers.Count == 0)
            return;

        Buyer front = _buyers[0];

        front.Received++;

        // Feedback ketika pelanggan menerima paket.
        if (front.Npc != null)
        {
            ItemReceiveFeedback feedback =
                front.Npc.GetComponentInChildren<ItemReceiveFeedback>();

            if (feedback != null)
                feedback.PlayFeedback();
        }

        Log($"Pembeli #{front.Id} menerima kemasan {front.Received}/{front.Requested}.");

        if (front.IsSatisfied)
            CompleteCurrentBuyer();
    }

    /// <summary>Pembeli membayar, pergi, dan pembeli berikutnya maju.</summary>
    private void CompleteCurrentBuyer()
    {
        Buyer buyer = _buyers[0];
        _buyers.RemoveAt(0);

        int payment = buyer.Requested * pricePerPack;

        for (int i = 0; i < buyer.Requested; i++)
            SpawnMoney();

        if (buyer.Npc != null)
            buyer.Npc.Leave(BuyerSpawnPosition());

        Log($"Pembeli #{buyer.Id} puas, membayar {payment} uang dan pergi. " +
            $"(sisa antrean: {_buyers.Count})");

        if (_buyers.Count > 0)
            Log($"Pembeli berikutnya #{_buyers[0].Id}: minta {_buyers[0].Requested} kemasan.");
    }

    /// <summary>
    /// Arah antrean: dari meja menuju titik tunggu, lalu diteruskan ke belakang.
    /// Sumbu X diabaikan agar antrean lurus sejajar Z (rotasi Y pembeli = 0).
    /// </summary>
    private Vector3 QueueDirection
    {
        get
        {
            Vector3 direction = buyerWaitPoint != null
                ? buyerWaitPoint.position - transform.position
                : transform.forward;
            direction.x = 0f;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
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
        Vector3 front = buyerWaitPoint != null ? buyerWaitPoint.position : transform.position;
        return front
            + QueueDirection * (index * queueSpacing)
            + transform.right * queueSideOffset;
    }

    /// <summary>NPC sudah dekat dengan posisi antreannya (jarak horizontal).</summary>
    private bool IsNpcAtSlot(BuyerNpc npc, int index)
    {
        Vector3 slot = QueueSlotPosition(index);
        Vector3 position = npc.transform.position;
        float dx = position.x - slot.x;
        float dz = position.z - slot.z;
        return dx * dx + dz * dz <= serveDistance * serveDistance;
    }

    /// <summary>Uang muncul di sisi kanan meja dan bisa diambil seperti resource lain.</summary>
    private void SpawnMoney()
    {
        if (moneyPrefab == null)
        {
            Debug.LogWarning("SellPoint: moneyPrefab belum diisi.", this);
            return;
        }

        Vector3 spawnPosition = moneySpawnPoint != null
            ? moneySpawnPoint.position
            : transform.position + transform.right * 4f + Vector3.up * 0.6f;

        GameObject money = Instantiate(
            moneyPrefab,
            spawnPosition + Random.insideUnitSphere * moneyScatterRadius,
            Random.rotation);
        money.name = "Uang";

        Rigidbody rb = money.GetComponent<Rigidbody>();
        if (rb == null) rb = money.AddComponent<Rigidbody>();
        rb.mass = 0.05f;
        rb.linearDamping = 0.2f;
        rb.angularDamping = 1f;
        rb.linearVelocity = moneyTossVelocity + Random.insideUnitSphere * 0.2f;
        rb.angularVelocity = Random.insideUnitSphere * 3f;

        Money moneyPickup = money.GetComponent<Money>();
        if (moneyPickup == null) moneyPickup = money.AddComponent<Money>();
        moneyPickup.SetValue(pricePerPack);
    }

    private bool InRange(Vector3 point)
    {
        if (_collider == null) return Vector3.Distance(transform.position, point) <= sellRadius;

        Vector3 closest = _collider.ClosestPoint(point);
        return (closest - point).sqrMagnitude <= sellRadius * sellRadius;
    }

    private void Log(string message)
    {
        if (!logEvents) return;
        Debug.Log($"[SellPoint] {message}", this);
    }
}
