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
import { localePath, type Locale } from "@/lib/i18n";
import { site } from "@/lib/site";
import { messages } from "@/messages";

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
    <section id={id} className="mx-auto max-w-7xl scroll-mt-16 px-5 py-14 sm:py-20">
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
  text: { title, text, alt },
  media,
  href,
  readMore,
  icon: Icon,
}: {
  text: { title: string; text: string; alt: string };
  media: string;
  href: string;
  readMore: string;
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
          {readMore} <ArrowRight className="size-3.5" />
        </Link>
      </div>
      <div className="mt-6 flex-1 px-7 pb-7">
        <Media src={media} alt={alt} className="transition duration-500 group-hover:-translate-y-0.5" />
      </div>
    </div>
  );
}

const capabilities = [
  { id: "reconnect", icon: Wifi },
  { id: "wake", icon: Power },
  { id: "away", icon: Globe },
  { id: "schedules", icon: AlarmClock },
  { id: "tray", icon: BellRing },
  { id: "script", icon: Terminal },
  { id: "encrypted", icon: KeyRound },
  { id: "languages", icon: Languages },
] as const;

function Hero({ locale }: { locale: Locale }) {
  const { hero: text, download } = messages[locale];
  return (
    <section className="border-b border-ink-700">
      <div className="mx-auto grid max-w-7xl lg:grid-cols-[minmax(0,1.2fr)_minmax(0,0.8fr)]">
        <div className="px-5 pt-16 pb-14 sm:pt-24 lg:pr-14 lg:pb-20">
          <a
            href={site.releases}
            className="label inline-flex items-center gap-2 rounded-full border border-ink-700 px-3 py-1.5 transition hover:border-ink-600 hover:text-paper"
          >
            <span className="size-1.5 rounded-full bg-success" />
            {text.badge}
            <ArrowRight className="size-3" />
          </a>
          <h1 className="mt-10">
            <span className="wordmark -ml-[0.05em] block text-8xl text-paper sm:text-[9.5rem]">Helix</span>
            <span className="mt-8 block max-w-xl text-2xl font-semibold tracking-tight text-balance text-paper sm:text-3xl">
              {text.tagline}
            </span>
          </h1>
          <p className="mt-5 max-w-xl text-lg leading-relaxed text-pretty text-mist-300">
            {text.text}
          </p>
          <div className="mt-10 flex flex-wrap items-start gap-3">
            <DownloadButton text={download} align="start" />
            <Link
              href={localePath(locale, "/docs/quick-start/")}
              className="inline-flex items-center gap-2 rounded-md border border-ink-600 px-5 py-2.5 text-sm font-semibold text-paper transition hover:border-mist-400"
            >
              {text.getStarted} <ArrowRight className="size-4" />
            </Link>
            <a
              href={site.repo}
              className="inline-flex items-center gap-2 rounded-md border border-ink-600 px-5 py-2.5 text-sm font-semibold text-paper transition hover:border-mist-400"
            >
              <GithubIcon /> {text.star}
            </a>
          </div>
          <dl className="mt-14 grid max-w-xl grid-cols-2 gap-x-4 gap-y-5 border-t border-ink-700 pt-6 sm:grid-cols-3">
            {[
              [text.protocols, "SMB · WebDAV · NFS"],
              [text.platforms, "Windows · macOS"],
              [text.license, "MIT"],
            ].map(([term, value]) => (
              <div key={term}>
                <dt className="label">{term}</dt>
                <dd className="mt-1.5 text-sm text-paper">{value}</dd>
              </div>
            ))}
          </dl>
        </div>

        <div className="relative hidden items-center justify-center overflow-hidden border-l border-ink-700 lg:flex">
          <div aria-hidden className="bg-dots absolute inset-0 [mask-image:radial-gradient(closest-side,black_30%,transparent)]" />
          <div
            aria-hidden
            className="absolute inset-0 bg-[radial-gradient(closest-side,rgb(47_107_232/0.16),transparent)]"
          />
          <HeroHelix className="relative h-[34rem] w-auto" />
        </div>
      </div>
    </section>
  );
}

export function HomePage({ locale }: { locale: Locale }) {
  const text = messages[locale];
  const { features, screens, terminal, security, cta } = text;

  return (
    <>
      <SiteHeader locale={locale} />
      <main>
        <Hero locale={locale} />

        <div className="mx-auto max-w-6xl px-5 pt-16">
          <Media
            src="overview.gif"
            alt={text.hero.overviewAlt}
            priority
          />
        </div>

        <Section
          id="features"
          index="01"
          eyebrow={features.eyebrow}
          title={features.title}
          intro={features.intro}
        >
          <div className="grid gap-px overflow-hidden rounded-t-lg border border-ink-700 bg-ink-700 lg:grid-cols-2">
            <Showcase
              icon={FolderSync}
              text={features.add}
              media="add-drive.gif"
              href={localePath(locale, "/docs/adding-drives/")}
              readMore={text.readMore}
            />
            <Showcase
              icon={Stethoscope}
              text={features.diagnose}
              media="diagnose.gif"
              href={localePath(locale, "/docs/diagnosing/")}
              readMore={text.readMore}
            />
            <Showcase
              icon={Layers}
              text={features.groups}
              media="selection.gif"
              href={localePath(locale, "/docs/groups/")}
              readMore={text.readMore}
            />
            <Showcase
              icon={Palette}
              text={features.themes}
              media="themes.gif"
              href={localePath(locale, "/docs/settings/")}
              readMore={text.readMore}
            />
          </div>

          <div className="grid gap-px overflow-hidden rounded-b-lg border-x border-b border-ink-700 bg-ink-700 sm:grid-cols-2 lg:grid-cols-4">
            {capabilities.map(({ id, icon: Icon }) => (
              <div key={id} className="bg-panel p-7 transition hover:bg-ink-850">
                <Icon className="size-5 text-signal-soft" />
                <h3 className="mt-4 font-semibold text-paper">{features[id].title}</h3>
                <p className="mt-1.5 text-sm leading-relaxed text-mist-300">{features[id].text}</p>
              </div>
            ))}
          </div>
        </Section>

        <Section
          id="screens"
          index="02"
          eyebrow={screens.eyebrow}
          title={screens.title}
          intro={screens.intro}
        >
          <ScreenGallery items={screens.items} />
        </Section>

        <Section
          index="03"
          eyebrow={terminal.eyebrow}
          title={terminal.title}
          intro={terminal.intro}
        >
          <Media src="tui.gif" alt={terminal.alt} />
          <Link
            href={localePath(locale, "/docs/terminal/")}
            className="mt-6 inline-flex items-center gap-1.5 text-sm font-semibold text-signal-soft hover:text-paper"
          >
            {text.readMore} <ArrowRight className="size-3.5" />
          </Link>
        </Section>

        <Section
          index="04"
          eyebrow={security.eyebrow}
          title={security.title}
          intro={security.intro}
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
                  <span className="text-mist-400">{security.scriptComment}</span>
                  {"\n"}
                  <span className="text-signal-soft">Helix.App.exe</span> --connect-group{" "}
                  <span className="text-success">&quot;Office&quot;</span>
                  {"\n"}
                  <span className="text-signal-soft">Helix.App.exe</span> --wake Z{"\n"}
                  <span className="text-signal-soft">Helix.App.exe</span> --status{"\n\n"}
                  <span className="text-mist-400">{security.waitComment}</span>
                  {"\n"}
                  <span className="text-signal-soft">Start-Process</span> Helix.App.exe -ArgumentList{" "}
                  <span className="text-success">&apos;--disconnect-all&apos;</span> -Wait
                </code>
              </pre>
            </div>
            <ul className="divide-y divide-ink-700 border-y border-ink-700 text-mist-300">
              {security.points.map(({ title, text }) => (
                <li key={title} className="flex gap-4 py-4">
                  <span className="mt-2 size-2 shrink-0 rounded-full bg-signal" />
                  <span>
                    <span className="font-semibold text-paper">{title}</span> {text}
                  </span>
                </li>
              ))}
              <li className="py-4">
                <Link
                  href={localePath(locale, "/docs/security/")}
                  className="inline-flex items-center gap-2 text-sm font-semibold text-signal-soft hover:text-paper"
                >
                  <LockKeyhole className="size-4" /> {security.link} <ArrowRight className="size-4" />
                </Link>
              </li>
            </ul>
          </div>
        </Section>

        <section className="mx-auto max-w-7xl px-5 pb-28">
          <div className="bg-dots relative overflow-hidden rounded-lg border border-ink-700 px-5 py-16 sm:px-8 text-center">
            <div
              aria-hidden
              className="absolute inset-0 bg-[radial-gradient(ellipse_at_50%_0%,rgb(47_107_232/0.14),transparent_65%)]"
            />
            <h2 className="relative text-4xl font-extrabold tracking-tight text-balance text-paper sm:text-5xl">
              {cta.title}
              <span className="text-signal-soft">{locale === "ja" ? "。" : "."}</span>
            </h2>
            <p className="relative mx-auto mt-4 max-w-xl text-pretty text-mist-300">
              {cta.text}
            </p>
            <div className="relative mt-8 flex justify-center">
              <DownloadButton text={text.download} showOthers={false} />
            </div>
            <div className="relative mt-6 flex justify-center">
              <CopyCommand command={site.install} label={text.copyCommand} />
            </div>
          </div>
        </section>
      </main>
      <SiteFooter locale={locale} />
    </>
  );
}
