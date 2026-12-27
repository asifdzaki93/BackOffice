# SIMPOS BackOffice

Aplikasi manajemen toko & inventori **SIMPOS BackOffice** berbasis **WinUI 3** (`net8.0-windows10.0.22621.0`).

## Struktur Solusi (`SimposBackOffice.sln`)

- **`BackOffice`** — Aplikasi UI WinUI 3 (`BackOffice.exe`, unpackaged, `x64`/`x86`/`arm64`).
- **`BackOffice.Core`** — Layanan inti aplikasi (`DialogService`, `SessionService`, `LocalSettingsService`).
- **`BackOffice.Infrastructure`** — Klien API (`KasirApiClient`), model DTO, helper konfigurasi & startup.
- **`BackOffice.Tests`** — Pengujian unit xUnit.
- **`../Shared/Simpos.Printing`** — Library cetak bersama (`FrontDesk` & `BackOffice`).

## Build & Pengujian

```powershell
dotnet build SimposBackOffice.sln -c Release -p:Platform=x64
dotnet test BackOffice.Tests\BackOffice.Tests.csproj -p:Platform=x64
```

## Rilis (Velopack)

```powershell
.\scripts\release.ps1 -Version "1.2.0"
```

- `PackId`: `SIMPOSBackOffice` (dipertahankan demi kompatibilitas pembaruan otomatis)
- `MainExe`: `BackOffice.exe`
- Lokasi data & log lokal: `%LocalAppData%\SIMPOSBackOffice\ApplicationData\`
- Lokasi profil printer bersama: `%LocalAppData%\Simpos\printers.json`
