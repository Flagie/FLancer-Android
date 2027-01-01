# FLancer Android: status dan rencana

Repo: https://github.com/Flagie/FLancer-Android

## Status (1 Januari 2027, versi 0.1.46)

- Nama app **FLauncer**, dengan ikon dan latar launcher sendiri (kapal Hispania).
- Game **sudah berfungsi** di vivo I2219 (Android 14, Adreno 710).
- Perbaikan tekstur BGRA untuk OpenGL ES sudah masuk (0.1.43).
- Sudah di-build, **belum dikonfirmasi di HP**: landscape penuh sampai area notch, tombol kembali ke launcher, progres impor ZIP, dan alat debug UI.

| Tahap | Status |
|---|---|
| 1. SDLActivity, layar tanpa crash | Selesai |
| 2. Mesin membaca data impor | Selesai |
| 3. Grafis dan shader, menu asli muncul | Selesai |
| 4. Kontrol sentuh | Belum |
| 5. Suara dan performa | Suara sudah keluar, performa belum |

### Alat debug (Pengaturan > Debug, bawaannya mati)

- Inspeksi UI: ketuk elemen untuk melihat jenis, ID, posisi, ukuran (ketukan tetap diteruskan ke game).
- Nama layar, log dialog (mulai/selesai), dan posisi sentuhan.

### Masalah yang diketahui

- GPU tidak mendukung S3TC/DXT, jadi tekstur didekompresi di CPU.
- HP bisa panas (status suhu pernah **Severe**) dan app pernah dihentikan karena RAM rendah.
- Pengaturan grafis dan kontrol di launcher belum tersambung ke mesin.

### Permintaan berikutnya

- Tombol skip dialog (dialog berhenti, misi tetap lanjut).
- Interface diperbesar (per tombol atau skala UI).
- Kontrol gyro untuk pesawat, setelah kontrol sentuh: nyala/mati, sensitivitas, zona mati, kalibrasi, balik sumbu, hanya aktif saat terbang.

## Perbaikan yang sudah dilakukan

Di `android/FLancer.csproj`, supaya Java SDL3 tidak dibuatkan binding C#:

```xml
<AndroidJavaSource Remove="java\**\*.java" />
<AndroidLibrary Update="java\sdl3.jar" Bind="false" />
```

Jangan ubah dua baris ini tanpa tes build.

### Perbaikan khusus Android lainnya

- `AndroidPlatform.cs` menggantikan `LinuxPlatform` (tanpa GTK, GLib, Fontconfig).
- Pengaturan GC .NET yang tidak didukung dilewati di Android.
- Nama file cache shader tidak lagi bergantung pada entry assembly.
- `apk.yml`: library native dan alat shader di-cache. `blurgtext` memakai toolchain `arm64.cmake`.
- `build.yml`: build otomatis kalau isi zip mengubah `android` atau `src`.
- Nama file APK: `FLauncer-0.1.x.apk`, judul rilis `FLauncer 0.1.x`.
- Tekstur BGRA memakai format internal BGRA di OpenGL ES.
- Orientasi dikunci lewat `setOrientationBis`; kembali ke launcher lewat `RestartActivity` (proses terpisah).

### Mengubah UI game

Sumber UI ada di `uixml/` (XML dan Lua), tetapi APK memakai `src/LibreLancer/Interface/Default/interface.json`. Build GitHub tidak membuatnya ulang, jadi `interface.json` harus ikut diperbarui.

## Cara unggah dari HP

- Zip di root repo diekstrak otomatis, tapi folder `.github` di dalamnya dibuang. Unggah file workflow langsung ke `.github/workflows`.
- Bungkus isi zip dengan satu folder teratas.
- Kalau APK gagal dipasang, coba lewat SAI untuk melihat kode error. `digest ... did not verify` berarti unduhan rusak, jadi unduh ulang.

## Tahapan berikutnya

Kerjakan satu per satu. Lanjut hanya kalau syarat selesai sudah terpenuhi.

| Tahap | Pekerjaan | Selesai kalau |
|---|---|---|
| 1 | Activity game berbasis `SDLActivity` | SDL3 membuka layar kosong tanpa crash |
| 2 | Jalankan Librelancer dengan data yang diimpor | Log menunjukkan data game terbaca mesin |
| 3 | Perbaiki grafis dan shader di OpenGL ES | Menu asli Freelancer muncul |
| 4 | Kontrol sentuh | Menu dan pesawat bisa dikendalikan |
| 5 | Suara dan performa | Suara keluar, FPS stabil |

## Aturan kerja (terutama kalau pakai AI)

- Rencananya branch baru untuk tiap tahap. Sejauh ini unggahan zip langsung ke `main`.
- Satu perubahan kecil per commit, dengan pesan yang jelas.
- Build harus hijau sebelum di-merge. Catatan: workflow saat ini hanya otomatis jalan di `main`, jadi untuk branch lain jalankan manual lewat **Actions > Build APK > Run workflow**.
- Workflow membuat rilis di setiap build yang berhasil, termasuk dari branch lain.
- Kalau gagal, baca `build.log` di branch `build-log`.
- Kalau crash di HP, simpan log dan kirim bersama nomor versinya.
- Jangan commit file data game Freelancer ke repo.
