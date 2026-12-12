using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Menampilkan item yang sedang digendong sebagai tumpukan di belakang karakter.
/// Setiap jenis resource memakai prefab visualnya sendiri agar mudah diganti.
/// </summary>
public class CarryVisual : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform stackPoint;

    [Header("Prefabs")]
    [SerializeField] private GameObject cornPrefab;
    [SerializeField] private GameObject eggPrefab;
    [SerializeField] private GameObject eggPackPrefab;
    [SerializeField] private GameObject moneyPrefab;

    [Header("Stack")]
    [SerializeField] private float stackGap = 0.02f;
    [SerializeField] private float minSpacing = 0.06f;
    [SerializeField] private float maxSpacing = 0.35f;
    [SerializeField] private Vector3 fallbackStackOffset = new(0f, 0.55f, -0.65f);

    [Header("Orientasi")]
    [SerializeField] private bool layTallItemsFlat = true;
    [SerializeField] private Vector3 lyingRotation = new(0f, 0f, 90f);

    private CarrySystem _carry;
    private readonly List<GameObject> _visuals = new();
    private ResourceType _visualType = ResourceType.None;
    private float _spacing = 0.1f;

    private void Start()
    {
        _carry = GetComponent<CarrySystem>();

        if (_carry == null)
        {
            Debug.LogError("CarrySystem tidak ditemukan!");
            return;
        }

        _carry.Changed += UpdateVisual;
        UpdateVisual();
    }

    private void OnDestroy()
    {
        if (_carry != null)
            _carry.Changed -= UpdateVisual;
    }

    private void UpdateVisual()
    {
        if (_carry == null) return;

        if (_carry.CurrentType != _visualType)
        {
            ClearVisuals();
            _visualType = _carry.CurrentType;
        }

        // Kurangi visual jika jumlah barang berkurang.
        while (_visuals.Count > _carry.Count)
        {
            int lastIndex = _visuals.Count - 1;
            Destroy(_visuals[lastIndex]);
            _visuals.RemoveAt(lastIndex);
        }

        // Tambahkan visual jika jumlah barang bertambah.
        while (_visuals.Count < _carry.Count)
        {
            if (!CreateVisual(_visuals.Count)) break;
        }
    }

    private bool CreateVisual(int index)
    {
        GameObject prefab = PrefabFor(_visualType);
        if (prefab == null) return false;

        Transform parent = stackPoint != null ? stackPoint : transform;
        GameObject visual = Instantiate(prefab, parent, false);
        visual.name = $"{_visualType}Visual_{index}";
        StripGameplay(visual);
        LayFlatIfTall(visual);

        if (index == 0)
            _spacing = MeasureSpacing(visual);

        Vector3 baseOffset = stackPoint != null ? Vector3.zero : fallbackStackOffset;
        visual.transform.localPosition = baseOffset + Vector3.up * (index * _spacing);

        _visuals.Add(visual);
        return true;
    }

    private GameObject PrefabFor(ResourceType type)
    {
        return type switch
        {
            ResourceType.Corn => cornPrefab,
            ResourceType.Egg => eggPrefab,
            ResourceType.EggPack => eggPackPrefab,
            ResourceType.Money => moneyPrefab,
            _ => null
        };
    }

    /// <summary>
    /// Item yang berdiri (lebih tinggi daripada lebar) dibuat tidur agar tumpukan
    /// tidak menjulang ke atas dan terlihat lebih rapi.
    /// </summary>
    private void LayFlatIfTall(GameObject visual)
    {
        if (!layTallItemsFlat) return;

        Bounds bounds = MeasureBounds(visual);
        if (bounds.size.y <= Mathf.Max(bounds.size.x, bounds.size.z)) return;

        visual.transform.localRotation *= Quaternion.Euler(lyingRotation);
    }

    /// <summary>Jarak tumpukan mengikuti tinggi prefab setelah orientasi, dibatasi agar tetap rapi.</summary>
    private float MeasureSpacing(GameObject visual)
    {
        Bounds bounds = MeasureBounds(visual);
        if (bounds.size == Vector3.zero) return minSpacing;

        return Mathf.Clamp(bounds.size.y + stackGap, minSpacing, maxSpacing);
    }

    private static Bounds MeasureBounds(GameObject visual)
    {
        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(visual.transform.position, Vector3.zero);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        return bounds;
    }

    /// <summary>Visual gendongan tidak boleh ikut fisika atau logika pengambilan.</summary>
    private static void StripGameplay(GameObject visual)
    {
        foreach (Collider collider in visual.GetComponentsInChildren<Collider>())
        {
            collider.enabled = false;
            Destroy(collider);
        }

        foreach (Rigidbody body in visual.GetComponentsInChildren<Rigidbody>())
        {
            body.isKinematic = true;
            body.detectCollisions = false;
            Destroy(body);
        }

        foreach (Egg egg in visual.GetComponentsInChildren<Egg>())
            egg.enabled = false;

        foreach (Money money in visual.GetComponentsInChildren<Money>())
            money.enabled = false;
    }

    private void ClearVisuals()
    {
        foreach (GameObject visual in _visuals)
            Destroy(visual);
        _visuals.Clear();
    }
}
