import Link from "next/link";
import {
  AlarmClock,
  ArrowRight,
  BellRing,
  FolderSync,
  Globe,
  KeyRound,
  Languages,
  Layers,
  LockKeyhole,
  Palette,
  Power,
  Stethoscope,
  Terminal,
  Wifi,
} from "lucide-react";

import { CopyCommand } from "@/components/copy-command";
import { DownloadButton } from "@/components/download-button";
import { GithubIcon } from "@/components/github-icon";
import { Media } from "@/components/media";
import { HeroHelix } from "@/components/brand";
import { ScreenGallery } from "@/components/screen-gallery";
import { SiteFooter } from "@/components/site-footer";
import { SiteHeader } from "@/components/site-header";
import { site } from "@/lib/site";

function Section({
  id,
  index,
  eyebrow,
  title,
  intro,
  children,
}: {
  id?: string;
  index: string;
  eyebrow: string;
  title: React.ReactNode;
  intro?: string;
  children: React.ReactNode;
}) {
  return (
    <section id={id} className="mx-auto max-w-7xl scroll-mt-24 px-5 py-24">
      <div className="label flex items-center gap-3 border-t border-ink-700 pt-6">
        <span className="size-2 rounded-full bg-signal" />
        <span className="text-paper">{index}</span>
        <span>/</span>
        <span>{eyebrow}</span>
      </div>
      <h2 className="mt-6 max-w-3xl text-4xl font-extrabold tracking-tight text-balance text-paper sm:text-5xl">
        {title}
      </h2>
      {intro && <p className="mt-5 max-w-2xl text-lg leading-relaxed text-pretty text-mist-300">{intro}</p>}
      <div className="mt-12">{children}</div>
    </section>
  );
}

function Showcase({
  title,
  text,
  media,
  alt,
  href,
  icon: Icon,
}: {
  title: string;
  text: string;
  media: string;
  alt: string;
  href: string;
  icon: React.ComponentType<{ className?: string }>;
}) {
  return (
    <div className="group flex flex-col bg-panel">
      <div className="p-7 pb-0">
        <Icon className="size-5 text-signal-soft" />
        <h3 className="mt-4 text-lg font-semibold text-paper">{title}</h3>
        <p className="mt-1.5 text-sm leading-relaxed text-mist-300">{text}</p>
        <Link
          href={href}
          className="mt-3 inline-flex items-center gap-1.5 text-sm font-semibold text-signal-soft hover:text-paper"
        >
          Read more <ArrowRight className="size-3.5" />
        </Link>
      </div>
      <div className="mt-6 flex-1 px-7 pb-7">
        <Media src={media} alt={alt} className="transition duration-500 group-hover:-translate-y-0.5" />
      </div>
    </div>
  );
}

const capabilities = [
  {
    icon: Wifi,
    title: "Reconnects on its own",
    text: "A watchdog brings dropped shares back, and catches up the moment the laptop wakes.",
  },
  {
    icon: Power,
    title: "Wakes a sleeping NAS",
    text: "Store its hardware address and Helix sends a Wake-on-LAN packet before giving up.",
  },
  {
    icon: Globe,
    title: "Away from home",
    text: "Pin a drive to its network, or give it a VPN address to use everywhere else.",
  },
  {
    icon: AlarmClock,
    title: "Schedules",
    text: "Connect Office at 07:00 on weekdays, take everything down at 23:00.",
  },
  {
    icon: BellRing,
    title: "Lives in the tray",
    text: "Connect, disconnect and open drives from the tray, with a toast when one drops.",
  },
  {
    icon: Terminal,
    title: "Scriptable",
    text: "--connect-all, --wake Z, --status: drive the running app from Task Scheduler.",
  },
  {
    icon: KeyRound,
    title: "Encrypted at rest",
    text: "SQLCipher database, PBKDF2 passwords, a recovery key, AES-256-GCM vault exports.",
  },
  {
    icon: Languages,
    title: "Six languages",
    text: "English, French, German, Dutch, Indonesian and Japanese, switched live.",
  },
];

function Hero() {
  return (
    <section className="border-b border-ink-700">
      <div className="mx-auto grid max-w-7xl lg:grid-cols-[minmax(0,1.2fr)_minmax(0,0.8fr)]">
        <div className="px-5 pt-16 pb-14 sm:pt-24 lg:pr-14 lg:pb-20">
          <a
            href={site.releases}
            className="label inline-flex items-center gap-2 rounded-full border border-ink-700 px-3 py-1.5 transition hover:border-ink-600 hover:text-paper"
          >
            <span className="size-1.5 rounded-full bg-success" />
            Windows 10+ and macOS 15+
            <ArrowRight className="size-3" />
          </a>
          <h1 className="mt-10">
            <span className="wordmark block text-8xl text-paper sm:text-[9.5rem]">Helix</span>
            <span className="mt-8 block max-w-xl text-2xl font-semibold tracking-tight text-balance text-paper sm:text-3xl">
              Your NAS drives, connected and kept that way.
            </span>
          </h1>
          <p className="mt-5 max-w-xl text-lg leading-relaxed text-pretty text-mist-300">
            Helix maps network shares to drive letters, watches them, and brings them back when they drop: after sleep,
            on a new network, or when the NAS wakes up. When one will not connect, it tells you why.
          </p>
          <div className="mt-10 flex flex-wrap items-start gap-3">
            <DownloadButton align="start" />
            <Link
              href="/docs/quick-start/"
              className="inline-flex items-center gap-2 rounded-md border border-ink-600 px-5 py-2.5 text-sm font-semibold text-paper transition hover:border-mist-400"
            >
              Get started <ArrowRight className="size-4" />
            </Link>
            <a
              href={site.repo}
              className="inline-flex items-center gap-2 rounded-md border border-ink-600 px-5 py-2.5 text-sm font-semibold text-paper transition hover:border-mist-400"
            >
              <GithubIcon /> Star on GitHub
            </a>
          </div>
          <dl className="mt-14 grid max-w-xl grid-cols-3 border-t border-ink-700 pt-6">
            {[
              ["Protocols", "SMB · WebDAV · NFS"],
              ["Platforms", "Windows · macOS"],
              ["License", "MIT"],
            ].map(([term, value]) => (
              <div key={term}>
                <dt className="label">{term}</dt>
                <dd className="mt-1.5 text-sm text-paper">{value}</dd>
              </div>
            ))}
          </dl>
        </div>

        <div className="bg-dots relative hidden items-center justify-center overflow-hidden border-l border-ink-700 lg:flex">
          <div
            aria-hidden
            className="absolute inset-0 bg-[radial-gradient(circle_at_55%_45%,rgb(47_107_232/0.16),transparent_60%)]"
          />
          <HeroHelix className="relative h-[34rem] w-auto" />
        </div>
      </div>
    </section>
  );
}

export default function Home() {
  return (
    <>
      <SiteHeader />
      <main>
        <Hero />

        <div className="mx-auto max-w-6xl px-5 pt-16">
          <Media
            src="overview.gif"
            alt="Signing in to Helix, then visiting the drives, files, audit log and settings"
            priority
          />
        </div>

        <Section
          id="features"
          index="01"
          eyebrow="Features"
          title="Built for the drives you actually have."
          intro="Thirteen shares on one NAS, a laptop that leaves the house, a server that sleeps at night. Helix is written around that, on the Win32 WNet API on Windows and NetFS on macOS."
        >
          <div className="grid gap-px overflow-hidden rounded-t-lg border border-ink-700 bg-ink-700 lg:grid-cols-2">
            <Showcase
              icon={FolderSync}
              title="Add a drive in seconds"
              text="Pick a free letter, type the server and the share, test it without mounting anything, save."
              media="add-drive.gif"
              alt="Filling in the add-drive sheet and saving a new drive"
              href="/docs/adding-drives/"
            />
            <Showcase
              icon={Stethoscope}
              title="Know why it will not connect"
              text="The connection check walks the name, the server, the share and the letter, and says which step failed."
              media="diagnose.gif"
              alt="Running the connection check on a drive whose server does not answer"
              href="/docs/diagnosing/"
            />
            <Showcase
              icon={Layers}
              title="Act on several at once"
              text="Tick rows for a one-off selection, or save groups like Home and Office for the sets you use daily."
              media="selection.gif"
              alt="Ticking three drive rows so the selection bar appears"
              href="/docs/groups/"
            />
            <Showcase
              icon={Palette}
              title="Make it yours"
              text="Dark by default, plus System, Light, Midnight, Amethyst, Sand, Glacier and Crimson."
              media="themes.gif"
              alt="Switching between Helix's themes in Settings"
              href="/docs/settings/"
            />
          </div>

          <div className="grid gap-px overflow-hidden rounded-b-lg border-x border-b border-ink-700 bg-ink-700 sm:grid-cols-2 lg:grid-cols-4">
            {capabilities.map(({ icon: Icon, title, text }) => (
              <div key={title} className="bg-panel p-7 transition hover:bg-ink-850">
                <Icon className="size-5 text-signal-soft" />
                <h3 className="mt-4 font-semibold text-paper">{title}</h3>
                <p className="mt-1.5 text-sm leading-relaxed text-mist-300">{text}</p>
              </div>
            ))}
          </div>
        </Section>

        <Section
          id="screens"
          index="02"
          eyebrow="Screens"
          title="One window, the whole estate."
          intro="Every screenshot is recorded from the real app against a demo account whose drives point at documentation addresses."
        >
          <ScreenGallery />
        </Section>

        <Section
          index="03"
          eyebrow="Terminal"
          title="The same drives, without leaving the terminal."
          intro="helix-tui signs in to the same account and works from the keyboard. While Helix is open it passes your changes to it, so the two never disagree."
        >
          <Media src="tui.gif" alt="Signing in to helix-tui, checking a drive and opening the groups" />
          <Link
            href="/docs/terminal/"
            className="mt-6 inline-flex items-center gap-1.5 text-sm font-semibold text-signal-soft hover:text-paper"
          >
            Read more <ArrowRight className="size-3.5" />
          </Link>
        </Section>

        <Section
          index="04"
          eyebrow="Security"
          title="Credentials that stay where they belong."
          intro="Helix holds the passwords to your NAS, so it treats them that way."
        >
          <div className="grid items-start gap-10 lg:grid-cols-2">
            <div className="overflow-hidden rounded-lg border border-ink-700">
              <div className="flex items-center justify-between border-b border-ink-700 px-5 py-3">
                <span className="label">PowerShell</span>
                <span className="flex gap-1.5">
                  <span className="size-2 rounded-full bg-ink-600" />
                  <span className="size-2 rounded-full bg-ink-600" />
                  <span className="size-2 rounded-full bg-signal" />
                </span>
              </div>
              <pre className="overflow-x-auto bg-ink-950 p-6 font-mono text-[0.85rem] leading-7 text-mist-300">
                <code>
                  <span className="text-mist-400"># drive the running app from a script</span>
                  {"\n"}
                  <span className="text-signal-soft">Helix.App.exe</span> --connect-group{" "}
                  <span className="text-success">&quot;Office&quot;</span>
                  {"\n"}
                  <span className="text-signal-soft">Helix.App.exe</span> --wake Z{"\n"}
                  <span className="text-signal-soft">Helix.App.exe</span> --status{"\n\n"}
                  <span className="text-mist-400"># PowerShell waits only when asked</span>
                  {"\n"}
                  <span className="text-signal-soft">Start-Process</span> Helix.App.exe -ArgumentList{" "}
                  <span className="text-success">&apos;--disconnect-all&apos;</span> -Wait
                </code>
              </pre>
            </div>
            <ul className="divide-y divide-ink-700 border-y border-ink-700 text-mist-300">
              {[
                ["Encrypted database", "SQLite under SQLCipher, keyed from the platform's secure store."],
                ["Never on a command line", "Share passwords go to the OS mount API, where no other process can read them."],
                ["A way back in", "A one-time recovery key resets a forgotten account password."],
                ["Verified updates", "A downloaded release is checked against the digest GitHub publishes before anything is replaced."],
              ].map(([title, text]) => (
                <li key={title} className="flex gap-4 py-4">
                  <span className="mt-2 size-2 shrink-0 rounded-full bg-signal" />
                  <span>
                    <span className="font-semibold text-paper">{title}.</span> {text}
                  </span>
                </li>
              ))}
              <li className="py-4">
                <Link
                  href="/docs/security/"
                  className="inline-flex items-center gap-2 text-sm font-semibold text-signal-soft hover:text-paper"
                >
                  <LockKeyhole className="size-4" /> Read the security notes <ArrowRight className="size-4" />
                </Link>
              </li>
            </ul>
          </div>
        </Section>

        <section className="mx-auto max-w-7xl px-5 pb-28">
          <div className="bg-dots relative overflow-hidden rounded-lg border border-ink-700 px-8 py-16 text-center">
            <div
              aria-hidden
              className="absolute inset-0 bg-[radial-gradient(ellipse_at_50%_0%,rgb(47_107_232/0.14),transparent_65%)]"
            />
            <h2 className="relative text-4xl font-extrabold tracking-tight text-balance text-paper sm:text-5xl">
              Unzip it, register, add a drive<span className="text-signal-soft">.</span>
            </h2>
            <p className="relative mx-auto mt-4 max-w-xl text-pretty text-mist-300">
              Releases are self-contained: nothing to install beside them. Or build it yourself with the .NET 11 SDK and
              the MAUI workload.
            </p>
            <div className="relative mt-8 flex justify-center">
              <DownloadButton showOthers={false} />
            </div>
            <div className="relative mt-6 flex justify-center">
              <CopyCommand command={site.install} />
            </div>
          </div>
        </section>
      </main>
      <SiteFooter />
    </>
  );
}
