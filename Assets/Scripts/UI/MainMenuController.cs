using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Main menu: tombol START memuat scene game, tombol QUIT keluar dari aplikasi.
/// Pasang di GameObject mana saja di scene MainMenu, lalu hubungkan
/// Button.onClick ke OnStartPressed() dan OnQuitPressed().
/// </summary>
public class MainMenuController : MonoBehaviour
{
    [Tooltip("Nama scene gameplay (harus ada di File > Build Profiles / Build Settings).")]
    [SerializeField] private string gameSceneName = "SampleScene";

    [Tooltip("Opsional: panel yang dimatikan saat loading supaya tombol tidak bisa diklik dua kali.")]
    [SerializeField] private CanvasGroup menuGroup;

    private bool isLoading;

    private void Start()
    {
        // Jaga-jaga kalau kembali dari game dalam keadaan pause.
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    public void OnStartPressed()
    {
        if (isLoading) return;
        isLoading = true;
        if (menuGroup != null) menuGroup.interactable = false;
        SceneManager.LoadScene(gameSceneName);
    }

    public void OnQuitPressed()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
