using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Membuat Image latar selalu menutupi seluruh layar tanpa gepeng
/// (seperti "cover"): ukuran disesuaikan dengan rasio sprite dan layar,
/// kelebihannya terpotong di pinggir. Dipakai di "Latar" scene MainMenu.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class UIBackgroundCover : MonoBehaviour
{
    [Tooltip("Kosong = ambil Image di objek ini.")]
    [SerializeField] private Image image;

    private RectTransform _rect;

    private void OnEnable()
    {
        Fit();
    }

    private void OnRectTransformDimensionsChange()
    {
        Fit();
    }

    private void Update()
    {
        // Murah: hanya menghitung ulang kalau ukuran parent berubah (rotasi layar, dll).
        Fit();
    }

    private void Fit()
    {
        if (_rect == null) _rect = (RectTransform)transform;
        if (image == null) image = GetComponent<Image>();

        RectTransform parent = _rect.parent as RectTransform;
        if (parent == null || image == null || image.sprite == null) return;

        Rect sr = image.sprite.rect;
        if (sr.width <= 0f || sr.height <= 0f) return;

        Vector2 area = parent.rect.size;
        if (area.x <= 0f || area.y <= 0f) return;

        float scale = Mathf.Max(area.x / sr.width, area.y / sr.height);
        Vector2 size = new(sr.width * scale, sr.height * scale);

        Vector2 center = new(0.5f, 0.5f);
        if (_rect.anchorMin != center) _rect.anchorMin = center;
        if (_rect.anchorMax != center) _rect.anchorMax = center;
        if (_rect.pivot != center) _rect.pivot = center;
        if (_rect.anchoredPosition != Vector2.zero) _rect.anchoredPosition = Vector2.zero;
        if ((_rect.sizeDelta - size).sqrMagnitude > 0.01f) _rect.sizeDelta = size;
    }
}
