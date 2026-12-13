
using System;
using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class ChickenUpgrade : MonoBehaviour, IUpgradeable
{
    [Serializable]
    public struct UpgradeLevel
    {
        public int cost;
    }

    [Header("Ayam per Level")]
    [SerializeField] private Transform[] chickens;

    [Header("Biaya Upgrade")]
    [SerializeField]
    private UpgradeLevel[] upgradeLevels =
    {
        new UpgradeLevel { cost = 25 },
        new UpgradeLevel { cost = 50 },
    };

    [Header("UI Upgrade")]
    [SerializeField] private RectTransform upgradePad;
    [SerializeField] private Vector3 padOffset = new(0f, 0.3f, -1.2f);

    [Header("Chicken Animation")]
    [SerializeField] private float growDuration = 0.25f;
    [SerializeField] private float overshootScale = 1.12f;
    [SerializeField] private float squeezeAmount = 0.08f;
    [SerializeField] private float squeezeDuration = 0.15f;

    [Header("Chicken Spawn VFX")]
    [SerializeField] private ParticleSystem spawnVFXPrefab;
    [SerializeField] private Transform[] vfxSpawnPoints;
    [SerializeField] private Vector3 vfxRotation = Vector3.zero;

    private int _level = 1;
    private Vector3[] _originalScales;

    public event Action<int> LevelChanged;

    public int Level => _level;
    public int ChickenCount => _level;

    public int MaxLevel => Mathf.Min(
        chickens != null ? chickens.Length : 1,
        upgradeLevels != null ? upgradeLevels.Length + 1 : 1
    );

    public bool CanUpgrade => _level < MaxLevel;

    public int NextUpgradeCost =>
        CanUpgrade && upgradeLevels != null
            ? upgradeLevels[_level - 1].cost
            : 0;

    public Transform GetChicken(int index)
    {
        if (chickens == null || index < 0 || index >= chickens.Length)
            return null;

        return chickens[index];
    }

    private void Awake()
    {
        if (chickens == null || chickens.Length == 0)
        {
            Debug.LogWarning("ChickenUpgrade: daftar ayam belum diisi.", this);
            return;
        }

        _originalScales = new Vector3[chickens.Length];

        for (int i = 0; i < chickens.Length; i++)
        {
            if (chickens[i] == null)
                continue;

            _originalScales[i] = chickens[i].localScale;
        }

        ApplyLevel(false);
    }

    public void ApplyUpgrade()
    {
        if (!CanUpgrade)
            return;

        int previousLevel = _level;

        _level++;

        ApplyLevel(true, previousLevel);
    }

    private void ApplyLevel(bool animateNewChicken, int previousLevel = 0)
    {
        if (chickens != null)
        {
            for (int i = 0; i < chickens.Length; i++)
            {
                if (chickens[i] == null)
                    continue;

                bool shouldBeActive = i < _level;

                chickens[i].gameObject.SetActive(shouldBeActive);

                if (animateNewChicken && i >= previousLevel && i < _level)
                {
                    PlaySpawnVFX(i);
                    StartCoroutine(AnimateChicken(i));
                }
            }
        }

        MoveUpgradePad();

        LevelChanged?.Invoke(_level);
    }

    private void PlaySpawnVFX(int index)
    {
        if (spawnVFXPrefab == null)
            return;

        if (vfxSpawnPoints == null ||
            index >= vfxSpawnPoints.Length ||
            vfxSpawnPoints[index] == null)
            return;

        Transform spawnPoint = vfxSpawnPoints[index];

        ParticleSystem vfx = Instantiate(
            spawnVFXPrefab,
            spawnPoint.position,
            spawnPoint.rotation * Quaternion.Euler(vfxRotation)
        );

        vfx.Play();

        float lifetime = vfx.main.duration +
                         vfx.main.startLifetime.constantMax;

        Destroy(vfx.gameObject, lifetime);
    }

    private IEnumerator AnimateChicken(int index)
    {
        Transform chicken = chickens[index];

        if (chicken == null)
            yield break;

        Vector3 originalScale = _originalScales[index];

        chicken.localScale = Vector3.zero;

        // GROW ANIMATION
        float timer = 0f;
        float growTime = Mathf.Max(0.01f, growDuration);

        while (timer < growTime)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / growTime);
            float eased = 1f - Mathf.Pow(1f - t, 3f);

            float scale = Mathf.Lerp(0f, overshootScale, eased);

            chicken.localScale = originalScale * scale;

            yield return null;
        }

        // SQUEEZE ANIMATION
        timer = 0f;
        float squeezeTime = Mathf.Max(0.01f, squeezeDuration);

        while (timer < squeezeTime)
        {
            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / squeezeTime);

            float baseScale = Mathf.Lerp(overshootScale, 1f, t);
            float squeeze = Mathf.Sin(t * Mathf.PI) * squeezeAmount;

            Vector3 factor = new Vector3(
                1f - squeeze,
                1f + squeeze,
                1f - squeeze
            ) * baseScale;

            chicken.localScale = Vector3.Scale(originalScale, factor);

            yield return null;
        }

        chicken.localScale = originalScale;
    }

    private void MoveUpgradePad()
    {
        if (upgradePad == null)
            return;

        bool maxed = !CanUpgrade;

        upgradePad.gameObject.SetActive(!maxed);

        if (maxed)
            return;

        Transform anchor = chickens != null && chickens.Length > 0
            ? chickens[Mathf.Clamp(_level - 1, 0, chickens.Length - 1)]
            : null;

        if (anchor != null)
            upgradePad.position = anchor.position + padOffset;
    }
}
