"use client";

import { useEffect, useState } from "react";
import { Download } from "lucide-react";

import {
  detectPlatform,
  fetchDownloads,
  formatSize,
  platformLabels,
  platforms,
  type Platform,
  type PlatformDownload,
} from "@/lib/releases";
import { site } from "@/lib/site";
import type { Messages } from "@/messages";

type Downloads = Partial<Record<Platform, PlatformDownload>>;

/**
 * Links straight to the release archive for the visitor's OS, so the download starts in place
 * instead of sending them to GitHub's releases page. Until the release list arrives (or if GitHub
 * cannot be reached) every link points at the releases page, so the button always works.
 */
export function DownloadButton({
  text,
  showOthers = true,
  align = "center",
}: {
  text: Messages["download"];
  showOthers?: boolean;
  align?: "center" | "start";
}) {
  const [platform, setPlatform] = useState<Platform | null>(null);
  const [downloads, setDownloads] = useState<Downloads>({});

  useEffect(() => {
    const controller = new AbortController();

    detectPlatform().then(setPlatform);
    fetchDownloads(controller.signal)
      .then(setDownloads)
      .catch(() => setDownloads({}));

    return () => controller.abort();
  }, []);

  const primary = platform ? downloads[platform] : undefined;
  const others = platforms.filter((p) => p !== platform && downloads[p]);

  const label = platform ? text.downloadFor.replace("{platform}", platformLabels[platform]) : text.download;

  return (
    <div className={`flex flex-col gap-2 ${align === "start" ? "items-start" : "items-center"}`}>
      <a
        href={primary?.url ?? site.releases}
        download={primary ? "" : undefined}
        className="inline-flex items-center justify-center gap-2 whitespace-nowrap rounded-md border border-signal bg-signal px-5 py-2.5 text-sm font-semibold text-white transition hover:brightness-110"
      >
        <Download className="size-4" /> {label}
      </a>

      {primary && (
        <span className="font-mono text-xs text-mist-400">
          {primary.tag} · {formatSize(primary.size)} zip
          {primary.platform === "macos" && ` · ${text.lastMac}`}
        </span>
      )}

      {showOthers && others.length > 0 && (
        <span className={`text-xs text-mist-400 ${align === "start" ? "w-0 min-w-full whitespace-nowrap" : ""}`}>
          {text.alsoFor}{" "}
          {others.map((p, index) => (
            <span key={p}>
              {index > 0 && " · "}
              <a
                href={downloads[p]!.url}
                download=""
                className="underline decoration-white/20 underline-offset-2 transition hover:text-white"
              >
                {platformLabels[p]}
              </a>
            </span>
          ))}
          {" · "}
          <a
            href={site.releases}
            className="underline decoration-white/20 underline-offset-2 transition hover:text-white"
          >
            {text.allReleases}
          </a>
        </span>
      )}
    </div>
  );
}
