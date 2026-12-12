# EggTycoon — Dokumen Mekanik (MVP)

Versi: 0.2 · Loop inti: **Jagung → Ayam → Telur → Kemasan → Jual → Uang → Upgrade**

- Kamera: third person, sudut tetap bergaya isometrik
- Visual: 3D low poly
- UI: ditunda dulu (feedback in-world)
- Offline progress: tidak ada

---

## 1. Ringkasan

Satu scene, satu loop produksi bertingkat, dengan pemain yang **berjalan dan menggendong**
barang. Pemain memindahkan resource antar stasiun secara manual: panen jagung, isi tempat
makan ayam, ambil telur, taruh di meja kemasan, ambil paket, jual. Uang dipakai untuk
upgrade yang mempercepat atau mengotomasi rantai produksi. Upgrade **terbatas**; ketika
semua upgrade maksimal, tidak ada lagi yang bisa di-upgrade (endgame).

```
[Kebun Jagung] --gendong--> [Tempat Makan] --> [Kandang Ayam] --telur--> [Meja Kemasan] --paket--> [Titik Jual] --uang--> [Upgrade]
                        ^                         |                                                              |
                        +----------------- conveyor (upgrade) --------------------------------------------------+
```

---

## 2. Resource & Penyimpanan

| ID | Nama | Disimpan di | Dipakai |
|---|---|---|---|
| `corn` | Jagung | tumpukan kebun, tempat makan kandang, gendongan | Pakan ayam |
| `egg` | Telur | buffer kandang, gendongan | Bahan kemasan |
| `egg_pack` | Telur Kemasan | buffer meja kemasan, gendongan | Dijual |
| `money` | Uang | global (hanya angka) | Upgrade |

Aturan:
- Item tidak memakai wallet global: item ada **di dunia** (buffer stasiun atau gendongan pemain).
- Uang satu-satunya resource global.
- Setiap buffer punya kapasitas. Jika penuh → stasiun berhenti produksi.

---

## 3. Sistem Gendong (Carry)

- Kapasitas **10 item**.
- **Hanya satu jenis item** dalam satu waktu. Untuk membawa jenis lain, taruh/jual dulu isinya.
- **Ambil otomatis**: saat pemain mendekati tumpukan item, item otomatis masuk gendongan
  selama kapasitas masih ada. Jika pemain pergi, pengambilan berhenti.
- **Taruh otomatis**: saat pemain mendekati stasiun tujuan, item dipindahkan ke buffer
  stasiun selama masih ada ruang.
- Visual: item bertumpuk di tangan/punggung karakter (3D low poly).
- Bisa di-upgrade (usulan): kapasitas gendong dan kecepatan jalan.

---

## 4. Stasiun Produksi

### 4.1 Kebun Jagung (Corn Field)
- Jagung dijatuhkan dengan **fisika** dan menumpuk tidak beraturan di tray (gaya Township).
- Sementara ini **tanpa batas jumlah tumpukan** (limit menyusul nanti).
- Pemain memanen (mengambil) jagung sesuai kapasitas gendong, bertahap per butir.
- Upgrade: kecepatan tumbuh, jumlah jagung per jatuh, jumlah plot.

### 4.2 Kandang Ayam (Chicken Coop)
- Punya **tempat makan** (feeder), kapasitas awal 20.
- Tahap awal: pemain **mengisi tempat makan manual** dengan jagung sampai penuh.
- Ayam makan otomatis dari tempat makan: 1 jagung → 1 telur per 12 detik per ayam.
- Telur menumpuk di buffer kandang (kapasitas 15); pemain mengambilnya.
- Tempat makan kosong → produksi berhenti (`BLOCKED_INPUT`). Telur penuh → berhenti (`BLOCKED_OUTPUT`).
- Upgrade: tambah ayam, kecepatan produksi, kapasitas telur, kapasitas tempat makan.
- Upgrade khusus: **Conveyor Jagung** → jagung dialirkan otomatis dari kebun ke tempat makan,
  pemain tidak perlu mengisi manual lagi. Saat ini hanya untuk jagung.

### 4.3 Meja Kemasan (Packaging Station)
- Pemain menaruh telur ke buffer input.
- 3 telur → 1 paket, durasi 6 detik.
- Paket menumpuk di buffer output (kapasitas 15); pemain mengambilnya.
- Upgrade: kecepatan kemasan, kapasitas.

### 4.4 Titik Jual (Sell Point)
- Pembeli datang dan mengantre (maksimal 3 orang). Setiap pembeli punya pesanan acak 1–3 kemasan.
- Pemain menyerahkan kemasan dari gendongan ke pembeli paling depan. Pembeli baru membayar
  setelah pesanannya terpenuhi, lalu pergi dan pembeli berikutnya dilayani.
- Pembayaran: 12 uang per kemasan (**harga statis**), muncul sebagai uang fisik di sisi meja.
- Pembeli tampil sebagai NPC kotak (placeholder seperti karakter pemain) yang datang
  dari belakang antrean, berbaris di titik tunggu, lalu pergi setelah membayar.
- Tanpa pembeli, kemasan tidak terjual (tetap di gendongan pemain).
- Sementara UI belum ada, kejadian pembeli (datang, menerima kemasan, membayar, pergi)
  ditampilkan lewat debug log.
- Upgrade: harga jual.

### 4.5 Papan Upgrade (Upgrade Board)
- Objek interaktif di dunia. Selama UI belum ada, bisa berupa board dengan teks world-space
  atau beberapa objek upgrade fisik.

### 4.6 State machine stasiun produksi

```
IDLE ──(input cukup & output belum penuh)──> PRODUCING ──(progress >= durasi)──> HASIL ──> IDLE
  │                                              │
  └──(input kurang)──> BLOCKED_INPUT              └──(output penuh)──> BLOCKED_OUTPUT
```

- `progress += dt × speedMultiplier` selama `PRODUCING`.
- Saat `progress ≥ duration`: konsumsi input, tambah output, reset progress.
- Progress tidak hilang saat `BLOCKED_*`.

---

## 5. Ekonomi & Balancing Awal

| Parameter | Nilai awal |
|---|---|
| Jagung / 3 detik | 1 |
| Ayam | 2 |
| Telur per ayam | 1 / 12 detik |
| Jagung per telur | 1 |
| Telur per paket | 3 |
| Durasi kemasan | 6 detik |
| Harga paket | 12 uang |
| Kapasitas gendong | 10 |
| Kapasitas tempat makan | 20 |

Estimasi produksi murni:
- 2 ayam → 1 telur / 6 detik → 1 paket / 18 detik → **≈ 0,67 uang/detik**.

Catatan balancing:
- Tanpa offline progress dan dengan sistem gendong, **pemain adalah bottleneck awal**
  (waktu jalan bolak-balik). Upgrade pertama harus terasa dalam ±2 menit.
- Biaya upgrade tumbuh ±1,6×; efek ±10–20% per level.
- Rasio value: 1 paket (3 telur) harus lebih untung daripada menjual telur mentah.

---

## 6. Upgrade (Terbatas)

Semua upgrade punya `maxLevel`. Ketika semua maksimal → **endgame** (tidak ada lagi yang bisa dibeli).

| ID | Nama | Target | Efek per level | Biaya dasar | Growth | Max level |
|---|---|---|---|---|---|---|
| `coop_chicken` | Tambah Ayam | Kandang | +1 ayam | 50 | 1,7× | 10 |
| `coop_speed` | Kecepatan Telur | Kandang | −10% durasi | 75 | 1,6× | 5 |
| `coop_capacity` | Kapasitas Telur | Kandang | +10 kapasitas | 40 | 1,5× | 5 |
| `feeder_capacity` | Kapasitas Tempat Makan | Kandang | +10 | 40 | 1,5× | 5 |
| `conveyor` | Conveyor Jagung | Kandang | unlock auto-feed | 500 | — | 1 |
| `pack_speed` | Kecepatan Kemasan | Kemasan | −10% durasi | 60 | 1,6× | 5 |
| `pack_capacity` | Kapasitas Paket | Kemasan | +10 | 50 | 1,5× | 5 |
| `sell_price` | Harga Jual | Titik Jual | +2 uang | 100 | 1,7× | 10 |
| `corn_speed` | Kecepatan Jagung | Kebun | −10% durasi | 40 | 1,6× | 5 |
| `corn_plot` | Tambah Plot | Kebun | +1 plot | 80 | 1,8× | 4 |
| `carry_capacity` | Kapasitas Gendong | Pemain | +5 item | 60 | 1,6× | 4 |
| `walk_speed` | Kecepatan Jalan | Pemain | +10% | 70 | 1,6× | 5 |

Rumus:
- `cost(level) = baseCost × growth^level` (dibulatkan)
- `duration = baseDuration × 0,9^level` (minimum 1 detik)

---

## 7. Save / Load (Tanpa Offline Progress)

- Format JSON di `Application.persistentDataPath`.
- Yang disimpan: buffer stasiun, isi tempat makan, progress produksi, level upgrade,
  isi gendongan, uang.
- Saat game dibuka, state dimuat apa adanya. **Tidak ada simulasi waktu pergi.**

---

## 8. Feedback In-World (Tanpa UI)

- Bar progress kecil di atas stasiun (world-space).
- Isi tempat makan dan tumpukan terlihat secara visual (jagung bertumpuk, telur di kandang).
- Floating text: `+1 telur`, `+12 uang`.
- Highlight objek saat dalam jangkauan interaksi.
- Indikator `PENUH` / `BUTUH JAGUNG`.
- Panel UI penuh menyusul di versi berikutnya.

---

## 9. Kamera & Kontrol

- **Target platform: mobile (HP), layar portrait (vertikal).**
- **Third person dengan sudut tetap** mengikuti pemain (rasa isometrik). Opsi: kamera
  orthographic untuk look isometrik murni.
- Gerak desktop: WASD / panah / left stick.
- Gerak mobile: **floating joystick** (sentuh & geser di mana saja). Mouse drag dipakai saat testing di editor.
- Ambil & taruh otomatis saat dalam jangkauan (tanpa tombol).
- Karakter sementara: **cube simetris** (mis. 1×1×1) sebagai placeholder, bukan balok panjang.

### 9.1 Layout Scene (mengikuti Township)

Area total ±40×30 m, datar, low poly. Prinsip Township yang dipakai: area produksi
(kebun & kandang) di pinggir, pengolahan di tengah, titik jual menghadap jalan masuk,
semua stasiun berdekatan agar loop jalan terasa cepat.

```
N
↑
+------------------------------------------+
|                                          |
|  [Kebun Jagung]        [Meja Kemasan]    |
|    12×8 m                 5×5 m          |
|                                          |
|  [Kandang Ayam]        [Titik Jual]      |
|    10×8 m                 5×5 m          |
|                                          |
|            [Papan Upgrade]               |
|               2×2 m                      |
|                                          |
|            (Spawn Pemain)                |
|                                          |
+------------------------------------------+
          jalan masuk dari selatan
```

Jarak & estimasi jalan (kecepatan dasar 3 m/detik):
- Spawn → papan upgrade: ±3 m (1 detik)
- Papan upgrade → kebun: ±10 m (3 detik)
- Kebun → kandang: ±6 m (2 detik), berdampingan
- Kandang → meja kemasan: ±8 m (3 detik)
- Meja kemasan → titik jual: ±6 m (2 detik)
- Titik jual → kebun (loop balik): ±14 m (5 detik)

Detail per stasiun:
- **Kebun**: beberapa plot jagung + tumpukan hasil di pinggir plot.
- **Kandang**: tempat makan dan buffer telur dekat pintu masuk.
- **Meja Kemasan**: buffer input telur & output paket di sisi yang menghadap jalur.
- **Titik Jual**: counter dengan tumpukan paket, menghadap jalan masuk.

---

## 10. Data Model (Unity)

```csharp
[Serializable]
public class GameData
{
    public int money;
    public CarrySave carry;              // itemId, count
    public List<StationSave> stations;    // id, progress, outputBuffer, feederStock, level
    public List<UpgradeSave> upgrades;    // id, level
}

[CreateAssetMenu]
public class ResourceDefinition : ScriptableObject
{
    public string id;            // "corn", "egg", "egg_pack", "money"
    public string displayName;
    public Sprite icon;
    public int baseCapacity;
}

[CreateAssetMenu]
public class StationConfig : ScriptableObject
{
    public string id;            // "field", "coop", "packaging", "sell"
    public float baseDuration;   // detik per siklus
    public RecipeInput[] inputs;
    public RecipeOutput[] outputs;
    public int baseCapacity;
    public int feederCapacity;   // khusus kandang
}

[CreateAssetMenu]
public class UpgradeDefinition : ScriptableObject
{
    public string id;
    public string targetId;      // stasiun atau "player"
    public UpgradeType type;     // Worker, Speed, Capacity, Price, Unlock
    public float valuePerLevel;
    public int baseCost;
    public float costGrowth;
    public int maxLevel;
}
```

Runtime minimal:
- `GameManager` — tick & load/save.
- `PlayerController` — gerak karakter.
- `CarrySystem` — kapasitas, jenis item, ambil/taruh.
- `InteractionSystem` — deteksi stasiun terdekat.
- `StationController` — progress, state machine, buffer.
- `UpgradeManager` — level upgrade & modifier.
- `SaveSystem` — JSON.

---

## 11. MVP Scope & Milestone

**MVP (wajib):**
- [ ] Karakter 3D + kamera sudut tetap
- [ ] Sistem gendong (10 item, satu jenis)
- [ ] Kebun jagung
- [ ] Kandang ayam + tempat makan manual
- [ ] Meja kemasan
- [ ] Titik jual
- [ ] Papan upgrade + 12 upgrade terbatas
- [ ] Save/load (tanpa offline)
- [ ] Feedback in-world

**Backlog:**
- Conveyor & otomasi lain
- UI panel
- Order/misi harian
- Prestige
- Art polish & audio

**Milestone pengerjaan:**
1. Player + kamera + interaksi.
2. Kebun + gendong.
3. Kandang + tempat makan.
4. Kemasan + jual + uang.
5. Upgrade.
6. Save/load.
7. Polish in-world.

---

## 12. Keputusan & Pertanyaan Tersisa

**Sudah diputuskan:**
- Gendong 10 item, tidak bisa campur jenis.
- Ambil item otomatis saat pemain mendekat (selama kapasitas tersedia); berhenti jika pemain pergi.
- Taruh barang otomatis saat dekat stasiun.
- Tempat makan ayam diisi manual; conveyor lewat upgrade (saat ini hanya jagung).
- Kapasitas gendong & kecepatan jalan bisa di-upgrade.
- Third person sudut tetap, 3D low poly.
- Karakter sementara: cube simetris (placeholder).
- Layout scene mengikuti gaya Township (lihat 9.1).
- Tanpa offline progress, tanpa UI dulu.
- Upgrade terbatas; semua maksimal = endgame.
- Harga jual statis.
- Sandbox tanpa target akhir.

**Belum diputuskan:** tidak ada untuk MVP.
