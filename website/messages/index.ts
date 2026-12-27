import type { Locale } from "@/lib/i18n";
import { de } from "./de";
import { en, type Messages } from "./en";
import { fr } from "./fr";
import { id } from "./id";
import { ja } from "./ja";
import { nl } from "./nl";

export type { Messages };

export const messages: Record<Locale, Messages> = { en, de, fr, id, ja, nl };
