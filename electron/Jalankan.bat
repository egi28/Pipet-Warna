@echo off
title Pipet Warna
cd /d "%~dp0"

where node >nul 2>nul
if errorlevel 1 (
  echo Node.js belum terpasang.
  echo Pasang dulu dari https://nodejs.org lalu jalankan file ini lagi.
  pause
  exit /b 1
)

if not exist "node_modules\electron\dist\electron.exe" (
  echo Pertama kali dijalankan: memasang komponen aplikasi.
  echo Mohon tunggu, proses ini butuh koneksi internet.
  call npm install --no-audit --no-fund
  if errorlevel 1 (
    echo Pemasangan gagal. Periksa koneksi internet lalu coba lagi.
    pause
    exit /b 1
  )
)

start "" "node_modules\electron\dist\electron.exe" .
