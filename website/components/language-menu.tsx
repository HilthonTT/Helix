"use client";

import { useEffect, useRef, useState } from "react";
import { usePathname } from "next/navigation";
import { Check, Globe } from "lucide-react";

import { localeNames, localePath, locales, splitPath } from "@/lib/i18n";
import { asset } from "@/lib/site";

/** Opens the page being read in another language. A plain link, since the whole document changes with it. */
export function LanguageMenu({ label }: { label: string }) {
  const [open, setOpen] = useState(false);
  const root = useRef<HTMLDivElement>(null);
  const { locale, path } = splitPath(usePathname());

  useEffect(() => {
    if (!open) return;
    const close = (e: PointerEvent) => {
      if (!root.current?.contains(e.target as Node)) setOpen(false);
    };
    document.addEventListener("pointerdown", close);
    return () => document.removeEventListener("pointerdown", close);
  }, [open]);

  return (
    <div ref={root} className="relative ml-2" onKeyDown={(e) => e.key === "Escape" && setOpen(false)}>
      <button
        type="button"
        aria-label={`${label}: ${localeNames[locale]}`}
        aria-expanded={open}
        onClick={() => setOpen(!open)}
        className="flex items-center gap-2 rounded-md border border-ink-600 px-3 py-2 uppercase transition hover:border-paper hover:text-paper"
      >
        <Globe className="size-4" /> {locale}
      </button>
      {open && (
        <ul className="absolute right-0 top-full mt-2 w-52 rounded-lg border border-ink-600 bg-ink-800 p-1 shadow-2xl shadow-black/50">
          {locales.map((l) => (
            <li key={l}>
              <a
                href={asset(localePath(l, path))}
                hrefLang={l}
                lang={l}
                aria-current={l === locale ? "true" : undefined}
                className={`flex items-center justify-between rounded-md px-3 py-2 transition hover:bg-ink-700 hover:text-paper ${
                  l === locale ? "text-paper" : ""
                }`}
              >
                {localeNames[l]}
                {l === locale && <Check className="size-4 text-signal-soft" />}
              </a>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}
