<p align="center">
  <img src="docs/icon.png" width="96" alt="Ikon Senja Shell">
</p>

<h1 align="center">Senja Shell</h1>

<p align="center">Menu bar, dock, dan papan desktop bergaya macOS untuk Windows.</p>

<p align="center">
  <a href="https://github.com/farhanfdlhq/senja-shell/releases/latest/download/SenjaShell.exe"><b>⬇ Download untuk Windows</b></a>
  &nbsp;·&nbsp; 1 file, 270 KB
  &nbsp;·&nbsp; <a href="https://farhanfdlhq.github.io/senja-shell/id/">Situs web</a>
</p>

<p align="center"><a href="README.md">English</a> · <b>Bahasa Indonesia</b></p>

![Senja Shell tema Senja kaca: menu bar, papan desktop berisi monitor sistem, sticky note, kalender dan agenda, dan dock](docs/board-senja.jpg)

## Fitur

- **Menu bar**: aplikasi aktif, Wi-Fi, kecerahan, volume, baterai, jam. Scroll di ikon volume atau kecerahan untuk mengatur.
- **Dock**: ikon membesar saat disorot, titik untuk aplikasi yang terbuka, sembunyi otomatis. Klik kanan ikon untuk menutup atau End task aplikasi yang hang.
- **Pratinjau jendela** saat ikon dock disorot.
- **Papan desktop**: monitor sistem, sticky note, kalender dan agenda. Dua tema: Senja kaca dan Cozy.
- **Pengaturan**: isi dock, tampilan, widget papan, bahasa, jalan saat Windows mulai.
- **Dua bahasa**: Indonesia dan English, otomatis mengikuti bahasa atau lokasi Windows.

Taskbar Windows disembunyikan selama Senja Shell berjalan dan kembali saat ditutup. Senja Shell juga membuat folder *Senja Shell* di Start menu.

![Tema Cozy](docs/board-cozy.jpg)

<p align="center">
  <img src="docs/preview.jpg" width="640" alt="Pratinjau jendela saat ikon dock disorot">
</p>

![Pengaturan: tab Konfigurasi dan Log versi](docs/settings.png)

## Install

1. [Download `SenjaShell.exe`](https://github.com/farhanfdlhq/senja-shell/releases/latest/download/SenjaShell.exe) lalu pindahkan ke folder sendiri, misalnya `Documents\SenjaShell`. Jangan jalankan dari Downloads: file lain di sana bisa ikut termuat.
2. Jalankan. Bila muncul *Windows protected your PC*, klik **More info** → **Run anyway**.

Untuk Windows 11 (Windows 10 versi 1903 ke atas belum diuji). Senja Shell hanya terhubung ke internet saat kamu menekan *Periksa update*, dan tidak mengirim data pribadi.

**Update:** Pengaturan → *Tentang* → *Periksa update* (mulai v1.1.0). Di versi lama: *Keluar* dari Senja Shell, ganti `SenjaShell.exe` dengan versi baru, lalu jalankan.

## Pemakaian

- **Pengaturan:** klik kanan logo di menu bar atau tombol Start di dock → *Pengaturan Senja Shell*.
- **Bahasa:** Pengaturan → *Umum* → *Bahasa*.
- **Keluar:** menu yang sama → *Keluar*.
- **Darurat:** bila taskbar Windows tidak kembali, cari *Pulihkan Taskbar* di Start menu.
- **Uninstall:** Pengaturan → *Tentang* → *Uninstall Senja Shell*.

Saat idle: CPU sekitar 0,02%, RAM sekitar 20 MB.

## Batasan

- Hanya monitor utama.

## Keaslian unduhan

`SenjaShell.exe` belum bertanda tangan digital. Mulai v1.0.1, exe rilis dibangun oleh GitHub Actions langsung dari kode di repo ini, disertai bukti build dari GitHub. Untuk memeriksanya:

```
gh attestation verify SenjaShell.exe -R farhanfdlhq/senja-shell
```

## Lisensi

MIT
