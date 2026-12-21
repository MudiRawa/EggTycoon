using UnityEngine;

public class GameSettings : MonoBehaviour
{
    void Awake()
    {
        // Mengatur target frame rate ke 60 FPS.
        Application.targetFrameRate = 60;

        QualitySettings.vSyncCount = 0; // Nonaktifkan VSync untuk mengontrol frame rate secara manual.
    }
}
