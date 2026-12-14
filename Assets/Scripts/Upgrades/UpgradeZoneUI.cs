using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI world-space untuk satu <see cref="UpgradeZone"/>.
/// Seluruh tampilan disusun langsung di Canvas_Upgrade (tidak ada UI yang
/// dibuat saat runtime); script ini hanya memperbarui teks, warna, dan isi bar.
/// </summary>
[DisallowMultipleComponent]
public class UpgradeZoneUI : MonoBehaviour
{
    private static readonly Color PanelIdle = new(0.16f, 0.11f, 0.07f, 0.88f);
    private static readonly Color PanelInside = new(0.21f, 0.15f, 0.08f, 0.95f);
    private static readonly Color PanelMaxed = new(0.27f, 0.21f, 0.08f, 0.94f);

    private static readonly Color AccentIdle = new(0.95f, 0.92f, 0.85f, 0.75f);
    private static readonly Color AccentMaxed = new(1f, 0.82f, 0.28f, 1f);

    private static readonly Color PadIdle = new(0.20f, 0.13f, 0.07f, 0.30f);
    private static readonly Color PadMaxed = new(0.30f, 0.23f, 0.07f, 0.30f);

    private static readonly Color ProgressGreen = new(0.42f, 0.88f, 0.38f, 1f);

    // Mode sprite (Resources/2D/Upgrade): sprite sudah berwarna, jadi tint dibuat terang.
    private static readonly Color SpritePanelIdle = Color.white;
    private static readonly Color SpritePanelInside = new(1f, 0.95f, 0.82f, 1f);
    private static readonly Color SpritePanelMaxed = new(1f, 0.86f, 0.45f, 1f);
    private static readonly Color SpritePadIdle = new(1f, 1f, 1f, 0.55f);
    private static readonly Color SpritePadMaxed = new(1f, 0.84f, 0.35f, 0.7f);
    private static readonly Color SpriteAccentMaxed = new(1f, 0.71f, 0.18f, 1f);
    private static readonly Color SpriteCostText = new(0.094f, 0.231f, 0.29f, 1f);   // Navy
    private static readonly Color SpriteCostMaxed = new(0.914f, 0.471f, 0.086f, 1f); // DeepOrange

    [Header("Tampilan")]
    [Tooltip("ON = pakai warna asli sprite Papan Harga / Alas Upgrade (tint terang). OFF = warna lama (panel cokelat gelap).")]
    [SerializeField] private bool pakaiWarnaSprite = true;

    [Header("Binding")]
    [Tooltip("Area upgrade yang ditampilkan UI ini.")]
    [SerializeField] private UpgradeZone zone;

    [Header("Referensi UI")]
    [SerializeField] private RectTransform billboard;
    [SerializeField] private Image panel;
    [SerializeField] private Image panelOutline;
    [SerializeField] private Image padFill;
    [SerializeField] private Image padOutline;
    [SerializeField] private Image progressFill;
    [SerializeField] private Image moneyIcon;
    [SerializeField] private Image moneyBorder;
    [SerializeField] private TMP_Text costText;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text progressText;
    [SerializeField] private TMP_Text statusText;

    private Camera _camera;

    public UpgradeZone Zone => zone;

    // ---------------------------------------------------------------------
    // Binding data
    // ---------------------------------------------------------------------

    private void Awake()
    {
        if (zone != null) Subscribe(zone);
    }

    private void Subscribe(UpgradeZone target)
    {
        Unsubscribe();
        zone = target;
        if (zone == null) return;

        zone.Changed += Refresh;
        zone.PresenceChanged += OnPresenceChanged;
        Refresh();
    }

    private void Unsubscribe()
    {
        if (zone == null) return;

        zone.Changed -= Refresh;
        zone.PresenceChanged -= OnPresenceChanged;
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }

    private void OnPresenceChanged(bool inside)
    {
        Refresh();
    }

    private void Refresh()
    {
        if (zone == null) return;

        bool maxed = zone.IsMaxed;
        bool inside = zone.IsPlayerInside;
        int level = zone.Level;
        int remaining = zone.Remaining;

        CarrySystem carry = CarrySystem.Instance;
        bool carryingMoney = carry != null && carry.CurrentType == ResourceType.Money && carry.Count > 0;

        if (levelText != null) levelText.text = $"LV {level}";

        bool sp = pakaiWarnaSprite;
        Color accentMaxed = sp ? SpriteAccentMaxed : AccentMaxed;

        // Angka besar di tengah = sisa biaya, langsung berkurang tiap setoran.
        if (costText != null)
        {
            costText.text = maxed ? "MAX" : remaining.ToString();
            costText.color = sp
                ? (maxed ? SpriteCostMaxed : SpriteCostText)
                : (maxed ? AccentMaxed : Color.white);
        }

        if (progressFill != null)
        {
            progressFill.fillAmount = maxed ? 1f : zone.Progress;
            progressFill.color = maxed ? accentMaxed : ProgressGreen;
        }

        // Teks "0 / 15" tidak dipakai lagi.
        if (progressText != null) progressText.text = string.Empty;

        // Warna aksen hanya berubah saat MAX; masuk area tidak lagi menghijaukan panel.
        Color accentIdle = sp ? Color.white : AccentIdle;
        Color accent = maxed ? accentMaxed : accentIdle;

        if (statusText != null)
        {
            statusText.text = maxed
                ? "MAX"
                : inside
                    ? carryingMoney ? "MENGISI..." : "DI AREA"
                    : "MASUK AREA";
            statusText.color = sp && !maxed ? SpriteCostText : accent;
        }

        if (panel != null)
        {
            panel.color = sp
                ? (maxed ? SpritePanelMaxed : inside ? SpritePanelInside : SpritePanelIdle)
                : (maxed ? PanelMaxed : inside ? PanelInside : PanelIdle);
        }
        // Alas area tidak berubah saat player masuk; hanya warna MAX yang ditampilkan.
        if (padFill != null) padFill.color = sp ? (maxed ? SpritePadMaxed : SpritePadIdle) : (maxed ? PadMaxed : PadIdle);
        if (padOutline != null) padOutline.color = accent;
        if (panelOutline != null) panelOutline.color = accent;

        if (moneyBorder != null) moneyBorder.gameObject.SetActive(!maxed);
        if (moneyIcon != null) moneyIcon.gameObject.SetActive(!maxed);
    }

    private void LateUpdate()
    {
        if (billboard == null) return;

        if (_camera == null) _camera = Camera.main;
        if (_camera != null) billboard.rotation = _camera.transform.rotation;
    }
}
