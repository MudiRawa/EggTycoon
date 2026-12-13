using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menyambungkan suara ke kejadian gameplay TANPA mengubah script tim:
/// - CarrySystem.ItemAdded      -> Ambil Telur + Tumpuk Telur 1..5 (nada naik), uang -> Koin
/// - CarrySystem barang berkurang -> Taruh Telur (telur/jagung/paket), uang -> Koin (bayar upgrade)
/// - PackagingStation            -> Proses Ngemas (selama mengemas), Ngemas Selesai (paket jadi)
/// - SellPoint pembeli selesai    -> Jual Telur
/// - UpgradeZone level naik       -> Upgrade / Pekerja Baru (EmployeeUpgrade) / Beli (ConveyorUpgrade)
/// - UpgradeZone dimasuki tanpa uang -> Uang Kurang
/// - PauseMenuController.IsPaused -> Buka Pause / Tutup Pause
/// Dipasang otomatis oleh AudioManager.
/// </summary>
public class GameAudioEvents : MonoBehaviour
{
    [Header("Tumpukan")]
    [Tooltip("Jeda (detik) sebelum urutan Tumpuk Telur kembali ke nada 1.")]
    [SerializeField] private float stackResetTime = 0.8f;

    [Header("Mesin kemasan")]
    [Tooltip("Jeda antar ketukan Proses Ngemas.")]
    [SerializeField] private float packTickInterval = 0.55f;
    [Tooltip("Di dalam jarak ini suara mesin terdengar penuh.")]
    [SerializeField] private float fullVolumeDistance = 5f;
    [Tooltip("Di luar jarak ini suara mesin tidak terdengar.")]
    [SerializeField] private float silentDistance = 16f;

    [Header("Lainnya")]
    [Tooltip("Jeda minimum antar suara Uang Kurang.")]
    [SerializeField] private float noMoneyCooldown = 3f;
    [Tooltip("Interval mencari stasiun baru di scene (detik).")]
    [SerializeField] private float rescanInterval = 1f;

    private sealed class PackState
    {
        public int Packs;
        public float Timer;
        public float NextTick;
    }

    private sealed class ZoneState
    {
        public int Level;
        public bool Inside;
    }

    private static FieldInfo _packTimerField;

    private CarrySystem _carry;
    private ResourceType _lastType = ResourceType.None;
    private int _lastCount;
    private int _stackIndex;
    private float _lastStackTime = -100f;

    private readonly Dictionary<PackagingStation, PackState> _stations = new();
    private readonly Dictionary<SellPoint, int> _sellPoints = new();
    private readonly Dictionary<UpgradeZone, ZoneState> _zones = new();
    private readonly List<Object> _dead = new();

    private bool _lastPaused;
    private float _suppressPauseUntil = -1f;
    private float _nextNoMoney;
    private float _nextScan;

    private void Awake()
    {
        _packTimerField ??= typeof(PackagingStation).GetField(
            "_packTimer", BindingFlags.Instance | BindingFlags.NonPublic);
    }

    private void OnDestroy()
    {
        BindCarry(null);
    }

    /// <summary>Dipanggil AudioManager setiap scene baru dimuat.</summary>
    public void OnSceneChanged()
    {
        _stations.Clear();
        _sellPoints.Clear();
        _zones.Clear();
        _lastPaused = PauseMenuController.IsPaused;
        _nextScan = 0f;
        Rescan();
    }

    /// <summary>Jangan bunyikan Tutup Pause sebentar (dipakai saat QUIT dari menu pause).</summary>
    public void SuppressPauseSound()
    {
        _suppressPauseUntil = Time.unscaledTime + 0.3f;
    }

    private void Update()
    {
        if (CarrySystem.Instance != _carry)
            BindCarry(CarrySystem.Instance);

        UpdatePause();

        if (Time.unscaledTime >= _nextScan)
            Rescan();

        UpdateStations();
        UpdateSellPoints();
        UpdateZones();
    }

    // ------------------------------------------------------------------
    // Pause
    // ------------------------------------------------------------------

    private void UpdatePause()
    {
        bool paused = PauseMenuController.IsPaused;
        if (paused == _lastPaused) return;
        _lastPaused = paused;

        if (Time.unscaledTime < _suppressPauseUntil) return;
        AudioManager.Play(paused ? Sfx.BukaPause : Sfx.TutupPause);
    }

    // ------------------------------------------------------------------
    // Gendongan pemain
    // ------------------------------------------------------------------

    private void BindCarry(CarrySystem carry)
    {
        if (_carry != null)
        {
            _carry.ItemAdded -= OnItemAdded;
            _carry.Changed -= OnCarryChanged;
        }

        _carry = carry;
        _lastType = ResourceType.None;
        _lastCount = 0;

        if (_carry != null)
        {
            _carry.ItemAdded += OnItemAdded;
            _carry.Changed += OnCarryChanged;
            _lastType = _carry.CurrentType;
            _lastCount = _carry.Count;
        }
    }

    private void OnItemAdded(ResourceType type, Vector3 source)
    {
        float now = Time.unscaledTime;

        if (type == ResourceType.Money)
        {
            int count = _carry != null ? _carry.Count : 0;
            AudioManager.Play(Sfx.Koin, 1f, 1f + Mathf.Min(count, 20) * 0.015f);
            return;
        }

        bool newBurst = now - _lastStackTime > stackResetTime;
        _lastStackTime = now;

        if (newBurst)
        {
            _stackIndex = 0;
            AudioManager.Play(Sfx.AmbilTelur);
            return;
        }

        int variants = AudioManager.VariantCount(Sfx.TumpukTelur);
        if (variants <= 0) return;

        AudioManager.PlayVariant(Sfx.TumpukTelur, _stackIndex % variants);
        _stackIndex++;
    }

    private void OnCarryChanged()
    {
        if (_carry == null) return;

        int count = _carry.Count;
        if (count < _lastCount)
        {
            switch (_lastType)
            {
                case ResourceType.Money:
                    // Uang disetor ke area upgrade.
                    AudioManager.Play(Sfx.Koin, 0.7f, 0.85f);
                    break;
                case ResourceType.Corn:
                case ResourceType.Egg:
                case ResourceType.EggPack:
                    AudioManager.Play(Sfx.TaruhTelur);
                    break;
            }
        }

        _lastCount = count;
        _lastType = _carry.CurrentType;
    }

    // ------------------------------------------------------------------
    // Stasiun di scene
    // ------------------------------------------------------------------

    private void Rescan()
    {
        _nextScan = Time.unscaledTime + Mathf.Max(0.1f, rescanInterval);

        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded) continue;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (PackagingStation station in root.GetComponentsInChildren<PackagingStation>(true))
                {
                    if (!_stations.ContainsKey(station))
                        _stations[station] = new PackState { Packs = station.PackBuffer, Timer = ReadPackTimer(station) };
                }

                foreach (SellPoint sell in root.GetComponentsInChildren<SellPoint>(true))
                {
                    if (!_sellPoints.ContainsKey(sell))
                        _sellPoints[sell] = sell.QueueCount;
                }

                foreach (UpgradeZone zone in root.GetComponentsInChildren<UpgradeZone>(true))
                {
                    if (!_zones.ContainsKey(zone))
                        _zones[zone] = new ZoneState { Level = zone.Level, Inside = zone.IsPlayerInside };
                }
            }
        }
    }

    private static float ReadPackTimer(PackagingStation station)
    {
        return _packTimerField != null ? (float)_packTimerField.GetValue(station) : 0f;
    }

    private void UpdateStations()
    {
        _dead.Clear();
        float now = Time.unscaledTime;

        foreach (KeyValuePair<PackagingStation, PackState> pair in _stations)
        {
            PackagingStation station = pair.Key;
            if (station == null) { _dead.Add(station); continue; }

            PackState state = pair.Value;
            int packs = station.PackBuffer;
            float timer = ReadPackTimer(station);
            float volume = DistanceVolume(station.transform.position);

            if (packs > state.Packs)
            {
                AudioManager.Play(Sfx.NgemasSelesai, Mathf.Max(0.35f, volume));
            }
            else if (timer > state.Timer && Time.timeScale > 0f && now >= state.NextTick)
            {
                // Mesin sedang mengemas.
                state.NextTick = now + packTickInterval;
                if (volume > 0f) AudioManager.Play(Sfx.ProsesNgemas, volume);
            }

            state.Packs = packs;
            state.Timer = timer;
        }

        foreach (Object o in _dead) _stations.Remove((PackagingStation)o);
    }

    private void UpdateSellPoints()
    {
        _dead.Clear();
        List<SellPoint> changed = null;

        foreach (KeyValuePair<SellPoint, int> pair in _sellPoints)
        {
            SellPoint sell = pair.Key;
            if (sell == null) { _dead.Add(sell); continue; }

            int queue = sell.QueueCount;
            if (queue == pair.Value) continue;

            // Antrean berkurang = satu pembeli selesai membayar.
            if (queue < pair.Value) AudioManager.Play(Sfx.JualTelur);

            changed ??= new List<SellPoint>();
            changed.Add(sell);
        }

        if (changed != null)
        {
            foreach (SellPoint sell in changed) _sellPoints[sell] = sell.QueueCount;
        }

        foreach (Object o in _dead) _sellPoints.Remove((SellPoint)o);
    }

    private void UpdateZones()
    {
        _dead.Clear();
        float now = Time.unscaledTime;

        foreach (KeyValuePair<UpgradeZone, ZoneState> pair in _zones)
        {
            UpgradeZone zone = pair.Key;
            if (zone == null) { _dead.Add(zone); continue; }

            ZoneState state = pair.Value;

            int level = zone.Level;
            if (level > state.Level)
            {
                IUpgradeable target = zone.Target;
                if (target is EmployeeUpgrade) AudioManager.Play(Sfx.PekerjaBaru);
                else if (target is ConveyorUpgrade) AudioManager.Play(Sfx.Beli);
                else AudioManager.Play(Sfx.Upgrade);
            }
            state.Level = level;

            bool inside = zone.IsPlayerInside;
            if (inside && !state.Inside && zone.CanUpgrade && zone.isActiveAndEnabled && !CarryingMoney() && now >= _nextNoMoney)
            {
                _nextNoMoney = now + noMoneyCooldown;
                AudioManager.Play(Sfx.UangKurang);
            }
            state.Inside = inside;
        }

        foreach (Object o in _dead) _zones.Remove((UpgradeZone)o);
    }

    private bool CarryingMoney()
    {
        return _carry != null && _carry.CurrentType == ResourceType.Money && _carry.Count > 0;
    }

    private float DistanceVolume(Vector3 position)
    {
        if (_carry == null) return 1f;

        float d = Vector3.Distance(position, _carry.transform.position);
        if (d <= fullVolumeDistance) return 1f;
        if (d >= silentDistance) return 0f;
        return 1f - (d - fullVolumeDistance) / Mathf.Max(0.01f, silentDistance - fullVolumeDistance);
    }
}
