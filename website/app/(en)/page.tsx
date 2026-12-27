import { HomePage } from "@/components/home-page";
import { alternates } from "@/lib/metadata";

export const metadata = { alternates: alternates("en", "/") };

export default function Page() {
  return <HomePage locale="en" />;
}
