// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells each new value of an attribute of the html element.
 * @param document - The page
 * @param name - The attribute
 * @param changed - Gets the new value; null when the attribute is gone
 * @returns Ends the watching
 */
export function kcWatchPageAttribute(document: Document, name: string, changed: (value: string | null) => void): () => void {
  const observer = new MutationObserver(() => changed(document.documentElement.getAttribute(name)));
  observer.observe(document.documentElement, { attributes: true, attributeFilter: [name] });
  return () => observer.disconnect();
}
