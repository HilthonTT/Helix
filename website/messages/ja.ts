import type { Messages } from "./en";

export const ja: Messages = {
  meta: {
    tagline: "NAS ドライブを、いつでもつながった状態に",
    description:
      "Helix は、NAS の共有をドライブ文字に割り当て、接続を維持し、接続できないときはその理由を示す、Windows および macOS 用のデスクトップ アプリです。",
  },
  header: {
    home: "Helix ホーム",
    features: "機能",
    screens: "画面",
    docs: "ドキュメント",
    commandLine: "コマンドライン",
    language: "言語",
    openMenu: "メニューを開く",
    closeMenu: "メニューを閉じる",
  },
  footer: {
    project: "プロジェクト",
    documentation: "ドキュメント",
    download: "ダウンロード",
    issues: "Issue",
    license: "MIT ライセンス",
    platforms: ".NET MAUI · Windows と macOS",
  },
  download: {
    download: "ダウンロード",
    downloadFor: "{platform} 用をダウンロード",
    lastMac: "最後の macOS ビルド",
    alsoFor: "ほかの対応環境:",
    allReleases: "すべてのリリース",
  },
  copyCommand: "コマンドをコピー",
  readMore: "詳しく見る",
  docs: {
    menu: "ドキュメント メニュー",
    previous: "前へ",
    next: "次へ",
    sections: {
      start: "入門",
      using: "Helix の使い方",
      reference: "リファレンス",
      contributing: "開発への参加",
    },
    pages: {
      introduction: "はじめに",
      installation: "インストール",
      "quick-start": "クイックスタート",
      dashboard: "ダッシュボード",
      insights: "インサイト",
      "nas-monitor": "NAS モニター",
      "adding-drives": "ドライブの追加",
      diagnosing: "ドライブの診断",
      groups: "グループと選択",
      schedules: "スケジュール",
      files: "ファイル",
      "away-from-home": "外出先での利用",
      "tray-and-shortcuts": "通知領域とショートカット",
      "command-line": "コマンドライン",
      terminal: "ターミナル",
      "import-export": "インポートとエクスポート",
      settings: "設定とテーマ",
      security: "セキュリティ",
      platforms: "対応プラットフォーム",
      troubleshooting: "トラブルシューティング",
      architecture: "アーキテクチャ",
      development: "開発",
      releasing: "リリース",
      media: "メディアの収録",
    },
  },
  hero: {
    badge: "Windows 10 以降と macOS 15 以降",
    tagline: "NAS ドライブを、いつでもつながった状態に。",
    text: "Helix はネットワーク共有をドライブ文字に割り当てて監視し、スリープの後、別のネットワークに移ったとき、NAS が起動したときなど、接続が切れても元に戻します。接続できないときは、その理由を示します。",
    getStarted: "使ってみる",
    star: "GitHub でスターを付ける",
    protocols: "プロトコル",
    platforms: "プラットフォーム",
    license: "ライセンス",
    overviewAlt: "Helix にサインインし、ドライブ、ファイル、監査ログ、設定を順に表示する様子",
  },
  features: {
    eyebrow: "機能",
    title: "実際の使い方に合わせた設計。",
    intro:
      "1 台の NAS に 13 個の共有、外に持ち出すノート PC、夜はスリープするサーバー。Helix はそうした環境のために、Windows では Win32 WNet API、macOS では NetFS を使って作られています。",
    add: {
      title: "数秒でドライブを追加",
      text: "空いているドライブ文字を選び、サーバーと共有を入力し、何もマウントせずにテストして保存するだけです。",
      alt: "ドライブの追加シートに入力して新しいドライブを保存する様子",
    },
    diagnose: {
      title: "接続できない理由がわかる",
      text: "接続の確認が、名前、サーバー、共有、ドライブ文字を順に調べ、どのステップで失敗したかを示します。",
      alt: "サーバーが応答しないドライブで接続の確認を実行する様子",
    },
    groups: {
      title: "複数のドライブをまとめて操作",
      text: "その場限りなら行にチェックを付けて選択し、毎日使う組み合わせは「自宅」や「オフィス」のようなグループとして保存できます。",
      alt: "3 台のドライブの行にチェックを付けると選択バーが表示される様子",
    },
    themes: {
      title: "好みの外観に",
      text: "既定はダーク。ほかにシステム、ライト、ミッドナイト、アメジスト、サンド、グレイシャー、クリムゾンがあります。",
      alt: "設定で Helix のテーマを切り替える様子",
    },
    reconnect: {
      title: "自動で再接続",
      text: "監視機能が接続の切れた共有を元に戻し、ノート PC がスリープから復帰するとすぐに再接続します。",
    },
    wake: {
      title: "スリープ中の NAS を起動",
      text: "ハードウェア アドレスを保存しておくと、Helix はあきらめる前に Wake-on-LAN パケットを送ります。",
    },
    away: {
      title: "外出先でも",
      text: "ドライブを特定のネットワークに固定したり、それ以外の場所で使う VPN のアドレスを設定したりできます。",
    },
    schedules: {
      title: "スケジュール",
      text: "平日の 07:00 にオフィスを接続し、23:00 にすべてを切断できます。",
    },
    tray: {
      title: "通知領域に常駐",
      text: "通知領域からドライブを接続、切断、表示でき、接続が切れると通知が表示されます。",
    },
    script: {
      title: "スクリプトから操作",
      text: "--connect-all、--wake Z、--status を使って、実行中のアプリをタスク スケジューラから操作できます。",
    },
    encrypted: {
      title: "保存データを暗号化",
      text: "SQLCipher データベース、PBKDF2 によるパスワード保護、回復キー、AES-256-GCM のボールト エクスポート。",
    },
    languages: {
      title: "6 つの言語",
      text: "英語、フランス語、ドイツ語、オランダ語、インドネシア語、日本語を、その場で切り替えられます。",
    },
  },
  screens: {
    eyebrow: "画面",
    title: "1 つのウィンドウですべてを把握。",
    intro:
      "スクリーンショットはすべて、文書用アドレスを指すドライブを登録したデモ アカウントで、実際のアプリを収録したものです。",
    items: {
      dashboard: { label: "ダッシュボード", note: "接続、ストレージ、最近のイベント" },
      drives: { label: "ドライブ", note: "すべてのドライブの状態と操作" },
      diagnose: { label: "接続の確認", note: "ドライブが接続できない理由" },
      groups: { label: "グループ", note: "名前を付けた組み合わせをワンクリックで接続" },
      files: { label: "ファイル", note: "フォルダーの同期、比較、整理" },
      auditLog: { label: "監査ログ", note: "いつ何が起きたか" },
      settings: { label: "設定", note: "通知領域、起動、ショートカット、アイドル ロック" },
      signIn: { label: "サインイン", note: "1 人に 1 つのアカウント" },
      terminal: { label: "ターミナル", note: "同じドライブをキーボードで操作" },
    },
  },
  terminal: {
    eyebrow: "ターミナル",
    title: "同じドライブを、ターミナルから離れずに。",
    intro:
      "helix-tui は同じアカウントにサインインし、キーボードだけで操作できます。Helix の起動中は変更を Helix に渡すため、両者が食い違うことはありません。",
    alt: "helix-tui にサインインし、ドライブを確認してグループを開く様子",
  },
  security: {
    eyebrow: "セキュリティ",
    title: "資格情報は、あるべき場所に。",
    intro: "Helix は NAS のパスワードを預かるため、それにふさわしい扱いをします。",
    scriptComment: "# 実行中のアプリをスクリプトから操作する",
    waitComment: "# PowerShell は指定したときだけ終了を待つ",
    points: [
      {
        title: "暗号化されたデータベース。",
        text: "SQLCipher で暗号化した SQLite。キーはプラットフォームの安全なストアに保存します。",
      },
      {
        title: "コマンドラインには載せません。",
        text: "共有のパスワードは OS のマウント API に渡すため、ほかのプロセスからは読み取れません。",
      },
      {
        title: "忘れても戻れます。",
        text: "アカウントのパスワードを忘れても、一度限りの回復キーでリセットできます。",
      },
      {
        title: "検証済みの更新。",
        text: "ダウンロードしたリリースは、何かを置き換える前に、GitHub が公開するダイジェストと照合します。",
      },
    ],
    link: "セキュリティの説明を読む",
  },
  cta: {
    title: "展開して、登録して、ドライブを追加",
    text: "リリースは自己完結型で、ほかに何もインストールする必要はありません。.NET 11 SDK と MAUI ワークロードを使って自分でビルドすることもできます。",
  },
  notFound: {
    title: "このページは存在しません",
    text: "移動した可能性があります。すべてのページはドキュメント メニューにあります。",
    link: "ドキュメントへ移動",
  },
};
