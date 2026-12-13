using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pemasangan satu klik untuk sistem upgrade conveyor jagung -> ayam.
///
/// Yang dilakukan:
/// 1. Menambah komponen <see cref="ConveyorUpgrade"/> ke "Spawner jagung".
/// 2. Membuat objek "Upgrade Convenyor Zone" berisi <see cref="UpgradeZone"/>
///    yang menargetkan ConveyorUpgrade tersebut.
/// 3. Mengarahkan pad UI "Upgrade Convenyor" ke zone baru itu (sebelumnya
///    pad tersebut masih memakai zone upgrade jagung).
///
/// Jalankan dari menu: EggTycoon > Setup Conveyor Jagung ke Ayam.
/// </summary>
public static class ConveyorUpgradeSetup
{
    private const string ZoneObjectName = "Upgrade Convenyor Zone";
    private const string TileAssetPath =
        "Assets/Resources/3D/Convenyor/Convenyor Tengah.fbx";

    [MenuItem("EggTycoon/Setup Conveyor Jagung ke Ayam")]
    public static void Setup()
    {
        if (Application.isPlaying)
        {
            Debug.LogWarning("[CONVEYOR] Hentikan Play Mode dulu sebelum setup.");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();

        GameObject spawner = GameObject.Find("Spawner jagung");
        GameObject ayam = GameObject.Find("Ayam");
        GameObject pad = GameObject.Find("Upgrade Convenyor");

        if (spawner == null || ayam == null || pad == null)
        {
            Debug.LogError(
                "[CONVEYOR] Objek 'Spawner jagung', 'Ayam', atau 'Upgrade Convenyor' " +
                "tidak ditemukan. Buka scene GamePlay terlebih dahulu.");
            return;
        }

        ChickenUpgrade chickenUpgrade = ayam.GetComponent<ChickenUpgrade>();
        CornField cornField = spawner.GetComponent<CornField>();
        UpgradeZoneUI padUI = pad.GetComponent<UpgradeZoneUI>();
        RectTransform padRect = pad.GetComponent<RectTransform>();

        if (chickenUpgrade == null || cornField == null || padUI == null || padRect == null)
        {
            Debug.LogError(
                "[CONVEYOR] Komponen pendukung tidak lengkap. Pastikan 'Ayam' punya " +
                "ChickenUpgrade dan pad 'Upgrade Convenyor' punya UpgradeZoneUI.");
            return;
        }

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Setup Conveyor Jagung ke Ayam");

        // 1) ConveyorUpgrade pada Spawner jagung.
        ConveyorUpgrade conveyor = spawner.GetComponent<ConveyorUpgrade>();

        if (conveyor == null)
            conveyor = Undo.AddComponent<ConveyorUpgrade>(spawner);

        SetObject(conveyor, "chickenUpgrade", chickenUpgrade);
        SetObject(conveyor, "cornField", cornField);
        SetObject(conveyor, "upgradePad", padRect);
        // Nilai tuning lama (0.5 / 2.5) dimigrasi ke default baru yang lebih ramai.
        SetFloatIfEqual(conveyor, "feedInterval", 0.25f, 0.5f);
        SetFloatIfEqual(conveyor, "cornSpeed", 4.5f, 2.5f);
        // Titik awal = tumpukan jagung yang asli. Referensi lama ke objek
        // "CornPile" (posisinya sudah basi) ikut diperbaiki saat setup diulang.
        SetObjectIfNullOrNamed(conveyor, "startPoint", cornField.PileAnchor, "CornPile");
        SetObjectIfNull(conveyor, "tilePrefab",
            AssetDatabase.LoadAssetAtPath<GameObject>(TileAssetPath));

        // 2) Zone baru untuk pad Upgrade Convenyor.
        GameObject zoneObject = GameObject.Find(ZoneObjectName);

        if (zoneObject == null)
        {
            zoneObject = new GameObject(ZoneObjectName);
            Undo.RegisterCreatedObjectUndo(zoneObject, "Buat Upgrade Convenyor Zone");
            zoneObject.transform.SetParent(spawner.transform, false);
        }

        UpgradeZone zone = zoneObject.GetComponent<UpgradeZone>();

        if (zone == null)
            zone = Undo.AddComponent<UpgradeZone>(zoneObject);

        SetObject(zone, "upgradeTarget", conveyor);
        SetObject(zone, "zoneCenter", padRect);
        SetFloat(zone, "radius", 1.65f);

        // 3) UI pad diarahkan ke zone baru.
        SetObject(padUI, "zone", zone);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Selection.activeGameObject = spawner;

        Debug.Log(
            "[CONVEYOR] Setup selesai. ConveyorUpgrade terpasang di 'Spawner jagung', " +
            "zone baru menargetkan pad 'Upgrade Convenyor'. Tekan Play untuk mencoba.",
            spawner);
    }

    private static void SetObject(Object target, string propertyName, Object value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);

        if (property == null)
        {
            Debug.LogError(
                $"[CONVEYOR] Properti '{propertyName}' tidak ditemukan di {target}.");
            return;
        }

        property.objectReferenceValue = value;
        serialized.ApplyModifiedProperties();
    }

    private static void SetObjectIfNull(Object target, string propertyName, Object value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);

        if (property == null) return;
        if (property.objectReferenceValue != null) return;

        property.objectReferenceValue = value;
        serialized.ApplyModifiedProperties();
    }

    /// <summary>Isi properti bila kosong ATAU masih menunjuk objek lama bernama staleName.</summary>
    private static void SetObjectIfNullOrNamed(
        Object target, string propertyName, Object value, string staleName)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);

        if (property == null) return;

        Object current = property.objectReferenceValue;
        bool stale = current == null || current.name == staleName;

        if (!stale) return;

        property.objectReferenceValue = value;
        serialized.ApplyModifiedProperties();
    }

    private static void SetFloat(Object target, string propertyName, float value)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);

        if (property == null)
        {
            Debug.LogError(
                $"[CONVEYOR] Properti '{propertyName}' tidak ditemukan di {target}.");
            return;
        }

        property.floatValue = value;
        serialized.ApplyModifiedProperties();
    }

    /// <summary>Ganti nilai hanya bila masih sama dengan nilai lama (belum diubah user).</summary>
    private static void SetFloatIfEqual(
        Object target, string propertyName, float value, float expectedCurrent)
    {
        SerializedObject serialized = new SerializedObject(target);
        SerializedProperty property = serialized.FindProperty(propertyName);

        if (property == null) return;
        if (!Mathf.Approximately(property.floatValue, expectedCurrent)) return;

        property.floatValue = value;
        serialized.ApplyModifiedProperties();
    }
}
