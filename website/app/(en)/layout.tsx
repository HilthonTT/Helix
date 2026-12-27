import { Document } from "@/components/document";
import { rootMetadata } from "@/lib/metadata";

export const metadata = rootMetadata("en");

export default function EnglishLayout({ children }: { children: React.ReactNode }) {
  return <Document locale="en">{children}</Document>;
}
