# POP & PANIC — Game Battle Bom 3D

Project Roll a Ball (Grafika Komputer) yang terinspirasi dari Bomberman 3D, dibuat dengan Unity.

## Anggota Kelompok “pencari duit”

| Nama | NRP |
|---|---|
| I Made Ryan Darmajaya | 5025241158 |
| Muh. Aqil Alqadri Syahid | 5025241161 |
| Hosea Felix Sanjaya | 5025241177 |

## Tautan

- [Slide presentasi](https://canva.link/k9ty5qnxcvopy4f)
- [Video demonstrasi](https://youtu.be/WT8KC6IzokU)

## Tentang Game

Pemain bertarung di arena grid 15 × 13 dengan menaruh bom untuk menghancurkan peti dan mengalahkan lawan. Karakter yang terakhir bertahan menang.

## Fitur

- Dua mode: 1 pemain (vs bot) dan 2 pemain (satu keyboard)
- Susunan peti diacak setiap pertandingan
- Ledakan berantai antarbom
- Bot yang menghindari ledakan, menaruh bom, mengambil power-up, dan mencari jalur dengan BFS (Breadth-First Search)
- Dua tampilan kamera: perspektif miring (dapat di-zoom) dan dari atas
- Menu utama, panduan bermain, menu jeda, HUD, musik, dan efek suara

## Kontrol

| Aksi | Player 1 | Player 2 |
|---|---|---|
| Bergerak | W A S D | Tombol panah |
| Taruh bom | Space | Enter |

Umum: **Scroll** untuk zoom, **C** untuk ganti kamera, **Esc** untuk jeda.

## Aturan

- Bom meledak setelah 3 detik dan apinya menyebar ke 4 arah.
- Tembok batu tidak bisa hancur. Peti kayu bisa hancur dan kadang menjatuhkan power-up.
- Terkena api berarti kalah (1 nyawa).
- Waktu pertandingan 3 menit. Jika habis dan lebih dari satu karakter masih hidup, hasilnya seri.

## Power-up

| Power-up | Efek |
|---|---|
| Bom | Jumlah bom aktif +1 (maksimal 8) |
| Api | Jangkauan ledakan +1 petak (maksimal 8) |
| Sepatu | Kecepatan bergerak bertambah (sampai batas tertentu) |

## Cara Menjalankan

Kebutuhan: [Git](https://git-scm.com/) (dengan [Git LFS](https://git-lfs.com/), sudah termasuk di Git for Windows) dan Unity Hub dengan **Unity 6000.6.7f1**.

1. Clone repository:

   ```bash
   git clone https://github.com/arkananta47/FP-Grafika-Komputer---Bomberman-3D.git
   ```

2. Buka **Unity Hub**, pilih **Add** → **Add project from disk**.
3. Pilih folder `FP-Grafika-Komputer---Bomberman-3D` di tempat repository tadi di-clone.
4. Buka project, tunggu impor selesai, buka `Assets/Scenes/MainMenu.unity`, lalu tekan **Play**.

## Struktur Folder

```
Assets/
├── Scenes/        MainMenu dan Game
├── Scripts/
│   ├── Core/      arena, karakter, bom, power-up, bot, kamera
│   ├── UI/        menu, HUD, layar akhir
│   ├── Audio/     pengelola musik dan efek suara
│   └── Editor/    Play selalu mulai dari menu utama
├── Prefabs/
├── Models/
├── Textures/
└── Audio/
```
