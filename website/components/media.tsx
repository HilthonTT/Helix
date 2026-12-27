import { imageSize } from "@/lib/image-size";
import { asset } from "@/lib/site";

type MediaProps = {
  src: string;
  alt: string;
  caption?: string;
  className?: string;
  priority?: boolean;
};

/** A screenshot or GIF of Helix, recorded with `website/scripts/record-media.py`. */
export function Media({ src, alt, caption, className = "", priority }: MediaProps) {
  const path = src.startsWith("/") ? src : `/media/${src}`;
  const img = (
    // eslint-disable-next-line @next/next/no-img-element
    <img
      src={asset(path)}
      {...imageSize(path)}
      alt={alt}
      loading={priority ? "eager" : "lazy"}
      className={`h-auto w-full rounded-lg border border-ink-600 bg-ink-950 shadow-2xl shadow-black/50 ${className}`}
    />
  );
  if (!caption) return img;
  return (
    <figure className="not-prose my-8">
      {img}
      <figcaption className="label mt-3 text-center normal-case tracking-normal">{caption}</figcaption>
    </figure>
  );
}
