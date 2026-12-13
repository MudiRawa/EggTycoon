using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Karyawan NPC (bentuknya sama seperti pemain).
/// Tugasnya hanya satu: mengambil telur kemasan dari meja pengemasan lalu
/// menyerahkannya ke pembeli di meja kasir.
/// Tidak memakai fisika agar tidak mendorong pemain.
/// </summary>
public class EmployeeNpc : MonoBehaviour
{
    /// <summary>Urutan pekerjaan karyawan.</summary>
    private enum State
    {
        KePengemasan,
        Mengambil,
        KeKasir,
        Melayani,
    }

    [Header("Gerak")]
    [SerializeField] private float moveSpeed = 2.5f;
    [SerializeField] private float turnSpeed = 10f;
    [SerializeField] private float arriveDistance = 0.08f;

    [Header("Tanah")]
    [SerializeField] private float groundRayHeight = 5f;
    [SerializeField] private float groundRayLength = 20f;
    [SerializeField] private float halfHeight = 0.5f;
    [Tooltip("Setinggi apa karyawan boleh naik per langkah. Meja/stasiun yang lebih tinggi tidak dipanjat.")]
    [SerializeField] private float maxStepHeight = 0.6f;

    [Header("Tugas")]
    [Tooltip("Jumlah kemasan yang bisa digendong sekaligus.")]
    [SerializeField] private int capacity = 6;
    [Tooltip("Jeda antar pengambilan kemasan (detik).")]
    [SerializeField] private float takeInterval = 0.15f;
    [Tooltip("Jeda antar penyerahan kemasan ke pembeli (detik).")]
    [SerializeField] private float deliverInterval = 0.3f;

    [Header("Referensi (kosong = dicari otomatis)")]
    [SerializeField] private PackagingStation packagingStation;
    [SerializeField] private SellPoint sellPoint;
    [Tooltip("Titik berdiri karyawan di dekat meja pengemasan.")]
    [SerializeField] private Transform packagingPoint;
    [Tooltip("Titik berdiri karyawan di dekat meja kasir.")]
    [SerializeField] private Transform counterPoint;

    [Header("Visual Gendongan")]
    [SerializeField] private Transform stackPoint;
    [SerializeField] private GameObject packVisualPrefab;
    [SerializeField] private Vector3 fallbackStackOffset = new(0f, 0.55f, -0.65f);
    [SerializeField] private float stackSpacing = 0.08f;

    private readonly List<GameObject> _packVisuals = new();
    private State _state = State.KePengemasan;
    private int _carried;
    private float _takeTimer;
    private float _deliverTimer;

    /// <summary>Jumlah kemasan yang sedang digendong.</summary>
    public int Carried => _carried;

    private void Start()
    {
        if (packagingStation == null)
            packagingStation = FindAnyObjectByType<PackagingStation>();
        if (sellPoint == null)
            sellPoint = FindAnyObjectByType<SellPoint>();

        if (packagingStation == null || sellPoint == null)
        {
            Debug.LogWarning(
                "EmployeeNpc: PackagingStation atau SellPoint tidak ditemukan di scene.", this);
        }

        SnapToGround();
    }

    private void Update()
    {
        if (packagingStation == null || sellPoint == null) return;

        switch (_state)
        {
            case State.KePengemasan:
                if (MoveTo(PackagingStandPoint)) _state = State.Mengambil;
                break;

            case State.Mengambil:
                TakePacks();
                break;

            case State.KeKasir:
                if (MoveTo(CounterStandPoint)) _state = State.Melayani;
                break;

            case State.Melayani:
                ServeBuyers();
                break;
        }

        UpdatePackVisuals();
    }

    /// <summary>Mengambil kemasan dari meja pengemasan sampai penuh atau habis.</summary>
    private void TakePacks()
    {
        if (_carried >= capacity || !packagingStation.HasPacks)
        {
            if (_carried > 0) _state = State.KeKasir;
            return;
        }

        _takeTimer += Time.deltaTime;
        if (_takeTimer < takeInterval) return;
        _takeTimer = 0f;

        if (packagingStation.TryTakePack()) _carried++;

        if (_carried >= capacity || !packagingStation.HasPacks)
            _state = State.KeKasir;
    }

    /// <summary>Menyerahkan kemasan ke pembeli paling depan satu per satu.</summary>
    private void ServeBuyers()
    {
        if (_carried <= 0)
        {
            _state = State.KePengemasan;
            return;
        }

        if (!sellPoint.HasBuyerWaiting) return;

        _deliverTimer += Time.deltaTime;
        if (_deliverTimer < deliverInterval) return;
        _deliverTimer = 0f;

        if (sellPoint.TryReceivePack()) _carried--;
    }

    /// <summary>Titik berdiri di sisi meja pengemasan yang menghadap kasir.</summary>
    private Vector3 PackagingStandPoint
    {
        get
        {
            if (packagingPoint != null) return packagingPoint.position;

            Vector3 toCounter = FlatDirection(
                sellPoint.transform.position - packagingStation.transform.position);
            return packagingStation.transform.position + toCounter * 2.2f;
        }
    }

    /// <summary>Titik berdiri di sisi kasir yang menghadap meja pengemasan.</summary>
    private Vector3 CounterStandPoint
    {
        get
        {
            if (counterPoint != null) return counterPoint.position;

            Vector3 toStation = FlatDirection(
                packagingStation.transform.position - sellPoint.transform.position);
            return sellPoint.transform.position + toStation * 1.8f;
        }
    }

    /// <summary>Berjalan mendekati titik tujuan. Benar jika sudah sampai.</summary>
    private bool MoveTo(Vector3 target)
    {
        Vector3 toTarget = target - transform.position;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        if (distance <= arriveDistance) return true;

        Vector3 direction = toTarget / distance;
        transform.position += direction * Mathf.Min(moveSpeed * Time.deltaTime, distance);

        Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
        transform.rotation = Quaternion.Slerp(
            transform.rotation, targetRotation, turnSpeed * Time.deltaTime);

        SnapToGround();
        return false;
    }

    /// <summary>
    /// Menempelkan karyawan ke permukaan tanah terdekat di bawahnya.
    /// Permukaan yang jauh lebih tinggi dari kaki (meja, stasiun) diabaikan
    /// supaya karyawan tidak memanjat benda.
    /// </summary>
    private void SnapToGround()
    {
        Vector3 position = transform.position;
        float feetY = position.y - halfHeight;
        float groundY = feetY;

        RaycastHit[] hits = Physics.RaycastAll(
            position + Vector3.up * groundRayHeight,
            Vector3.down,
            groundRayLength);

        float best = float.NegativeInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.point.y > feetY + maxStepHeight) continue;
            if (hit.point.y > best) best = hit.point.y;
        }

        if (best > float.NegativeInfinity) groundY = best;

        transform.position = new Vector3(position.x, groundY + halfHeight, position.z);
    }

    private static Vector3 FlatDirection(Vector3 direction)
    {
        direction.y = 0f;
        return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
    }

    /// <summary>Menampilkan tumpukan kemasan yang sedang digendong di belakang badan.</summary>
    private void UpdatePackVisuals()
    {
        while (_packVisuals.Count > _carried)
        {
            int last = _packVisuals.Count - 1;
            Destroy(_packVisuals[last]);
            _packVisuals.RemoveAt(last);
        }

        while (_packVisuals.Count < _carried)
        {
            if (packVisualPrefab == null) return;

            Transform parent = stackPoint != null ? stackPoint : transform;
            GameObject visual = Instantiate(packVisualPrefab, parent, false);
            visual.name = $"KemasanVisual_{_packVisuals.Count}";
            StripGameplay(visual);

            Vector3 baseOffset = stackPoint != null ? Vector3.zero : fallbackStackOffset;
            visual.transform.localPosition =
                baseOffset + Vector3.up * (_packVisuals.Count * stackSpacing);

            _packVisuals.Add(visual);
        }
    }

    /// <summary>Visual gendongan tidak boleh ikut fisika atau logika pengambilan.</summary>
    private static void StripGameplay(GameObject visual)
    {
        foreach (Collider collider in visual.GetComponentsInChildren<Collider>())
            Destroy(collider);

        foreach (Rigidbody body in visual.GetComponentsInChildren<Rigidbody>())
            Destroy(body);
    }
}
