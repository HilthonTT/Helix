import { DocsLayout } from "@/components/docs-layout";
import type { Locale } from "@/lib/i18n";

type Props = { children: React.ReactNode; params: Promise<{ lang: string }> };

export default async function Layout({ children, params }: Props) {
  return <DocsLayout locale={(await params).lang as Locale}>{children}</DocsLayout>;
}
