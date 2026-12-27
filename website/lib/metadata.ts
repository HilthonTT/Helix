import type { Metadata } from "next";

import { messages } from "@/messages";
import { defaultLocale, localePath, locales, type Locale } from "./i18n";
import { asset, site } from "./site";

/** Tells search engines which pages are the same one in another language. */
export function alternates(locale: Locale, path: string): Metadata["alternates"] {
  return {
    canonical: asset(localePath(locale, path)),
    languages: {
      ...Object.fromEntries(locales.map((l) => [l, asset(localePath(l, path))])),
      "x-default": asset(localePath(defaultLocale, path)),
    },
  };
}

export function rootMetadata(locale: Locale): Metadata {
  const { tagline, description } = messages[locale].meta;
  return {
    metadataBase: new URL(site.origin),
    title: { default: `${site.name} — ${tagline}`, template: `%s · ${site.name}` },
    description,
    icons: { icon: asset("/favicon.svg") },
  };
}
