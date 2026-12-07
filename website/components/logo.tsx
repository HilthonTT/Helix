import { asset } from "@/lib/site";

/** The pixel double helix, drawn by `docs/brand/generate.py` into `public/logo.svg`. */
export function LogoMark({ className = "size-7" }: { className?: string }) {
  return (
    // eslint-disable-next-line @next/next/no-img-element
    <img src={asset("/logo.svg")} alt="" aria-hidden className={className} style={{ imageRendering: "pixelated" }} />
  );
}

export function Logo() {
  return (
    <span className="flex items-center gap-2.5">
      <LogoMark />
      <span className="flex items-end gap-1">
        <span className="text-xl font-extrabold leading-none tracking-tight text-paper">helix</span>
        <span className="mb-0.5 size-1.5 bg-signal" />
      </span>
    </span>
  );
}
