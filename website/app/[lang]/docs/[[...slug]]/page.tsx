import { DocsPage, docMetadata } from "@/components/docs-page";
import { docParams } from "@/lib/docs";
import type { Locale } from "@/lib/i18n";

type Props = { params: Promise<{ lang: string; slug?: string[] }> };

export const dynamicParams = false;

export function generateStaticParams() {
  return docParams;
}

export async function generateMetadata({ params }: Props) {
  const { lang, slug } = await params;
  return docMetadata(lang as Locale, slug);
}

export default async function Page({ params }: Props) {
  const { lang, slug } = await params;
  return <DocsPage locale={lang as Locale} slug={slug} />;
}
