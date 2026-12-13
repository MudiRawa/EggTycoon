using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tool editor untuk menyusun ulang layout scene GamePlay (duplikat) menyerupai
/// referensi video: satu area datar, kebun jagung di barat-laut, kandang ayam di
/// timur-laut, conveyor berbentuk L menuju meja kemasan di tengah, titik jual di
/// selatan menghadap gerbang. Semua visual memakai asset yang sudah ada di
/// Assets/Resources/3D (tanpa membuat asset baru).
/// </summary>
public static class EggLayoutTools
{
    private const string SourceScene = "Assets/Scenes/GamePlay.unity";
    private const string LayoutScene = "Assets/Scenes/GamePlay_Layout.unity";
    private const string Root3D = "Assets/Resources/3D";
    private const string GroupName = "Layout_Video";

    // Dua tingkat (adegan pertama video): deck atas untuk jagung+ayam,
    // lantai bawah untuk pengemasan+jual. Tepi deck di z=DeckEdgeZ,
    // selaras batas ubin ground (kelipatan 9 m dari -24).
    private const float DeckSlabY = 5f;
    private const float DeckTopY = 5.02f;
    private const float DeckEdgeZ = 3f;

    // ------------------------------------------------------------------
    // PROBE: log bounds tiap FBX + render thumbnail tiap asset
    // ------------------------------------------------------------------
    [MenuItem("EggTycoon/Probe Assets 3D + Render Thumbnail")]
    public static void ProbeAssets()
    {
        string outDir = RenderDir();
        Directory.CreateDirectory(outDir);

        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { Root3D });
        var paths = new List<string>();
        foreach (string g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) paths.Add(p);
        }
        paths.Sort();

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject lightGo = CreateLight();

        int i = 0;
        foreach (string p in paths)
        {
            i++;
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (prefab == null) { Debug.LogError($"[PROBE] gagal load {p}"); continue; }

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = "Probe_" + i;
            Bounds b = AggregateBounds(inst);
            Debug.Log($"[PROBE] {p} | size=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2}) " +
                      $"min=({b.min.x:F2},{b.min.y:F2},{b.min.z:F2}) center=({b.center.x:F2},{b.center.y:F2},{b.center.z:F2})");

            // Thumbnail: skala agar muat ~5 m, alas di y=0, tengah di origin.
            float maxXZ = Mathf.Max(b.size.x, b.size.z, 0.001f);
            float s = 5f / maxXZ;
            MultiplyScale(inst.transform, s);
            inst.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            Bounds b2 = AggregateBounds(inst);
            inst.transform.position += new Vector3(-b2.center.x, -b2.min.y, -b2.center.z);

            string file = Path.Combine(outDir, $"asset_{i:00}.png");
            RenderIso(file, Vector3.zero, 4.2f, 640, 640);
            File.AppendAllText(Path.Combine(outDir, "probe_index.txt"),
                $"{i:00} {Path.GetFileName(p)} -> {Path.GetFileName(file)}\n");

            UnityEngine.Object.DestroyImmediate(inst);
        }

        UnityEngine.Object.DestroyImmediate(lightGo);
        Debug.Log($"[PROBE] selesai. Render di {outDir}");
    }

    [MenuItem("EggTycoon/Render Scene Saat Ini (ISO)")]
    public static void RenderCurrentScene()
    {
        string outDir = RenderDir();
        Directory.CreateDirectory(outDir);

        Scene scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
        CreateLight();
        string file = Path.Combine(outDir, "scene_asli.png");
        RenderIso(file, new Vector3(2f, 2f, 0f), 34f, 1400, 1400);
        Debug.Log($"[RENDER] {file} (scene {scene.name})");
    }

    [MenuItem("EggTycoon/Bangun Layout Video (duplikat GamePlay)")]
    public static void BuildLayout()
    {
        // 1) Duplikat scene bila belum ada.
        if (!File.Exists(Path.Combine(ProjectRoot(), LayoutScene)))
        {
            if (!AssetDatabase.CopyAsset(SourceScene, LayoutScene))
                throw new Exception("Gagal menduplikat scene GamePlay.");
            AssetDatabase.Refresh();
            Debug.Log("[LAYOUT] Scene diduplikat -> " + LayoutScene);
        }

        EditorSceneManager.OpenScene(LayoutScene, OpenSceneMode.Single);
        Scene scene = SceneManager.GetActiveScene();

        // 2) Grup layout lama dibuang dulu (biar builder bisa dijalankan ulang).
        // Belt conveyor & EggSpawnPoint dari run sebelumnya diselamatkan dulu.
        GameObject beltKeep = GameObject.Find("Conveyor telur");
        GameObject eggKeep = GameObject.Find("EggSpawnPoint");
        GameObject old = FindRoot(GroupName);
        if (old != null) UnityEngine.Object.DestroyImmediate(old);
        if (beltKeep != null) beltKeep.transform.SetParent(null, true);
        if (eggKeep != null) eggKeep.transform.SetParent(null, true);
        var group = new GameObject(GroupName);
        group.transform.SetParent(scene.GetRootGameObjects()[0].transform.parent, false);

        // ---------- Tanah: dua tingkat ----------
        GameObject tanahBawah = FindRoot("Tanah bawah");
        if (tanahBawah != null)
        {
            tanahBawah.transform.position = new Vector3(0f, -0.03f, -2f);
            tanahBawah.transform.localScale = new Vector3(8f, 1f, 8f);
            foreach (Renderer r in tanahBawah.GetComponents<Renderer>()) r.enabled = false;
        }
        // "Tanah atas" lama dipakai ulang sebagai slab dek atas (plane + MeshCollider).
        GameObject tanahAtas = FindRoot("Tanah atas");
        if (tanahAtas != null)
        {
            tanahAtas.SetActive(true);
            tanahAtas.transform.position = new Vector3(0f, DeckSlabY, 18f);
            tanahAtas.transform.rotation = Quaternion.identity;
            tanahAtas.transform.localScale = new Vector3(6f, 1f, 3f); // 60 x 30 m, z: 3..33
        }
        // "Tangga" lama dipakai ulang sebagai ramp penghubung lantai bawah -> dek.
        // Lebar 5 m di x[-2.5,2.5]; kaki bawah di z=-5, ujung atas menyentuh tepi dek z=3.
        GameObject tangga = FindRoot("Tangga");
        if (tangga != null)
        {
            tangga.SetActive(true);
            const float rise = DeckSlabY, run = 8f;
            float len = Mathf.Sqrt(rise * rise + run * run);
            float pitch = -Mathf.Atan2(rise, run) * Mathf.Rad2Deg; // ujung +Z (utara) terangkat
            tangga.transform.rotation = Quaternion.Euler(pitch, 0f, 0f);
            tangga.transform.localScale = new Vector3(5f, 0.4f, len);
            tangga.transform.position = new Vector3(0f, rise * 0.5f, DeckEdgeZ - run * 0.5f);
        }

        // ---------- Ground tiles (visual saja; collider tetap di Tanah bawah) ----------
        const float plotX = 18f, plotZ = 15f; // setengah ukuran plot dalam
        GameObject grassPrefab = LoadFBX("Ground/Ground Grass.fbx");
        Vector3 tileSize = MeasureSize(grassPrefab, Vector3.one);
        float stepX = tileSize.x, stepZ = tileSize.z;

        var groundTypes = new Dictionary<string, GameObject>
        {
            ["grass"] = grassPrefab,
            ["dirt"] = LoadFBX("Ground/Ground Dirt.fbx"),
            ["wood"] = LoadFBX("Ground/Ground Wood.fbx"),
            ["floor"] = LoadFBX("Ground/Ground Floor.fbx"),
        };

        int nx = Mathf.CeilToInt((plotX * 2f + stepX * 2f) / stepX);
        int nz = Mathf.CeilToInt((plotZ * 2f + stepZ * 2f) / stepZ);
        for (int ix = 0; ix < nx; ix++)
        for (int iz = 0; iz < nz; iz++)
        {
            float cx = -plotX - stepX + stepX * (ix + 0.5f);
            float cz = -plotZ - stepZ + stepZ * (iz + 0.5f);
            string type = "grass";
            bool inside = Mathf.Abs(cx) <= plotX && Mathf.Abs(cz) <= plotZ;
            if (inside)
            {
                if (cx <= -6f && cz >= DeckEdgeZ) type = "wood";   // kebun jagung (dek NW)
                else if (cx >= 9f && cz >= DeckEdgeZ) type = "dirt"; // kandang (dek NE)
                else if (cz <= -9f) type = "floor";                // zona jual (S bawah)
                else if (cx >= 3f && cx <= 12f && cz >= -3f && cz <= 6f) type = "floor"; // kemasan (bawah)
            }
            else if (cz < -plotZ && Mathf.Abs(cx) <= 9f) type = "dirt"; // jalan masuk pembeli (S)

            GameObject tile = InstantiateFBX(groundTypes[type], group.transform);
            tile.name = $"Ground_{type}_{ix}_{iz}";
            float tileBaseY = cz >= DeckEdgeZ ? DeckTopY - 0.01f : -0.01f;
            // Rotasi bawaan instance FBX dipertahankan oleh PlaceAt (normal bidang ke atas).
            PlaceAt(tile, cx, cz, tileBaseY, 0f);
        }
        Debug.Log($"[LAYOUT] Ground tiles {nx}x{nz} step=({stepX:F2},{stepZ:F2})");

        // ---------- Perimeter ----------
        BuildPerimeter(group.transform);

        // ---------- Pads ----------
        GameObject padJagung = InstantiateFBX(LoadFBX("Pads/Pads Lubung Jagung.fbx"), group.transform);
        padJagung.name = "Pads_LumbungJagung";
        PlaceAt(padJagung, -12f, 10f, DeckTopY, 0f);

        GameObject padJualan = InstantiateFBX(LoadFBX("Pads/Pads Jualan.fbx"), group.transform);
        padJualan.name = "Pads_Jualan";
        PlaceAt(padJualan, 0f, -13.2f, 0.02f, 0f);

        // Batu hias di kaki tembok utara (di atas dek).
        GameObject batu = LoadFBX("Wall/Batu Tambahan Samping.fbx");
        foreach (float bx in new[] { -12f, -4f, 4f, 12f })
        {
            GameObject b = InstantiateFBX(batu, group.transform);
            b.name = "BatuHias";
            MultiplyScale(b.transform, 1.6f);
            PlaceAt(b, bx, 13.9f, DeckTopY, bx * 7f);
        }

        // ---------- Stasiun: pindahkan & perbaiki visual ----------
        // Kebun jagung (dek NW)
        GameObject spawner = FindRoot("Spawner jagung");
        spawner.transform.position = new Vector3(-11f, DeckTopY + 1f, 10f);
        spawner.transform.rotation = Quaternion.identity; // tray jatuh di sisi selatan (local -Z)
        AlignVisualBaseY(spawner, spawner.transform.Find("J_VisualRoot")?.gameObject, DeckTopY);
        Transform tray = spawner.transform.Find("Tempat jagung jatuh");
        GameObject cornPile = FindRoot("CornPile");
        if (cornPile != null && tray != null)
            cornPile.transform.position = new Vector3(tray.position.x, tray.position.y + 0.15f, tray.position.z);

        // Kandang ayam (dek NE)
        GameObject ayam = FindRootWithComponent("Ayam", "StationUpgradeVisual");
        ayam.transform.position = new Vector3(11.5f, DeckTopY, 9.5f);
        ayam.transform.rotation = Quaternion.identity; // ayam ke utara, wadah makan di barat
        Transform aVisual = ayam.transform.Find("A_VisualRoot");
        if (aVisual != null)
        {
            aVisual.localPosition = new Vector3(2f, 0f, 4.8f); // SEBELUM rotasi root: belakang kandang
            AlignVisualBaseY(ayam, aVisual.gameObject, DeckTopY);
        }

        // Meja kemasan (lantai bawah, tengah-timur di kaki dek)
        GameObject kemas = FindRoot("Pengemas telur");
        kemas.transform.position = new Vector3(7f, 0f, -2f);
        kemas.transform.rotation = Quaternion.identity; // tray hasil di selatan root
        Transform pVisual = kemas.transform.Find("P_VisualRoot");
        if (pVisual != null)
        {
            pVisual.localPosition = Vector3.zero;
            AlignVisualBaseY(kemas, pVisual.gameObject, 0.02f);
        }

        // Meja kasir / titik jual (S)
        GameObject kasir = FindRoot("Meja kasir");
        kasir.transform.position = new Vector3(0f, 0.5f, -11.5f);
        kasir.transform.rotation = Quaternion.identity;
        GameObject buyerWait = FindRoot("Buyer Wait");
        if (buyerWait != null) buyerWait.transform.position = new Vector3(0f, 0f, -13.4f);

        // Pad upgrade (world-space canvas) mengikuti stasiunnya
        SetPadWorldPosition("Upgrade Jagung", new Vector3(-11f, DeckTopY + 0.3f, 5.2f));
        SetPadWorldPosition("Upgrade Pengemasan", new Vector3(5.8f, 0.3f, -4.6f));

        // ---------- Conveyor L: kandang -> meja kemasan ----------
        BuildConveyor(group.transform);

        // ---------- Player spawn (lantai bawah, selatan kaki tangga) ----------
        GameObject player = FindRoot("Player");
        player.transform.position = new Vector3(0f, 1.2f, -7f);
        player.transform.rotation = Quaternion.identity;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.Refresh();
        Debug.Log("[LAYOUT] Selesai -> " + LayoutScene);

        string outDir = RenderDir();
        Directory.CreateDirectory(outDir);
        CreateLight();
        RenderIso(Path.Combine(outDir, "layout_iso.png"), new Vector3(0f, 2f, 0f), 26f, 1600, 1600);
    }

    [MenuItem("EggTycoon/Verifikasi Layout (log posisi)")]
    public static void VerifyLayout()
    {
        EditorSceneManager.OpenScene(LayoutScene, OpenSceneMode.Single);
        string[] names =
        {
            "Spawner jagung", "Ayam", "Pengemas telur", "Meja kasir", "Player",
            "Conveyor telur", "EggSpawnPoint", "Buyer Wait", "CornPile", "Tanah bawah", "Tanah atas", "Tangga"
        };
        foreach (string n in names)
        {
            GameObject go = GameObject.Find(n);
            if (go == null) { Debug.LogWarning($"[VERIFY] TIDAK ADA: {n}"); continue; }
            Vector3 p = go.transform.position;
            Debug.Log($"[VERIFY] {n} pos=({p.x:F2},{p.y:F2},{p.z:F2}) active={go.activeInHierarchy}");
        }
        GameObject layout = FindRoot(GroupName);
        if (layout != null)
        {
            int count = 0;
            foreach (Transform t in layout.GetComponentsInChildren<Transform>(true)) count++;
            Debug.Log($"[VERIFY] {GroupName}: {count} transform anak");
            Bounds b = AggregateBounds(layout);
            Debug.Log($"[VERIFY] bounds grup size=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2}) center=({b.center.x:F2},{b.center.y:F2},{b.center.z:F2})");
        }
        foreach (string n in new[] { "Upgrade Jagung", "Upgrade Pengemasan" })
        {
            GameObject go = GameObject.Find(n);
            Debug.Log(go != null
                ? $"[VERIFY] pad {n} world=({go.transform.position.x:F2},{go.transform.position.y:F2},{go.transform.position.z:F2})"
                : $"[VERIFY] pad TIDAK ADA: {n}");
        }
    }

    [MenuItem("EggTycoon/Render Layout (ISO)")]
    public static void RenderLayout()
    {
        string outDir = RenderDir();
        Directory.CreateDirectory(outDir);
        EditorSceneManager.OpenScene(LayoutScene, OpenSceneMode.Single);
        CreateLight();
        RenderIso(Path.Combine(outDir, "layout_iso.png"), new Vector3(0f, 2f, 0f), 26f, 1600, 1600);
        RenderIso(Path.Combine(outDir, "layout_dekat.png"), new Vector3(8f, 3f, 6f), 13f, 1400, 1400);
        Debug.Log("[RENDER] layout selesai di " + outDir);
    }

    [MenuItem("EggTycoon/Smoke Test Layout (play 6 detik)")]
    public static void SmokeTest()
    {
        SessionState.SetBool("EggSmokeTest", true);
        SmokeWatcher.Reset();
        EditorSceneManager.OpenScene(LayoutScene, OpenSceneMode.Single);
        EditorApplication.isPlaying = true;
    }

    // Bertahan melewati domain reload saat masuk playmode.
    private static class SmokeWatcher
    {
        private static double _t0 = -1;

        public static void Reset() { _t0 = -1; _phase = 0; _tPhase = -1; _playerRb = null; _playerCtrl = null; }

        [InitializeOnLoadMethod]
        private static void Init()
        {
            if (SessionState.GetBool("EggSmokeTest", false))
                EditorApplication.update += Tick;
        }

        private static int _phase;
        private static double _tPhase;
        private static Rigidbody _playerRb;
        private static PlayerController _playerCtrl;

        private static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (_t0 < 0) { _t0 = now; _tPhase = now; }
            GameObject player = GameObject.Find("Player");

            if (_phase == 0 && now - _tPhase >= 6.0)
            {
                var corn = UnityEngine.Object.FindAnyObjectByType<CornField>();
                var coop = UnityEngine.Object.FindAnyObjectByType<ChickenCoop>();
                var pack = UnityEngine.Object.FindAnyObjectByType<PackagingStation>();
                var sell = UnityEngine.Object.FindAnyObjectByType<SellPoint>();
                Debug.Log($"[SMOKE] Player pos={(player != null ? player.transform.position.ToString() : "?")} " +
                          $"cornStored={(corn != null ? corn.Stored.ToString() : "?")} " +
                          $"coopFeed={(coop != null ? coop.Feed.ToString() : "?")} coopEggs={(coop != null ? coop.EggCount.ToString() : "?")} " +
                          $"packBuffer={(pack != null ? pack.PackBuffer.ToString() : "?")} " +
                          $"buyerQueue={(sell != null ? sell.QueueCount.ToString() : "?")}");

                // Fase 2: uji naik ramp tangga (controller dimatikan, velocity diset manual).
                _phase = 1;
                _tPhase = now;
                if (player != null)
                {
                    _playerRb = player.GetComponent<Rigidbody>();
                    _playerCtrl = player.GetComponent<PlayerController>();
                    if (_playerCtrl != null) _playerCtrl.enabled = false;
                    player.transform.position = new Vector3(0f, 1.0f, -7.5f);
                    player.transform.rotation = Quaternion.identity;
                    if (_playerRb != null) _playerRb.linearVelocity = Vector3.zero;
                }
                return;
            }

            if (_phase == 1)
            {
                if (_playerRb != null)
                    _playerRb.linearVelocity = new Vector3(0f, _playerRb.linearVelocity.y, 2.8f);

                bool reachedTop = player != null && player.transform.position.z > 2.2f && player.transform.position.y > 4.0f;
                if (reachedTop || now - _tPhase > 9.0)
                {
                    Debug.Log($"[SMOKE2] ramp reachedTop={reachedTop} pos={(player != null ? player.transform.position.ToString() : "?")}");
                    if (_playerCtrl != null) _playerCtrl.enabled = true;
                    _phase = 2;
                    EditorApplication.update -= Tick;
                    SessionState.SetBool("EggSmokeTest", false);
                    EditorApplication.isPlaying = false;
                    if (Application.isBatchMode) EditorApplication.Exit(0);
                }
            }
        }
    }

    // ------------------------------------------------------------------
    // Perimeter: tembok bata di utara & barat, pagar di timur & selatan
    // ------------------------------------------------------------------
    // Pemasangan tembok/pagar SELALU rapat edge-to-edge: lebar native tiap
    // segmen (berbeda-beda: polos 4.00 m, pilar/jendela 4.22 m) dijumlahkan,
    // lalu skala run dipilih agar totalnya pas sepanjang bentang. Tidak ada
    // step tetap, jadi tidak ada celah antar segmen.
    private static void BuildPerimeter(Transform group)
    {
        GameObject wallBata = LoadFBX("Wall/Tembok Bata.fbx");
        GameObject wallPilar = LoadFBX("Wall/Tembok Bata Pilar.fbx");
        GameObject wallJendela = LoadFBX("Wall/Tembok Bata Jendela.fbx");
        GameObject wallMiring = LoadFBX("Wall/Tembok Bata Miring.fbx");

        // Utara: di atas dek (parapet), barat -> timur.
        WallRun(group, wallBata, wallPilar, wallJendela, wallMiring,
            new Vector3(-18f, 0f, 15f), Vector3.right, 36f, 0f, DeckTopY, "TembokUtara");
        // Barat atas: dari sudut NW ke tepi dek.
        WallRun(group, wallBata, wallPilar, wallJendela, wallMiring,
            new Vector3(-18f, 0f, 15f), Vector3.back, 12f, -90f, DeckTopY, "TembokBaratAtas");
        // Barat bawah: dari tepi dek ke selatan.
        WallRun(group, wallBata, wallPilar, wallJendela, wallMiring,
            new Vector3(-18f, 0f, DeckEdgeZ), Vector3.back, 18f, -90f, 0f, "TembokBaratBawah");

        // Fascia penahan dek di tepi selatan dek (z=3): dua baris rapat
        // (tembok penuh + tembok setengah sebagai parapet ~1 m di atas dek),
        // dengan celah selebar ramp tangga x[-2.5,2.5].
        GameObject wallSetengah = LoadFBX("Wall/Tembok Bata Setengah.fbx");
        FasciaRun(group, wallBata, wallPilar, wallSetengah, -18f, 15.5f, "FasciaBarat");
        FasciaRun(group, wallBata, wallPilar, wallSetengah, 2.5f, 15.5f, "FasciaTimur");

        // Pagar: dua gaya alternatif (BUKAN ditumpuk).
        // Atas = pagar rel kayu (padang ternak), Bawah = pagar panel kisi.
        GameObject fenceRail = LoadFBX("Pagar/Pagar Atas.fbx");
        GameObject fenceLattice = LoadFBX("Pagar/Pagar Bawah.fbx");

        // Timur: rel, bawah (lantai) + atas (dek).
        FenceRun(group, fenceRail, new Vector3(18f, 0f, -15f), Vector3.forward, 18f, 90f, 0f, "PagarTimurBawah");
        FenceRun(group, fenceRail, new Vector3(18f, 0f, DeckEdgeZ), Vector3.forward, 12f, 90f, DeckTopY, "PagarTimurAtas");
        // Selatan (z = -15) pagar kisi lantai bawah, gerbang di tengah x[-2.6, 2.6].
        FenceRun(group, fenceLattice, new Vector3(-18f, 0f, -15f), Vector3.right, 15.4f, 0f, 0f, "PagarSelatanKiri");
        FenceRun(group, fenceLattice, new Vector3(2.6f, 0f, -15f), Vector3.right, 15.4f, 0f, 0f, "PagarSelatanKanan");

        // Batu hias menjepit gerbang selatan + menutup sudut NE (dek) / SE (lantai).
        GameObject batuGate = LoadFBX("Wall/Batu Tambahan Samping.fbx");
        foreach (float gx in new[] { -3.3f, 3.3f })
        {
            GameObject b = InstantiateFBX(batuGate, group);
            b.name = "BatuGerbang";
            MultiplyScale(b.transform, 2.2f);
            PlaceAt(b, gx, -15f, 0f, gx * 13f);
        }
        GameObject cornerNE = InstantiateFBX(batuGate, group);
        cornerNE.name = "BatuSudutNE";
        MultiplyScale(cornerNE.transform, 3.2f);
        PlaceAt(cornerNE, 18f, 15f, DeckTopY, 33f);
        GameObject cornerSE = InstantiateFBX(batuGate, group);
        cornerSE.name = "BatuSudutSE";
        MultiplyScale(cornerSE.transform, 3.2f);
        PlaceAt(cornerSE, 18f, -15f, 0f, 33f);
    }

    private static readonly Dictionary<GameObject, Vector3> NativeSizeCache = new();

    private static Vector3 NativeSize(GameObject prefab)
    {
        if (!NativeSizeCache.TryGetValue(prefab, out Vector3 s))
        {
            s = MeasureSize(prefab, Vector3.one);
            NativeSizeCache[prefab] = s;
        }
        return s;
    }

    private static void WallRun(Transform group, GameObject plain, GameObject pilar,
        GameObject jendela, GameObject miring, Vector3 start, Vector3 direction, float length,
        float yaw, float baseY, string name)
    {
        float approxSeg = NativeSize(plain).x * 0.72f;
        int count = Mathf.Max(1, Mathf.RoundToInt(length / approxSeg));

        var prefabs = new List<GameObject>();
        for (int i = 0; i < count; i++)
        {
            GameObject p = plain;
            if (i == count - 1) p = miring;
            else if (i > 0 && i % 4 == 0) p = pilar;
            else if (i == count / 2 || i == count / 2 + 1) p = jendela;
            prefabs.Add(p);
        }

        float totalNative = 0f;
        foreach (GameObject p in prefabs) totalNative += NativeSize(p).x;

        float scale = length / totalNative;
        float cursor = 0f;
        for (int i = 0; i < prefabs.Count; i++)
        {
            float w = NativeSize(prefabs[i]).x * scale;
            GameObject seg = InstantiateFBX(prefabs[i], group);
            seg.name = $"{name}_{i}";
            MultiplyScale(seg.transform, scale);
            Vector3 c = start + direction * (cursor + w * 0.5f);
            PlaceAt(seg, c.x, c.z, baseY, yaw);
            AddMeshBoxColliders(seg);
            cursor += w;
        }
        Debug.Log($"[LAYOUT] {name}: {prefabs.Count} segmen scale={scale:F3} totalNative={totalNative:F2}");
    }

    // Fascia dua baris di tepi dek: baris bawah tembok penuh (polos/pilar),
    // baris atas tembok setengah. Masing-masing baris di-scale agar pas rapat
    // sepanjang bentang; total tinggi ≈ 6 m (parapet ±1 m di atas dek).
    private static void FasciaRun(Transform group, GameObject plain, GameObject pilar,
        GameObject half, float startX, float length, string name)
    {
        float cz = DeckEdgeZ + 0.3f;

        var row1 = new List<GameObject> { plain, pilar, plain, pilar };
        float total1 = 0f;
        foreach (GameObject p in row1) total1 += NativeSize(p).x;
        float s1 = length / total1;
        float h1 = NativeSize(plain).y * s1;
        float cursor = startX;
        for (int i = 0; i < row1.Count; i++)
        {
            float w = NativeSize(row1[i]).x * s1;
            GameObject seg = InstantiateFBX(row1[i], group);
            seg.name = $"{name}Bawah_{i}";
            MultiplyScale(seg.transform, s1);
            PlaceAt(seg, cursor + w * 0.5f, cz, 0f, 0f);
            AddMeshBoxColliders(seg);
            cursor += w;
        }

        var row2 = new List<GameObject> { half, half, half, half };
        float total2 = 0f;
        foreach (GameObject p in row2) total2 += NativeSize(p).x;
        float s2 = length / total2;
        cursor = startX;
        for (int i = 0; i < row2.Count; i++)
        {
            float w = NativeSize(row2[i]).x * s2;
            GameObject seg = InstantiateFBX(row2[i], group);
            seg.name = $"{name}Atas_{i}";
            MultiplyScale(seg.transform, s2);
            PlaceAt(seg, cursor + w * 0.5f, cz, h1 - 0.02f, 0f);
            AddMeshBoxColliders(seg);
            cursor += w;
        }
        Debug.Log($"[LAYOUT] {name}: baris1 h={h1:F2} s={s1:F3}, baris2 s={s2:F3}");
    }

    private static void FenceRun(Transform group, GameObject prefab,
        Vector3 start, Vector3 direction, float length, float yaw, float baseY, string name)
    {
        float nativeW = NativeSize(prefab).x;
        int count = Mathf.Max(1, Mathf.RoundToInt(length / nativeW));
        float scale = length / (count * nativeW); // pas rapat sepanjang bentang
        float step = nativeW * scale;
        for (int i = 0; i < count; i++)
        {
            Vector3 c = start + direction * (step * (i + 0.5f));
            GameObject seg = InstantiateFBX(prefab, group);
            seg.name = $"{name}_{i}";
            MultiplyScale(seg.transform, scale);
            PlaceAt(seg, c.x, c.z, baseY, yaw);
            AddMeshBoxColliders(seg);
        }
    }

    // ------------------------------------------------------------------
    // Conveyor L: dari EggSpawnPoint (kandang) ke selatan, belok ke barat
    // menuju meja kemasan. Tile visual di atas belt fisika (cube lama).
    // ------------------------------------------------------------------
    private static void BuildConveyor(Transform group)
    {
        GameObject tileMid = LoadFBX("Convenyor/Convenyor Tengah.fbx");
        GameObject tileCorner = LoadFBX("Convenyor/Convenyor Belok.fbx");
        GameObject tileEnd = LoadFBX("Convenyor/Convenyor Ujung.fbx");

        Vector3 tileSize = MeasureSize(tileMid, Vector3.one);
        float tileH = tileSize.y;
        float step = Mathf.Max(tileSize.x, tileSize.z);
        float topY = DeckTopY + 0.03f + tileH;

        const float beltX = 14.5f;      // jalur vertikal di dek (selatan)
        const float beltZ = 5f;         // jalur horizontal di dek (barat)
        const float spawnZ = 12.3f;
        const float cornerX = beltX;
        const float endX = 8.5f;

        // Belt fisika A (yang sudah ada): dari spawn ke selatan sampai belokan.
        GameObject beltA = FindRoot("Conveyor telur");
        float lenA = spawnZ - beltZ + step * 0.5f;
        beltA.transform.position = new Vector3(beltX, topY - 0.5f, beltZ + lenA * 0.5f);
        beltA.transform.rotation = Quaternion.identity;
        beltA.transform.localScale = new Vector3(1f, 1f, lenA);
        beltA.transform.SetParent(group, true);

        // Belt fisika B (duplikat A): belokan ke barat menuju kemasan.
        GameObject beltB = UnityEngine.Object.Instantiate(beltA, group);
        beltB.name = "Conveyor telur (belok)";
        float lenB = cornerX - endX + step * 0.5f;
        beltB.transform.position = new Vector3(endX + lenB * 0.5f, topY - 0.5f, beltZ);
        beltB.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        beltB.transform.localScale = new Vector3(1f, 1f, lenB);

        // Visual tiles. Yaw mengikuti arah jalan; disesuaikan dari thumbnail.
        const float yawSouth = 0f;   // TODO-ORIENTASI (cek thumbnail)
        const float yawWest = 90f;

        // Segmen A: ujung di utara -> tengah ke selatan.
        int nA = Mathf.Max(1, Mathf.RoundToInt((spawnZ - beltZ) / step));
        for (int i = 0; i < nA; i++)
        {
            float z = spawnZ - step * (i + 0.5f);
            GameObject t = InstantiateFBX(i == 0 ? tileEnd : tileMid, group);
            t.name = $"ConveyorTileA_{i}";
            PlaceAt(t, beltX, z, DeckTopY + 0.03f, yawSouth);
        }
        // Belokan.
        GameObject corner = InstantiateFBX(tileCorner, group);
        corner.name = "ConveyorTile_Belok";
        PlaceAt(corner, cornerX, beltZ, DeckTopY + 0.03f, yawSouth);
        // Segmen B: tengah ke barat -> ujung (telur jatuh di dek dekat tepi).
        int nB = Mathf.Max(1, Mathf.RoundToInt((cornerX - endX) / step));
        for (int i = 0; i < nB; i++)
        {
            float x = cornerX - step * (i + 1.5f);
            GameObject t = InstantiateFBX(i == nB - 1 ? tileEnd : tileMid, group);
            t.name = $"ConveyorTileB_{i}";
            PlaceAt(t, x, beltZ, DeckTopY + 0.03f, yawWest);
        }

        GameObject eggSpawn = FindRoot("EggSpawnPoint");
        if (eggSpawn != null)
        {
            eggSpawn.transform.position = new Vector3(beltX, topY + 0.9f, spawnZ - step * 0.5f);
            eggSpawn.transform.SetParent(group, true);
        }
        Debug.Log($"[LAYOUT] Conveyor tile step={step:F2} topY={topY:F2} lenA={lenA:F2} lenB={lenB:F2}");
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------
    private static string ProjectRoot() =>
        Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

    private static string RenderDir() =>
        Path.Combine(ProjectRoot(), "TempLayoutRenders");

    private static GameObject LoadFBX(string subPath)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root3D}/{subPath}");
        if (go == null) throw new Exception("Asset tidak ditemukan: " + subPath);
        return go;
    }

    private static GameObject InstantiateFBX(GameObject prefab, Transform parent)
    {
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        return inst;
    }

    // Bounds dihitung manual dari mesh lokal x matrix transform dunia.
    // (Renderer.bounds di editor bisa basi tepat setelah transform digeser.)
    private static Bounds AggregateBounds(GameObject go)
    {
        bool first = true;
        var b = new Bounds();
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            Bounds wb = TransformBounds(mf.sharedMesh.bounds, WorldMatrix(mf.transform));
            if (first) { b = wb; first = false; }
            else b.Encapsulate(wb);
        }
        foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;
            Bounds wb = TransformBounds(smr.sharedMesh.bounds, WorldMatrix(smr.transform));
            if (first) { b = wb; first = false; }
            else b.Encapsulate(wb);
        }
        if (first) return new Bounds(go.transform.position, Vector3.zero);
        return b;
    }

    private static Matrix4x4 WorldMatrix(Transform t)
    {
        Matrix4x4 m = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
        return t.parent == null ? m : WorldMatrix(t.parent) * m;
    }

    private static Bounds TransformBounds(Bounds b, Matrix4x4 m)
    {
        Vector3 min = b.min, max = b.max;
        var result = new Bounds(m.MultiplyPoint3x4(new Vector3(min.x, min.y, min.z)), Vector3.zero);
        for (int i = 1; i < 8; i++)
        {
            var c = new Vector3(
                (i & 1) == 0 ? min.x : max.x,
                (i & 2) == 0 ? min.y : max.y,
                (i & 4) == 0 ? min.z : max.z);
            result.Encapsulate(m.MultiplyPoint3x4(c));
        }
        return result;
    }

    // Instance FBX membawa skala internal dari file (mis. 100/150/300).
    // Skala selalu DIKALIKAN terhadap skala bawaan itu, tidak pernah ditimpa.
    private static void MultiplyScale(Transform t, float factor)
    {
        t.localScale = Vector3.Scale(t.localScale, new Vector3(factor, factor, factor));
    }

    private static Vector3 MeasureSize(GameObject prefab, Vector3 scale)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.transform.localScale = Vector3.Scale(inst.transform.localScale, scale);
        Vector3 s = AggregateBounds(inst).size;
        UnityEngine.Object.DestroyImmediate(inst);
        return s;
    }

    /// <summary>Letakkan objek: tengah XZ di (cx,cz), alas renderer di baseY, menghadap yaw.
    /// Rotasi bawaan instance FBX (konversi sumbu, mis. -90° X pada ground/conveyor)
    /// dipertahankan; yaw dunia dikalikan di depannya.</summary>
    private static void PlaceAt(GameObject go, float cx, float cz, float baseY, float yawDeg, bool pitch180 = false)
    {
        Quaternion q = Quaternion.Euler(0f, yawDeg, 0f) * go.transform.rotation;
        if (pitch180) q = q * Quaternion.Euler(180f, 0f, 0f);
        go.transform.rotation = q;
        Bounds b = AggregateBounds(go);
        go.transform.position += new Vector3(cx - b.center.x, baseY - b.min.y, cz - b.center.z);
    }

    /// <summary>Geser root stasiun agar alas visualnya menyentuh baseY.</summary>
    private static void AlignVisualBaseY(GameObject stationRoot, GameObject visualRoot, float baseY)
    {
        if (visualRoot == null) return;
        Bounds b = AggregateBounds(visualRoot);
        stationRoot.transform.position += Vector3.up * (baseY - b.min.y);
    }

    private static void AddMeshBoxColliders(GameObject go)
    {
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            if (mf.GetComponent<BoxCollider>() != null) continue;
            var bc = mf.gameObject.AddComponent<BoxCollider>();
            bc.center = mf.sharedMesh.bounds.center;
            bc.size = mf.sharedMesh.bounds.size;
        }
    }

    private static void SetPadWorldPosition(string padName, Vector3 worldPos)
    {
        GameObject go = GameObject.Find(padName);
        if (go == null) { Debug.LogWarning("[LAYOUT] Pad tidak ditemukan: " + padName); return; }
        // RectTransform.position/localPosition tidak andal di batch mode (canvas
        // belum ter-update sehingga konversi anchored-nya meleset dan kembali ke
        // nilai lama saat scene di-reload). Tulis field terserialisasi langsung:
        // m_AnchoredPosition (xy) + m_LocalPosition (xyz) dari invers transform
        // canvas induk (skala canvas 0.0075 ikut terhitung).
        var rt = go.GetComponent<RectTransform>();
        Transform parent = go.transform.parent;
        Vector3 local = parent.InverseTransformPoint(worldPos);
        var so = new SerializedObject(rt);
        so.FindProperty("m_AnchoredPosition").vector2Value = new Vector2(local.x, local.y);
        so.FindProperty("m_LocalPosition").vector3Value = local;
        so.ApplyModifiedProperties();
        Debug.Log($"[LAYOUT] Pad {padName} -> world {go.transform.position} (local {local})");
    }

    private static GameObject FindRoot(string name)
    {
        foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.name == name) return go;
        return null;
    }

    private static GameObject FindRootWithComponent(string name, string typeName)
    {
        foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (go.name != name) continue;
            foreach (var c in go.GetComponents<Component>())
                if (c != null && c.GetType().Name == typeName) return go;
        }
        return GameObject.Find(name);
    }

    private static GameObject CreateLight()
    {
        var go = new GameObject("TempLight");
        var light = go.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;
        go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
        return go;
    }

    private static void RenderIso(string file, Vector3 center, float orthoSize, int w, int h)
    {
        var camGo = new GameObject("TempCam");
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = orthoSize;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 500f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.75f, 0.9f);
        camGo.transform.position = center + new Vector3(-38f, 34f, -38f);
        camGo.transform.LookAt(center, Vector3.up);

        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        var tex = new Texture2D(w, h);
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        Debug.Log("[RENDER] " + file);

        cam.targetTexture = null;
        RenderTexture.active = null;
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
        UnityEngine.Object.DestroyImmediate(camGo);
    }
}
