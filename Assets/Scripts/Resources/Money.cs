
using UnityEngine;

/// <summary>
/// Uang fisik hasil penjualan telur kemasan. Seperti resource lain, uang
/// otomatis masuk ke gendongan pemain saat didekati dan bisa ditumpuk.
/// </summary>
public class Money : MonoBehaviour
{
    [Header("Pengambilan")]
    [SerializeField] private int value = 12;
    [SerializeField] private float pickupRadius = 2f;
    [SerializeField] private float pickupInterval = 0.05f;
    [SerializeField] private float pickupDelay = 0.25f;

    private float _spawnTime;
    private float _pickupTimer;

    public int Value => value;

    private void Awake()
    {
        _spawnTime = Time.time;
    }

    public void SetValue(int newValue)
    {
        value = newValue;
    }

    private void Update()
    {
        if (Time.time - _spawnTime < pickupDelay) return;

        CarrySystem carry = CarrySystem.Instance;
        if (carry == null || carry.IsFull) return;

        if (Vector3.Distance(transform.position, carry.transform.position) > pickupRadius)
            return;

        _pickupTimer += Time.deltaTime;
        if (_pickupTimer < pickupInterval) return;

        _pickupTimer = 0f;

        // Ambil posisi uang sebelum objek dihancurkan.
        Vector3 sourcePosition = transform.position;

        if (carry.Add(ResourceType.Money, 1, sourcePosition) <= 0)
            return;

        Destroy(gameObject);
    }
}
