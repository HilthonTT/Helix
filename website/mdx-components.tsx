import type { MDXComponents } from "mdx/types";

/** Needed by @next/mdx. The components depend on the language, so components/docs-page.tsx passes them. */
export function useMDXComponents(components: MDXComponents): MDXComponents {
  return components;
}
