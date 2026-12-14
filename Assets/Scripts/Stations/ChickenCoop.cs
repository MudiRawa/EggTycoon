
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChickenCoop : MonoBehaviour
{
    [Header("Tempat Makan")]
    [SerializeField] private int feedCapacity = 20;
    [SerializeField] private float depositInterval = 0.08f;
    [SerializeField] private float interactRadius = 2.5f;
    [SerializeField] private Transform feedVisualRoot;

    [Tooltip("Model jagung yang ditumpuk di tempat makan. Kosongkan = otomatis pakai Resources/3D/Prop/Bulir Jagung.")]
    [SerializeField] private GameObject feedVisualPrefab;

    [Tooltip("Ukuran tiap bulir di dunia (meter, sisi terpanjang).")]
    [SerializeField] private float feedVisualSize = 0.08f;

    [Tooltip("Jarak antar bulir di tumpukan (meter).")]
    [SerializeField] private float feedVisualSpacing = 0.09f;

    private const string DefaultFeedModelPath = "3D/Prop/Bulir Jagung";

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

    [Header("Egg Pop Animation")]
    [SerializeField] private float popDuration = 0.25f;
    [SerializeField] private float popOvershoot = 1.2f;
    [SerializeField] private float popSqueeze = 0.1f;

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

    public Transform DepositPoint =>
        cornDepositPoint != null ? cornDepositPoint : transform;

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
            Debug.LogWarning(
                "ChickenCoop: CarryVisual tidak ditemukan pada Player.",
                this
            );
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
            _depositInProgress = false;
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

        // Mainkan animasi pop.
        Vector3 originalScale = egg.transform.localScale;

        StartCoroutine(PlayEggPop(egg.transform, originalScale));
    }

    private IEnumerator PlayEggPop(Transform target, Vector3 originalScale)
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

        if (feedVisualPrefab == null)
            feedVisualPrefab = Resources.Load<GameObject>(DefaultFeedModelPath);

        GameObject piece;

        if (feedVisualPrefab != null)
        {
            // Holder kosong supaya rotasi bawaan model (-90 X dari Blender) tidak tertimpa.
            piece = new GameObject("Feed");
            piece.transform.SetParent(parent, false);

            GameObject model = Instantiate(feedVisualPrefab, piece.transform, false);
            StripPhysics(model);
        }
        else
        {
            // Cadangan kalau model tidak ketemu.
            piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.name = "Feed";
            Destroy(piece.GetComponent<Collider>());
            piece.transform.SetParent(parent, false);

            MaterialPropertyBlock block = new();
            block.SetColor("_BaseColor", new Color(0.98f, 0.82f, 0.12f));
            block.SetColor("_Color", new Color(0.98f, 0.82f, 0.12f));
            piece.GetComponent<MeshRenderer>().SetPropertyBlock(block);
        }

        const int columns = 5;

        int index = _feedVisuals.Count;
        int column = index % columns;
        int row = (index / columns) % 4;
        int layer = index / (columns * 4);

        float gap = feedVisualSpacing;

        Vector3 worldOffset = new(
            (column - (columns - 1) * 0.5f) * gap,
            0.4f + layer * gap,
            row * gap
        );

        piece.transform.localPosition = new Vector3(
            worldOffset.x / Mathf.Max(0.0001f, parentScale.x),
            worldOffset.y / Mathf.Max(0.0001f, parentScale.y),
            worldOffset.z / Mathf.Max(0.0001f, parentScale.z)
        );

        piece.transform.localRotation =
            Quaternion.Euler(0f, 15f * index, 0f);

        // Samakan ukuran: sisi terpanjang model = feedVisualSize meter.
        float modelSize = MeasureMaxSize(piece);
        float size = modelSize > 0.0001f
            ? feedVisualSize / modelSize
            : feedVisualSize;

        piece.transform.localScale = new Vector3(
            size / Mathf.Max(0.0001f, parentScale.x),
            size / Mathf.Max(0.0001f, parentScale.y),
            size / Mathf.Max(0.0001f, parentScale.z)
        );

        _feedVisuals.Add(piece);
    }

    // Ukuran model (sisi terpanjang) saat holder ber-scale 1.
    private static float MeasureMaxSize(GameObject piece)
    {
        Transform t = piece.transform;
        Vector3 savedScale = t.localScale;
        Transform parent = t.parent;
        Vector3 parentScale = parent != null ? parent.lossyScale : Vector3.one;

        t.localScale = new Vector3(
            1f / Mathf.Max(0.0001f, parentScale.x),
            1f / Mathf.Max(0.0001f, parentScale.y),
            1f / Mathf.Max(0.0001f, parentScale.z)
        );

        Renderer[] renderers = piece.GetComponentsInChildren<Renderer>();
        float result = 0f;

        if (renderers.Length > 0)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);

            Vector3 s = bounds.size;
            result = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
        }

        t.localScale = savedScale;
        return result;
    }

    private static void StripPhysics(GameObject target)
    {
        foreach (Collider c in target.GetComponentsInChildren<Collider>())
            Destroy(c);

        foreach (Rigidbody rb in target.GetComponentsInChildren<Rigidbody>())
            Destroy(rb);
    }

    private void DespawnFeedVisual()
    {
        int last = _feedVisuals.Count - 1;

        if (last < 0) return;

        Destroy(_feedVisuals[last]);
        _feedVisuals.RemoveAt(last);
    }
}
