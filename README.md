<p align="center">
  <img src="docs/icon.png" width="96" alt="Ikon Senja Shell">
</p>

<h1 align="center">Senja Shell</h1>

<p align="center">Menu bar, dock, dan widget desktop bergaya macOS untuk Windows 11.<br>Satu file program kecil, tanpa aplikasi pihak ketiga.</p>

![Desktop dengan Senja Shell: menu bar di atas, dashboard di kiri, dock di bawah](docs/desktop.jpg)

> Versi 0.4.0 (beta). Baru diuji di Windows 11 25H2, satu monitor, skala 125%. Riwayat perubahan ada di [CHANGELOG.md](CHANGELOG.md).

## Isi

- **Menu bar** di atas layar: nama aplikasi aktif, Wi-Fi, volume, baterai, jam. Memesan ruang layar seperti taskbar, jadi jendela yang dimaksimalkan tidak menutupinya.
- **Dock** di bawah: ikon membesar saat disorot, titik untuk aplikasi yang terbuka, sembunyi otomatis saat tertutup jendela. Tiap akun Chrome/Edge punya ikon sendiri. Klik kanan ikon untuk menutup atau menutup paksa (End task) aplikasi yang hang.
- **Pratinjau jendela** saat ikon dock disorot, seperti taskbar Windows. Klik untuk membuka, × untuk menutup.
- **Papan desktop**: monitor sistem, sticky note, serta kalender dan agenda (ketik `09:00 rapat` untuk agenda berjam). Dua tema (Senja kaca dan Cozy), tiap widget bisa dimatikan. Bisa diketik, tapi tetap di belakang jendela aplikasi. Muncul seketika saat `Win + D`.
- **Pengaturan**: atur isi dan urutan dock, ukuran ikon, efek membesar, sembunyi otomatis, tema dan widget papan, dan jalan saat Windows mulai.

<p align="center">
  <img src="docs/preview.jpg" width="560" alt="Pratinjau jendela saat ikon dock disorot">
  <img src="docs/settings.png" width="300" alt="Jendela Pengaturan Senja Shell">
</p>

Taskbar Windows disembunyikan selama Senja Shell berjalan dan muncul lagi saat program ditutup.

## Pemakaian sumber daya

Saat idle: CPU sekitar 0,02% (papan tertutup jendela atau dimatikan); RAM sekitar 20 MB. Program hanya bekerja saat Windows memberi tahu ada perubahan (jendela dibuka/ditutup, fokus pindah, volume berubah), tidak memeriksa terus-menerus.

## Build

Butuh .NET Framework 4.8, sudah bawaan Windows 10 (1903+) dan Windows 11. Tidak perlu install apa pun.

```
build.cmd
```

Hasilnya `SenjaShell.exe`. Cek cepat: `SenjaShell.exe --self-test` (exit code 0 = lulus).

## Menjalankan

Jalankan `SenjaShell.exe`.

- **Pengaturan:** klik kanan logo Windows di menu bar atau tombol Start (paling kiri) di dock → *Pengaturan Senja Shell*. Bisa juga dicari di Windows Search.
- **Atur isi dock:** lewat Pengaturan, atau klik kanan ikon di dock → *Sematkan* / *Lepas*. Saat pertama jalan, isinya diambil dari aplikasi yang disematkan di taskbar Windows.
- **Keluar:** dari menu yang sama → *Keluar*.
- **Darurat:** kalau taskbar Windows tidak kembali (misalnya Senja Shell dimatikan paksa), cari *Pulihkan Taskbar* di Start menu, atau jalankan `Pulihkan-Taskbar.cmd`.

## Batasan saat ini

- Hanya monitor utama.
- Teks antarmuka masih berbahasa Indonesia.
- Tombol media di pratinjau (seperti putar/jeda Spotify di taskbar Windows) belum didukung.

## Lisensi

MIT
