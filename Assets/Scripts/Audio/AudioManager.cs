using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Daftar efek suara. Nama file ada di Assets/Resources/Audio/SFX.
/// </summary>
public enum Sfx
{
    None = 0,
    KlikTombol,
    TombolStart,
    BukaPause,
    TutupPause,
    AmbilTelur,
    TumpukTelur,
    TaruhTelur,
    ProsesNgemas,
    NgemasSelesai,
    Koin,
    JualTelur,
    Beli,
    Upgrade,
    PekerjaBaru,
    UangKurang,
}

/// <summary>
/// Pemutar musik (BGM) dan efek suara (SFX).
///
/// TIDAK PERLU dipasang di scene: AudioManager dibuat otomatis sebelum scene
/// pertama dimuat dan tetap hidup antar scene (DontDestroyOnLoad).
/// - Scene "MainMenu"  -> BGM Main Menu
/// - Scene lain        -> BGM Gameplay (crossfade saat pindah scene)
/// - Semua Button di scene otomatis bunyi "Klik Tombol"
///   (START main menu -> "Tombol Start"; tombol Pause/Resume pakai suara pause).
/// - Suara gameplay dipasang oleh GameAudioEvents (otomatis juga).
///
/// Dari script lain: AudioManager.Play(Sfx.Koin);
/// Volume: AudioManager.MasterVolume / MusicVolume / SfxVolume (0..1, tersimpan di PlayerPrefs).
/// </summary>
[DefaultExecutionOrder(-500)]
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private const string BgmFolder = "Audio/BGM/";
    private const string SfxFolder = "Audio/SFX/";
    private const string BgmMainMenu = "BGM Main Menu";
    private const string BgmGameplay = "BGM Gameplay";

    private const string KeyMaster = "audio_master";
    private const string KeyMusic = "audio_music";
    private const string KeySfx = "audio_sfx";
    private const string KeyMute = "audio_mute";

    [Header("Scene")]
    [Tooltip("Scene yang memakai BGM Main Menu. Scene lain memakai BGM Gameplay.")]
    [SerializeField] private string[] mainMenuScenes = { "MainMenu" };

    [Header("Musik")]
    [Tooltip("Volume dasar BGM (sebelum dikali pengaturan pemain).")]
    [Range(0f, 1f)] [SerializeField] private float musicBaseVolume = 0.55f;
    [Tooltip("Lama crossfade antar BGM (detik, tidak terpengaruh pause).")]
    [SerializeField] private float musicFadeTime = 0.8f;
    [Tooltip("Volume BGM saat game di-pause (dikali volume normal).")]
    [Range(0f, 1f)] [SerializeField] private float pausedMusicFactor = 0.35f;

    [Header("SFX")]
    [Range(0f, 1f)] [SerializeField] private float sfxBaseVolume = 0.9f;
    [Tooltip("Jumlah suara gameplay yang bisa bunyi bersamaan.")]
    [SerializeField] private int sfxVoices = 12;
    [Tooltip("Jumlah suara UI (tombol, pause) yang bisa bunyi bersamaan.")]
    [SerializeField] private int uiVoices = 4;

    private sealed class SfxDef
    {
        public readonly string[] Files;
        public readonly float Volume;
        public readonly float MinInterval;
        public readonly bool IsUi;
        public AudioClip[] Clips;
        public float LastPlayed = -100f;

        public SfxDef(float volume, float minInterval, bool isUi, params string[] files)
        {
            Volume = volume;
            MinInterval = minInterval;
            IsUi = isUi;
            Files = files;
        }
    }

    // Volume & jeda minimum per suara. UI = tetap bunyi saat game di-pause.
    private readonly Dictionary<Sfx, SfxDef> _sfx = new()
    {
        { Sfx.KlikTombol,    new SfxDef(0.8f, 0.05f, true,  "Klik Tombol") },
        { Sfx.TombolStart,   new SfxDef(0.9f, 0.20f, true,  "Tombol Start") },
        { Sfx.BukaPause,     new SfxDef(0.8f, 0.10f, true,  "Buka Pause") },
        { Sfx.TutupPause,    new SfxDef(0.8f, 0.10f, true,  "Tutup Pause") },
        { Sfx.AmbilTelur,    new SfxDef(0.7f, 0.08f, false, "Ambil Telur") },
        { Sfx.TumpukTelur,   new SfxDef(0.55f, 0.05f, false, "Tumpuk Telur 1", "Tumpuk Telur 2", "Tumpuk Telur 3", "Tumpuk Telur 4", "Tumpuk Telur 5") },
        { Sfx.TaruhTelur,    new SfxDef(0.6f, 0.05f, false, "Taruh Telur") },
        { Sfx.ProsesNgemas,  new SfxDef(0.35f, 0.15f, false, "Proses Ngemas") },
        { Sfx.NgemasSelesai, new SfxDef(0.7f, 0.15f, false, "Ngemas Selesai") },
        { Sfx.Koin,          new SfxDef(0.5f, 0.04f, false, "Koin") },
        { Sfx.JualTelur,     new SfxDef(0.8f, 0.20f, false, "Jual Telur") },
        { Sfx.Beli,          new SfxDef(0.9f, 0.30f, false, "Beli") },
        { Sfx.Upgrade,       new SfxDef(0.9f, 0.30f, false, "Upgrade") },
        { Sfx.PekerjaBaru,   new SfxDef(0.9f, 0.30f, false, "Pekerja Baru") },
        { Sfx.UangKurang,    new SfxDef(0.7f, 1.00f, false, "Uang Kurang") },
    };

    private AudioClip _menuMusic;
    private AudioClip _gameMusic;

    private readonly AudioSource[] _music = new AudioSource[2];
    private readonly float[] _musicWeight = new float[2];
    private int _activeMusic;
    private float _pauseDuck = 1f;

    private AudioSource[] _sfxPool;
    private AudioSource[] _uiPool;
    private int _sfxNext;
    private int _uiNext;

    private readonly HashSet<Button> _hookedButtons = new();

    private static float _master = 1f;
    private static float _musicVol = 1f;
    private static float _sfxVol = 1f;
    private static bool _muted;
    private static bool _prefsLoaded;

    // ------------------------------------------------------------------
    // Volume (dipakai slider pengaturan / script lain)
    // ------------------------------------------------------------------

    public static float MasterVolume
    {
        get { LoadPrefs(); return _master; }
        set { LoadPrefs(); _master = Mathf.Clamp01(value); PlayerPrefs.SetFloat(KeyMaster, _master); PlayerPrefs.Save(); }
    }

    public static float MusicVolume
    {
        get { LoadPrefs(); return _musicVol; }
        set { LoadPrefs(); _musicVol = Mathf.Clamp01(value); PlayerPrefs.SetFloat(KeyMusic, _musicVol); PlayerPrefs.Save(); }
    }

    public static float SfxVolume
    {
        get { LoadPrefs(); return _sfxVol; }
        set { LoadPrefs(); _sfxVol = Mathf.Clamp01(value); PlayerPrefs.SetFloat(KeySfx, _sfxVol); PlayerPrefs.Save(); }
    }

    public static bool Muted
    {
        get { LoadPrefs(); return _muted; }
        set { LoadPrefs(); _muted = value; PlayerPrefs.SetInt(KeyMute, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    private static void LoadPrefs()
    {
        if (_prefsLoaded) return;
        _prefsLoaded = true;
        _master = PlayerPrefs.GetFloat(KeyMaster, 1f);
        _musicVol = PlayerPrefs.GetFloat(KeyMusic, 1f);
        _sfxVol = PlayerPrefs.GetFloat(KeySfx, 1f);
        _muted = PlayerPrefs.GetInt(KeyMute, 0) == 1;
    }

    // ------------------------------------------------------------------
    // API statis
    // ------------------------------------------------------------------

    /// <summary>Mainkan efek suara. Aman dipanggil walau AudioManager belum ada.</summary>
    public static void Play(Sfx sfx, float volumeScale = 1f, float pitch = 1f)
    {
        if (Instance != null) Instance.PlaySfx(sfx, -1, volumeScale, pitch);
    }

    /// <summary>Mainkan varian tertentu (mis. Tumpuk Telur 1..5 -> index 0..4).</summary>
    public static void PlayVariant(Sfx sfx, int index, float volumeScale = 1f, float pitch = 1f)
    {
        if (Instance != null) Instance.PlaySfx(sfx, index, volumeScale, pitch);
    }

    public static int VariantCount(Sfx sfx)
    {
        if (Instance == null || !Instance._sfx.TryGetValue(sfx, out SfxDef def) || def.Clips == null) return 0;
        return def.Clips.Length;
    }

    // ------------------------------------------------------------------
    // Bootstrap
    // ------------------------------------------------------------------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        // Supaya aman kalau "Enter Play Mode Options" (tanpa domain reload) dipakai.
        Instance = null;
        _prefsLoaded = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;

        GameObject go = new("AudioManager");
        go.AddComponent<AudioManager>();
        go.AddComponent<GameAudioEvents>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        LoadPrefs();

        _menuMusic = LoadClip(BgmFolder + BgmMainMenu);
        _gameMusic = LoadClip(BgmFolder + BgmGameplay);

        foreach (SfxDef def in _sfx.Values)
        {
            List<AudioClip> clips = new();
            foreach (string file in def.Files)
            {
                AudioClip clip = LoadClip(SfxFolder + file);
                if (clip != null) clips.Add(clip);
            }
            def.Clips = clips.ToArray();
        }

        for (int i = 0; i < _music.Length; i++)
        {
            AudioSource src = CreateSource($"BGM {i + 1}", true);
            src.loop = true;
            src.priority = 0;
            _music[i] = src;
        }

        _sfxPool = new AudioSource[Mathf.Max(1, sfxVoices)];
        for (int i = 0; i < _sfxPool.Length; i++)
            _sfxPool[i] = CreateSource($"SFX {i + 1}", false);

        _uiPool = new AudioSource[Mathf.Max(1, uiVoices)];
        for (int i = 0; i < _uiPool.Length; i++)
            _uiPool[i] = CreateSource($"UI {i + 1}", true);

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start()
    {
        // Kalau AudioManager ditaruh manual di scene, sceneLoaded scene pertama bisa terlewat.
        Scene active = SceneManager.GetActiveScene();
        if (active.isLoaded) SetupScene(active);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }

    private AudioSource CreateSource(string sourceName, bool ignorePause)
    {
        GameObject child = new(sourceName);
        child.transform.SetParent(transform, false);
        AudioSource src = child.AddComponent<AudioSource>();
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        // PauseMenuController memakai AudioListener.pause = true saat pause.
        // Musik & suara UI tetap jalan, suara gameplay ikut berhenti.
        src.ignoreListenerPause = ignorePause;
        return src;
    }

    private static AudioClip LoadClip(string path)
    {
        AudioClip clip = Resources.Load<AudioClip>(path);
        if (clip == null)
            Debug.LogWarning($"[AudioManager] Audio tidak ditemukan: Resources/{path}");
        return clip;
    }

    // ------------------------------------------------------------------
    // Scene: BGM + tombol
    // ------------------------------------------------------------------

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        SetupScene(scene);
    }

    private void SetupScene(Scene scene)
    {
        if (SceneManager.GetActiveScene() == scene)
            PlayMusic(IsMainMenu(scene.name) ? _menuMusic : _gameMusic);

        _hookedButtons.RemoveWhere(b => b == null);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
                HookButton(button);
        }

        if (TryGetComponent(out GameAudioEvents events))
            events.OnSceneChanged();
    }

    private bool IsMainMenu(string sceneName)
    {
        foreach (string s in mainMenuScenes)
        {
            if (s == sceneName) return true;
        }
        return false;
    }

    /// <summary>Pasang suara klik ke tombol (dipanggil otomatis saat scene dimuat).</summary>
    public void HookButton(Button button)
    {
        if (button == null || !_hookedButtons.Add(button)) return;

        Sfx sfx = Sfx.KlikTombol;
        bool fromPauseMenuQuit = false;

        if (button.TryGetComponent(out ButtonSfx custom))
        {
            sfx = custom.Sound;
        }
        else
        {
            int n = button.onClick.GetPersistentEventCount();
            for (int i = 0; i < n; i++)
            {
                switch (button.onClick.GetPersistentMethodName(i))
                {
                    case "PlayGame":
                    case "OnStartPressed":
                        sfx = Sfx.TombolStart;
                        break;
                    // Buka/tutup pause sudah punya suara sendiri (lihat GameAudioEvents).
                    case "Pause":
                    case "Resume":
                    case "TogglePause":
                        sfx = Sfx.None;
                        break;
                    case "QuitFromPause":
                        fromPauseMenuQuit = true;
                        break;
                }
            }
        }

        if (sfx == Sfx.None) return;

        button.onClick.AddListener(() =>
        {
            if (fromPauseMenuQuit && TryGetComponent(out GameAudioEvents events))
                events.SuppressPauseSound();
            Play(sfx);
        });
    }

    public void PlayMusic(AudioClip clip)
    {
        if (clip == null) return;

        AudioSource current = _music[_activeMusic];
        if (current.clip == clip && current.isPlaying) return;

        _activeMusic = 1 - _activeMusic;
        AudioSource next = _music[_activeMusic];
        next.clip = clip;
        next.time = 0f;
        _musicWeight[_activeMusic] = musicFadeTime > 0f && current.isPlaying ? 0f : 1f;
        next.Play();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        float duckTarget = PauseMenuController.IsPaused ? pausedMusicFactor : 1f;
        _pauseDuck = Mathf.MoveTowards(_pauseDuck, duckTarget, dt * 3f);

        float step = musicFadeTime > 0f ? dt / musicFadeTime : 1f;
        float musicVolume = Muted ? 0f : musicBaseVolume * MasterVolume * MusicVolume * _pauseDuck;

        for (int i = 0; i < _music.Length; i++)
        {
            AudioSource src = _music[i];
            float target = i == _activeMusic ? 1f : 0f;
            _musicWeight[i] = Mathf.MoveTowards(_musicWeight[i], target, step);
            src.volume = musicVolume * _musicWeight[i];

            if (i != _activeMusic && _musicWeight[i] <= 0f && src.isPlaying)
                src.Stop();
        }
    }

    // ------------------------------------------------------------------
    // SFX
    // ------------------------------------------------------------------

    private void PlaySfx(Sfx sfx, int variant, float volumeScale, float pitch)
    {
        if (sfx == Sfx.None || Muted) return;
        if (!_sfx.TryGetValue(sfx, out SfxDef def) || def.Clips == null || def.Clips.Length == 0) return;

        float now = Time.unscaledTime;
        if (now - def.LastPlayed < def.MinInterval) return;

        float volume = def.Volume * sfxBaseVolume * MasterVolume * SfxVolume * Mathf.Clamp01(volumeScale);
        if (volume <= 0.001f) return;

        def.LastPlayed = now;

        AudioClip clip = variant >= 0
            ? def.Clips[Mathf.Clamp(variant, 0, def.Clips.Length - 1)]
            : def.Clips[Random.Range(0, def.Clips.Length)];

        AudioSource src = def.IsUi ? NextSource(_uiPool, ref _uiNext) : NextSource(_sfxPool, ref _sfxNext);
        src.clip = clip;
        src.volume = volume;
        src.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
        src.Play();
    }

    private static AudioSource NextSource(AudioSource[] pool, ref int next)
    {
        // Pakai sumber yang sedang diam; kalau semua sibuk, timpa yang paling lama.
        for (int i = 0; i < pool.Length; i++)
        {
            int idx = (next + i) % pool.Length;
            if (!pool[idx].isPlaying)
            {
                next = (idx + 1) % pool.Length;
                return pool[idx];
            }
        }

        AudioSource oldest = pool[next];
        next = (next + 1) % pool.Length;
        return oldest;
    }
}
