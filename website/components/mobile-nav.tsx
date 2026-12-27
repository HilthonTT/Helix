"use client";

import { useState } from "react";
import Link from "next/link";
import { Menu, X } from "lucide-react";

/** The header's links behind a button, for screens too narrow to show them. */
export function MobileNav({
  links,
  openLabel,
  closeLabel,
}: {
  links: { href: string; label: string }[];
  openLabel: string;
  closeLabel: string;
}) {
  const [open, setOpen] = useState(false);
  const Icon = open ? X : Menu;

  return (
    <div className="md:hidden" onKeyDown={(e) => e.key === "Escape" && setOpen(false)}>
      <button
        type="button"
        aria-label={open ? closeLabel : openLabel}
        aria-expanded={open}
        onClick={() => setOpen(!open)}
        className="ml-2 flex items-center rounded-md border border-ink-600 p-2.5 transition hover:border-paper hover:text-paper"
      >
        <Icon className="size-4" />
      </button>
      {open && (
        <div className="absolute inset-x-0 top-full border-y border-ink-700 bg-panel px-5 py-2 shadow-2xl shadow-black/50">
          {links.map((l) => (
            <Link
              key={l.href}
              href={l.href}
              onClick={() => setOpen(false)}
              className="block border-b border-ink-700 py-3 text-base last:border-b-0 hover:text-paper"
            >
              {l.label}
            </Link>
          ))}
        </div>
      )}
    </div>
  );
}
