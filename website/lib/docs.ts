import { messages, type Messages } from "@/messages";
import { localePath, type Locale } from "./i18n";

export type DocPage = keyof Messages["docs"]["pages"];
export type DocLink = { title: string; href: string };
export type DocSection = { title: string; links: DocLink[] };

/** Order of the docs sidebar and the previous/next links. Each page is content/<locale>/<page>.mdx. */
const order: { section: keyof Messages["docs"]["sections"]; pages: DocPage[] }[] = [
  { section: "start", pages: ["introduction", "installation", "quick-start"] },
  {
    section: "using",
    pages: [
      "dashboard",
      "insights",
      "nas-monitor",
      "adding-drives",
      "diagnosing",
      "groups",
      "schedules",
      "files",
      "away-from-home",
      "tray-and-shortcuts",
      "command-line",
      "terminal",
      "import-export",
      "settings",
    ],
  },
  { section: "reference", pages: ["security", "platforms", "troubleshooting"] },
  { section: "contributing", pages: ["architecture", "development", "releasing", "media"] },
];

/** The introduction is the docs' front page. */
const frontPage: DocPage = "introduction";

export const docPages: DocPage[] = order.flatMap((s) => s.pages);

export const docParams = docPages.map((page) => ({ slug: page === frontPage ? [] : [page] }));

export function docPath(page: DocPage): string {
  return page === frontPage ? "/docs/" : `/docs/${page}/`;
}

export function pageOf(slug: string[] | undefined): DocPage | undefined {
  const name = slug?.join("/") ?? frontPage;
  return docPages.find((page) => page === name);
}

export function docSections(locale: Locale): DocSection[] {
  const { sections, pages } = messages[locale].docs;
  return order.map((s) => ({
    title: sections[s.section],
    links: s.pages.map((page) => ({ title: pages[page], href: localePath(locale, docPath(page)) })),
  }));
}
