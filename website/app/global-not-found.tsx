import type { Metadata } from "next";

import { Document } from "@/components/document";
import { NotFoundText } from "@/components/not-found-text";
import { rootMetadata } from "@/lib/metadata";
import { locales } from "@/lib/i18n";
import { messages } from "@/messages";

export const metadata: Metadata = { ...rootMetadata("en"), title: "404 · Helix" };

export default function GlobalNotFound() {
  return (
    <Document locale="en">
      <NotFoundText texts={Object.fromEntries(locales.map((l) => [l, messages[l].notFound]))} />
    </Document>
  );
}
