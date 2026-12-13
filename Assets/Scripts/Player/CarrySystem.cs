
using System;
using UnityEngine;

public class CarrySystem : MonoBehaviour
{
    [SerializeField] private int capacity = 10;

    public static CarrySystem Instance { get; private set; }

    public int Capacity => capacity;
    public ResourceType CurrentType { get; private set; } = ResourceType.None;
    public int Count { get; private set; }

    public bool IsEmpty => Count <= 0;
    public bool IsFull => Count >= capacity;
    public int FreeSpace => Mathf.Max(0, capacity - Count);

    public event Action Changed;
    public event Action<ResourceType, Vector3> ItemAdded;

    private void Awake()
    {
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    // Add biasa: barang dianggap berasal dari posisi player.
    public int Add(ResourceType type, int amount)
    {
        return Add(type, amount, transform.position);
    }

    // Add dengan posisi asal barang.
    public int Add(ResourceType type, int amount, Vector3 sourcePosition)
    {
        if (amount <= 0 || type == ResourceType.None) return 0;
        if (Count > 0 && CurrentType != type) return 0;

        int accepted = Mathf.Min(amount, FreeSpace);
        if (accepted <= 0) return 0;

        CurrentType = type;
        Count += accepted;

        // Beritahu CarryVisual untuk membuat animasi.
        for (int i = 0; i < accepted; i++)
        {
            ItemAdded?.Invoke(type, sourcePosition);
        }

        Changed?.Invoke();
        return accepted;
    }

    public int Remove(int amount)
    {
        if (amount <= 0) return 0;

        int removed = Mathf.Min(amount, Count);
        Count -= removed;

        if (Count <= 0)
        {
            Count = 0;
            CurrentType = ResourceType.None;
        }

        Changed?.Invoke();
        return removed;
    }

    public int RemoveAll() => Remove(Count);
}
