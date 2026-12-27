import { asset } from "@/lib/site";

/** The "H" monogram tile, drawn by `docs/brand/generate.py` into `public/logo.svg`. */
export function LogoMark({ className = "size-7" }: { className?: string }) {
  return (
    // eslint-disable-next-line @next/next/no-img-element
    <img src={asset("/logo.svg")} alt="" aria-hidden className={className} />
  );
}

export function Logo() {
  return (
    <span className="flex items-center gap-2.5">
      <LogoMark />
      <span className="text-xl font-bold leading-none tracking-tight text-paper">Helix</span>
    </span>
  );
}
