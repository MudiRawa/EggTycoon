using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Sistem pause untuk scene gameplay.
/// - Tombol pause di HUD  -> Pause()
/// - Tombol START di panel -> Resume()
/// - Tombol QUIT di panel  -> QuitFromPause() (kembali ke main menu, atau keluar aplikasi)
/// - Esc / tombol Back Android juga membuka/menutup pause.
/// - Otomatis pause saat aplikasi diminimize di HP.
/// </summary>
public class PauseMenuController : MonoBehaviour
{
    public static bool IsPaused { get; private set; }

    [Header("UI")]
    [Tooltip("Root panel pause (berisi overlay gelap + panel PAUSE + tombol START & QUIT).")]
    [SerializeField] private GameObject pausePanel;
    [Tooltip("Tombol pause di HUD (disembunyikan saat panel pause terbuka).")]
    [SerializeField] private GameObject pauseHudButton;

    [Header("Quit")]
    [Tooltip("Kalau true, QUIT kembali ke scene main menu. Kalau false, QUIT keluar aplikasi.")]
    [SerializeField] private bool quitGoesToMainMenu = true;
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("Lainnya")]
    [SerializeField] private bool pauseWhenAppLosesFocus = true;
    [SerializeField] private bool pauseAudio = true;

    private void Start()
    {
        SetPaused(false);
    }

    private void Update()
    {
        if (BackPressedThisFrame())
            TogglePause();
    }

    private static bool BackPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape); // Back Android = Escape
#else
        return false;
#endif
    }

    public void Pause() => SetPaused(true);
    public void Resume() => SetPaused(false);
    public void TogglePause() => SetPaused(!IsPaused);

    public void QuitFromPause()
    {
        SetPaused(false); // kembalikan timeScale sebelum pindah scene
        if (quitGoesToMainMenu)
        {
            SceneManager.LoadScene(mainMenuSceneName);
        }
        else
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }

    private void SetPaused(bool paused)
    {
        IsPaused = paused;
        Time.timeScale = paused ? 0f : 1f;
        if (pauseAudio) AudioListener.pause = paused;
        if (pausePanel != null) pausePanel.SetActive(paused);
        if (pauseHudButton != null) pauseHudButton.SetActive(!paused);
    }

    private void OnApplicationPause(bool appPaused)
    {
        if (appPaused && pauseWhenAppLosesFocus && !IsPaused) Pause();
    }

    private void OnDestroy()
    {
        // Jangan sampai game "beku" setelah scene diganti.
        if (IsPaused)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            IsPaused = false;
        }
    }
}
