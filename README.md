<p align="center">
  <img src="docs/icon.png" width="96" alt="Ikon Senja Shell">
</p>

<h1 align="center">Senja Shell</h1>

<p align="center">Menu bar, dock, dan papan desktop bergaya macOS untuk Windows 11.<br>Satu file program kecil, tanpa aplikasi pihak ketiga.</p>

<p align="center">
  <a href="https://github.com/farhanfdlhq/senja-shell/releases/download/v0.5.0/SenjaShell.exe"><b>⬇ Download untuk Windows</b></a>
  &nbsp;·&nbsp; v0.5.0 beta &nbsp;·&nbsp; 1 file, ±230 KB
</p>

![Senja Shell tema Senja kaca: menu bar di atas, papan desktop berisi monitor sistem, sticky note, kalender dan agenda, dock di bawah](docs/board-senja.jpg)

> Versi 0.5.0 (beta). Baru diuji di Windows 11 25H2, satu monitor, skala 125%. Riwayat perubahan ada di [CHANGELOG.md](CHANGELOG.md).

## Isi

- **Menu bar** di atas layar: nama aplikasi aktif, Wi-Fi, volume, baterai, jam. Memesan ruang layar seperti taskbar, jadi jendela yang dimaksimalkan tidak menutupinya.
- **Dock** di bawah: ikon membesar saat disorot, titik untuk aplikasi yang terbuka, sembunyi otomatis saat tertutup jendela, mengecil sendiri bila aplikasinya banyak. Tiap akun Chrome/Edge punya ikon sendiri. Klik kanan ikon untuk menutup atau menutup paksa (End task) aplikasi yang hang.
- **Pratinjau jendela** saat ikon dock disorot, seperti taskbar Windows. Klik untuk membuka, × untuk menutup.
- **Papan desktop**: monitor sistem, sticky note (klik kanan untuk ganti warna), serta kalender dan agenda (ketik `09:00 rapat` untuk agenda berjam). Bisa diketik, tapi tetap di belakang jendela aplikasi. Muncul seketika saat `Win + D`.
- **Dua tema papan**: Senja kaca (wallpaper + kartu kaca) dan Cozy (pegboard, kartu kertas, sticky bertulisan tangan). Tiap widget bisa dimatikan.
- **Pengaturan**: isi dan urutan dock, ukuran ikon, efek membesar, sembunyi otomatis, tema dan widget papan, jalan saat Windows mulai, riwayat versi, dan uninstall.

![Tema Cozy](docs/board-cozy.jpg)

<p align="center">
  <img src="docs/preview.jpg" width="560" alt="Pratinjau jendela saat ikon dock disorot">
  <img src="docs/settings.png" width="300" alt="Jendela Pengaturan Senja Shell">
</p>

Taskbar Windows disembunyikan selama Senja Shell berjalan dan muncul lagi saat program ditutup.

## Install

1. [Download `SenjaShell.exe`](https://github.com/farhanfdlhq/senja-shell/releases/download/v0.5.0/SenjaShell.exe) dan simpan di folder tetap, misalnya `Documents\SenjaShell`.
2. Jalankan. Karena belum bertanda tangan digital, Windows bisa menampilkan *"Windows protected your PC"*: klik **More info** → **Run anyway**.
3. Supaya ikut jalan saat Windows mulai: buka Pengaturan, centang *Jalankan Senja Shell saat Windows mulai*.

Butuh Windows 10 (1903+) atau Windows 11. .NET Framework 4.8 yang dibutuhkan sudah bawaan Windows. Tidak ada yang dikirim ke internet.

## Menjalankan

- **Pengaturan:** klik kanan logo Windows di menu bar atau tombol Start (paling kiri) di dock → *Pengaturan Senja Shell*. Bisa juga dicari di Windows Search.
- **Atur isi dock:** lewat Pengaturan, atau klik kanan ikon di dock → *Sematkan* / *Lepas*. Saat pertama jalan, isinya diambil dari aplikasi yang disematkan di taskbar Windows.
- **Keluar:** dari menu yang sama → *Keluar*.
- **Darurat:** kalau taskbar Windows tidak kembali (misalnya Senja Shell dimatikan paksa), cari *Pulihkan Taskbar* di Start menu, atau jalankan `SenjaShell.exe --restore-taskbar`.

## Uninstall

Pengaturan → bagian *Tentang* → **Uninstall Senja Shell**. Senja Shell ditutup, taskbar Windows kembali, lalu autostart, shortcut Start menu, dan `SenjaShell.exe` dihapus. Kamu akan ditanya apakah catatan, agenda, dan pengaturan (`%APPDATA%\SenjaShell`) ikut dihapus atau disimpan.

## Pemakaian sumber daya

Saat idle: CPU sekitar 0,01–0,05%, RAM sekitar 20 MB. Program hanya bekerja saat Windows memberi tahu ada perubahan (jendela dibuka/ditutup, fokus pindah, volume berubah), tidak memeriksa terus-menerus.

## Build dari kode

Tidak perlu install apa pun; compiler .NET Framework sudah bawaan Windows.

```
build.cmd
```

Hasilnya `SenjaShell.exe`. Cek cepat: `SenjaShell.exe --self-test` (exit code 0 = lulus).

## Batasan saat ini

- Hanya monitor utama.
- Teks antarmuka masih berbahasa Indonesia.
- Tombol media di pratinjau (seperti putar/jeda Spotify di taskbar Windows) belum didukung.

## Lisensi

MIT
