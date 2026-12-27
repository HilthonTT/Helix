"use client";

import { useState } from "react";

import { asset } from "@/lib/site";
import type { Messages } from "@/messages";

const files = {
  dashboard: "dashboard.png",
  drives: "drives.png",
  diagnose: "diagnose.png",
  groups: "groups.png",
  files: "files.png",
  auditLog: "audit-log.png",
  settings: "settings.png",
  signIn: "sign-in.png",
  terminal: "tui.png",
};

type Screen = keyof typeof files;

const screens = Object.keys(files) as Screen[];

/** A screenshot of each part of the app, picked from a list. */
export function ScreenGallery({ items }: { items: Messages["screens"]["items"] }) {
  const [active, setActive] = useState<Screen>("dashboard");
  return (
    <div className="grid grid-cols-[minmax(0,1fr)] gap-8 lg:grid-cols-[17rem_1fr]">
      <div className="flex gap-px overflow-x-auto rounded-lg border border-ink-700 bg-ink-700 lg:flex-col lg:self-start lg:overflow-hidden">
        {screens.map((s) => (
          <button
            key={s}
            type="button"
            onClick={() => setActive(s)}
            className={`flex shrink-0 flex-col border-l-[3px] px-4 py-3 text-left text-sm transition ${
              active === s
                ? "border-signal bg-ink-850 text-paper"
                : "border-transparent bg-panel text-mist-300 hover:bg-ink-850 hover:text-paper"
            }`}
          >
            <span className="text-sm font-semibold">{items[s].label}</span>
            <span className="mt-1 text-xs text-mist-400">{items[s].note}</span>
          </button>
        ))}
      </div>
      {/* eslint-disable-next-line @next/next/no-img-element */}
      <img
        src={asset(`/media/${files[active]}`)}
        alt={`Helix: ${items[active].label}`}
        className="aspect-[1600/863] w-full self-start rounded-lg border border-ink-600 bg-ink-950 object-contain shadow-2xl shadow-black/50"
      />
    </div>
  );
}
