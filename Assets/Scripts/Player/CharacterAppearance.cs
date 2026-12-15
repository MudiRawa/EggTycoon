using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Menampilkan model karakter (FBX) di bawah root karakter, memutar animasi
/// idle / run sesuai gerakannya, dan bila disediakan lebih dari satu model
/// salah satunya dipilih acak supaya tiap NPC yang muncul terlihat berbeda.
/// </summary>
[DisallowMultipleComponent]
public class CharacterAppearance : MonoBehaviour
{
    [Serializable]
    public class ModelOption
    {
        [Tooltip("Model karakter (FBX/prefab) yang dipakai sebagai visual.")]
        public Transform model;

        [Tooltip("Path di Resources ke FBX yang sama, untuk mengambil animasi idle/run-nya. Contoh: 3D/Orang/Karyawan")]
        public string resourcePath;
    }

    [Header("Model")]
    [Tooltip("Daftar model karakter yang bisa dipakai.")]
    [SerializeField] private ModelOption[] models;

    [Tooltip("Pilih model secara acak saat karakter dibuat.")]
    [SerializeField] private bool randomize;

    [Header("Penyesuaian")]
    [Tooltip("Tinggi model yang diinginkan. 0 = ikuti ukuran asli model.")]
    [SerializeField] private float targetHeight;

    [Tooltip("Rotasi tambahan sumbu Y (derajat). Isi 180 kalau model menghadap ke belakang.")]
    [SerializeField] private float yawOffset;

    [Tooltip("Tempelkan kaki model ke dasar collider di object ini (misal CapsuleCollider Player).")]
    [SerializeField] private bool alignFeetToCollider = true;

    [Tooltip("Geseran manual model (X/Z untuk memusatkan, Y untuk menaikkan/menurunkan).")]
    [SerializeField] private Vector3 modelOffset;

    [Header("Animasi")]
    [Tooltip("Kecepatan animasi idle.")]
    [SerializeField] private float idleSpeed = 1f;

    [Tooltip("Kecepatan animasi run.")]
    [SerializeField] private float runSpeed = 1f;

    [Tooltip("Kecepatan gerak minimum (unit/detik) agar dianggap berlari.")]
    [SerializeField] private float runThreshold = 0.05f;

    [Tooltip("Geser model otomatis supaya kaki tetap menapak tanah mengikuti animasi.")]
    [SerializeField] private bool snapFeetToGround = true;

    // Clip dibaca dari sub-asset FBX di Resources, jadi cukup di-cache sekali.
    private static readonly Dictionary<string, AnimationClip[]> ClipCache = new();

    private Transform _visualRoot;
    private Transform _activeModel;

    private AnimationClip _idleClip;
    private AnimationClip _runClip;
    private AnimationClip _currentClip;
    private float _clipTime;

    private Vector3 _lastPosition;
    private bool _hasLastPosition;

    // Tulang ujung (ujung kaki) dipakai untuk menempelkan model ke tanah
    // mengikuti pose animasi, bukan hanya pose diam.
    private Transform[] _groundBones;
    private float _restLowestBoneY;

    /// <summary>Model yang sedang dipakai.</summary>
    public Transform ActiveModel => _activeModel;

    /// <summary>Jumlah model yang tersedia.</summary>
    public int ModelCount => models != null ? models.Length : 0;

    private void Awake()
    {
        Apply();
    }

    private void Update()
    {
        if (_activeModel == null || _currentClip == null) return;

        bool moving = IsMoving();

        AnimationClip target = moving && _runClip != null ? _runClip : _idleClip;

        if (target != null && target != _currentClip)
            SwitchClip(target);

        _clipTime = Mathf.Repeat(
            _clipTime + Time.deltaTime * (moving ? runSpeed : idleSpeed),
            _currentClip.length
        );

        // SampleAnimation aman untuk clip Generic tanpa Animator Controller.
        _currentClip.SampleAnimation(_activeModel.gameObject, _clipTime);

        GroundFeet();
    }

    /// <summary>
    /// Menjaga ujung kaki tetap di permukaan tanah mengikuti pose animasi.
    /// Posisi tulang ujung kaki diukur tiap frame lalu model digeser naik/turun.
    /// </summary>
    private void GroundFeet()
    {
        if (!snapFeetToGround || _groundBones == null || _groundBones.Length == 0)
            return;

        float lowest = float.MaxValue;

        foreach (Transform bone in _groundBones)
        {
            if (bone == null) continue;

            lowest = Mathf.Min(lowest, transform.InverseTransformPoint(bone.position).y);
        }

        if (lowest == float.MaxValue) return;

        // Ujung kaki selalu dikembalikan ke permukaan tanah,
        // berapa pun pose animasinya.
        float target = FeetPlaneY() + modelOffset.y;
        float correction = target - lowest;

        if (Mathf.Abs(correction) < 0.001f) return;

        _visualRoot.localPosition += Vector3.up * correction;
    }

    /// <summary>Benar jika karakter berpindah posisi secara horizontal.</summary>
    private bool IsMoving()
    {
        Vector3 position = transform.position;
        bool moving = false;

        if (_hasLastPosition)
        {
            Vector3 delta = position - _lastPosition;
            delta.y = 0f;
            moving = delta.sqrMagnitude >
                runThreshold * runThreshold * Time.deltaTime * Time.deltaTime;
        }

        _lastPosition = position;
        _hasLastPosition = true;

        return moving;
    }

    /// <summary>Memilih model (acak bila aktif), menyesuaikan ukuran, lalu memuat animasinya.</summary>
    public void Apply()
    {
        if (models == null || models.Length == 0) return;

        ModelOption chosen = PickModel();

        if (chosen == null || chosen.model == null) return;

        _activeModel = chosen.model;

        // Di build, SampleAnimation hanya berfungsi kalau object yang di-sample
        // punya Animator. Di editor tidak wajib, makanya animasi terlihat jalan
        // di editor tapi diam di HP.
        EnsureSamplingAnimator(_activeModel.gameObject);

        foreach (ModelOption option in models)
        {
            if (option != null && option.model != null)
                option.model.gameObject.SetActive(option == chosen);
        }

        // Model ditempel di bawah "Visual" agar penyesuaian ukuran tidak
        // ditimpa kurva animasi yang mengenai root model.
        if (_visualRoot == null)
        {
            _visualRoot = new GameObject("Visual").transform;
            _visualRoot.SetParent(transform, false);
        }

        _activeModel.SetParent(_visualRoot, false);

        _visualRoot.localPosition = Vector3.zero;
        _visualRoot.localRotation = Quaternion.Euler(0f, yawOffset, 0f);
        _visualRoot.localScale = Vector3.one;

        CollectGroundBones();
        FitToTarget();
        LoadAnimations(chosen.resourcePath);

        _hasLastPosition = false;
    }

    /// <summary>
    /// Mencatat tulang ujung (ujung kaki, jari, dll) dan ketinggian terendahnya
    /// saat pose diam sebagai acuan penempelan ke tanah.
    /// </summary>
    private void CollectGroundBones()
    {
        _groundBones = null;
        _restLowestBoneY = 0f;

        if (_activeModel == null) return;

        List<Transform> leaves = new();

        foreach (Transform child in _activeModel.GetComponentsInChildren<Transform>(true))
        {
            if (child == _activeModel) continue;
            if (child.childCount == 0) leaves.Add(child);
        }

        if (leaves.Count == 0) return;

        float lowest = float.MaxValue;

        foreach (Transform leaf in leaves)
            lowest = Mathf.Min(lowest, transform.InverseTransformPoint(leaf.position).y);

        _groundBones = leaves.ToArray();
        _restLowestBoneY = lowest;
    }

    private ModelOption PickModel()
    {
        if (!randomize || models.Length == 1)
            return FirstValidModel();

        int start = UnityEngine.Random.Range(0, models.Length);

        for (int i = 0; i < models.Length; i++)
        {
            ModelOption candidate = models[(start + i) % models.Length];

            if (candidate != null && candidate.model != null)
                return candidate;
        }

        return null;
    }

    private ModelOption FirstValidModel()
    {
        foreach (ModelOption option in models)
        {
            if (option != null && option.model != null)
                return option;
        }

        return null;
    }

    /// <summary>
    /// Menskala model ke tinggi target (bila diisi) dan menaruh ujung kaki
    /// model tepat di permukaan tanah karakter.
    /// </summary>
    private void FitToTarget()
    {
        float scale = 1f;

        if (targetHeight > 0.0001f &&
            TryGetLocalBounds(_activeModel, out Bounds bounds) &&
            bounds.size.y > 0.0001f)
        {
            scale = targetHeight / bounds.size.y;
            _visualRoot.localScale = Vector3.one * scale;
        }

        float y = FeetPlaneY() + modelOffset.y;

        // Pivot model belum tentu di kaki, jadi ujung kaki yang dipakai acuan.
        if (_groundBones != null && _groundBones.Length > 0)
            y -= _restLowestBoneY * scale;

        _visualRoot.localPosition = new Vector3(modelOffset.x, y, modelOffset.z);
    }

    /// <summary>Ketinggian permukaan tanah karakter di ruang lokal.</summary>
    private float FeetPlaneY()
    {
        return alignFeetToCollider ? ColliderFeetY() : 0f;
    }

    /// <summary>Batas visual model di ruang lokal karakter.</summary>
    private bool TryGetLocalBounds(Transform model, out Bounds bounds)
    {
        bounds = default;
        bool hasBounds = false;

        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null) continue;

            Matrix4x4 toRoot =
                transform.worldToLocalMatrix * renderer.transform.localToWorldMatrix;

            Bounds local = TransformBounds(renderer.localBounds, toRoot);

            if (!hasBounds)
            {
                bounds = local;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(local);
            }
        }

        return hasBounds;
    }

    private static Bounds TransformBounds(Bounds bounds, Matrix4x4 matrix)
    {
        Vector3 center = matrix.MultiplyPoint3x4(bounds.center);
        Vector3 extents = bounds.extents;

        Vector3 axisX = matrix.MultiplyVector(new Vector3(extents.x, 0f, 0f));
        Vector3 axisY = matrix.MultiplyVector(new Vector3(0f, extents.y, 0f));
        Vector3 axisZ = matrix.MultiplyVector(new Vector3(0f, 0f, extents.z));

        Vector3 newExtents = new(
            Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x),
            Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y),
            Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z)
        );

        return new Bounds(center, newExtents * 2f);
    }

    /// <summary>Posisi Y kaki collider di object ini (misal dasar CapsuleCollider).</summary>
    private float ColliderFeetY()
    {
        CapsuleCollider capsule = GetComponent<CapsuleCollider>();

        if (capsule != null)
            return capsule.center.y - Mathf.Max(capsule.height, capsule.radius * 2f) * 0.5f;

        return 0f;
    }

    // ---------------------------------------------------------
    // ANIMASI
    // ---------------------------------------------------------

    /// <summary>
    /// SampleAnimation di luar editor mensyaratkan adanya Animator pada object
    /// yang di-sample, walaupun Animator itu tanpa controller dan tidak aktif.
    /// Tanpa ini animasi hanya jalan di editor, tidak di build (mis. Android).
    /// </summary>
    private static void EnsureSamplingAnimator(GameObject target)
    {
        if (target == null) return;

        if (!target.TryGetComponent(out Animator animator))
        {
            animator = target.AddComponent<Animator>();
            animator.enabled = false;
        }
    }

    /// <summary>Mengambil clip idle & run dari sub-asset FBX di Resources.</summary>
    private void LoadAnimations(string resourcePath)
    {
        _idleClip = null;
        _runClip = null;
        _currentClip = null;

        if (string.IsNullOrEmpty(resourcePath))
        {
            Debug.LogWarning($"[CharacterAppearance] {name}: resourcePath kosong, animasi dimatikan.", this);
            enabled = false;
            return;
        }

        if (!ClipCache.TryGetValue(resourcePath, out AnimationClip[] clips))
        {
            clips = Resources.LoadAll<AnimationClip>(resourcePath);
            ClipCache[resourcePath] = clips;
        }

        if (clips == null || clips.Length == 0)
        {
            Debug.LogWarning(
                $"[CharacterAppearance] Tidak ada AnimationClip di Resources/{resourcePath}. " +
                "Cek setting Import Animation di FBX-nya.",
                this);
            enabled = false;
            return;
        }

        _idleClip = FindClip(clips, "idle") ?? clips[0];
        _runClip = FindClip(clips, "run", "walk", "jog");

        if (_runClip == _idleClip)
            _runClip = null;

        if (_runClip == null && clips.Length > 1)
        {
            foreach (AnimationClip clip in clips)
            {
                if (clip != _idleClip)
                {
                    _runClip = clip;
                    break;
                }
            }
        }

        if (_idleClip == null || _idleClip.length <= 0f)
        {
            enabled = false;
            return;
        }

        // Mulai dari fase acak supaya animasi antar NPC tidak serempak.
        _currentClip = _idleClip;
        _clipTime = UnityEngine.Random.Range(0f, _idleClip.length);
        enabled = true;
    }

    private static AnimationClip FindClip(AnimationClip[] clips, params string[] keywords)
    {
        foreach (AnimationClip clip in clips)
        {
            if (clip == null) continue;

            foreach (string keyword in keywords)
            {
                if (clip.name.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    return clip;
            }
        }

        return null;
    }

    /// <summary>Ganti clip sambil menjaga fase animasi supaya transisinya halus.</summary>
    private void SwitchClip(AnimationClip next)
    {
        float phase = _currentClip != null && _currentClip.length > 0f
            ? _clipTime / _currentClip.length
            : 0f;

        _currentClip = next;
        _clipTime = phase * next.length;
    }
}
