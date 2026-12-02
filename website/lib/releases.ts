export type Platform = "win-x64" | "win-arm64" | "macos";

export type PlatformDownload = {
  platform: Platform;
  label: string;
  tag: string;
  url: string;
  size: number;
};

export const platformLabels: Record<Platform, string> = {
  "win-x64": "Windows (x64)",
  "win-arm64": "Windows (ARM64)",
  macos: "macOS",
};

export const platforms: Platform[] = ["win-x64", "win-arm64", "macos"];

const releasesApi = "https://api.github.com/repos/HilthonTT/Helix/releases?per_page=30";

type GitHubAsset = { name: string; browser_download_url: string; size: number };
type GitHubRelease = { tag_name: string; draft: boolean; prerelease: boolean; assets: GitHubAsset[] };

/**
 * The newest stable release that carries an archive for each platform. Asset names are
 * Helix-<tag>-<moniker>.zip, the same exact `-<moniker>.` + `.zip` match the in-app updater uses,
 * so a manifest such as Helix-<tag>-signatures.txt is never picked. A platform missing from the
 * latest release (macOS since 2.4.0) falls back to the newest release that still has it.
 */
export async function fetchDownloads(signal?: AbortSignal): Promise<Partial<Record<Platform, PlatformDownload>>> {
  const response = await fetch(releasesApi, {
    headers: { Accept: "application/vnd.github+json" },
    signal,
  });

  if (!response.ok) {
    throw new Error(`GitHub answered ${response.status}`);
  }

  const releases = ((await response.json()) as GitHubRelease[]).filter((r) => !r.draft && !r.prerelease);
  const found: Partial<Record<Platform, PlatformDownload>> = {};

  for (const platform of platforms) {
    for (const release of releases) {
      const asset = release.assets.find(
        (a) => a.name.includes(`-${platform}.`) && a.name.toLowerCase().endsWith(".zip"),
      );

      if (asset) {
        found[platform] = {
          platform,
          label: platformLabels[platform],
          tag: release.tag_name,
          url: asset.browser_download_url,
          size: asset.size,
        };
        break;
      }
    }
  }

  return found;
}

type UADataLike = {
  platform?: string;
  getHighEntropyValues?: (hints: string[]) => Promise<{ architecture?: string; bitness?: string }>;
};

/** Best guess at the visitor's platform; null when it is neither Windows nor a Mac. */
export async function detectPlatform(): Promise<Platform | null> {
  if (typeof navigator === "undefined") {
    return null;
  }

  const uaData = (navigator as Navigator & { userAgentData?: UADataLike }).userAgentData;
  const platform = (uaData?.platform || navigator.platform || "").toLowerCase();
  const agent = navigator.userAgent.toLowerCase();

  const isWindows = platform.includes("win") || agent.includes("windows");
  const isMac = !isWindows && (platform.includes("mac") || agent.includes("mac os x")) && !/iphone|ipad|ipod/.test(agent);

  if (isMac) {
    return "macos";
  }

  if (!isWindows) {
    return null;
  }

  if (agent.includes("arm64") || agent.includes("aarch64")) {
    return "win-arm64";
  }

  try {
    const hints = await uaData?.getHighEntropyValues?.(["architecture", "bitness"]);
    if (hints?.architecture === "arm") {
      return "win-arm64";
    }
  } catch {
    // Browsers may refuse high-entropy hints; x64 is the safe default.
  }

  return "win-x64";
}

export function formatSize(bytes: number): string {
  return `${(bytes / (1024 * 1024)).toFixed(0)} MB`;
}
