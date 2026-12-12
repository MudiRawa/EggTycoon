using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Progress bar ngemas telur (world-space di atas mesin packing, atau di HUD).
/// Pakai sprite pb_fill_green.png pada Image dengan Image Type = Filled.
/// Dipanggil oleh PackingStation lewat SetProgress(), atau dari script lain.
/// </summary>
public class PackingProgressBar : MonoBehaviour
{
    [SerializeField] private Image fillImage;
    [SerializeField] private TMP_Text label;
    [Tooltip("Alternatif label pakai UI Text biasa (tidak butuh TMP Essentials).")]
    [SerializeField] private Text legacyLabel;
    [Tooltip("Paksa fillImage jadi Filled Horizontal dari kiri. Matikan kalau pakai versi radial.")]
    [SerializeField] private bool forceHorizontalFill = true;
    [Tooltip("Kecepatan animasi isi bar. 0 = langsung.")]
    [SerializeField] private float smoothSpeed = 8f;
    [Tooltip("Untuk canvas World Space: selalu menghadap kamera.")]
    [SerializeField] private bool faceCamera = true;
    [Tooltip("Opsional: untuk show/hide dengan fade.")]
    [SerializeField] private CanvasGroup canvasGroup;

    private float target;
    private float current;
    private Camera cam;

    public float Progress => target;

    private void Awake()
    {
        if (fillImage != null && forceHorizontalFill)
        {
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        }
        if (fillImage != null) fillImage.fillAmount = 0f;
    }

    /// <param name="normalized">0..1</param>
    /// <param name="text">Opsional, misal "13/20". null = teks tidak diubah.</param>
    public void SetProgress(float normalized, string text = null)
    {
        normalized = Mathf.Clamp01(normalized);
        // Kalau bar reset (penuh -> kosong), langsung lompat, jangan animasi mundur.
        if (normalized < current - 0.5f) current = normalized;
        target = normalized;
        if (text != null)
        {
            if (label != null) label.text = text;
            if (legacyLabel != null) legacyLabel.text = text;
        }
    }

    public void SetVisible(bool visible)
    {
        if (canvasGroup != null) canvasGroup.alpha = visible ? 1f : 0f;
        else gameObject.SetActive(visible);
    }

    private void LateUpdate()
    {
        current = smoothSpeed <= 0f ? target : Mathf.Lerp(current, target, 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime));
        if (fillImage != null) fillImage.fillAmount = current;

        if (faceCamera)
        {
            if (cam == null) cam = Camera.main;
            if (cam != null) transform.rotation = cam.transform.rotation;
        }
    }
}
