
using UnityEngine;

/// <summary>
/// Telur hasil kandang ayam: tidak dapat diambil selama masih berada di atas conveyor.
/// Setelah lepas dari conveyor, telur otomatis masuk ke gendongan pemain saat didekati.
/// </summary>
public class Egg : MonoBehaviour
{
    [Header("Pengambilan")]
    [SerializeField] private float pickupRadius = 2f;
    [SerializeField] private float pickupInterval = 0.05f;

    [Header("Conveyor")]
    [SerializeField] private float conveyorGraceTime = 0.15f;

    private ChickenCoop _coop;
    private float _lastConveyorContactTime = float.NegativeInfinity;
    private float _pickupTimer;

    public bool OnConveyor =>
        Time.time - _lastConveyorContactTime < conveyorGraceTime;

    public void SetSource(ChickenCoop coop)
    {
        _coop = coop;
    }

    private void OnCollisionStay(Collision collision)
    {
        if (collision.collider.GetComponentInParent<ConveyorBelt>() != null)
            _lastConveyorContactTime = Time.time;
    }

    private void Update()
    {
        if (OnConveyor) return;

        CarrySystem carry = CarrySystem.Instance;
        if (carry == null || carry.IsFull) return;

        if (Vector3.Distance(transform.position, carry.transform.position) > pickupRadius)
            return;

        _pickupTimer += Time.deltaTime;
        if (_pickupTimer < pickupInterval) return;

        _pickupTimer = 0f;

        // Simpan posisi telur sebelum objek dihancurkan.
        Vector3 sourcePosition = transform.position;

        // Tambahkan telur ke gendongan sekaligus kirim posisi awal animasi.
        if (carry.Add(ResourceType.Egg, 1, sourcePosition) <= 0)
            return;

        if (_coop != null)
            _coop.NotifyEggRemoved(gameObject);

        Destroy(gameObject);
    }
}
