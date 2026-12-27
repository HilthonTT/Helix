import { HomePage } from "@/components/home-page";
import type { Locale } from "@/lib/i18n";
import { alternates } from "@/lib/metadata";

type Props = { params: Promise<{ lang: string }> };

export async function generateMetadata({ params }: Props) {
  return { alternates: alternates((await params).lang as Locale, "/") };
}

export default async function Page({ params }: Props) {
  return <HomePage locale={(await params).lang as Locale} />;
}
