import { openSync, readSync, closeSync } from "node:fs";
import { join } from "node:path";

/** Reads a PNG's or GIF's size from its header, so the page can hold the room before the image loads. */
export function imageSize(publicPath: string): { width: number; height: number } | undefined {
  const header = Buffer.alloc(24);
  const file = openSync(join(process.cwd(), "public", publicPath), "r");
  try {
    readSync(file, header, 0, header.length, 0);
  } finally {
    closeSync(file);
  }

  if (header.toString("latin1", 1, 4) === "PNG") {
    return { width: header.readUInt32BE(16), height: header.readUInt32BE(20) };
  }

  if (header.toString("latin1", 0, 3) === "GIF") {
    return { width: header.readUInt16LE(6), height: header.readUInt16LE(8) };
  }

  return undefined;
}
