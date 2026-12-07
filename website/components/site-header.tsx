import Link from "next/link";
import { GithubIcon } from "./github-icon";

import { site } from "@/lib/site";
import { Logo } from "./logo";

const links = [
  { href: "/#features", label: "Features" },
  { href: "/#screens", label: "Screens" },
  { href: "/docs/", label: "Docs" },
  { href: "/docs/command-line/", label: "Command line" },
];

export function SiteHeader() {
  return (
    <header className="sticky top-0 z-40 border-b border-ink-700 bg-panel/90 backdrop-blur-xl">
      <div className="mx-auto flex h-16 max-w-7xl items-center justify-between px-5">
        <Link href="/" aria-label="Helix home">
          <Logo />
        </Link>
        <nav className="flex items-center gap-1 font-mono text-xs uppercase tracking-widest text-label">
          {links.map((l) => (
            <Link
              key={l.href}
              href={l.href}
              className="hidden px-3 py-2 transition hover:text-paper sm:block"
            >
              {l.label}
            </Link>
          ))}
          <a
            href={site.repo}
            className="ml-2 flex items-center gap-2 border border-ink-600 px-3 py-2 transition hover:border-paper hover:text-paper"
          >
            <GithubIcon />
            <span className="hidden sm:inline">GitHub</span>
          </a>
        </nav>
      </div>
    </header>
  );
}
