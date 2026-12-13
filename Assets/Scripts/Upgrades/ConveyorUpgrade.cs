
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Upgrade conveyor jagung menuju kandang ayam.
/// Jagung bergerak mengikuti jalur conveyor dengan animasi sway,
/// naik-turun, rotasi, serta squash & stretch.
/// Conveyor memiliki animasi saat pertama kali dibangun.
/// </summary>
[DisallowMultipleComponent]
public class ConveyorUpgrade : MonoBehaviour, IUpgradeable
{
    [Serializable]
    public struct UpgradeLevel
    {
        public int cost;
    }

    private class CornTravel
    {
        public GameObject visual;
        public int targetChicken;
        public List<Vector3> path;
        public int nextPoint;
        public float speedScale = 1f;
        public Vector3 pathPosition;
        public Vector3 direction = Vector3.forward;
        public float phase;
        public float sway;
        public float spin;
        public Vector3 originalScale;
    }

    private const string DefaultTileResource =
        "3D/Convenyor/Convenyor Tengah";

    private const string UpgradePadName =
        "Upgrade Convenyor";

    [Header("Referensi")]
    [SerializeField] private ChickenUpgrade chickenUpgrade;
    [SerializeField] private CornField cornField;

    [Header("Biaya Upgrade")]
    [SerializeField]
    private UpgradeLevel[] upgradeLevels =
    {
        new UpgradeLevel { cost = 15 },
    };

    [Header("Visual Conveyor")]
    [SerializeField] private Transform startPoint;
    [SerializeField] private GameObject tilePrefab;
    [SerializeField] private float beltHeight = 5.05f;

    [Range(0.1f, 1f)]
    [SerializeField] private float tileOverlap = 0.92f;

    [SerializeField] private Transform[] segments;

    [Header("Pakan Otomatis")]
    [SerializeField] private bool autoFeed = true;
    [SerializeField] private float feedInterval = 0.25f;
    [SerializeField] private int cornPerDelivery = 1;

    [Min(1)]
    [SerializeField] private int kernelsPerTick = 3;

    [SerializeField] private float cornSpeed = 4.5f;

    [Range(0f, 0.5f)]
    [SerializeField] private float speedVariation = 0.15f;

    [Header("Corn Conveyor Animation")]
    [SerializeField] private float squeezeAmount = 0.08f;
    [SerializeField] private float squeezeSpeed = 8f;

    [Header("Conveyor Build Animation")]
    [SerializeField] private float buildDuration = 0.35f;
    [SerializeField] private float buildOvershoot = 1.12f;
    [SerializeField] private float buildSqueeze = 0.08f;
    [SerializeField] private float tileBuildDelay = 0.025f;

    [Header("UI Upgrade")]
    [SerializeField] private RectTransform upgradePad;

    private readonly List<CornTravel> _travelingCorn = new();

    private readonly HashSet<Transform> _animatedSegments = new();

    private bool _unlocked;
    private bool _segmentsBuilt;
    private float _feedTimer;
    private int _nextChicken;
    private float _surfaceY;

    private Vector3[] _pathPoints;
    private GameObject _runtimeRoot;

    public int Level => _unlocked ? 2 : 1;

    public bool CanUpgrade =>
        !_unlocked &&
        upgradeLevels != null &&
        upgradeLevels.Length > 0;

    public int NextUpgradeCost =>
        CanUpgrade ? upgradeLevels[0].cost : 0;

    public bool Unlocked => _unlocked;

    public int ActiveSegments { get; private set; }

    private float SurfaceY =>
        _surfaceY > 0f ? _surfaceY : beltHeight + 0.2f;

    private void Awake()
    {
        if (chickenUpgrade == null)
            chickenUpgrade = FindAnyObjectByType<ChickenUpgrade>();

        if (cornField == null)
            cornField = FindAnyObjectByType<CornField>();

        if (startPoint == null && cornField != null)
            startPoint = cornField.PileAnchor;

        if (upgradePad == null)
        {
            GameObject pad = GameObject.Find(UpgradePadName);

            if (pad != null)
                upgradePad = pad.GetComponent<RectTransform>();
        }
    }

    private void OnEnable()
    {
        if (chickenUpgrade != null)
            chickenUpgrade.LevelChanged += OnChickenLevelChanged;

        Refresh();
    }

    private void OnDisable()
    {
        if (chickenUpgrade != null)
            chickenUpgrade.LevelChanged -= OnChickenLevelChanged;
    }

    private void OnDestroy()
    {
        if (_runtimeRoot != null)
            Destroy(_runtimeRoot);
    }

    private void Update()
    {
        MoveTravelingCorn();

        if (!_unlocked || !autoFeed)
            return;

        _feedTimer += Time.deltaTime;

        if (_feedTimer < Mathf.Max(0.05f, feedInterval))
            return;

        _feedTimer = 0f;
        DeliverCorn();
    }

    public void ApplyUpgrade()
    {
        if (!CanUpgrade)
            return;

        _unlocked = true;
        Refresh();
    }

    private void OnChickenLevelChanged(int level)
    {
        Refresh();
    }

    // ---------------------------------------------------------
    // REFRESH CONVEYOR
    // ---------------------------------------------------------

    private void Refresh()
    {
        int chickenCount = chickenUpgrade != null
            ? chickenUpgrade.ChickenCount
            : 1;

        EnsureSegments();

        int segmentCount = segments != null
            ? segments.Length
            : 0;

        int active = _unlocked
            ? Mathf.Clamp(chickenCount, 0, segmentCount)
            : 0;

        ActiveSegments = active;

        if (segments != null)
        {
            for (int i = 0; i < segments.Length; i++)
            {
                Transform segment = segments[i];

                if (segment == null)
                    continue;

                bool shouldBeActive = i < active;

                if (!shouldBeActive)
                {
                    segment.gameObject.SetActive(false);
                    continue;
                }

                if (!segment.gameObject.activeSelf)
                    segment.gameObject.SetActive(true);

                if (_unlocked && _animatedSegments.Add(segment))
                {
                    StartCoroutine(
                        AnimateSegmentBuild(segment)
                    );
                }
            }
        }

        UpdatePad();

        if (cornField != null)
            cornField.PlayerPickupEnabled = !_unlocked;
    }

    private void UpdatePad()
    {
        if (upgradePad == null)
            return;

        upgradePad.gameObject.SetActive(CanUpgrade);
    }

    // ---------------------------------------------------------
    // CONVEYOR BUILD ANIMATION
    // ---------------------------------------------------------

    private IEnumerator AnimateSegmentBuild(Transform segment)
    {
        if (segment == null)
            yield break;

        List<Transform> targets = new();

        foreach (Transform child in segment)
        {
            targets.Add(child);
        }

        if (targets.Count == 0)
            targets.Add(segment);

        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] == null)
                continue;

            StartCoroutine(
                AnimateSingleTile(
                    targets[i],
                    i * tileBuildDelay
                )
            );
        }

        yield return null;
    }

    private IEnumerator AnimateSingleTile(
        Transform tile,
        float delay
    )
    {
        if (tile == null)
            yield break;

        Vector3 originalScale = tile.localScale;

        tile.localScale = originalScale * 0.01f;

        if (delay > 0f)
            yield return new WaitForSeconds(delay);

        float duration = Mathf.Max(0.01f, buildDuration);

        float growDuration = duration * 0.75f;
        float settleDuration = duration * 0.25f;

        float timer = 0f;

        // Grow dan overshoot.
        while (timer < growDuration)
        {
            if (tile == null)
                yield break;

            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / growDuration);

            float eased = 1f - Mathf.Pow(1f - t, 3f);

            float scale = Mathf.Lerp(
                0.01f,
                buildOvershoot,
                eased
            );

            tile.localScale = originalScale * scale;

            yield return null;
        }

        // Squeeze dan kembali ke ukuran normal.
        timer = 0f;

        while (timer < settleDuration)
        {
            if (tile == null)
                yield break;

            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / settleDuration);

            float baseScale = Mathf.Lerp(
                buildOvershoot,
                1f,
                t
            );

            float squeeze = Mathf.Sin(t * Mathf.PI) *
                            buildSqueeze;

            Vector3 factor = new Vector3(
                baseScale * (1f + squeeze),
                baseScale * (1f - squeeze),
                baseScale * (1f + squeeze)
            );

            tile.localScale = Vector3.Scale(
                originalScale,
                factor
            );

            yield return null;
        }

        if (tile != null)
            tile.localScale = originalScale;
    }

    // ---------------------------------------------------------
    // PEMBANGUNAN VISUAL
    // ---------------------------------------------------------

    private void EnsureSegments()
    {
        if (_segmentsBuilt)
            return;

        if (segments != null && segments.Length > 0)
        {
            _segmentsBuilt = true;
            return;
        }

        if (chickenUpgrade == null)
            return;

        BuildSegments();
        _segmentsBuilt = true;
    }

    private void BuildSegments()
    {
        int count = Mathf.Max(1, chickenUpgrade.MaxLevel);

        segments = new Transform[count];
        _pathPoints = new Vector3[count + 1];

        Transform root = GetRuntimeRoot().transform;

        Vector3 from = startPoint != null
            ? startPoint.position
            : transform.position;

        _pathPoints[0] = from;

        for (int i = 0; i < count; i++)
        {
            Transform chicken = chickenUpgrade.GetChicken(i);

            Vector3 to = chicken != null
                ? GetFeedPoint(chicken)
                : from + Vector3.forward;

            GameObject segment = new GameObject(
                $"Conveyor Jagung Segmen {i + 1}"
            );

            segment.transform.SetParent(root, false);

            BuildRun(segment.transform, from, to);

            segments[i] = segment.transform;
            _pathPoints[i + 1] = to;

            from = to;
        }
    }

    private GameObject GetRuntimeRoot()
    {
        if (_runtimeRoot == null)
            _runtimeRoot = new GameObject(
                "Conveyor Jagung (Runtime)"
            );

        return _runtimeRoot;
    }

    private static Vector3 GetFeedPoint(Transform chicken)
    {
        ChickenCoop coop =
            chicken.GetComponentInChildren<ChickenCoop>(true);

        return coop != null
            ? coop.DepositPoint.position
            : chicken.position;
    }

    private void BuildRun(
        Transform parent,
        Vector3 from,
        Vector3 to
    )
    {
        if (tilePrefab == null)
            tilePrefab = Resources.Load<GameObject>(
                DefaultTileResource
            );

        if (tilePrefab == null)
        {
            Debug.LogWarning(
                "ConveyorUpgrade: prefab tile conveyor tidak ditemukan.",
                this
            );

            return;
        }

        Vector3 delta = to - from;
        delta.y = 0f;

        float length = delta.magnitude;

        if (length < 0.01f)
            return;

        Vector3 direction = delta / length;

        float yaw = Mathf.Atan2(
            direction.x,
            direction.z
        ) * Mathf.Rad2Deg;

        GameObject probe = Instantiate(tilePrefab);

        Bounds probeBounds = RendererBounds(probe);

        bool lengthIsX =
            probeBounds.size.x > probeBounds.size.z;

        float step = Mathf.Max(
            0.01f,
            (lengthIsX
                ? probeBounds.size.x
                : probeBounds.size.z) *
            Mathf.Max(0.1f, tileOverlap)
        );

        _surfaceY = beltHeight +
                    Mathf.Max(0.02f, probeBounds.size.y) +
                    0.04f;

        Destroy(probe);

        if (lengthIsX)
            yaw += 90f;

        int tileCount = Mathf.Max(
            1,
            Mathf.CeilToInt(length / step)
        );

        float spacing = length / tileCount;

        for (int i = 0; i < tileCount; i++)
        {
            Vector3 target = from +
                direction * (spacing * (i + 0.5f));

            GameObject tile = Instantiate(
                tilePrefab,
                parent
            );

            tile.name = $"Tile_{i}";

            tile.transform.rotation =
                Quaternion.Euler(0f, yaw, 0f) *
                tile.transform.rotation;

            Bounds bounds = RendererBounds(tile);

            tile.transform.position += new Vector3(
                target.x - bounds.center.x,
                beltHeight - bounds.min.y,
                target.z - bounds.center.z
            );
        }
    }

    private static Bounds RendererBounds(GameObject target)
    {
        Renderer[] renderers =
            target.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
            return new Bounds(
                target.transform.position,
                Vector3.zero
            );

        Bounds bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        return bounds;
    }

    // ---------------------------------------------------------
    // JAGUNG BERJALAN DI CONVEYOR
    // ---------------------------------------------------------

    private void DeliverCorn()
    {
        int chickenCount = chickenUpgrade != null
            ? chickenUpgrade.ChickenCount
            : 0;

        if (chickenCount <= 0 || cornField == null)
            return;

        int perTick = Mathf.Max(1, kernelsPerTick);

        int sent = 0;
        int attempts = 0;
        int maxAttempts = chickenCount * perTick;

        while (sent < perTick && attempts < maxAttempts)
        {
            attempts++;

            int index = _nextChicken;

            _nextChicken = (_nextChicken + 1) % chickenCount;

            ChickenCoop coop = GetCoop(index);

            if (coop == null || coop.FreeFeedSpace <= 0)
                continue;

            GameObject kernel = cornField.TakeKernel();

            if (kernel == null)
                return;

            StartTravel(kernel, index);

            sent++;
        }
    }

    private void StartTravel(
        GameObject kernel,
        int targetChicken
    )
    {
        kernel.transform.SetParent(
            GetRuntimeRoot().transform,
            true
        );

        foreach (Rigidbody body in
                 kernel.GetComponentsInChildren<Rigidbody>())
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        foreach (Collider kernelCollider in
                 kernel.GetComponentsInChildren<Collider>())
        {
            kernelCollider.enabled = false;
        }

        _travelingCorn.Add(new CornTravel
        {
            visual = kernel,
            originalScale = kernel.transform.localScale,

            targetChicken = targetChicken,

            path = BuildTravelPath(
                kernel.transform.position,
                targetChicken
            ),

            speedScale = 1f + UnityEngine.Random.Range(
                -speedVariation,
                speedVariation
            ),

            pathPosition = kernel.transform.position,

            phase = UnityEngine.Random.Range(
                0f,
                Mathf.PI * 2f
            ),

            sway = UnityEngine.Random.Range(0.03f, 0.07f),

            spin = UnityEngine.Random.Range(-70f, 70f)
        });
    }

    private List<Vector3> BuildTravelPath(
        Vector3 from,
        int targetChicken
    )
    {
        List<Vector3> path = new() { from };

        float y = SurfaceY + 0.12f;

        if (_pathPoints != null &&
            targetChicken + 1 < _pathPoints.Length)
        {
            for (int i = 0; i <= targetChicken + 1; i++)
            {
                path.Add(new Vector3(
                    _pathPoints[i].x,
                    y,
                    _pathPoints[i].z
                ));
            }
        }
        else
        {
            Transform chicken = chickenUpgrade != null
                ? chickenUpgrade.GetChicken(targetChicken)
                : null;

            Vector3 to = chicken != null
                ? GetFeedPoint(chicken)
                : from;

            path.Add(new Vector3(to.x, y, to.z));
        }

        return path;
    }

    private void MoveTravelingCorn()
    {
        float baseStep = Mathf.Max(0.05f, cornSpeed) *
                         Time.deltaTime;

        for (int i = _travelingCorn.Count - 1; i >= 0; i--)
        {
            CornTravel travel = _travelingCorn[i];

            if (travel.visual == null)
            {
                _travelingCorn.RemoveAt(i);
                continue;
            }

            ChickenCoop coop = GetCoop(
                travel.targetChicken
            );

            if (coop != null && coop.FreeFeedSpace <= 0)
            {
                if (!TryRetargetAhead(travel))
                {
                    ApplyDynamicVisual(travel);
                    continue;
                }

                coop = GetCoop(travel.targetChicken);
            }

            Vector3 position = travel.pathPosition;

            float remaining = baseStep *
                Mathf.Max(0.1f, travel.speedScale);

            while (remaining > 0f &&
                   travel.nextPoint < travel.path.Count)
            {
                Vector3 target =
                    travel.path[travel.nextPoint];

                Vector3 delta = target - position;

                float distance = delta.magnitude;

                if (distance <= remaining)
                {
                    position = target;
                    remaining -= distance;

                    travel.nextPoint++;
                }
                else
                {
                    position += delta / distance * remaining;
                    remaining = 0f;
                }
            }

            Vector3 moved = position -
                            travel.pathPosition;

            if (moved.sqrMagnitude > 0.000001f)
                travel.direction = moved.normalized;

            travel.pathPosition = position;

            ApplyDynamicVisual(travel);

            if (travel.nextPoint < travel.path.Count)
                continue;

            if (coop != null)
            {
                coop.AddFeed(
                    Mathf.Min(
                        cornPerDelivery,
                        coop.FreeFeedSpace
                    )
                );
            }

            Destroy(travel.visual);

            _travelingCorn.RemoveAt(i);
        }
    }

    // ---------------------------------------------------------
    // ANIMASI VISUAL JAGUNG
    // ---------------------------------------------------------

    private void ApplyDynamicVisual(CornTravel travel)
    {
        if (travel.visual == null)
            return;

        float t = Time.time + travel.phase;

        Vector3 lateral = Vector3.Cross(
            Vector3.up,
            travel.direction
        );

        if (lateral.sqrMagnitude < 0.0001f)
            lateral = Vector3.right;
        else
            lateral.Normalize();

        Vector3 offset =
            lateral * (Mathf.Sin(t * 2.2f) * travel.sway) +
            Vector3.up * (
                Mathf.Abs(Mathf.Sin(t * 3.1f)) * 0.02f
            );

        travel.visual.transform.position =
            travel.pathPosition + offset;

        travel.visual.transform.Rotate(
            Vector3.up,
            travel.spin * Time.deltaTime,
            Space.World
        );

        float squeeze = Mathf.Sin(t * squeezeSpeed) *
                        squeezeAmount;

        Vector3 scaleFactor = new Vector3(
            1f + squeeze,
            1f - squeeze,
            1f + squeeze
        );

        travel.visual.transform.localScale =
            Vector3.Scale(
                travel.originalScale,
                scaleFactor
            );
    }

    // ---------------------------------------------------------
    // RETARGET JAGUNG
    // ---------------------------------------------------------

    private bool TryRetargetAhead(CornTravel travel)
    {
        int chickenCount = chickenUpgrade != null
            ? chickenUpgrade.ChickenCount
            : 0;

        for (int i = travel.targetChicken + 1;
             i < chickenCount;
             i++)
        {
            ChickenCoop coop = GetCoop(i);

            if (coop == null || coop.FreeFeedSpace <= 0)
                continue;

            ExtendPathTo(travel, i);

            travel.targetChicken = i;

            return true;
        }

        return false;
    }

    private void ExtendPathTo(
        CornTravel travel,
        int newTarget
    )
    {
        if (_pathPoints != null &&
            newTarget < _pathPoints.Length)
        {
            float y = SurfaceY + 0.12f;

            for (
                int p = travel.targetChicken + 2;
                p <= newTarget + 1;
                p++
            )
            {
                travel.path.Add(new Vector3(
                    _pathPoints[p].x,
                    y,
                    _pathPoints[p].z
                ));
            }

            return;
        }

        Transform chicken = chickenUpgrade != null
            ? chickenUpgrade.GetChicken(newTarget)
            : null;

        if (chicken == null)
            return;

        Vector3 to = GetFeedPoint(chicken);

        travel.path.Add(new Vector3(
            to.x,
            SurfaceY + 0.12f,
            to.z
        ));
    }

    private ChickenCoop GetCoop(int index)
    {
        Transform chicken = chickenUpgrade != null
            ? chickenUpgrade.GetChicken(index)
            : null;

        return chicken != null
            ? chicken.GetComponentInChildren<ChickenCoop>(true)
            : null;
    }
}
