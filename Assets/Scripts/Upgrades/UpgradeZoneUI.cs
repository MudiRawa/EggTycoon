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

        // Angka besar di tengah = sisa biaya, langsung berkurang tiap setoran.
        if (costText != null)
        {
            costText.text = maxed ? "MAX" : remaining.ToString();
            costText.color = maxed ? AccentMaxed : Color.white;
        }

        if (progressFill != null)
        {
            progressFill.fillAmount = maxed ? 1f : zone.Progress;
            progressFill.color = maxed ? AccentMaxed : ProgressGreen;
        }

        // Teks "0 / 15" tidak dipakai lagi.
        if (progressText != null) progressText.text = string.Empty;

        // Warna aksen hanya berubah saat MAX; masuk area tidak lagi menghijaukan panel.
        Color accent = maxed ? AccentMaxed : AccentIdle;

        if (statusText != null)
        {
            statusText.text = maxed
                ? "MAX"
                : inside
                    ? carryingMoney ? "MENGISI..." : "DI AREA"
                    : "MASUK AREA";
            statusText.color = accent;
        }

        if (panel != null) panel.color = maxed ? PanelMaxed : inside ? PanelInside : PanelIdle;
        // Alas area tidak berubah saat player masuk; hanya warna MAX yang ditampilkan.
        if (padFill != null) padFill.color = maxed ? PadMaxed : PadIdle;
        if (padOutline != null) padOutline.color = maxed ? AccentMaxed : AccentIdle;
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
