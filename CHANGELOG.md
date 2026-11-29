# Riwayat perubahan

Format mengikuti [Keep a Changelog](https://keepachangelog.com/id-ID/1.1.0/), nomor versi mengikuti [SemVer](https://semver.org/lang/id/).

## [0.5.1] - 2026-11-29

### Diperbaiki
- Ikon aplikasi yang exe-nya hanya punya ikon kecil (misalnya Laragon) tidak lagi tampil kecil di dalam kotak di dock dan Pengaturan.

## [0.5.0] - 2026-11-29

### Ditambahkan
- Tombol **Uninstall Senja Shell** di Pengaturan (bagian Tentang): menutup Senja Shell, mengembalikan taskbar Windows, menghapus autostart, shortcut Start menu, dan `SenjaShell.exe`. Catatan, agenda, dan pengaturan boleh disimpan atau ikut dihapus.

### Diperbaiki
- Aplikasi tanpa installer yang tercatat dengan path exe langsung (misalnya Laragon) kini muncul di daftar "Tambah aplikasi".

## [0.4.0] - 2026-11-29

Hasil audit keamanan, bug, dan performa.

### Ditambahkan
- Batas isi: sticky note maksimal 120 karakter dan 12 catatan, agenda 80 karakter, pencarian aplikasi 40 karakter.
- Start menu > Senja Shell: shortcut "Pengaturan Senja Shell" (bisa dicari di Windows Search) dan "Pulihkan Taskbar".
- Rilis satu file: `SenjaShell.exe` sudah memuat semuanya, termasuk pemulihan taskbar darurat (`--restore-taskbar`), sehingga `Pulihkan-Taskbar.cmd` tidak diperlukan lagi.
- README: tombol download, cara install/uninstall, gambar papan tema Senja kaca dan Cozy.

### Diperbaiki
- End task tidak lagi bisa mematikan Explorer setelah Windows memakai ulang nomor proses (PID); keputusan End task membaca proses tanpa cache.
- Dock diperkecil otomatis bila aplikasinya terlalu banyak untuk lebar layar.
- Nama aplikasi berisi `|` tidak lagi merusak daftar dock; baris ganda di pins.txt diabaikan.
- Jendela Pengaturan tidak membeku saat memuat daftar aplikasi.
- Dock tidak tersendat saat pins.txt berubah.

### Keamanan
- File data papan di atas 1 MB disisihkan, tidak dimuat.

### Dihapus
- Kode yang tidak terpakai lagi (sekitar 30 baris).

## [0.3.0] - 2026-11-29

Fokus kembali ke performa: papan desktop dipangkas ke tiga widget.

### Ditambahkan
- Menu klik kanan bertema Senja (gelap, sudut membulat), menggantikan menu putih bawaan Windows.
- Pengaturan bisa dibuka dari klik kanan tombol Start (logo Windows) di dock.
- Klik kanan sticky note: ganti warna (6 warna), potong/salin/tempel, hapus catatan. Kotak teks lain juga memakai menu edit bertema.
- Font sticky note mengikuti tema: Segoe UI untuk Senja kaca, tulisan tangan (Segoe Print) untuk Cozy.
- Paksa tutup (End task) di menu klik kanan ikon dock, dengan konfirmasi. Aplikasi yang hang ditandai "tidak merespons". Shell Windows dan proses sistem tidak bisa ditutup paksa dari dock.

### Dihapus
- Widget papan: jam, to-do, timer fokus beserta notifikasinya, progres harian, jurnal, panel file desktop, pintasan aplikasi, dan ilustrasi jendela senja.

### Diperbaiki
- Petunjuk di kotak agenda tidak lagi keluar batas; judul bulan tidak menabrak tombol panah; angka persen monitor sistem tidak menempel ke bar.

### Diubah
- Papan desktop kini berisi monitor sistem, sticky note, serta kalender dan agenda. Monitor diperbarui tiap 2 detik dan hanya saat papan terlihat.
- Data jurnal dan statistik fokus yang sudah ada tetap disimpan di `board.json` agar tidak hilang.

## [0.2.0] - 2026-11-29

### Ditambahkan
- Papan desktop layar penuh menggantikan dashboard: to-do, sticky note, kalender dengan agenda (ketik `09:00 rapat` untuk agenda berjam), timer fokus 25/5/15 menit dengan notifikasi, progres harian, jurnal, panel file desktop, jam, monitor sistem, pintasan.
- Dua tema papan: Senja kaca (wallpaper + kartu kaca) dan Cozy (pegboard, kartu kertas, ilustrasi jendela senja). Tiap widget bisa dinyalakan atau dimatikan di Pengaturan.
- Data papan disimpan di `%APPDATA%\SenjaShell\board.json` dengan file cadangan; file rusak tidak ditimpa.
- Nomor versi dan riwayat versi di Pengaturan → Tentang; nomor versi juga di menu klik kanan menu bar.

### Keamanan
- ID aplikasi dan nama profil browser dari jendela lain disaring sebelum dipakai sebagai argumen.
- Judul jendela tidak lagi dicatat di log.

## [0.1.0] - 2026-11-29

Rilis beta pertama, diuji di Windows 11 25H2.

### Ditambahkan
- Menu bar di atas layar: nama aplikasi aktif, Wi-Fi, volume, baterai, jam. Memesan ruang layar seperti taskbar.
- Dock: ikon membesar saat disorot, titik aplikasi terbuka, sembunyi otomatis, ikon terpisah per akun Chrome/Edge.
- Pratinjau jendela saat ikon dock disorot (DWM, termasuk jendela yang di-minimize).
- Dashboard desktop: jam, CPU, RAM, baterai, SSD, pintasan. Muncul seketika saat `Win + D`.
- Jendela Pengaturan bertema Senja.
- Daftar dock awal diambil dari pin taskbar Windows.
- `--self-test` untuk pemeriksaan cepat.
