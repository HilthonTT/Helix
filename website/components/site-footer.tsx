import Link from "next/link";

import { localePath, type Locale } from "@/lib/i18n";
import { site } from "@/lib/site";
import { messages } from "@/messages";
import { Logo } from "./logo";

export function SiteFooter({ locale }: { locale: Locale }) {
  const { footer: text, hero } = messages[locale];
  return (
    <footer className="border-t border-ink-700">
      <div className="mx-auto flex max-w-7xl flex-col gap-8 px-5 py-12 sm:flex-row sm:items-start sm:justify-between">
        <div className="space-y-4">
          <Logo />
          <p className="max-w-xs text-sm text-mist-400">{hero.tagline}</p>
        </div>
        <div className="grid grid-cols-2 gap-x-16 gap-y-3 text-sm">
          <p className="label col-span-2 mb-1">{text.project}</p>
          <Link href={localePath(locale, "/docs/")} className="text-mist-300 hover:text-paper">
            {text.documentation}
          </Link>
          <a href={site.releases} className="text-mist-300 hover:text-paper">
            {text.download}
          </a>
          <a href={site.repo} className="text-mist-300 hover:text-paper">
            GitHub
          </a>
          <a href={`${site.repo}/issues`} className="text-mist-300 hover:text-paper">
            {text.issues}
          </a>
        </div>
      </div>
      <div className="border-t border-ink-700">
        <div className="label mx-auto flex max-w-7xl flex-wrap justify-between gap-x-6 gap-y-1 px-5 py-4">
          <span>{text.license}</span>
          <span>{text.platforms}</span>
        </div>
      </div>
    </footer>
  );
}
