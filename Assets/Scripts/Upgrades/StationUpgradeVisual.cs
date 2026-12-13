
using System.Collections;
using UnityEngine;

public class StationUpgradeVisual : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform visualRoot;

    [Header("Model Levels")]
    [Tooltip("Urutan: Level 1, Level 2, Level 3")]
    [SerializeField] private GameObject[] levelModels;

    [Header("Starting Level")]
    [SerializeField] private int startingLevel = 1;

    [Header("Shrink Animation")]
    [SerializeField] private float shrinkDuration = 0.2f;

    [Header("Grow Animation")]
    [SerializeField] private float growDuration = 0.3f;

    [Header("Squeeze Animation")]
    [SerializeField] private float squeezeAmount = 0.12f;
    [SerializeField] private float squeezeDuration = 0.15f;

    [Header("Upgrade VFX")]
    [SerializeField] private ParticleSystem upgradeVFX;
    [SerializeField] private Transform vfxSpawnPoint;
    [SerializeField] private Vector3 vfxRotation = Vector3.zero;

    private Vector3[] _originalScales;
    private int _currentLevelIndex;
    private bool _isAnimating;

    public int CurrentLevel => _currentLevelIndex + 1;
    public bool IsAnimating => _isAnimating;

    private void Awake()
    {
        if (visualRoot == null)
        {
            Debug.LogError(
                $"{name}: VisualRoot belum diatur!",
                this
            );
            return;
        }

        if (levelModels == null || levelModels.Length == 0)
        {
            Debug.LogError(
                $"{name}: Model level belum diisi!",
                this
            );
            return;
        }

        // Simpan skala asli setiap model.
        _originalScales = new Vector3[levelModels.Length];

        for (int i = 0; i < levelModels.Length; i++)
        {
            if (levelModels[i] == null)
                continue;

            _originalScales[i] =
                levelModels[i].transform.localScale;

            levelModels[i].SetActive(false);
        }

        // Aktifkan model sesuai starting level.
        _currentLevelIndex = Mathf.Clamp(
            startingLevel - 1,
            0,
            levelModels.Length - 1
        );

        GameObject startingModel =
            levelModels[_currentLevelIndex];

        if (startingModel != null)
        {
            startingModel.transform.localScale =
                _originalScales[_currentLevelIndex];

            startingModel.SetActive(true);
        }
    }

    // Dipanggil ketika upgrade berhasil.
    // Level menggunakan angka 1, 2, atau 3.
    public bool PlayUpgrade(int newLevel)
    {
        if (_isAnimating)
            return false;

        if (_originalScales == null)
            return false;

        int newIndex = newLevel - 1;

        if (newIndex < 0 || newIndex >= levelModels.Length)
            return false;

        if (newIndex == _currentLevelIndex)
            return false;

        if (levelModels[newIndex] == null)
            return false;

        StartCoroutine(UpgradeAnimation(newIndex));

        return true;
    }

    private IEnumerator UpgradeAnimation(int newIndex)
    {
        _isAnimating = true;

        GameObject oldModel = levelModels[_currentLevelIndex];
        GameObject newModel = levelModels[newIndex];

        // =========================
        // 1. SHRINK MODEL LAMA
        // =========================

        Vector3 oldScale =
            _originalScales[_currentLevelIndex];

        float timer = 0f;
        float duration = Mathf.Max(0.01f, shrinkDuration);

        while (timer < duration)
        {
            if (oldModel == null)
                break;

            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            oldModel.transform.localScale =
                Vector3.Lerp(oldScale, Vector3.zero, smoothT);

            yield return null;
        }

        if (oldModel != null)
        {
            oldModel.transform.localScale = Vector3.zero;
            oldModel.SetActive(false);
        }

        // =========================
        // 2. GANTI MODEL
        // =========================

        _currentLevelIndex = newIndex;

        Vector3 newScale = _originalScales[newIndex];

        newModel.transform.localScale = Vector3.zero;
        newModel.SetActive(true);

        // Mainkan VFX ketika model baru muncul.
        PlayUpgradeVFX();

        // =========================
        // 3. GROW MODEL BARU
        // =========================

        timer = 0f;
        duration = Mathf.Max(0.01f, growDuration);

        while (timer < duration)
        {
            if (newModel == null)
                break;

            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);

            // Sedikit overshoot agar terasa membal.
            float overshoot = 1f + squeezeAmount;

            float scaleMultiplier;

            if (t < 0.8f)
            {
                float growT = Mathf.SmoothStep(0f, 1f, t / 0.8f);

                scaleMultiplier = Mathf.Lerp(
                    0f,
                    overshoot,
                    growT
                );
            }
            else
            {
                float settleT = Mathf.SmoothStep(
                    0f,
                    1f,
                    (t - 0.8f) / 0.2f
                );

                scaleMultiplier = Mathf.Lerp(
                    overshoot,
                    1f,
                    settleT
                );
            }

            newModel.transform.localScale =
                newScale * scaleMultiplier;

            yield return null;
        }

        if (newModel != null)
            newModel.transform.localScale = newScale;

        // =========================
        // 4. SQUEEZE EFFECT
        // =========================

        timer = 0f;
        duration = Mathf.Max(0.01f, squeezeDuration);

        while (timer < duration)
        {
            if (newModel == null)
                break;

            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);

            // Squash lalu kembali normal.
            float squeeze = Mathf.Sin(t * Mathf.PI);

            Vector3 squeezeScale = new Vector3(
                1f - squeeze * squeezeAmount,
                1f + squeeze * squeezeAmount,
                1f - squeeze * squeezeAmount
            );

            newModel.transform.localScale =
                Vector3.Scale(newScale, squeezeScale);

            yield return null;
        }

        if (newModel != null)
            newModel.transform.localScale = newScale;

        _isAnimating = false;
    }

    // =========================
    // UPGRADE VFX
    // =========================

    private void PlayUpgradeVFX()
    {
        if (upgradeVFX == null)
            return;

        Vector3 spawnPosition = vfxSpawnPoint != null
            ? vfxSpawnPoint.position
            : visualRoot.position;

        Quaternion rotation = Quaternion.Euler(vfxRotation);

        ParticleSystem vfx = Instantiate(
            upgradeVFX,
            spawnPosition,
            rotation
        );

        vfx.Play();

        float duration =
            vfx.main.duration +
            vfx.main.startLifetime.constantMax;

        Destroy(vfx.gameObject, duration);
    }
}
