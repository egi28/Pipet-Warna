# DESIGN.md: Pipet Warna

Arah desain aplikasi. Dipakai sebagai sumber arah untuk aturan anti-slop (R-37, R-31).

## Design Read

Reading this as: aplikasi desktop utilitas warna (Windows) untuk kreator dan desainer, bergaya netral dengan satu aksen dari warna terpilih, dial ENERGY 2 / RHYTHM 2 / MOTION 2.

## Identitas

- **Motif identitas:** seluruh aplikasi mengikuti warna yang sedang dipilih. Header, tab aktif, tombol utama, dan kolom fokus memakai warna itu. Alasan: ini alat warna, jadi warnanya sendiri adalah antarmukanya.
- **Header datar, tanpa gradasi penutup.** Alasan: header menampilkan warna terpilih, jadi harus persis warna aslinya, tidak boleh diubah oleh lapisan hiasan.
- **Aksen tunggal:** warna terpilih. Antarmuka lain netral (grafit untuk gelap, abu terang untuk terang). Alasan: satu aksen terasa disengaja, banyak aksen terasa acak (R-29).

## Palet

| Peran | Gelap | Terang | Alasan |
|---|---|---|---|
| Latar (Bg) | #0E1012 | #F1F3F5 | netral, tidak bersaing dengan warna yang diukur |
| Panel | #15181B | #FFFFFF | satu tingkat di atas latar untuk memisahkan isi |
| Garis dekoratif (Line) | #272C32 | #DCE1E6 | pemisah halus, bukan batas kontrol |
| Batas kontrol (Edge) | #6B7683 | #7A8590 | batas tombol dan input harus 3:1 (WCAG 1.4.11) |
| Teks (Fg) | #ECEFF2 | #14181C | 16.5:1 di latar gelap |
| Teks redup (Muted) | #8B95A0 | #5C6670 | 5.9:1 dan 5.8:1, lolos AA |
| Cincin fokus | #7FA2FF | #1F5BFF | 7.2:1 dan 5.3:1; di header berwarna cincin memakai warna tinta hitam atau putih |

Kontras dihitung dengan skrip contrast-check bawaan anti-slop, bukan ditebak.

## Tipografi

- **Segoe UI** untuk teks antarmuka. Alasan: font sistem Windows, tajam di semua DPI, tanpa biaya muat.
- **Cascadia Mono / Consolas** hanya untuk kode warna (HEX, RGB, HSL). Alasan: angka lebar tetap memudahkan membandingkan kode. Tidak dipakai untuk judul.
- Ukuran terkecil 11 px. Alasan: 10 px terlalu kecil untuk dibaca di layar 100%.

## Dial

- **ENERGY 2:** rapi dan modern, satu fokus per layar (tombol pipet di Kode, pita gradasi di Tone, kartu warna di Riwayat).
- **RHYTHM 2:** tiap tab punya komposisi sendiri (daftar format, tiga pita rampa, grid kartu, halaman tentang), bukan satu pola yang diulang.
- **MOTION 2:** gerak hanya yang berguna. Gelombang warna saat memilih, kartu baru yang muncul, tombol tekan, dan lingkaran pergantian tema. Semua mengikuti pengaturan Windows "Show animations": bila dimatikan, tampilan berpindah langsung.

## Keputusan yang dibuang (dan alasannya)

- Garis aksen vertikal di baris format: dekorasi tanpa fungsi.
- Bayangan dan pembesaran kartu saat disorot: membuat semuanya terasa mengambang. Diganti batas yang menebal.
- Ikon simpan dan tombol yang bergoyang terus selama kursor di atasnya: gerak tanpa tujuan.
- Gradasi dan bayangan di tombol utama: diganti isi rata yang menggelap sedikit saat disorot.

## Interaksi dan aksesibilitas

- Semua kontrol bisa dipakai dengan keyboard. Tab dan Shift+Tab berpindah antar kelompok, panah berpindah di dalam kelompok, Enter atau Spasi mengaktifkan.
- Riwayat: panah memilih kartu, Enter memakai warna, **S** menyimpan JPG, **Delete** menghapus.
- Ctrl+1 sampai Ctrl+4 pindah tab, Ctrl+E pipet layar, Ctrl+V tempel kode HEX.
- Ikon salin di daftar format selalu terlihat, bukan hanya saat kursor di atasnya.
- Keadaan: kosong (Riwayat), gagal (pesan saat pipet layar error), dan tanpa tahap memuat karena semua data lokal.
