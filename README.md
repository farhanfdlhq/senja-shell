# Senja Shell

Menu bar, dock, dan widget desktop bergaya macOS untuk Windows 11. Satu file program kecil, tanpa aplikasi pihak ketiga.

> Status: beta. Baru diuji di Windows 11 25H2, satu monitor, skala 125%.

## Isi

- **Menu bar** di atas layar: nama aplikasi aktif, Wi-Fi, volume, baterai, jam. Memesan ruang layar seperti taskbar, jadi jendela yang dimaksimalkan tidak menutupinya.
- **Dock** di bawah: ikon membesar saat disorot, titik untuk aplikasi yang terbuka, pratinjau jendela saat disorot, sembunyi otomatis saat tertutup jendela. Tiap akun Chrome/Edge punya ikon sendiri.
- **Dashboard** di desktop: jam, CPU, RAM, baterai, SSD, pintasan aplikasi.

Taskbar Windows disembunyikan selama Senja Shell berjalan dan muncul lagi saat program ditutup.

## Pemakaian sumber daya

Saat idle: CPU sekitar 0,05%, RAM sekitar 15–45 MB. Program hanya bekerja saat Windows memberi tahu ada perubahan (jendela dibuka/ditutup, fokus pindah, volume berubah), tidak memeriksa terus-menerus.

## Build

Butuh .NET Framework 4.8, sudah bawaan Windows 10 (1903+) dan Windows 11. Tidak perlu install apa pun.

```
build.cmd
```

Hasilnya `SenjaShell.exe`.

## Menjalankan

Jalankan `SenjaShell.exe`. Untuk ikut jalan saat login, buat shortcut ke file itu di folder `shell:startup`.

- **Keluar:** klik kanan logo Windows di menu bar → *Keluar*.
- **Atur isi dock:** klik kanan ikon di dock → *Sematkan* / *Lepas*, atau edit `%APPDATA%\SenjaShell\pins.txt`. Saat pertama jalan, isinya diambil dari aplikasi yang disematkan di taskbar Windows.
- **Darurat:** kalau taskbar Windows tidak kembali, jalankan `Pulihkan-Taskbar.cmd`.

## Batasan saat ini

- Hanya monitor utama.
- Teks antarmuka masih berbahasa Indonesia.
- Tombol media di pratinjau (seperti putar/jeda Spotify di taskbar Windows) belum didukung.

## Lisensi

MIT
