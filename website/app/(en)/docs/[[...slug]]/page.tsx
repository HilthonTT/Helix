import { DocsPage, docMetadata } from "@/components/docs-page";
import { docParams } from "@/lib/docs";

type Props = { params: Promise<{ slug?: string[] }> };

export const dynamicParams = false;

export function generateStaticParams() {
  return docParams;
}

export async function generateMetadata({ params }: Props) {
  return docMetadata("en", (await params).slug);
}

export default async function Page({ params }: Props) {
  return <DocsPage locale="en" slug={(await params).slug} />;
}
