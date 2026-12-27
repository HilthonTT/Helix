import type { Metadata } from "next";
import type { MDXContent } from "mdx/types";
import { notFound } from "next/navigation";

import { docPath, pageOf, type DocPage } from "@/lib/docs";
import type { Locale } from "@/lib/i18n";
import { alternates } from "@/lib/metadata";
import { mdxParts } from "./mdx-parts";

type DocModule = { default: MDXContent; metadata: Metadata };

function load(locale: Locale, page: DocPage): Promise<DocModule> {
  return import(`@/content/${locale}/${page}.mdx`);
}

export async function docMetadata(locale: Locale, slug: string[] | undefined): Promise<Metadata> {
  const page = pageOf(slug) ?? notFound();
  const { metadata } = await load(locale, page);
  return { ...metadata, alternates: alternates(locale, docPath(page)) };
}

export async function DocsPage({ locale, slug }: { locale: Locale; slug: string[] | undefined }) {
  const page = pageOf(slug) ?? notFound();
  const { default: Content } = await load(locale, page);
  return <Content components={mdxParts(locale)} />;
}
