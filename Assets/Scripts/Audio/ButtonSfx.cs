using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Opsional: pasang di Button untuk mengganti suara kliknya.
/// Tanpa komponen ini, semua Button otomatis bunyi "Klik Tombol"
/// (diatur oleh AudioManager). Pilih None supaya tombol diam.
/// </summary>
[RequireComponent(typeof(Button))]
public class ButtonSfx : MonoBehaviour
{
    [SerializeField] private Sfx sound = Sfx.KlikTombol;

    public Sfx Sound => sound;

    private void Start()
    {
        // Tombol yang dibuat saat game berjalan (bukan dari scene) tetap dapat suara.
        if (AudioManager.Instance != null)
            AudioManager.Instance.HookButton(GetComponent<Button>());
    }
}
