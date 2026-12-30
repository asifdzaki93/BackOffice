# SIMPOS BackOffice

![Version](https://img.shields.io/badge/version-1.3.0-blue)
![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078D6)
![Framework](https://img.shields.io/badge/.NET-8.0%20%7C%20WinUI%203-512BD4)
![Updater](https://img.shields.io/badge/updates-Velopack-0F766E)

Aplikasi manajemen toko, inventori, analitik bisnis, dan administrasi **SIMPOS BackOffice** berbasis **WinUI 3 (.NET 8)** dengan desain Fluent 2 modern (Mica / Acrylic, Hero Backdrops, jendela *rounded* khas Windows 11) serta kompatibilitas penuh dengan database **Firebird 2.5** milik `KASIR.exe`.

---

## Ekosistem SIMPOS

| Komponen | Repository | Deskripsi |
| --- | --- | --- |
| **API Service** | [asifdzaki93/KasirApiService](https://github.com/asifdzaki93/KasirApiService) | Backend REST API bridge ke Firebird 2.5 (`DATA.FDB`), PDF, AI proxy, & Tunnel |
| **BackOffice Desktop** | [asifdzaki93/BackOffice](https://github.com/asifdzaki93/BackOffice) | Manajemen master data, pembelian, inventori, analitik, PDF, & Utility (WinUI 3) |
| **FrontDesk POS** | [asifdzaki93/FrontDesk](https://github.com/asifdzaki93/FrontDesk) | Aplikasi kasir *keyboard-first*, multi-payment, & cetak thermal ESC/POS (WinUI 3) |
| **BackOffice Android** | [asifdzaki93/BackOffice-Android](https://github.com/asifdzaki93/BackOffice-Android) | Aplikasi monitoring, master, pembelian, & scanner barcode mobile (Compose) |

---

## Fitur Utama

- **Startup Cepat & Login Compact Frameless:** Langsung membuka jendela `LoginWindow` mandiri bersudut membulat (tanpa splash screen & tanpa jendela besar di belakangnya), auto-resize DPI-aware, area drag khusus, tombol close minimalis, dan pengaturan URL API / Scan LAN.
- **Beranda & Analitik Bisnis:** 5 hub analitik strategis (Penjualan & Performa Produk, Pembelian, Stok & Restock, Komisi/Loyalitas, Laba Rugi), tabel anak rincian item per transaksi, filter periode, ekspor CSV, dan cetak PDF langsung sesuai filter aktif.
- **Master Data Lengkap:** Barang (PLU otomatis mengikuti struktur Divisi/Kelompok, multi-satuan, harga bertingkat, barcode/EAN, cetak price tag & label), Pelanggan/Member, Pemasok, Karyawan, Jasa, dan Promo dengan **penomoran otomatis identik `KASIR.exe`**.
- **Penjualan & Retur:** Monitoring faktur penjualan, cetak dokumen A4/Surat Jalan/Struk, serta workspace Retur Penjualan.
- **Pembelian, PO & Konsinyasi:** Workspace layar penuh untuk Order Pembelian (PO), Penerimaan Barang (termasuk input tanggal kedaluwarsa, pembelian tunai/kredit & jatuh tempo), Pembayaran Hutang, Retur Pembelian, Konsinyasi, pencarian barang cepat (`F10`), dan **Scan Faktur AI (OCR)**.
- **Inventori & Stock Opname:** Stok gudang dengan caching cepat, aksi massal (set stok min/max/reorder), pemantauan kedaluwarsa, kartu stok di panel detail samping, penyesuaian stok, serta riwayat & workspace **Stock Opname** layar penuh.
- **Keuangan *(Beta)*:** Petty Cash (Kantor/Bank), mutasi kas, serta setoran kasir & bukti PDF.
- **Laporan PDF & Penampil PDF Multi-Tab Internal:** Laporan resmi PDF terpisah dari dokumen transaksi (struk, surat jalan, faktur) yang langsung terbuka di penampil PDF internal multi-tab dengan ikon lencana jumlah tab di bilah atas.
- **Asisten AI & Copilot Drawer:** Halaman chat AI penuh (mendukung Markdown & tautan navigasi fitur) serta **Copilot Drawer kontekstual** di setiap modul yang menyimpan riwayat terpadu.
- **Utility & Pengaturan Toko Terpusat:** Manajemen user & hak akses 152 menu, Pengaturan Toko 7 kategori (tersinkron dengan tabel `SETING` & `Setting.ini`), Audit Log (`USR_LOG`), Periode/Tutup Buku/Backup DB (`gbak`), Ekspor & Impor Excel 8-sheet (*Safe Upsert*), serta data Referensi.
- **Auto-Update (Velopack):** Pembaruan otomatis di latar belakang melalui GitHub Releases.

---

## Struktur Solusi (`SimposBackOffice.sln`)

```text
BackOffice/
├── BackOffice/                 # Aplikasi UI WinUI 3 (Views, Dialogs, Controls, ViewModels, Assets)
├── BackOffice.Core/            # Layanan inti (DialogService, SessionService, PdfViewerService, Theme/Backdrop)
├── BackOffice.Infrastructure/  # Klien API (KasirApiClient), DTO, LanServerScanner, konfigurasi printer
├── BackOffice.Tests/           # Pengujian unit xUnit (20 test)
├── scripts/release.ps1         # Skrip publish win-x64 + paket Velopack (Setup.exe, nupkg, RELEASES)
└── ../Shared/Simpos.Printing/  # Library cetak bersama (FrontDesk & BackOffice)
```

---

## Prasyarat, Build & Pengujian

- **Windows 10/11 (x64)**
- **.NET 8 SDK** (`net8.0-windows10.0.22621.0`)
- **KasirApiService** aktif (lokal di `http://localhost:5050`, LAN, atau Cloudflare Tunnel)

```powershell
# Jalankan unit test
dotnet test BackOffice.Tests\BackOffice.Tests.csproj --nologo

# Build Release (x64)
dotnet build BackOffice\BackOffice.csproj -c Release -p:Platform=x64
```

## Rilis (Velopack)

```powershell
# Install tool Velopack (sekali saja)
dotnet tool install -g vpk

# Build paket Velopack di folder _releases\
.\scripts\release.ps1 -Version "1.3.0"

# Sekaligus unggah ke GitHub Release
.\scripts\release.ps1 -Version "1.3.0" -Upload
```

> **Catatan Ruang Disk:** Jika drive `C:` hampir penuh saat menjalankan `vpk pack`, arahkan sementara `$env:TEMP` dan `$env:TMP` ke drive lain yang lega (mis. `D:\Temp_vpk`).

- **PackId:** `SIMPOSBackOffice` | **MainExe:** `BackOffice.exe`
- **Data & log lokal:** `%LocalAppData%\SIMPOSBackOffice\ApplicationData\`
- **Profil printer bersama:** `%LocalAppData%\Simpos\printers.json`

Unduh installer terbaru di halaman [Releases](https://github.com/asifdzaki93/BackOffice/releases).
