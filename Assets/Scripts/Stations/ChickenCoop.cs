
using System.Collections.Generic;
using UnityEngine;

public class ChickenCoop : MonoBehaviour
{
    [Header("Tempat Makan")]
    [SerializeField] private int feedCapacity = 20;
    [SerializeField] private float depositInterval = 0.08f;
    [SerializeField] private float interactRadius = 2.5f;
    [SerializeField] private Transform feedVisualRoot;

    [Header("Titik Deposit Jagung")]
    [SerializeField] private Transform cornDepositPoint;

    [Header("Receive Feedback")]
    [SerializeField] private ItemReceiveFeedback receiveFeedback;

    [Header("Produksi Telur")]
    [SerializeField] private float secondsPerCorn = 3f;
    [SerializeField] private float eggsPerCorn = 1f;
    [SerializeField] private float eggSpawnInterval = 0.5f;
    [SerializeField] private Transform eggSpawnPoint;

    [Header("Prefab")]
    [SerializeField] private GameObject eggPrefab;

    private static float _nextEggSpawnTime;

    private readonly List<GameObject> _eggs = new();
    private readonly List<GameObject> _feedVisuals = new();

    private int _feed;
    private int _pendingEggs;

    private float _depositTimer;
    private float _eggTimer;
    private float _eggProgress;

    private bool _depositInProgress;

    public int Feed => _feed;
    public int FeedCapacity => feedCapacity;
    public int EggCount => _eggs.Count;
    public int FreeFeedSpace => Mathf.Max(0, feedCapacity - _feed);

    /// <summary>Titik tempat jagung diletakkan (untuk ujung conveyor).</summary>
    public Transform DepositPoint =>
        cornDepositPoint != null ? cornDepositPoint : transform;

    /// <summary>
    /// Menambah pakan tanpa lewat player (mis. dari conveyor).
    /// Mengembalikan jumlah pakan yang benar-benar diterima.
    /// </summary>
    public int AddFeed(int amount)
    {
        if (amount <= 0) return 0;

        int accepted = Mathf.Min(amount, FreeFeedSpace);

        for (int i = 0; i < accepted; i++)
        {
            _feed++;
            SpawnFeedVisual();
        }

        return accepted;
    }

    private void Awake()
    {
        if (receiveFeedback == null)
            receiveFeedback = GetComponentInChildren<ItemReceiveFeedback>();
    }

    private void Update()
    {
        TryDepositFromPlayer();
        ProduceEggs();
        EmitPendingEggs();
    }

    private void TryDepositFromPlayer()
    {
        if (_feed >= feedCapacity) return;
        if (_depositInProgress) return;

        CarrySystem carry = CarrySystem.Instance;

        if (carry == null ||
            carry.CurrentType != ResourceType.Corn ||
            carry.Count <= 0)
            return;

        if (Vector3.Distance(transform.position, carry.transform.position) > interactRadius)
            return;

        _depositTimer += Time.deltaTime;

        if (_depositTimer < depositInterval)
            return;

        CarryVisual carryVisual = carry.GetComponent<CarryVisual>();

        if (carryVisual == null)
        {
            Debug.LogWarning("ChickenCoop: CarryVisual tidak ditemukan pada Player.", this);
            return;
        }

        Transform target = cornDepositPoint != null
            ? cornDepositPoint
            : feedVisualRoot != null ? feedVisualRoot : transform;

        _depositInProgress = true;
        _depositTimer = 0f;

        bool started = carryVisual.TrySendOneToStation(target, () =>
        {
            _feed++;
            SpawnFeedVisual();

            if (receiveFeedback != null)
                receiveFeedback.PlayFeedback();

            _depositInProgress = false;
        });

        if (!started)
        {
            _depositInProgress = false;
        }
    }

    private void ProduceEggs()
    {
        if (_feed <= 0) return;

        _eggTimer += Time.deltaTime;

        while (_eggTimer >= secondsPerCorn && _feed > 0)
        {
            _eggTimer -= secondsPerCorn;

            _feed--;
            DespawnFeedVisual();

            _eggProgress += eggsPerCorn;

            while (_eggProgress >= 1f)
            {
                _eggProgress -= 1f;
                _pendingEggs++;
            }
        }
    }

    private void EmitPendingEggs()
    {
        if (_pendingEggs <= 0) return;
        if (Time.time < _nextEggSpawnTime) return;

        _pendingEggs--;
        _nextEggSpawnTime = Time.time + eggSpawnInterval;

        SpawnEgg();
    }

    private void SpawnEgg()
    {
        if (eggPrefab == null)
        {
            Debug.LogWarning("ChickenCoop: eggPrefab belum diisi.", this);
            return;
        }

        GameObject egg = Instantiate(eggPrefab);
        egg.name = "Egg";

        Vector3 spawnPosition = eggSpawnPoint != null
            ? eggSpawnPoint.position
            : transform.position + Vector3.up * 0.8f;

        egg.transform.position =
            spawnPosition + Random.insideUnitSphere * 0.08f;

        egg.transform.rotation = Random.rotation;

        if (eggSpawnPoint != null)
            egg.transform.SetParent(eggSpawnPoint, true);

        Rigidbody rb = egg.GetComponent<Rigidbody>();

        if (rb == null)
            rb = egg.AddComponent<Rigidbody>();

        rb.mass = 0.05f;
        rb.linearDamping = 0.1f;
        rb.angularDamping = 1.5f;

        rb.linearVelocity = new Vector3(
            Random.Range(-0.1f, 0.1f),
            0.2f,
            Random.Range(-0.1f, 0.1f)
        );

        EnsureCollider(egg);

        _eggs.Add(egg);

        Egg eggPickup = egg.GetComponent<Egg>();

        if (eggPickup == null)
            eggPickup = egg.AddComponent<Egg>();

        eggPickup.SetSource(this);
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

    public void NotifyEggRemoved(GameObject egg)
    {
        _eggs.Remove(egg);
    }

    private void SpawnFeedVisual()
    {
        Transform parent = feedVisualRoot != null
            ? feedVisualRoot
            : transform;

        Vector3 parentScale = parent.lossyScale;

        GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
        piece.name = "Feed";

        Destroy(piece.GetComponent<Collider>());

        piece.transform.SetParent(parent, false);

        const int columns = 5;

        int index = _feedVisuals.Count;
        int column = index % columns;
        int row = (index / columns) % 4;
        int layer = index / (columns * 4);

        Vector3 worldOffset = new(
            (column - (columns - 1) * 0.5f) * 0.09f,
            0.4f + layer * 0.09f,
            row * 0.09f
        );

        piece.transform.localPosition = new Vector3(
            worldOffset.x / Mathf.Max(0.0001f, parentScale.x),
            worldOffset.y / Mathf.Max(0.0001f, parentScale.y),
            worldOffset.z / Mathf.Max(0.0001f, parentScale.z)
        );

        piece.transform.localScale = new Vector3(
            0.07f / Mathf.Max(0.0001f, parentScale.x),
            0.07f / Mathf.Max(0.0001f, parentScale.y),
            0.07f / Mathf.Max(0.0001f, parentScale.z)
        );

        piece.transform.localRotation =
            Quaternion.Euler(0f, 15f * index, 0f);

        MeshRenderer meshRenderer = piece.GetComponent<MeshRenderer>();

        MaterialPropertyBlock block = new();

        block.SetColor("_BaseColor", new Color(0.98f, 0.82f, 0.12f));
        block.SetColor("_Color", new Color(0.98f, 0.82f, 0.12f));

        meshRenderer.SetPropertyBlock(block);

        _feedVisuals.Add(piece);
    }

    private void DespawnFeedVisual()
    {
        int last = _feedVisuals.Count - 1;

        if (last < 0) return;

        Destroy(_feedVisuals[last]);
        _feedVisuals.RemoveAt(last);
    }
}
