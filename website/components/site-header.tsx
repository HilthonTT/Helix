import Link from "next/link";
import { GithubIcon } from "./github-icon";

import { localePath, type Locale } from "@/lib/i18n";
import { site } from "@/lib/site";
import { messages } from "@/messages";
import { LanguageMenu } from "./language-menu";
import { Logo } from "./logo";
import { MobileNav } from "./mobile-nav";

export function SiteHeader({ locale }: { locale: Locale }) {
  const text = messages[locale].header;
  const links = [
    { href: localePath(locale, "/#features"), label: text.features },
    { href: localePath(locale, "/#screens"), label: text.screens },
    { href: localePath(locale, "/docs/"), label: text.docs },
    { href: localePath(locale, "/docs/command-line/"), label: text.commandLine },
  ];

  return (
    <header className="sticky top-0 z-40 border-b border-ink-700 bg-panel/90 backdrop-blur-xl">
      <div className="mx-auto flex h-16 max-w-7xl items-center justify-between px-5">
        <Link href={localePath(locale, "/")} aria-label={text.home}>
          <Logo />
        </Link>
        <nav className="flex items-center text-sm font-semibold text-label">
          {links.map((l) => (
            <Link
              key={l.href}
              href={l.href}
              className="hidden whitespace-nowrap px-3 py-2 transition hover:text-paper md:block"
            >
              {l.label}
            </Link>
          ))}
          <LanguageMenu label={text.language} />
          <a
            href={site.repo}
            aria-label="GitHub"
            className="ml-2 flex items-center gap-2 rounded-md border border-ink-600 px-3 py-2 transition hover:border-paper hover:text-paper"
          >
            <GithubIcon />
            <span className="hidden lg:inline">GitHub</span>
          </a>
          <MobileNav links={links} openLabel={text.openMenu} closeLabel={text.closeMenu} />
        </nav>
      </div>
    </header>
  );
}
