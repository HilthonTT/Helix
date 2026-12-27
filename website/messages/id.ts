import type { Messages } from "./en";

export const id: Messages = {
  meta: {
    tagline: "Drive NAS Anda, tersambung dan tetap tersambung",
    description:
      "Helix adalah aplikasi desktop untuk Windows dan macOS yang memetakan share NAS ke huruf drive, menjaganya tetap tersambung, dan memberi tahu alasannya saat ada yang gagal tersambung.",
  },
  header: {
    home: "Beranda Helix",
    features: "Fitur",
    screens: "Tampilan",
    docs: "Dokumentasi",
    commandLine: "Baris perintah",
    language: "Bahasa",
    openMenu: "Buka menu",
    closeMenu: "Tutup menu",
  },
  footer: {
    project: "Proyek",
    documentation: "Dokumentasi",
    download: "Unduh",
    issues: "Laporan masalah",
    license: "Berlisensi MIT",
    platforms: ".NET MAUI · Windows dan macOS",
  },
  download: {
    download: "Unduh",
    downloadFor: "Unduh untuk {platform}",
    lastMac: "build macOS terakhir",
    alsoFor: "Juga untuk",
    allReleases: "semua rilis",
  },
  copyCommand: "Salin perintah",
  readMore: "Selengkapnya",
  docs: {
    menu: "Menu dokumentasi",
    previous: "Sebelumnya",
    next: "Berikutnya",
    sections: {
      start: "Memulai",
      using: "Menggunakan Helix",
      reference: "Referensi",
      contributing: "Berkontribusi",
    },
    pages: {
      introduction: "Pengantar",
      installation: "Pemasangan",
      "quick-start": "Mulai cepat",
      dashboard: "Dasbor",
      insights: "Wawasan",
      "nas-monitor": "Pemantau NAS",
      "adding-drives": "Menambahkan drive",
      diagnosing: "Mendiagnosis drive",
      groups: "Grup & pilihan",
      schedules: "Jadwal",
      files: "File",
      "away-from-home": "Di luar rumah",
      "tray-and-shortcuts": "Baki sistem & pintasan",
      "command-line": "Baris perintah",
      terminal: "Terminal",
      "import-export": "Impor & ekspor",
      settings: "Pengaturan & tema",
      security: "Keamanan",
      platforms: "Dukungan platform",
      troubleshooting: "Pemecahan masalah",
      architecture: "Arsitektur",
      development: "Pengembangan",
      releasing: "Merilis",
      media: "Merekam media",
    },
  },
  hero: {
    badge: "Windows 10+ dan macOS 15+",
    tagline: "Drive NAS Anda, tersambung dan tetap tersambung.",
    text: "Helix memetakan share jaringan ke huruf drive, memantaunya, dan menyambungkannya kembali saat koneksinya hilang: setelah mode tidur, di jaringan baru, atau ketika NAS bangun. Jika ada yang gagal tersambung, Helix memberi tahu alasannya.",
    getStarted: "Mulai",
    star: "Beri bintang di GitHub",
    protocols: "Protokol",
    platforms: "Platform",
    license: "Lisensi",
    overviewAlt: "Masuk ke Helix, lalu membuka halaman drive, file, log audit, dan pengaturan",
  },
  features: {
    eyebrow: "Fitur",
    title: "Dibuat untuk drive yang benar-benar Anda miliki.",
    intro:
      "Tiga belas share di satu NAS, laptop yang dibawa keluar rumah, server yang tidur di malam hari. Helix dirancang untuk semua itu, dengan API Win32 WNet di Windows dan NetFS di macOS.",
    add: {
      title: "Tambahkan drive dalam hitungan detik",
      text: "Pilih huruf yang kosong, ketik server dan share, uji tanpa memasang apa pun, lalu simpan.",
      alt: "Mengisi lembar tambah drive dan menyimpan drive baru",
    },
    diagnose: {
      title: "Ketahui mengapa drive gagal tersambung",
      text: "Pemeriksaan koneksi menelusuri nama, server, share, dan huruf, lalu menunjukkan langkah mana yang gagal.",
      alt: "Menjalankan pemeriksaan koneksi pada drive yang servernya tidak menjawab",
    },
    groups: {
      title: "Tangani beberapa sekaligus",
      text: "Centang baris untuk pilihan sesaat, atau simpan grup seperti Rumah dan Kantor untuk kumpulan yang Anda pakai setiap hari.",
      alt: "Mencentang tiga baris drive sehingga bilah pilihan muncul",
    },
    themes: {
      title: "Sesuaikan dengan selera Anda",
      text: "Gelap secara bawaan, ditambah Sistem, Terang, Tengah Malam, Ametis, Pasir, Gletser, dan Krimson.",
      alt: "Berganti-ganti tema Helix di Pengaturan",
    },
    reconnect: {
      title: "Tersambung kembali sendiri",
      text: "Pemantau latar belakang memulihkan share yang koneksinya hilang, dan langsung menyusul begitu laptop bangun.",
    },
    wake: {
      title: "Membangunkan NAS yang tidur",
      text: "Simpan alamat perangkat kerasnya, dan Helix mengirim paket Wake-on-LAN sebelum menyerah.",
    },
    away: {
      title: "Di luar rumah",
      text: "Sematkan drive ke jaringannya, atau beri alamat VPN untuk dipakai di tempat lain.",
    },
    schedules: {
      title: "Jadwal",
      text: "Sambungkan Kantor pukul 07.00 pada hari kerja, putuskan semuanya pukul 23.00.",
    },
    tray: {
      title: "Tinggal di baki sistem",
      text: "Sambungkan, putuskan, dan buka drive dari baki sistem, dengan notifikasi saat koneksi hilang.",
    },
    script: {
      title: "Bisa dipakai dalam skrip",
      text: "--connect-all, --wake Z, --status: kendalikan aplikasi yang sedang berjalan dari Penjadwal Tugas.",
    },
    encrypted: {
      title: "Terenkripsi saat disimpan",
      text: "Basis data SQLCipher, kata sandi PBKDF2, kunci pemulihan, ekspor vault AES-256-GCM.",
    },
    languages: {
      title: "Enam bahasa",
      text: "Inggris, Prancis, Jerman, Belanda, Indonesia, dan Jepang, langsung berganti tanpa memulai ulang.",
    },
  },
  screens: {
    eyebrow: "Tampilan",
    title: "Satu jendela, semua drive Anda.",
    intro:
      "Setiap tangkapan layar direkam dari aplikasi sebenarnya dengan akun demo yang drive-nya mengarah ke alamat dokumentasi.",
    items: {
      dashboard: { label: "Dasbor", note: "Koneksi, penyimpanan, dan peristiwa terbaru" },
      drives: { label: "Drive", note: "Setiap drive, status, dan tindakannya" },
      diagnose: { label: "Pemeriksaan koneksi", note: "Mengapa drive gagal tersambung" },
      groups: { label: "Grup", note: "Kumpulan bernama, tersambung dengan sekali klik" },
      files: { label: "File", note: "Sinkronkan, bandingkan, dan rapikan folder" },
      auditLog: { label: "Log audit", note: "Apa yang terjadi, dan kapan" },
      settings: { label: "Pengaturan", note: "Baki sistem, startup, pintasan, kunci otomatis" },
      signIn: { label: "Masuk", note: "Satu akun per orang" },
      terminal: { label: "Terminal", note: "Drive yang sama dari keyboard" },
    },
  },
  terminal: {
    eyebrow: "Terminal",
    title: "Drive yang sama, tanpa meninggalkan terminal.",
    intro:
      "helix-tui masuk ke akun yang sama dan dioperasikan dari keyboard. Selama Helix terbuka, perubahan Anda diteruskan ke Helix, sehingga keduanya selalu sejalan.",
    alt: "Masuk ke helix-tui, memeriksa drive, dan membuka grup",
  },
  security: {
    eyebrow: "Keamanan",
    title: "Kredensial yang tetap berada di tempatnya.",
    intro: "Helix menyimpan kata sandi NAS Anda, dan memperlakukannya sebagaimana mestinya.",
    scriptComment: "# kendalikan aplikasi yang berjalan dari skrip",
    waitComment: "# PowerShell hanya menunggu jika diminta",
    points: [
      {
        title: "Basis data terenkripsi.",
        text: "SQLite dengan SQLCipher, dengan kunci dari penyimpanan aman milik platform.",
      },
      {
        title: "Tidak pernah di baris perintah.",
        text: "Kata sandi share diserahkan ke API pemasangan sistem operasi, di mana proses lain tidak dapat membacanya.",
      },
      {
        title: "Jalan untuk masuk kembali.",
        text: "Kunci pemulihan sekali pakai mengatur ulang kata sandi akun yang terlupa.",
      },
      {
        title: "Pembaruan terverifikasi.",
        text: "Rilis yang diunduh dicocokkan dengan digest yang diterbitkan GitHub sebelum ada yang diganti.",
      },
    ],
    link: "Baca catatan keamanan",
  },
  cta: {
    title: "Ekstrak, daftar, tambahkan drive",
    text: "Setiap rilis sudah lengkap: tidak ada lagi yang perlu dipasang. Atau buat sendiri dengan .NET 11 SDK dan workload MAUI.",
  },
  notFound: {
    title: "Halaman ini tidak ada",
    text: "Mungkin sudah dipindahkan. Menu dokumentasi memuat semua halaman.",
    link: "Buka dokumentasi",
  },
};
