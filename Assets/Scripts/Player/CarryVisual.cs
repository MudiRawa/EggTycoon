
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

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

    [Header("Rotasi Per Resource")]
    [SerializeField] private Vector3 cornRotation = Vector3.zero;
    [SerializeField] private Vector3 eggRotation = Vector3.zero;
    [SerializeField] private Vector3 eggPackRotation = Vector3.zero;
    [SerializeField] private Vector3 moneyRotation = Vector3.zero;

    [Header("Incoming Animation")]
    [SerializeField] private float flyDuration = 0.35f;
    [SerializeField] private float flyHeight = 0.5f;

    [Header("Outgoing Animation")]
    [SerializeField] private float sendDuration = 0.15f;
    [SerializeField] private float sendHeight = 0.25f;

    [Header("Upgrade Animation")]
    [SerializeField] private float upgradeFlyDuration = 0.18f;
    [SerializeField] private float upgradeFlyHeight = 1.2f;

    private CarrySystem _carry;
    private readonly List<GameObject> _visuals = new();

    private ResourceType _visualType = ResourceType.None;
    private float _spacing = 0.1f;
    private bool _isSending;

    private void Start()
    {
        _carry = GetComponent<CarrySystem>();

        if (_carry == null)
        {
            Debug.LogError("CarrySystem tidak ditemukan!");
            return;
        }

        _carry.ItemAdded += OnItemAdded;
        _carry.Changed += OnCarryChanged;

        _visualType = _carry.CurrentType;

        for (int i = 0; i < _carry.Count; i++)
        {
            CreateStaticVisual(i);
        }
    }

    private void OnDestroy()
    {
        if (_carry == null) return;

        _carry.ItemAdded -= OnItemAdded;
        _carry.Changed -= OnCarryChanged;
    }

    private void OnItemAdded(ResourceType type, Vector3 sourcePosition)
    {
        if (type != _visualType)
        {
            ClearVisuals();
            _visualType = type;
        }

        CreateFlyingVisual(_visuals.Count, sourcePosition);
    }

    private void OnCarryChanged()
    {
        if (_carry.CurrentType != _visualType)
        {
            ClearVisuals();
            _visualType = _carry.CurrentType;
        }

        while (_visuals.Count > _carry.Count)
        {
            int lastIndex = _visuals.Count - 1;

            if (_visuals[lastIndex] != null)
                Destroy(_visuals[lastIndex]);

            _visuals.RemoveAt(lastIndex);
        }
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

    private Vector3 RotationFor(ResourceType type)
    {
        return type switch
        {
            ResourceType.Corn => cornRotation,
            ResourceType.Egg => eggRotation,
            ResourceType.EggPack => eggPackRotation,
            ResourceType.Money => moneyRotation,
            _ => Vector3.zero
        };
    }

    private Quaternion StackRotation =>
        Quaternion.Euler(RotationFor(_visualType));

    private Transform StackParent =>
        stackPoint != null ? stackPoint : transform;

    private Vector3 BaseOffset =>
        stackPoint != null ? Vector3.zero : fallbackStackOffset;

    private Vector3 StackPosition(int index)
    {
        return StackParent.TransformPoint(
            BaseOffset + Vector3.up * (index * _spacing)
        );
    }

    // Membuat visual resource yang terbang menuju punggung Player.
    private void CreateFlyingVisual(int index, Vector3 sourcePosition)
    {
        GameObject prefab = PrefabFor(_visualType);
        if (prefab == null) return;

        GameObject visual = Instantiate(
            prefab,
            sourcePosition,
            StackParent.rotation * StackRotation
        );

        visual.name = $"{_visualType}Visual_{index}";

        StripGameplay(visual);

        if (_visuals.Count == 0)
            _spacing = MeasureSpacing(visual);

        _visuals.Add(visual);

        StartCoroutine(FlyToStack(visual, index));
    }

    private IEnumerator FlyToStack(GameObject visual, int index)
    {
        Vector3 startPosition = visual.transform.position;
        float duration = Mathf.Max(0.01f, flyDuration);
        float timer = 0f;

        while (timer < duration)
        {
            if (visual == null) yield break;

            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            Vector3 targetPosition = StackPosition(index);

            Vector3 position = Vector3.Lerp(
                startPosition,
                targetPosition,
                smoothT
            );

            position += Vector3.up *
                (Mathf.Sin(t * Mathf.PI) * flyHeight);

            visual.transform.position = position;
            visual.transform.rotation =
                StackParent.rotation * StackRotation;

            yield return null;
        }

        if (visual == null) yield break;

        visual.transform.SetParent(StackParent, false);

        visual.transform.localPosition =
            BaseOffset + Vector3.up * (index * _spacing);

        visual.transform.localRotation = StackRotation;
    }

    // Membuat visual resource yang sudah ada di inventory.
    private void CreateStaticVisual(int index)
    {
        GameObject prefab = PrefabFor(_visualType);
        if (prefab == null) return;

        GameObject visual = Instantiate(
            prefab,
            StackParent,
            false
        );

        visual.name = $"{_visualType}Visual_{index}";

        StripGameplay(visual);

        if (index == 0)
            _spacing = MeasureSpacing(visual);

        visual.transform.localPosition =
            BaseOffset + Vector3.up * (index * _spacing);

        visual.transform.localRotation = StackRotation;

        _visuals.Add(visual);
    }

    // Mengirim satu barang dari punggung Player ke station atau pembeli.
    public bool TrySendOneToStation(Transform target, Action onDelivered)
    {
        if (_isSending) return false;
        if (_carry == null || _carry.Count <= 0) return false;
        if (_visuals.Count <= 0) return false;
        if (target == null) return false;

        int lastIndex = _visuals.Count - 1;
        GameObject visual = _visuals[lastIndex];

        if (visual == null) return false;

        _visuals.RemoveAt(lastIndex);
        _isSending = true;

        // Lepas dari parent agar tidak mengikuti Player.
        visual.transform.SetParent(null, true);

        StartCoroutine(
            SendVisualToStation(visual, target, onDelivered)
        );

        return true;
    }

    private IEnumerator SendVisualToStation(
        GameObject visual,
        Transform target,
        Action onDelivered)
    {
        Vector3 startPosition = visual.transform.position;
        float duration = Mathf.Max(0.01f, sendDuration);
        float timer = 0f;

        while (timer < duration)
        {
            if (visual == null)
            {
                _isSending = false;
                yield break;
            }

            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            Vector3 targetPosition = target != null
                ? target.position
                : startPosition;

            Vector3 position = Vector3.Lerp(
                startPosition,
                targetPosition,
                smoothT
            );

            position += Vector3.up *
                (Mathf.Sin(t * Mathf.PI) * sendHeight);

            visual.transform.position = position;

            yield return null;
        }

        if (visual != null)
            Destroy(visual);

        // Inventory berkurang setelah animasi selesai.
        if (_carry != null && _carry.Remove(1) > 0)
        {
            onDelivered?.Invoke();
        }
        else
        {
            Debug.LogWarning(
                "Pengiriman gagal: inventory tidak berhasil dikurangi."
            );
        }

        _isSending = false;
    }

    // Mengirim uang lurus ke atas saat melakukan upgrade.
    public bool TrySendOneStraightUp(Action onDelivered)
    {
        if (_isSending) return false;
        if (_carry == null || _carry.Count <= 0) return false;
        if (_visualType != ResourceType.Money) return false;
        if (_visuals.Count <= 0) return false;

        int lastIndex = _visuals.Count - 1;
        GameObject visual = _visuals[lastIndex];

        if (visual == null) return false;

        _visuals.RemoveAt(lastIndex);
        _isSending = true;

        // Lepas dari parent stack, posisi dunia tetap sama.
        visual.transform.SetParent(null, true);

        StartCoroutine(
            SendVisualStraightUp(visual, onDelivered)
        );

        return true;
    }

    private IEnumerator SendVisualStraightUp(
        GameObject visual,
        Action onDelivered)
    {
        Vector3 startPosition = visual.transform.position;

        Vector3 targetPosition =
            startPosition + Vector3.up * upgradeFlyHeight;

        float duration = Mathf.Max(0.01f, upgradeFlyDuration);
        float timer = 0f;

        while (timer < duration)
        {
            if (visual == null)
            {
                _isSending = false;
                yield break;
            }

            timer += Time.deltaTime;

            float t = Mathf.Clamp01(timer / duration);
            float smoothT = Mathf.SmoothStep(0f, 1f, t);

            visual.transform.position = Vector3.Lerp(
                startPosition,
                targetPosition,
                smoothT
            );

            yield return null;
        }

        if (visual != null)
            Destroy(visual);

        // Uang berkurang setelah animasi selesai.
        if (_carry != null && _carry.Remove(1) > 0)
        {
            onDelivered?.Invoke();
        }
        else
        {
            Debug.LogWarning(
                "Upgrade gagal: inventory tidak berhasil dikurangi."
            );
        }

        _isSending = false;
    }

    private float MeasureSpacing(GameObject visual)
    {
        Bounds bounds = MeasureBounds(visual);

        if (bounds.size == Vector3.zero)
            return minSpacing;

        return Mathf.Clamp(
            bounds.size.y + stackGap,
            minSpacing,
            maxSpacing
        );
    }

    private static Bounds MeasureBounds(GameObject visual)
    {
        Renderer[] renderers =
            visual.GetComponentsInChildren<Renderer>();

        if (renderers.Length == 0)
            return new Bounds(visual.transform.position, Vector3.zero);

        Bounds bounds = renderers[0].bounds;

        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);

        return bounds;
    }

    private static void StripGameplay(GameObject visual)
    {
        foreach (Collider col in visual.GetComponentsInChildren<Collider>())
        {
            col.enabled = false;
            Destroy(col);
        }

        foreach (Rigidbody rb in visual.GetComponentsInChildren<Rigidbody>())
        {
            rb.isKinematic = true;
            rb.detectCollisions = false;
            Destroy(rb);
        }

        foreach (Egg egg in visual.GetComponentsInChildren<Egg>())
            egg.enabled = false;

        foreach (Money money in visual.GetComponentsInChildren<Money>())
            money.enabled = false;
    }

    private void ClearVisuals()
    {
        foreach (GameObject visual in _visuals)
        {
            if (visual != null)
                Destroy(visual);
        }

        _visuals.Clear();
    }
}
