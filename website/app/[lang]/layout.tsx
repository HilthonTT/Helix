import { Document } from "@/components/document";
import { translatedLocales, type Locale } from "@/lib/i18n";
import { rootMetadata } from "@/lib/metadata";

type Props = { children: React.ReactNode; params: Promise<{ lang: string }> };

export const dynamicParams = false;

export function generateStaticParams() {
  return translatedLocales.map((lang) => ({ lang }));
}

export async function generateMetadata({ params }: Props) {
  return rootMetadata((await params).lang as Locale);
}

export default async function TranslatedLayout({ children, params }: Props) {
  return <Document locale={(await params).lang as Locale}>{children}</Document>;
}
