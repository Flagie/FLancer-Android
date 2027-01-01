# FLancer Android

Port **percobaan** [Librelancer](https://github.com/Librelancer/Librelancer) (implementasi ulang game *Freelancer*, 2003) untuk Android. Port from Flagie.

> **Status: belum bisa dimainkan.** Mesin sudah berjalan di HP dan berhasil memuat data game, tetapi tampilan dalam game masih dikerjakan.

## Yang dibutuhkan

- HP Android 7.0 ke atas, arm64, dengan OpenGL ES 3
- Data game Freelancer asli milikmu sendiri (tidak disertakan di repo maupun APK)

## Cara pasang

1. Unduh APK terbaru dari [Releases](https://github.com/Flagie/FLancer-Android/releases/latest).
2. Pasang, lalu buka **FLancer**.
3. Di launcher, pilih **Impor data (ZIP)**. ZIP harus berisi folder game lengkap, termasuk `EXE/freelancer.ini`.
4. Tekan **Main**.

## Fitur launcher

- Impor data game dari ZIP
- Bahasa Indonesia / Inggris
- Log debug, info perangkat, overlay FPS, dan simpan log ke file

## Kemajuan

- [x] APK dibuild otomatis lewat GitHub Actions
- [x] SDL3 dan OpenGL ES berjalan
- [x] Library native arm64
- [x] Data game berhasil dimuat
- [ ] Menu utama dan grafis tampil benar
- [ ] Kontrol sentuh
- [ ] Suara dan performa

## Melapor masalah

Di launcher buka **Pengaturan > Debug > Simpan log**, lalu lampirkan file-nya di [Issues](https://github.com/Flagie/FLancer-Android/issues) repo ini. Jangan laporkan masalah port Android ke proyek Librelancer asli.

## Kredit dan lisensi

Mesin game adalah [Librelancer](https://librelancer.net) oleh Callum McGing dan para kontributor, berlisensi [MIT](LICENSE). Proyek ini tidak berafiliasi dengan Librelancer, Microsoft, maupun Digital Anvil.
