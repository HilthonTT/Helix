"use client";

import { useEffect, useState } from "react";
import { ArrowRight } from "lucide-react";

import { defaultLocale, localePath, splitPath, type Locale } from "@/lib/i18n";
import { asset } from "@/lib/site";
import type { Messages } from "@/messages";
import { Logo } from "./logo";

/** GitHub Pages serves one 404 page for every address, so the language is read from the address itself. */
export function NotFoundText({ texts }: { texts: Record<string, Messages["notFound"]> }) {
  const [locale, setLocale] = useState<Locale>(defaultLocale);

  useEffect(() => {
    const found = splitPath(window.location.pathname.slice(asset("/").length - 1)).locale;
    document.documentElement.lang = found;
    setLocale(found);
  }, []);

  const text = texts[locale];
  return (
    <main className="mx-auto flex min-h-screen max-w-xl flex-col items-start justify-center px-5">
      <Logo />
      <h1 className="mt-10 text-4xl font-extrabold tracking-tight text-paper">{text.title}</h1>
      <p className="mt-4 text-lg text-mist-300">{text.text}</p>
      <a
        href={asset(localePath(locale, "/docs/"))}
        className="mt-8 inline-flex items-center gap-2 rounded-md bg-signal px-5 py-2.5 text-sm font-semibold text-white transition hover:brightness-110"
      >
        {text.link} <ArrowRight className="size-4" />
      </a>
    </main>
  );
}
