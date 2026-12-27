export const defaultLocale = "en";

/** The app's own six languages. English keeps the bare URLs, the others live under /<locale>/. */
export const localeNames = {
  en: "English",
  de: "Deutsch",
  fr: "Français",
  id: "Bahasa Indonesia",
  ja: "日本語",
  nl: "Nederlands",
};

export type Locale = keyof typeof localeNames;

export const locales = Object.keys(localeNames) as Locale[];
export const translatedLocales = locales.filter((locale) => locale !== defaultLocale);

export function localePath(locale: Locale, path: string): string {
  return locale === defaultLocale ? path : `/${locale}${path}`;
}

/** Splits /de/docs/files/ into its language and the path every language shares. */
export function splitPath(pathname: string): { locale: Locale; path: string } {
  const [, first, ...rest] = pathname.split("/");
  const locale = translatedLocales.find((l) => l === first);
  const path = locale ? `/${rest.join("/")}` : pathname;
  return { locale: locale ?? defaultLocale, path: path.endsWith("/") ? path : `${path}/` };
}
