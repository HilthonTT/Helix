import type { MDXComponents } from "mdx/types";
import Link from "next/link";
import { Info, TriangleAlert } from "lucide-react";

import { localePath, type Locale } from "@/lib/i18n";
import { messages } from "@/messages";
import { DownloadButton } from "./download-button";
import { Media } from "./media";

function Callout({ type = "info", children }: { type?: "info" | "warn"; children: React.ReactNode }) {
  const warn = type === "warn";
  const Icon = warn ? TriangleAlert : Info;
  return (
    <div
      className={`not-prose my-6 flex gap-3 rounded-lg border border-l-[3px] p-4 text-sm leading-relaxed ${
        warn ? "border-ink-700 border-l-warning bg-warning/5 text-mist-100" : "border-ink-700 border-l-signal bg-ink-850 text-mist-100"
      }`}
    >
      <Icon className={`mt-0.5 size-4 shrink-0 ${warn ? "text-warning" : "text-signal-soft"}`} />
      <div className="min-w-0 [&_a]:font-medium [&_a]:text-signal-soft [&_a:hover]:underline [&_code]:rounded [&_code]:[overflow-wrap:anywhere] [&_code]:bg-white/10 [&_code]:px-1 [&_code]:font-mono">{children}</div>
    </div>
  );
}

function Kbd({ children }: { children: React.ReactNode }) {
  return (
    <kbd className="rounded border border-ink-600 bg-ink-800 px-1.5 py-0.5 font-mono text-[0.8em] text-mist-100">
      {children}
    </kbd>
  );
}

/** A table that scrolls on its own when the screen is too narrow for it. */
function Table(props: React.ComponentProps<"table">) {
  return (
    <div className="my-8 overflow-x-auto">
      <table {...props} />
    </div>
  );
}

/** What a docs page may use. Its links are written without a language and stay in the reader's own. */
export function mdxParts(locale: Locale): MDXComponents {
  return {
    a: ({ href = "", ...props }) =>
      href.startsWith("/") ? <Link href={localePath(locale, href)} {...props} /> : <a href={href} {...props} />,
    table: Table,
    Media,
    Callout,
    Kbd,
    DownloadButton: (props: { align?: "center" | "start" }) => (
      <DownloadButton text={messages[locale].download} {...props} />
    ),
  };
}
