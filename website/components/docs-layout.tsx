import { DocsPager, DocsSidebar } from "@/components/docs-nav";
import { SiteFooter } from "@/components/site-footer";
import { SiteHeader } from "@/components/site-header";
import { docSections } from "@/lib/docs";
import type { Locale } from "@/lib/i18n";
import { messages } from "@/messages";

export function DocsLayout({ locale, children }: { locale: Locale; children: React.ReactNode }) {
  const text = messages[locale].docs;
  const sections = docSections(locale);
  return (
    <>
      <SiteHeader locale={locale} />
      <div className="mx-auto grid max-w-7xl gap-10 px-5 lg:grid-cols-[15rem_1fr] lg:gap-0">
        <aside className="hidden border-r border-ink-700 lg:block">
          <div className="sticky top-16 max-h-[calc(100vh-4rem)] overflow-y-auto overscroll-contain py-10 pr-4">
            <DocsSidebar sections={sections} />
          </div>
        </aside>
        <main className="min-w-0 py-10 lg:py-14 lg:pl-12">
          <details className="mb-8 rounded-lg border border-ink-700 p-4 lg:hidden">
            <summary className="label cursor-pointer">{text.menu}</summary>
            <div className="mt-4">
              <DocsSidebar sections={sections} />
            </div>
          </details>
          <article className="prose prose-invert max-w-3xl prose-headings:tracking-tight prose-headings:text-paper prose-h1:text-4xl sm:prose-h1:text-5xl prose-h1:font-extrabold prose-h2:font-bold prose-a:text-signal-soft prose-a:no-underline hover:prose-a:underline prose-strong:text-paper prose-th:text-mist-100 prose-td:text-mist-300">
            {children}
          </article>
          <div className="max-w-3xl">
            <DocsPager sections={sections} previousLabel={text.previous} nextLabel={text.next} />
          </div>
        </main>
      </div>
      <SiteFooter locale={locale} />
    </>
  );
}
