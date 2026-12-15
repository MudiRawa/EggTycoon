using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sistem baling-baling pemanen jagung.
///
/// Rotor (piringan pisau di "Baling-Baling Jagung") berputar pelan sepanjang
/// waktu. Setiap pohon jagung mengikuti siklus mandiri yang diurutkan
/// berdasarkan sudutnya terhadap pusat baling-baling, jadi terpotongnya
/// terlihat menyapu mengikuti arah putaran pisau:
///
///   1. Tumbuh   : skala 0 -> ukuran normal (sedikit overshoot di akhir).
///   2. Siap     : menunggu di ukuran normal sampai tumpukan di station
///                 jagung di bawah batas maksimum.
///   3. Terpotong: membesar sebentar (swell), lalu mengecil sampai hilang.
///   4. Jagung utuh (Jagung.fbx) muncul di pangkal pohon yang hilang itu,
///      lalu bergelinding di atas tanah menuju station, sampai tepat di
///      atas PileAnchor milik CornField ("Spawner jagung").
///      Kalau titik "Animasi Jagung/Awal" dan ".../Akhir" tersedia, jagung
///      malah bergerak lurus di antara kedua titik itu: spawn di Awal dan
///      berhenti di Akhir, tanpa raycast tanah (jadi tidak menembus tanah).
///   5. Di atas station jagungnya mengecil lalu hilang. Ini hanya animasi:
///      produksi jagung tetap dari spawn otomatis CornField (opsional,
///      jagung hasil animasi bisa ikut menambah tumpukan lewat
///      spawnKernelWhenCobDisappears).
///   6. Pohon tumbuh lagi dari kecil dan siklus berulang.
///
/// Semua referensi boleh dikosongkan: baling-baling dicari dari nama
/// "Baling-Baling Jagung", pohon dari nama yang diawali "Pohon Jagung",
/// rotor dari renderer terbesar di bawah baling-baling, CornField dicari
/// di scene, dan prefab jagung diambil dari Resources/3D/Prop/Jagung.
/// </summary>
public class CornHarvestBlade : MonoBehaviour
{
    [Header("Baling-Baling")]
    [Tooltip("Akar model Baling-Baling Jagung. Kosongkan untuk auto-find dari nama.")]
    [SerializeField] private Transform bladeRoot;

    [Tooltip("Pisau yang diputar. Kosongkan untuk auto-find (renderer terbesar di bawah baling-baling).")]
    [SerializeField] private Transform[] rotorTransforms;

    [Tooltip("Kecepatan putar pisau, derajat per detik. Kecilkan untuk putaran lebih pelan.")]
    [SerializeField] private float rotationSpeed = 35f;

    [Tooltip("Sumbu putar pisau. Model ini piringannya horizontal, jadi biarkan (0,1,0).")]
    [SerializeField] private Vector3 rotationAxis = Vector3.up;

    [Header("Pohon Jagung")]
    [Tooltip("Pohon-pohon yang dipanen bergantian. Kosongkan untuk auto-find dari nama \"Pohon Jagung...\".")]
    [SerializeField] private Transform[] treeTransforms;

    [Header("Station Spawner Jagung")]
    [Tooltip("CornField tempat jagung hasil panen mendarat. Kosongkan untuk auto-find di scene.")]
    [SerializeField] private CornField cornField;

    [Tooltip("Opsional: titik landing manual. Kosongkan untuk memakai PileAnchor milik CornField.")]
    [SerializeField] private Transform landingTransform;

    [Tooltip("Ketinggian jagung melayang di atas tumpukan saat mendarat.")]
    [SerializeField] private float landingHeightAbovePile = 0.5f;

    [Tooltip("Sebaran acak (X,Z) posisi landing di atas tumpukan.")]
    [SerializeField] private Vector2 landingScatter = new(1.6f, 1.2f);

    [Header("Animasi Jagung (Awal & Akhir)")]
    [Tooltip("Titik awal jagung hasil panen muncul. Kosongkan untuk auto-find \"Animasi Jagung/Awal\".")]
    [SerializeField] private Transform cornStartTransform;

    [Tooltip("Titik akhir pergerakan jagung sebelum mengecil dan menghilang. Kosongkan untuk auto-find \"Animasi Jagung/Akhir\".")]
    [SerializeField] private Transform cornEndTransform;

    [Tooltip("Saat Awal & Akhir terisi, jagung bergerak langsung di antara keduanya tanpa mengikuti permukaan tanah, jadi tidak bisa menembus tanah.")]
    [SerializeField] private bool useCornAnimationPath = true;

    [Header("Jagung Hasil Panen")]
    [Tooltip("Prefab jagung utuh (CornCob / Jagung.fbx). Kosongkan untuk load dari Resources/3D/Prop/Jagung.")]
    [SerializeField] private GameObject cornCobPrefab;

    [Tooltip("Pengali skala jagung yang di-spawn.")]
    [SerializeField] private float cobScaleMultiplier = 1f;

    [Tooltip("Kecepatan gelinding jagung menuju station (unit/detik). Durasi dibatasi 1.1-2.4 detik.")]
    [SerializeField] private float flySpeed = 4f;

    [Tooltip("Tambahan ketinggian di atas titik kontak tanah (radius jagung) saat jagung pertama muncul. 0.05 = nyaris menempel tanah.")]
    [SerializeField] private float cobSpawnHeightAboveBase = 0.05f;

    [Tooltip("Pantulan kecil jagung saat bergelinding. Bukan ketinggian terbang; biarkan kecil supaya jagung tetap mepet tanah.")]
    [SerializeField] private float flyArcHeight = 0.15f;

    [Tooltip("Tinggi jagung mengikuti permukaan tanah (raycast ke bawah) selama bergelinding ke station.")]
    [SerializeField] private bool followGroundWhileRolling = true;

    [Tooltip("Seberapa landai jagung boleh turun mengikuti tanah per jarak tempuhnya (turun vertikal per unit horizontal). 0.75 = turun maks 0.75 unit tiap jalan 1 unit, jadi tepi ladang dilewati seperti slope, bukan terjun.")]
    [SerializeField] private float maxDescentSlope = 0.75f;

    [Tooltip("Setelah jagung hilang, station mengeluarkan 1 jagung tumpukan biasa. Biarkan mati kalau jagung dari pohon hanya animasi dan produksi tetap dari CornField.")]
    [SerializeField] private bool spawnKernelWhenCobDisappears = false;

    [Tooltip("Lama jagung mengecil hingga hilang setelah sampai di atas station.")]
    [SerializeField] private float vanishDuration = 0.18f;

    [Header("Siklus Pohon")]
    [Tooltip("Lama pohon tumbuh dari kecil sampai ukuran normal.")]
    [SerializeField] private float growDuration = 6f;

    [Tooltip("Variasi acak lama tumbuh per pohon (0 = semua sama).")]
    [SerializeField] private float growDurationRandomness = 0.15f;

    [Tooltip("Durasi pohon membesar sesaat sebelum mengecil saat terpotong.")]
    [SerializeField] private float swellDuration = 0.22f;

    [Tooltip("Skala maksimum sesaat saat pohon membesar sebelum mengecil.")]
    [SerializeField] private float swellScale = 1.18f;

    [Tooltip("Durasi pohon mengecil sampai hilang setelah membesar.")]
    [SerializeField] private float shrinkDuration = 0.5f;

    [Tooltip("Jeda pohon hilang sebelum mulai tumbuh lagi.")]
    [SerializeField] private float respawnDelay = 0.35f;

    [Header("Tumpukan")]
    [Tooltip("Batas jagung di station. Saat penuh, pohon tetap dipanen dan berputar normal, tetapi jagung tambahan tidak ditambahkan ke tumpukan.")]
    [SerializeField] private int maxStoredCorn = 25;

    [Tooltip("Matikan spawn otomatis lama CornField (jagung jatuh dari langit) kalau sumber jagung hanya dari panen pohon.")]
    [SerializeField] private bool replaceLegacyAutoSpawn = false;

    private enum TreePhase { Growing, Ready, Cutting, Gone }

    private sealed class TreeState
    {
        public Transform Transform;
        public Vector3 FullScale;
        public TreePhase Phase;
        public float Timer;
        public float GrowDuration;
    }

    private readonly List<TreeState> _trees = new();
    private readonly List<Transform> _rotors = new();

    private GameObject _resolvedCobPrefab;
    private Vector3 _rotorCenter;

    private void Start()
    {
        ResolveCornField();
        ResolveBladeRoot();
        ResolveRotors();
        ResolveTrees();
        ResolveCobPrefab();
        ResolveCornAnimationPath();

        if (_trees.Count == 0)
        {
            Debug.LogWarning(
                "CornHarvestBlade: tidak ada pohon jagung ditemukan. " +
                "Isi field Tree Transforms secara manual atau beri nama pohon \"Pohon Jagung...\".",
                this);
            return;
        }

        // Jagung sekarang datang dari panen, bukan spawn dari langit.
        if (replaceLegacyAutoSpawn && cornField != null)
            cornField.AutoProductionEnabled = false;

        _rotorCenter = bladeRoot != null ? bladeRoot.position : transform.position;

        InitTrees();
        WarnTreesOutsideBladeRadius();
    }

    private void Update()
    {
        SpinRotors();
        UpdateTrees();
    }

    // =========================
    // RESOLVE REFERENSI
    // =========================

    private void ResolveCornField()
    {
        if (cornField == null)
            cornField = GetComponent<CornField>();

        if (cornField == null)
            cornField = FindAnyObjectByType<CornField>();
    }

    private void ResolveBladeRoot()
    {
        if (bladeRoot != null)
            return;

        GameObject found = GameObject.Find("Baling-Baling Jagung");
        if (found != null)
            bladeRoot = found.transform;
    }

    private void ResolveRotors()
    {
        _rotors.Clear();

        if (rotorTransforms != null)
        {
            foreach (Transform t in rotorTransforms)
            {
                if (t != null && !_rotors.Contains(t))
                    _rotors.Add(t);
            }
        }

        if (_rotors.Count > 0)
            return;

        if (bladeRoot == null)
        {
            Debug.LogWarning(
                "CornHarvestBlade: Blade Root kosong dan \"Baling-Baling Jagung\" tidak ditemukan di scene. " +
                "Pisau tidak akan berputar.",
                this);
            return;
        }

        // Piringan pisau adalah renderer dengan bentang horizontal terbesar
        // di bawah baling-baling (jauh lebih besar dari hub dan tiang).
        Renderer[] renderers = bladeRoot.GetComponentsInChildren<Renderer>(true);

        float maxExtent = 0f;
        foreach (Renderer r in renderers)
        {
            float extent = HorizontalExtent(r.bounds);
            if (extent > maxExtent)
                maxExtent = extent;
        }

        if (maxExtent > 0.1f)
        {
            foreach (Renderer r in renderers)
            {
                if (HorizontalExtent(r.bounds) >= maxExtent * 0.6f &&
                    !_rotors.Contains(r.transform))
                {
                    _rotors.Add(r.transform);
                }
            }
        }

        if (_rotors.Count == 0 && renderers.Length > 0)
        {
            Renderer largest = renderers[0];
            foreach (Renderer r in renderers)
            {
                if (HorizontalExtent(r.bounds) > HorizontalExtent(largest.bounds))
                    largest = r;
            }

            _rotors.Add(largest.transform);
        }

        if (_rotors.Count == 0)
        {
            // Terakhir: putar seluruh baling-baling pada poros vertikalnya.
            _rotors.Add(bladeRoot);
            Debug.LogWarning(
                "CornHarvestBlade: renderer pisau tidak ditemukan, seluruh baling-baling diputar.",
                this);
        }
    }

    private void ResolveTrees()
    {
        _trees.Clear();

        var accepted = new HashSet<Transform>();

        if (treeTransforms != null)
        {
            foreach (Transform t in treeTransforms)
            {
                if (t != null)
                    accepted.Add(t);
            }
        }
        else
        {
            Transform[] all = FindObjectsByType<Transform>(
                FindObjectsInactive.Exclude);

            foreach (Transform t in all)
            {
                if (!t.name.StartsWith("Pohon Jagung"))
                    continue;

                // Lewati mesh anak yang kebetulan bernama sama dengan induknya.
                if (t.parent != null && t.parent.name.StartsWith("Pohon Jagung"))
                    continue;

                accepted.Add(t);
            }
        }

        foreach (Transform t in accepted)
        {
            _trees.Add(new TreeState
            {
                Transform = t,
                FullScale = t.localScale,
                Phase = TreePhase.Growing,
                Timer = 0f,
                GrowDuration = growDuration
            });
        }
    }

    private void ResolveCobPrefab()
    {
        _resolvedCobPrefab = cornCobPrefab;

        if (_resolvedCobPrefab == null)
        {
            _resolvedCobPrefab = Resources.Load<GameObject>("3D/Prop/Jagung");
        }

        if (_resolvedCobPrefab == null)
        {
            Debug.LogWarning(
                "CornHarvestBlade: prefab jagung tidak ditemukan. " +
                "Isi field Corn Cob Prefab atau pastikan Jagung.fbx ada di Resources/3D/Prop.",
                this);
        }
    }

    private void ResolveCornAnimationPath()
    {
        if (cornStartTransform != null && cornEndTransform != null)
            return;

        GameObject pathRoot = GameObject.Find("Animasi Jagung");

        if (pathRoot == null)
            return;

        if (cornStartTransform == null)
            cornStartTransform = pathRoot.transform.Find("Awal");

        if (cornEndTransform == null)
            cornEndTransform = pathRoot.transform.Find("Akhir");
    }

    // Jalur eksplisit Awal -> Akhir hanya dipakai kalau kedua titik tersedia.
    private bool UseCornAnimationPath =>
        useCornAnimationPath &&
        cornStartTransform != null &&
        cornEndTransform != null;

    // =========================
    // INISIALISASI POHON
    // =========================

    private void InitTrees()
    {
        // Urutkan berdasarkan sudut terhadap pusat baling-baling supaya
        // urutan terpotongnya menyapu mengikuti putaran pisau, lalu beri
        // progres tumbuh awal yang tersebar supaya ladang tidak kosong
        // dan tidak semua pohon terpotong di detik yang sama.
        var ordered = new List<TreeState>(_trees);
        ordered.Sort((a, b) =>
            Azimuth(a.Transform.position).CompareTo(Azimuth(b.Transform.position)));

        for (int i = 0; i < ordered.Count; i++)
        {
            TreeState state = ordered[i];

            float variety = growDurationRandomness > 0f
                ? Random.Range(1f - growDurationRandomness, 1f + growDurationRandomness)
                : 1f;

            state.GrowDuration = Mathf.Max(0.1f, growDuration * variety);

            float progress = Mathf.Lerp(0.25f, 1f, (i + 1f) / ordered.Count);
            state.Phase = TreePhase.Growing;
            state.Timer = progress * state.GrowDuration;

            if (state.FullScale == Vector3.zero)
                state.FullScale = Vector3.one;

            state.Transform.localScale = state.FullScale * GrowCurve(progress);
        }
    }

    private void WarnTreesOutsideBladeRadius()
    {
        if (_rotors.Count == 0)
            return;

        float radius = 0f;
        foreach (Transform rotor in _rotors)
        {
            Renderer[] renderers = rotor.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in renderers)
            {
                float extent = HorizontalExtent(r.bounds) * 0.5f;
                if (extent > radius)
                    radius = extent;
            }
        }

        if (radius <= 0f)
            return;

        foreach (TreeState state in _trees)
        {
            Vector3 toTree = state.Transform.position - _rotorCenter;
            float distance = new Vector2(toTree.x, toTree.z).magnitude;

            if (distance > radius + 0.5f)
            {
                Debug.LogWarning(
                    $"CornHarvestBlade: \"{state.Transform.name}\" berada {distance:F1} unit dari pusat " +
                    $"baling-baling, di luar jangkauan pisau ({radius:F1}). Pohon tetap dipanen, " +
                    "tetapi secara visual tidak terjangkau pisau.",
                    this);
            }
        }
    }

    private float Azimuth(Vector3 worldPosition)
    {
        Vector3 to = worldPosition - _rotorCenter;
        float angle = Mathf.Atan2(to.z, to.x);
        return angle < 0f ? angle + Mathf.PI * 2f : angle;
    }

    private static float HorizontalExtent(Bounds bounds)
    {
        return Mathf.Max(bounds.size.x, bounds.size.z);
    }

    // =========================
    // UPDATE
    // =========================

    private void SpinRotors()
    {
        Vector3 axis = rotationAxis.sqrMagnitude > 0.0001f
            ? rotationAxis.normalized
            : Vector3.up;

        float degrees = rotationSpeed * Time.deltaTime;

        foreach (Transform rotor in _rotors)
        {
            if (rotor != null)
                rotor.Rotate(axis, degrees, Space.World);
        }
    }

    private void UpdateTrees()
    {
        foreach (TreeState state in _trees)
        {
            if (state.Transform == null)
                continue;

            switch (state.Phase)
            {
                case TreePhase.Growing:
                {
                    state.Timer += Time.deltaTime;
                    float progress = Mathf.Clamp01(state.Timer / state.GrowDuration);
                    state.Transform.localScale = state.FullScale * GrowCurve(progress);

                    if (progress >= 1f)
                    {
                        state.Phase = TreePhase.Ready;
                        state.Timer = 0f;
                    }
                    break;
                }

                case TreePhase.Ready:
                {
                    state.Transform.localScale = state.FullScale;

                    // Pohon selalu lanjut dipanen. Kalau tumpukan penuh,
                    // jagung tambahan tidak dimasukkan (lihat SpawnKernelAtPile).
                    state.Phase = TreePhase.Cutting;
                    state.Timer = 0f;
                    break;
                }

                case TreePhase.Cutting:
                {
                    state.Timer += Time.deltaTime;

                    float swellTime = Mathf.Max(0.01f, swellDuration);
                    float shrinkTime = Mathf.Max(0.01f, shrinkDuration);

                    if (state.Timer < swellTime)
                    {
                        // Membesar sesaat saat terkena pisau.
                        float t = Mathf.SmoothStep(0f, 1f, state.Timer / swellTime);
                        float factor = Mathf.Lerp(1f, swellScale, t);
                        state.Transform.localScale = state.FullScale * factor;
                    }
                    else if (state.Timer < swellTime + shrinkTime)
                    {
                        // Lalu mengecil sampai hilang.
                        float t = (state.Timer - swellTime) / shrinkTime;
                        float eased = t * t * (3f - 2f * t);
                        float factor = Mathf.Lerp(swellScale, 0f, eased);
                        state.Transform.localScale = state.FullScale * Mathf.Max(factor, 0.001f);
                    }
                    else
                    {
                        state.Transform.localScale = state.FullScale * 0.001f;
                        SpawnCobFromTree(state);
                        state.Phase = TreePhase.Gone;
                        state.Timer = 0f;
                    }
                    break;
                }

                case TreePhase.Gone:
                {
                    state.Timer += Time.deltaTime;

                    if (state.Timer >= respawnDelay)
                    {
                        // Tumbuh lagi dari kecil.
                        state.Phase = TreePhase.Growing;
                        state.Timer = 0f;
                        state.Transform.localScale = state.FullScale * 0.001f;
                    }
                    break;
                }
            }
        }
    }

    private static float GrowCurve(float progress)
    {
        // 0 -> 1.12 (overshoot) di 80% pertama, lalu settle ke 1.
        if (progress < 0.8f)
        {
            float t = Mathf.SmoothStep(0f, 1f, progress / 0.8f);
            return Mathf.Lerp(0f, 1.12f, t);
        }

        float settle = Mathf.SmoothStep(0f, 1f, (progress - 0.8f) / 0.2f);
        return Mathf.Lerp(1.12f, 1f, settle);
    }

    // =========================
    // JAGUNG BERGELINDING KE STATION
    // =========================

    // Radius penampang jagung saat berbaring bergelinding. Diambil dari
    // CapsuleCollider prefab pada skala penuh, jadi tidak tergantung
    // pada timing update bounds renderer.
    private static float EstimateCobRadius(GameObject cob)
    {
        CapsuleCollider capsule = cob.GetComponentInChildren<CapsuleCollider>(true);

        if (capsule != null)
        {
            float radius = capsule.radius * cob.transform.lossyScale.x;
            return Mathf.Clamp(radius, 0.08f, 0.6f);
        }

        Renderer[] renderers = cob.GetComponentsInChildren<Renderer>(true);
        float extent = 0f;
        foreach (Renderer r in renderers)
            extent = Mathf.Max(extent, HorizontalExtent(r.bounds));

        return Mathf.Clamp(extent * 0.5f, 0.08f, 0.6f);
    }

    private void SpawnCobFromTree(TreeState state)
    {
        if (_resolvedCobPrefab == null)
            return;

        Transform parent = cornField != null ? cornField.PileRoot : null;

        GameObject cob = Instantiate(_resolvedCobPrefab, parent);

        cob.name = "CornCob";

        Vector3 fullScale = cob.transform.localScale * cobScaleMultiplier;
        if (fullScale == Vector3.zero)
            fullScale = Vector3.one;

        // Matikan collider selama bergelinding supaya tidak tertahan pohon/pisau.
        Collider[] colliders = cob.GetComponentsInChildren<Collider>(true);
        foreach (Collider col in colliders)
            col.enabled = false;

        Rigidbody rb = cob.GetComponent<Rigidbody>();
        if (rb == null)
            rb = cob.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        bool useAnimationPath = UseCornAnimationPath;

        Vector3 target = useAnimationPath
            ? cornEndTransform.position
            : GetLandingPoint();

        // Ukur radius gelinding dari skala penuh SEBELUM animasi pop
        // mengecilkan jagung. Kalau diukur saat skala pop (0.01), radiusnya
        // jadi nyaris nol dan jagung tenggelam menembus tanah.
        cob.transform.localScale = fullScale;
        float cobRadius = EstimateCobRadius(cob);

        Vector3 start;

        if (useAnimationPath)
        {
            // Pakai transform Animasi Jagung: muncul di "Awal" dan
            // berhenti di "Akhir" sebelum mengecil lalu menghilang.
            start = cornStartTransform.position;
        }
        else
        {
            // Jagung muncul di pangkal pohon (bukan di atas pohon), sedikit
            // bergeser ke arah station supaya langsung terlihat bergelinding pergi.
            Vector3 toTarget = target - state.Transform.position;
            toTarget.y = 0f;
            Vector3 directionToStation = toTarget.sqrMagnitude > 0.01f
                ? toTarget.normalized
                : Vector3.forward;

            // Jagung muncul tepat di titik kontak tanah: permukaan tanah
            // (di pangkal pohon) ditambah radius jagungnya sendiri.
            float spawnHeight = cobRadius + cobSpawnHeightAboveBase;
            start = state.Transform.position
                + directionToStation * 0.5f
                + Vector3.up * spawnHeight;
        }

        cob.transform.position = start;
        cob.transform.localScale = fullScale * 0.01f;

        StartCoroutine(FlyCob(cob, start, target, fullScale, cobRadius, useAnimationPath));
    }

    private Vector3 GetLandingPoint()
    {
        Vector3 basePoint;

        if (landingTransform != null)
            basePoint = landingTransform.position;
        else if (cornField != null)
            basePoint = cornField.PileAnchor.position;
        else
            basePoint = transform.position;

        Vector2 offset = Random.insideUnitCircle * 0.5f;

        return basePoint + new Vector3(
            offset.x * landingScatter.x,
            landingHeightAbovePile,
            offset.y * landingScatter.y);
    }

    private IEnumerator FlyCob(
        GameObject cob,
        Vector3 start,
        Vector3 target,
        Vector3 fullScale,
        float cobRadius,
        bool scriptedPath)
    {
        if (cob == null)
            yield break;

        Vector3 horizontal = target - start;
        horizontal.y = 0f;

        float distance = horizontal.magnitude;
        float duration = flySpeed > 0f
            ? Mathf.Clamp(distance / flySpeed, 1.1f, 2.4f)
            : 1.4f;

        // Jagung berbaring melintang terhadap arah jalan, lalu berputar
        // pada sumbu panjangnya sendiri: persis seperti gelindingan kayu.
        Vector3 travelDirection = distance > 0.01f
            ? horizontal.normalized
            : Vector3.forward;

        Vector3 rollAxis = Vector3.Cross(Vector3.up, travelDirection);

        Quaternion lyingRotation = Quaternion.FromToRotation(Vector3.up, rollAxis);

        float totalRollDegrees = distance / cobRadius * Mathf.Rad2Deg;
        float bounceCount = Mathf.Clamp(totalRollDegrees / 360f, 2f, 10f);
        float horizontalSpeed = duration > 0f ? distance / duration : flySpeed;
        float smoothedY = start.y;
        Vector3 lastPosition = start;

        float timer = 0f;

        while (timer < duration)
        {
            if (cob == null)
                yield break;

            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);

            // Posisi horizontal bergerak lurus dari pohon ke station;
            // ketinggiannya mengikuti tanah di bawahnya, bukan garis
            // lurus dari pohon ke station. Garis lurus hanya cadangan
            // kalau tidak ada tanah terdeteksi di bawah jagung.
            Vector3 position = Vector3.Lerp(start, target, t);
            float lineY = position.y + Mathf.Sin(t * Mathf.PI) * flyArcHeight;
            float desiredY = lineY;

            if (!scriptedPath && followGroundWhileRolling)
            {
                Vector3 rayOrigin = new Vector3(position.x, smoothedY + 1.5f, position.z);
                float rayLength = rayOrigin.y - (Mathf.Min(start.y, target.y) - 3f);

                RaycastHit[] hits = Physics.RaycastAll(
                    rayOrigin, Vector3.down, rayLength, ~0, QueryTriggerInteraction.Ignore);

                float highestGround = float.NegativeInfinity;

                foreach (RaycastHit hit in hits)
                {
                    if (hit.normal.y < 0.5f) continue;
                    if (hit.point.y > smoothedY + 1f) continue;
                    if (hit.point.y < smoothedY - 8f) continue;

                    if (hit.point.y > highestGround)
                        highestGround = hit.point.y;
                }

                if (highestGround > float.NegativeInfinity)
                    desiredY = highestGround + cobRadius + 0.02f;
            }

            if (scriptedPath)
            {
                // Jalur eksplisit Awal -> Akhir: ikuti garis antara kedua
                // titik (dengan lengkung kecil), tanpa raycast tanah yang
                // bisa menyeret jagung tenggelam ke dalam tanah.
                position.y = desiredY;
                smoothedY = position.y;
            }
            else
            {
                // Batasi perubahan ketinggian per jarak tempuhnya: naik
                // mengikuti undakan, turun seperti slope yang bisa digelindingi.
                // Tanpa batas ini, tepi ladang yang curam akan membuat jagung
                // melompat turun (terlihat jatuh dari atas) atau tenggelam.
                float maxRise = horizontalSpeed * 2f * Time.deltaTime;
                float fallMultiplier = t > 0.9f ? 2f : 1f;
                float maxFall = horizontalSpeed * Mathf.Max(0.05f, maxDescentSlope)
                    * fallMultiplier * Time.deltaTime;

                smoothedY = desiredY > smoothedY
                    ? Mathf.Min(desiredY, smoothedY + maxRise)
                    : Mathf.Max(desiredY, smoothedY - maxFall);

                position.y = smoothedY;

                // Pantulan kecil tiap satu putaran gelindingan.
                position.y += Mathf.Abs(Mathf.Sin(t * Mathf.PI * bounceCount))
                    * flyArcHeight * 0.18f * (1f - t * 0.5f);
            }

            cob.transform.position = position;
            lastPosition = position;

            Quaternion roll = Quaternion.AngleAxis(totalRollDegrees * t, rollAxis);
            cob.transform.rotation = roll * lyingRotation;

            // Pop dari kecil di awal gelindingan.
            if (timer < 0.25f)
            {
                float popT = Mathf.Clamp01(timer / 0.25f);
                float popEased = 1f - Mathf.Pow(1f - popT, 3f);
                float popFactor = Mathf.Lerp(0.01f, 1.15f, popEased);
                if (popT > 0.7f)
                    popFactor = Mathf.Lerp(1.15f, 1f, (popT - 0.7f) / 0.3f);

                cob.transform.localScale = fullScale * popFactor;
            }
            else
            {
                cob.transform.localScale = fullScale;
            }

            yield return null;
        }

        if (cob == null)
            yield break;

        // Sampai tepat di atas station spawner jagung, tetap di posisi
        // gelindingan terakhirnya (tidak melompat ke titik lain).
        // Pada jalur eksplisit, berhenti persis di titik "Akhir".
        cob.transform.position = scriptedPath ? target : lastPosition;
        cob.transform.rotation = Quaternion.AngleAxis(
            totalRollDegrees, rollAxis) * lyingRotation;
        cob.transform.localScale = fullScale;

        // Jagungnya mengecil lalu hilang terserap station.
        float vanishTime = Mathf.Max(0.01f, vanishDuration);
        float vanishTimer = 0f;

        while (vanishTimer < vanishTime)
        {
            if (cob == null)
                yield break;

            vanishTimer += Time.deltaTime;
            float t = Mathf.Clamp01(vanishTimer / vanishTime);
            float eased = t * t;

            cob.transform.localScale = fullScale * Mathf.Max(1f - eased, 0.001f);

            yield return null;
        }

        Destroy(cob);

        // Station mengeluarkan satu jagung tumpukan biasa supaya hasil
        // panennya tetap bisa diambil player dari station ini.
        // Saat tumpukan sudah penuh, jagungnya dibiarkan hilang supaya
        // tumpukan tidak tumbuh tanpa batas.
        if (cornField != null && spawnKernelWhenCobDisappears && HasPileRoom)
            cornField.SpawnKernelAtPile();
    }

    private bool HasPileRoom =>
        cornField == null || cornField.Stored < maxStoredCorn;
}
