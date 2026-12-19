using System.Collections.Generic;

namespace PipetWarna
{
    // Teks dua bahasa: Indonesia (id) dan Inggris (en).
    static class Loc
    {
        public static bool En;

        static readonly Dictionary<string, string[]> D = new Dictionary<string, string[]>
        {
            { "tab_code", new[] { "Kode", "Code" } },
            { "tab_tone", new[] { "Tone", "Tone" } },
            { "tab_history", new[] { "Riwayat", "History" } },
            { "tab_about", new[] { "About", "About" } },
            { "tip_light", new[] { "Mode terang", "Light mode" } },
            { "tip_dark", new[] { "Mode gelap", "Dark mode" } },
            { "tip_pin", new[] { "Selalu di atas", "Always on top" } },
            { "tip_unpin", new[] { "Lepas sematan", "Unpin" } },
            { "tip_lang", new[] { "Ganti ke English", "Switch to Indonesian" } },
            { "pick", new[] { "Pipet layar", "Pick color" } },
            { "copied", new[] { "Disalin", "Copied" } },
            { "tint_sub", new[] { "campur putih", "mix with white" } },
            { "tone_sub", new[] { "campur abu-abu", "mix with gray" } },
            { "shade_sub", new[] { "campur hitam", "mix with black" } },
            { "ramp_hint", new[] { "Klik warna untuk menyalin", "Click a color to copy" } },
            { "clear_all", new[] { "Hapus semua", "Clear all" } },
            { "clear_confirm", new[] { "Hapus semua riwayat warna?", "Delete all color history?" } },
            { "cleared", new[] { "Riwayat dihapus", "History cleared" } },
            { "save", new[] { "Simpan", "Save" } },
            { "empty_1", new[] { "Belum ada warna", "No colors yet" } },
            { "empty_2", new[] { "Warna yang kamu ambil tersimpan di sini", "Colors you pick are saved here" } },
            { "save_all", new[] { "Simpan semuanya", "Save all" } },
            { "pin_on", new[] { "Selalu di atas: aktif", "Always on top: on" } },
            { "pin_off", new[] { "Selalu di atas: mati", "Always on top: off" } },
            { "hist_empty", new[] { "Riwayat masih kosong", "History is empty" } },
            { "saved_jpg", new[] { "Tersimpan: JPG 800×800", "Saved: JPG 800×800" } },
            { "saved_zip", new[] { "Tersimpan: ZIP", "Saved: ZIP" } },
            { "save_fail", new[] { "Gagal menyimpan", "Save failed" } },
            { "pick_fail", new[] { "Pipet layar gagal:", "Screen picker failed:" } },
            { "hint", new[] { "Klik: ambil   Esc: batal", "Click: pick   Esc: cancel" } },
            { "about_1", new[] { "Selalu support", "Always support" } },
            { "about_2", new[] { "Vibe Coder indonesia.", "Indonesian Vibe Coder." } },
            { "splash_sub", new[] { "Pengambil kode warna layar", "Screen color picker" } }
        };

        public static void Init()
        {
            En = false; // selalu mulai Bahasa Indonesia; pengguna yang memilih sendiri
        }

        public static string T(string key)
        {
            string[] v;
            return D.TryGetValue(key, out v) ? v[En ? 1 : 0] : key;
        }
    }
}
