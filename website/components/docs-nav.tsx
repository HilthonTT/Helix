"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { ArrowLeft, ArrowRight } from "lucide-react";

import type { DocSection } from "@/lib/docs";

function useCurrent() {
  const path = usePathname();
  return path.endsWith("/") ? path : `${path}/`;
}

export function DocsSidebar({ sections }: { sections: DocSection[] }) {
  const current = useCurrent();
  return (
    <nav className="space-y-8 text-sm">
      {sections.map((section) => (
        <div key={section.title}>
          <p className="label mb-3 flex items-center gap-2">
            <span className="size-1.5 rounded-full bg-signal" />
            {section.title}
          </p>
          <ul className="border-l border-ink-700">
            {section.links.map((link) => {
              const active = current === link.href;
              return (
                <li key={link.href}>
                  <Link
                    href={link.href}
                    className={`-ml-px block border-l-2 py-1.5 pr-3 pl-4 transition ${
                      active
                        ? "border-signal bg-ink-850 font-medium text-paper"
                        : "border-transparent text-mist-300 hover:border-ink-600 hover:text-paper"
                    }`}
                  >
                    {link.title}
                  </Link>
                </li>
              );
            })}
          </ul>
        </div>
      ))}
    </nav>
  );
}

export function DocsPager({
  sections,
  previousLabel,
  nextLabel,
}: {
  sections: DocSection[];
  previousLabel: string;
  nextLabel: string;
}) {
  const allDocs = sections.flatMap((s) => s.links);
  const current = useCurrent();
  const index = allDocs.findIndex((d) => d.href === current);
  const prev = index > 0 ? allDocs[index - 1] : undefined;
  const next =
    index >= 0 && index < allDocs.length - 1 ? allDocs[index + 1] : undefined;
  return (
    <div className="mt-16 grid divide-y divide-ink-700 overflow-hidden rounded-lg border border-ink-700 sm:grid-cols-2 sm:divide-x sm:divide-y-0">
      {prev ? (
        <Link
          href={prev.href}
          className="group bg-panel p-5 transition hover:bg-ink-850"
        >
          <span className="label flex items-center gap-1">
            <ArrowLeft className="size-3" /> {previousLabel}
          </span>
          <span className="mt-1 block font-semibold text-paper group-hover:text-signal-soft">
            {prev.title}
          </span>
        </Link>
      ) : (
        <span className="hidden sm:block" />
      )}
      {next && (
        <Link
          href={next.href}
          className="group bg-panel p-5 text-right transition hover:bg-ink-850"
        >
          <span className="label flex items-center justify-end gap-1">
            {nextLabel} <ArrowRight className="size-3" />
          </span>
          <span className="mt-1 block font-semibold text-paper group-hover:text-signal-soft">
            {next.title}
          </span>
        </Link>
      )}
    </div>
  );
}
