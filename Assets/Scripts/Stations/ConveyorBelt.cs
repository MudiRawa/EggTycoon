using UnityEngine;

/// <summary>
/// Ban berjalan: benda ber-rigidbody yang berada di atas sabuk ikut terdorong
/// searah sabuk, sehingga telur terbawa sepanjang conveyor.
/// </summary>
[RequireComponent(typeof(Collider))]
public class ConveyorBelt : MonoBehaviour
{
    [Header("Sabuk")]
    [Tooltip("Arah gerak sabuk dalam ruang lokal objek.")]
    [SerializeField] private Vector3 localDirection = Vector3.forward;
    [SerializeField] private float speed = 1.5f;
    [SerializeField] private float acceleration = 12f;
    [Tooltip("Redaman putaran agar benda tidak berputar di tempat di atas sabuk.")]
    [SerializeField] private float angularDamping = 15f;

    private Vector3 BeltVelocity => transform.TransformDirection(localDirection.normalized) * speed;

    private void OnCollisionStay(Collision collision)
    {
        Rigidbody body = collision.rigidbody;
        if (body == null || body.isKinematic) return;
        if (!IsOnTop(collision, body)) return;

        Vector3 beltVelocity = BeltVelocity;
        Vector3 velocity = body.linearVelocity;

        // Komponen tegak lurus sabuk (mis. jatuh ke bawah) dibiarkan,
        // komponen searah sabuk disamakan perlahan dengan kecepatan sabuk.
        Vector3 alongBelt = Vector3.Project(velocity, beltVelocity);
        Vector3 targetVelocity = velocity - alongBelt + beltVelocity;

        body.linearVelocity = Vector3.MoveTowards(velocity, targetVelocity, acceleration * Time.fixedDeltaTime);

        // Gesekan sabuk sering mengubah dorongan maju menjadi putaran sehingga
        // telur berputar di tempat tanpa berpindah. Redam putarannya tiap step
        // supaya dorongan sabuk benar-benar membuat benda bergerak maju.
        body.angularVelocity = Vector3.MoveTowards(
            body.angularVelocity, Vector3.zero, angularDamping * Time.fixedDeltaTime);
    }

    /// <summary>Hanya benda yang bersentuhan dari sisi atas sabuk yang ikut terbawa.</summary>
    private bool IsOnTop(Collision collision, Rigidbody body)
    {
        if (body.position.y < transform.position.y) return false;

        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            if (Mathf.Abs(contact.normal.y) > 0.5f) return true;
        }

        return false;
    }
}
