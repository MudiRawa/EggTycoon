using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Papan/latar yang menempel ke objek lain (mis. teks hitung telur meja kemasan):
/// ikut posisi + rotasi target (target di-billboard script lain) dan ikut tampil/sembunyi.
/// Taruh objek ini DI ATAS target di Hierarchy supaya digambar di belakangnya.
/// </summary>
[DisallowMultipleComponent]
public class IkutTarget : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private bool ikutPosisi = true;
    [SerializeField] private bool ikutRotasi = true;

    private Graphic _graphic;

    private void Awake()
    {
        _graphic = GetComponent<Graphic>();
    }

    private void LateUpdate()
    {
        if (target == null) return;

        bool tampil = target.gameObject.activeInHierarchy;
        if (_graphic != null) _graphic.enabled = tampil;
        if (!tampil) return;

        if (ikutPosisi) transform.position = target.position;
        if (ikutRotasi) transform.rotation = target.rotation;
    }
}
