using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Kebun jagung: menjatuhkan biji jagung dengan fisika sehingga menumpuk tidak beraturan
/// di atas tray, lalu pemain mengambilnya otomatis saat berada dalam jangkauan.
/// </summary>
public class CornField : MonoBehaviour
{
    [Header("Produksi")]
    [SerializeField] private float productionInterval = 3f;
    [SerializeField] private int cornPerSpawn = 3;

    [Header("Jatuh & Tumpukan")]
    [SerializeField] private Transform pileAnchor;
    [SerializeField] private Transform pileRoot;
    [SerializeField] private float spawnHeight = 1.4f;
    [SerializeField] private Vector2 spawnArea = new(2f, 1.5f);
    [SerializeField] private float initialDownSpeed = 1.2f;
    [SerializeField] private Vector3 kernelScale = new(0.07f, 0.09f, 0.07f);

    [Header("Pengambilan")]
    [SerializeField] private float pickupRadius = 2.5f;
    [SerializeField] private float pickupInterval = 0.08f;

    private readonly List<GameObject> _kernels = new();
    private Vector3 _pickupPoint;
    private Vector3 _spawnCenter;
    private float _spawnTimer;
    private float _pickupTimer;

    public int Stored => _kernels.Count;

    private void Start()
    {
        Vector3 anchor = pileAnchor != null ? pileAnchor.position : transform.position;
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
            for (int i = 0; i < cornPerSpawn; i++) SpawnKernel();
        }
    }

    private void TryGiveToPlayer()
    {
        if (_kernels.Count == 0) return;

        CarrySystem carry = CarrySystem.Instance;
        if (carry == null || carry.IsFull) return;
        if (Vector3.Distance(_pickupPoint, carry.transform.position) > pickupRadius) return;

        _pickupTimer += Time.deltaTime;
        if (_pickupTimer < pickupInterval) return;

        _pickupTimer = 0f;
        if (carry.Add(ResourceType.Corn, 1) <= 0) return;

        DestroyKernel(_kernels.Count - 1);
    }

    private void SpawnKernel()
    {
        GameObject kernel = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        kernel.name = "CornKernel";
        kernel.transform.SetParent(pileRoot != null ? pileRoot : transform, false);

        Vector2 offset = Random.insideUnitCircle * 0.5f;
        kernel.transform.position = _spawnCenter + new Vector3(
            offset.x * spawnArea.x,
            Random.Range(-0.05f, 0.05f),
            offset.y * spawnArea.y);
        kernel.transform.rotation = Random.rotation;
        kernel.transform.localScale = kernelScale;

        Rigidbody rb = kernel.AddComponent<Rigidbody>();
        rb.mass = 0.05f;
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.8f;
        rb.linearVelocity = new Vector3(Random.Range(-0.2f, 0.2f), -initialDownSpeed, Random.Range(-0.2f, 0.2f));
        rb.angularVelocity = Random.insideUnitSphere * 4f;

        MeshRenderer meshRenderer = kernel.GetComponent<MeshRenderer>();
        MaterialPropertyBlock block = new();
        block.SetColor("_BaseColor", new Color(0.98f, 0.82f, 0.12f));
        block.SetColor("_Color", new Color(0.98f, 0.82f, 0.12f));
        meshRenderer.SetPropertyBlock(block);

        _kernels.Add(kernel);
    }

    private void DestroyKernel(int index)
    {
        Destroy(_kernels[index]);
        _kernels.RemoveAt(index);
    }
}
