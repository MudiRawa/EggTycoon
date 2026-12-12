using System.Reflection;
using UnityEngine;

/// <summary>
/// Menghubungkan PackagingStation (meja kemasan) ke PackingProgressBar.
/// Bar = progres kemasan yang sedang dibuat, teks = jumlah paket siap diambil.
/// Tidak perlu mengubah PackagingStation.cs: timer dibaca lewat reflection.
/// </summary>
public class PackagingProgressUI : MonoBehaviour
{
    [SerializeField] private PackagingStation station;
    [SerializeField] private PackingProgressBar bar;
    [Tooltip("Sembunyikan bar kalau telur kurang dan tidak ada paket.")]
    [SerializeField] private bool hideWhenIdle = false;

    private static FieldInfo _timerField;
    private static FieldInfo _eggsPerPackField;

    private void Awake()
    {
        if (station == null) station = GetComponentInParent<PackagingStation>();
        if (bar == null) bar = GetComponentInChildren<PackingProgressBar>(true);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        _timerField ??= typeof(PackagingStation).GetField("_packTimer", flags);
        _eggsPerPackField ??= typeof(PackagingStation).GetField("eggsPerPack", flags);
        if (_timerField == null)
            Debug.LogWarning("[PackagingProgressUI] Field _packTimer tidak ditemukan di PackagingStation. Bar akan tetap kosong.", this);
    }

    private void Update()
    {
        if (station == null || bar == null) return;

        float timer = _timerField != null ? (float)_timerField.GetValue(station) : 0f;
        float progress = station.PackDuration > 0f ? timer / station.PackDuration : 0f;
        bar.SetProgress(progress, station.PackBuffer.ToString());

        if (hideWhenIdle)
        {
            int perPack = _eggsPerPackField != null ? (int)_eggsPerPackField.GetValue(station) : 3;
            bar.SetVisible(station.EggBuffer >= perPack || station.PackBuffer > 0 || timer > 0f);
        }
    }
}
