import type { Messages } from "./en";

export const de: Messages = {
  meta: {
    tagline: "Ihre NAS-Laufwerke, verbunden und dauerhaft verfügbar",
    description:
      "Helix ist eine Desktop-App für Windows und macOS, die NAS-Freigaben Laufwerksbuchstaben zuordnet, sie verbunden hält und Ihnen sagt, warum sich eine nicht verbinden lässt.",
  },
  header: {
    home: "Helix-Startseite",
    features: "Funktionen",
    screens: "Ansichten",
    docs: "Doku",
    commandLine: "Befehlszeile",
    language: "Sprache",
    openMenu: "Menü öffnen",
    closeMenu: "Menü schließen",
  },
  footer: {
    project: "Projekt",
    documentation: "Dokumentation",
    download: "Download",
    issues: "Issues",
    license: "Unter MIT-Lizenz",
    platforms: ".NET MAUI · Windows und macOS",
  },
  download: {
    download: "Herunterladen",
    downloadFor: "Für {platform} herunterladen",
    lastMac: "letzter macOS-Build",
    alsoFor: "Auch für",
    allReleases: "alle Releases",
  },
  copyCommand: "Befehl kopieren",
  readMore: "Weiterlesen",
  docs: {
    menu: "Dokumentationsmenü",
    previous: "Zurück",
    next: "Weiter",
    sections: {
      start: "Erste Schritte",
      using: "Helix verwenden",
      reference: "Referenz",
      contributing: "Mitwirken",
    },
    pages: {
      introduction: "Einführung",
      installation: "Installation",
      "quick-start": "Schnellstart",
      dashboard: "Das Dashboard",
      insights: "Einblicke",
      "nas-monitor": "NAS-Monitor",
      "adding-drives": "Laufwerke hinzufügen",
      diagnosing: "Diagnose eines Laufwerks",
      groups: "Gruppen & Auswahl",
      schedules: "Zeitpläne",
      files: "Dateien",
      "away-from-home": "Unterwegs",
      "tray-and-shortcuts": "Infobereich & Tastenkürzel",
      "command-line": "Befehlszeile",
      terminal: "Terminal",
      "import-export": "Import & Export",
      settings: "Einstellungen & Designs",
      security: "Sicherheit",
      platforms: "Unterstützte Plattformen",
      troubleshooting: "Fehlerbehebung",
      architecture: "Architektur",
      development: "Entwicklung",
      releasing: "Releases veröffentlichen",
      media: "Medien aufnehmen",
    },
  },
  hero: {
    badge: "Windows 10+ und macOS 15+",
    tagline: "Ihre NAS-Laufwerke, verbunden und dauerhaft verfügbar.",
    text: "Helix ordnet Netzwerkfreigaben Laufwerksbuchstaben zu, überwacht sie und holt sie nach einem Abbruch zurück: nach dem Ruhezustand, in einem neuen Netzwerk oder wenn das NAS aufwacht. Lässt sich eine nicht verbinden, sagt es Ihnen, warum.",
    getStarted: "Loslegen",
    star: "Stern auf GitHub",
    protocols: "Protokolle",
    platforms: "Plattformen",
    license: "Lizenz",
    overviewAlt: "Anmeldung bei Helix, danach ein Blick auf Laufwerke, Dateien, Prüfprotokoll und Einstellungen",
  },
  features: {
    eyebrow: "Funktionen",
    title: "Gebaut für die Laufwerke, die Sie wirklich haben.",
    intro:
      "Dreizehn Freigaben auf einem NAS, ein Laptop, der das Haus verlässt, ein Server, der nachts schläft. Genau dafür ist Helix gemacht, mit der Win32-WNet-API unter Windows und NetFS unter macOS.",
    add: {
      title: "Ein Laufwerk in Sekunden hinzufügen",
      text: "Freien Buchstaben wählen, Server und Freigabe eingeben, testen, ohne etwas einzubinden, speichern.",
      alt: "Ausfüllen des Formulars und Speichern eines neuen Laufwerks",
    },
    diagnose: {
      title: "Wissen, warum es sich nicht verbindet",
      text: "Die Verbindungsprüfung geht Name, Server, Freigabe und Buchstabe durch und sagt, welcher Schritt fehlgeschlagen ist.",
      alt: "Verbindungsprüfung für ein Laufwerk, dessen Server nicht antwortet",
    },
    groups: {
      title: "Mehrere auf einmal steuern",
      text: "Haken Sie Zeilen für eine einmalige Auswahl an, oder speichern Sie Gruppen wie Zuhause und Büro für das, was Sie täglich brauchen.",
      alt: "Anhaken von drei Laufwerkszeilen, sodass die Auswahlleiste erscheint",
    },
    themes: {
      title: "Ganz nach Ihrem Geschmack",
      text: "Standardmäßig Dunkel, dazu System, Hell, Mitternacht, Amethyst, Sand, Gletscher und Karmesin.",
      alt: "Wechsel zwischen den Designs von Helix in den Einstellungen",
    },
    reconnect: {
      title: "Verbindet von selbst wieder",
      text: "Eine Hintergrundüberwachung holt abgebrochene Freigaben zurück und legt los, sobald der Laptop aufwacht.",
    },
    wake: {
      title: "Weckt ein schlafendes NAS",
      text: "Hinterlegen Sie die Hardwareadresse, und Helix sendet ein Wake-on-LAN-Paket, bevor es aufgibt.",
    },
    away: {
      title: "Unterwegs",
      text: "Binden Sie ein Laufwerk an sein Netzwerk, oder geben Sie ihm eine VPN-Adresse für überall sonst.",
    },
    schedules: {
      title: "Zeitpläne",
      text: "Büro werktags um 07:00 verbinden, um 23:00 alles trennen.",
    },
    tray: {
      title: "Lebt im Infobereich",
      text: "Laufwerke im Infobereich verbinden, trennen und öffnen, mit einer Benachrichtigung, wenn eines abbricht.",
    },
    script: {
      title: "Skriptfähig",
      text: "--connect-all, --wake Z, --status: Steuern Sie die laufende App über die Aufgabenplanung.",
    },
    encrypted: {
      title: "Verschlüsselt gespeichert",
      text: "SQLCipher-Datenbank, PBKDF2-Passwörter, ein Wiederherstellungsschlüssel, Tresor-Exporte mit AES-256-GCM.",
    },
    languages: {
      title: "Sechs Sprachen",
      text: "Englisch, Französisch, Deutsch, Niederländisch, Indonesisch und Japanisch, im laufenden Betrieb umschaltbar.",
    },
  },
  screens: {
    eyebrow: "Ansichten",
    title: "Ein Fenster für alle Laufwerke.",
    intro:
      "Jeder Screenshot ist in der echten App aufgenommen, mit einem Demokonto, dessen Laufwerke auf Dokumentationsadressen zeigen.",
    items: {
      dashboard: { label: "Dashboard", note: "Verbindungen, Speicher und letzte Ereignisse" },
      drives: { label: "Laufwerke", note: "Jedes Laufwerk mit Status und Aktionen" },
      diagnose: { label: "Verbindungsprüfung", note: "Warum sich ein Laufwerk nicht verbindet" },
      groups: { label: "Gruppen", note: "Benannte Gruppen, mit einem Klick verbunden" },
      files: { label: "Dateien", note: "Ordner synchronisieren, vergleichen und aufräumen" },
      auditLog: { label: "Prüfprotokoll", note: "Was passiert ist und wann" },
      settings: { label: "Einstellungen", note: "Infobereich, Autostart, Tastenkürzel, Sperre" },
      signIn: { label: "Anmeldung", note: "Ein Konto pro Person" },
      terminal: { label: "Terminal", note: "Dieselben Laufwerke über die Tastatur" },
    },
  },
  terminal: {
    eyebrow: "Terminal",
    title: "Dieselben Laufwerke, ohne das Terminal zu verlassen.",
    intro:
      "helix-tui meldet sich mit demselben Konto an und wird über die Tastatur bedient. Solange Helix geöffnet ist, reicht es Ihre Änderungen dorthin weiter, sodass sich die beiden nie widersprechen.",
    alt: "Anmeldung bei helix-tui, Prüfen eines Laufwerks und Öffnen der Gruppen",
  },
  security: {
    eyebrow: "Sicherheit",
    title: "Anmeldedaten, die bleiben, wo sie hingehören.",
    intro: "Helix bewahrt die Passwörter für Ihr NAS auf und behandelt sie entsprechend.",
    scriptComment: "# die laufende App aus einem Skript steuern",
    waitComment: "# PowerShell wartet nur auf Anweisung",
    points: [
      {
        title: "Verschlüsselte Datenbank.",
        text: "SQLite mit SQLCipher, der Schlüssel liegt im sicheren Speicher der Plattform.",
      },
      {
        title: "Nie in einer Befehlszeile.",
        text: "Passwörter für Freigaben gehen an die Einbinde-API des Betriebssystems, wo kein anderer Prozess sie lesen kann.",
      },
      {
        title: "Ein Weg zurück.",
        text: "Ein einmaliger Wiederherstellungsschlüssel setzt ein vergessenes Kontopasswort zurück.",
      },
      {
        title: "Geprüfte Updates.",
        text: "Ein heruntergeladenes Release wird gegen den von GitHub veröffentlichten Hash geprüft, bevor etwas ersetzt wird.",
      },
    ],
    link: "Die Hinweise zur Sicherheit lesen",
  },
  cta: {
    title: "Entpacken, registrieren, Laufwerk hinzufügen",
    text: "Releases bringen alles mit: Sie müssen nichts weiter installieren. Oder bauen Sie Helix selbst, mit dem .NET 11 SDK und dem MAUI-Workload.",
  },
  notFound: {
    title: "Diese Seite gibt es nicht",
    text: "Vielleicht wurde sie verschoben. Das Dokumentationsmenü listet alle Seiten auf.",
    link: "Zur Dokumentation",
  },
};
