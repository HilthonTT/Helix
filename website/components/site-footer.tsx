import Link from "next/link";

import { site } from "@/lib/site";
import { Ramp } from "./brand";
import { Logo } from "./logo";

export function SiteFooter() {
  return (
    <footer className="border-t border-ink-700">
      <div className="mx-auto flex max-w-7xl flex-col gap-8 px-5 py-12 sm:flex-row sm:items-start sm:justify-between">
        <div className="space-y-4">
          <Logo />
          <p className="max-w-xs text-sm text-mist-400">{site.tagline}.</p>
          <Ramp />
        </div>
        <div className="grid grid-cols-2 gap-x-16 gap-y-3 text-sm">
          <p className="label col-span-2 mb-1">Project</p>
          <Link href="/docs/" className="text-mist-300 hover:text-paper">
            Documentation
          </Link>
          <a href={site.releases} className="text-mist-300 hover:text-paper">
            Download
          </a>
          <a href={site.repo} className="text-mist-300 hover:text-paper">
            GitHub
          </a>
          <a href={`${site.repo}/issues`} className="text-mist-300 hover:text-paper">
            Issues
          </a>
        </div>
      </div>
      <div className="border-t border-ink-700">
        <div className="label mx-auto flex max-w-7xl justify-between px-5 py-4">
          <span>MIT licensed</span>
          <span>.NET MAUI · Windows and macOS</span>
        </div>
      </div>
    </footer>
  );
}
