import { JetBrains_Mono, Open_Sans } from "next/font/google";

import "@/app/globals.css";
import type { Locale } from "@/lib/i18n";

const openSans = Open_Sans({ subsets: ["latin"], variable: "--font-open-sans" });
const jetbrains = JetBrains_Mono({ subsets: ["latin"], variable: "--font-jetbrains" });

/** The html and body shared by every root layout. */
export function Document({ locale, children }: { locale: Locale; children: React.ReactNode }) {
  return (
    <html lang={locale} className={`${openSans.variable} ${jetbrains.variable}`}>
      <body className="min-h-screen font-sans antialiased">{children}</body>
    </html>
  );
}
