# Integrasi Model 3D Raku

Karakter maskotnya bernama **Raku**. Model dan animasinya dibuat dengan
Blender MCP dan Rigify, paket sumbernya `Tunas-V10` (nama file sumbernya
masih Tunas). Klip animasi yang tersedia: Idle, Wave, Talk, Walk, Run,
dan Jump. Rig-nya Generic dengan 38 tulang, satu mesh skinned, dan satu
atlas tekstur 1024 x 1024.

Catatan: audio `Talk.wav` dari paket sumber masih menyebut nama Tunas
("Halo, aku Tunas!"), jadi audio itu sengaja tidak dipasang di integrasi
ini. Kalau mau dipakai, rekam ulang dengan nama Raku dulu.

## Cara kerjanya

- Model yang dipakai di Unity: `Assets/Resources/Mascot/raku.fbx`
- Atlas tekstur: `Assets/Resources/Mascot/raku.png`
- Model sumber sebelum konversi: `ModelSource/raku.glb`
  (di luar folder `Assets`, jadi tidak ikut diimpor Unity)
- `Assets/Scripts/MascotModelAttacher.cs` memasang Raku ke root
  `MascotPlaceholder` saat runtime, menyembunyikan kubus placeholder,
  memasang atlas sebagai Base Map material URP Unlit (atlasnya sudah punya shading bawaan, material Lit membuat Raku jadi siluet hitam karena normal FBX-nya menghadap ke dalam di Unity), dan menormalisasi
  tinggi model jadi sekitar 33 cm dengan kaki di titik root.
- `Assets/Scripts/MascotAnimationController.cs` adalah wrapper Animator:
  Idle, Listen (memakai klip Idle), Talk, Wave, Walk, Run, dan Jump.
  Talk diulang selama bubble jawaban Gemini tampil, lalu balik ke Idle.
- `Assets/Editor/MascotControllerBuilder.cs` membuat Animator Controller
  dari klip FBX langsung di editor yang sedang dipakai, sekaligus
  memastikan import setting FBX-nya Generic, root node `Root`, dan
  Loop Time hanya untuk Idle, Walk, dan Run.
- `VuforiaMascotAnchor` dan `CameraFallbackSpawner` memasang Raku saat
  maskot di-spawn. `GeminiRagChatController` mengubah Raku jadi Listen
  saat menunggu jawaban, lalu Talk saat jawaban tampil.

Scene dan prefab yang sudah ada tidak diubah. Itu disengaja supaya
integrasi ini bisa dites di Unity 6, tetapi file yang dipush tetap
kompatibel dengan Unity 2022.3.62f3 yang dipakai anggota kelompok lain.
Animator Controller hasil generate tidak dipush dan sudah masuk
`.gitignore`, karena file `.controller` hasil Unity 6 belum tentu aman
dibuka Unity 2022. Builder-nya yang dipush, controller-nya dibuat ulang
otomatis di editor masing-masing.

Jangan push hasil upgrade Unity 6 seperti `ProjectSettings/`,
`Packages/manifest.json`, `Packages/packages-lock.json`, atau scene dan
prefab yang disimpan dari Unity 6.

File `raku.fbx` dan `raku.png` masuk Git LFS mengikuti `.gitattributes`
yang sudah ada di repo, jadi pastikan Git LFS terpasang sebelum pull
dan sebelum commit perubahan model.

## Tes di Unity 2022

1. Pasang Git LFS, lalu pull branch integrasi ini.
2. Buka project dengan Unity 2022.3.62f3 dan tunggu import selesai.
   Animator Controller Raku dibuat otomatis saat editor terbuka.
3. Buka scene `03_MascotRag`, tekan Play, lalu spawn maskot lewat
   Ground Plane atau tombol fallback spawn.
4. Raku harus muncul menggantikan kubus, menyapa dengan animasi Talk,
   lalu bergerak Listen dan Talk saat chat Gemini dipakai.

Kalau Raku tidak muncul, cek Console untuk pesan `[Mascot]`. Kalau
modelnya muncul tapi diam, pakai menu
`Tools > Mascot > Rebuild Animator Controller`, lalu Play lagi.
