using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Meja kemasan: pemain menaruh telur, 3 telur diubah menjadi 1 paket telur,
/// lalu paket bisa diambil pemain untuk dijual.
/// </summary>
public class PackagingStation : MonoBehaviour
{
    [Header("Kemasan")]
    [SerializeField] private int eggsPerPack = 3;
    [SerializeField] private float packDuration = 6f;
    [SerializeField] private int inputCapacity = 15;
    [SerializeField] private int outputCapacity = 15;

    [Header("Interaksi")]
    [SerializeField] private float interactRadius = 2.5f;
    [SerializeField] private float depositInterval = 0.08f;
    [SerializeField] private float pickupInterval = 0.08f;

    [Header("Visual")]
    [SerializeField] private Transform packVisualRoot;

    private readonly List<GameObject> _packVisuals = new();
    private int _eggs;
    private int _packs;
    private float _packTimer;
    private float _depositTimer;
    private float _pickupTimer;

    public int EggBuffer => _eggs;
    public int PackBuffer => _packs;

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

    /// <summary>Menata paket yang sudah jadi sebagai objek baru di atas wadah hasil.</summary>
    private void SpawnPackVisual()
    {
        Transform parent = packVisualRoot != null ? packVisualRoot : transform;

        GameObject pack = new("PaketTelur");
        pack.transform.SetParent(parent, false);

        const int columns = 3;
        int index = _packVisuals.Count;
        int column = index % columns;
        int row = (index / columns) % 3;
        int layer = index / (columns * 3);

        pack.transform.localPosition = new Vector3(
            (column - (columns - 1) * 0.5f) * 0.27f,
            0.55f + layer * 0.12f,
            (row - 1) * 0.25f);

        GameObject carton = GameObject.CreatePrimitive(PrimitiveType.Cube);
        carton.name = "Karton";
        Destroy(carton.GetComponent<Collider>());
        carton.transform.SetParent(pack.transform, false);
        carton.transform.localScale = new Vector3(0.26f, 0.06f, 0.2f);
        SetColor(carton, new Color(0.86f, 0.64f, 0.32f));

        for (int i = 0; i < 3; i++)
        {
            GameObject egg = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            egg.name = "Telur";
            Destroy(egg.GetComponent<Collider>());
            egg.transform.SetParent(pack.transform, false);
            egg.transform.localPosition = new Vector3((i - 1) * 0.075f, 0.06f, 0f);
            egg.transform.localScale = new Vector3(0.05f, 0.055f, 0.05f);
            SetColor(egg, new Color(0.97f, 0.95f, 0.88f));
        }

        _packVisuals.Add(pack);
    }

    private void DespawnPackVisual()
    {
        int last = _packVisuals.Count - 1;
        if (last < 0) return;

        Destroy(_packVisuals[last]);
        _packVisuals.RemoveAt(last);
    }

    private static void SetColor(GameObject target, Color color)
    {
        MeshRenderer meshRenderer = target.GetComponent<MeshRenderer>();
        MaterialPropertyBlock block = new();
        block.SetColor("_BaseColor", color);
        block.SetColor("_Color", color);
        meshRenderer.SetPropertyBlock(block);
    }
}
