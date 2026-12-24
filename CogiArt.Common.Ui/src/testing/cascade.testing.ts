// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The declared value that wins the cascade for an element, from the top-level rules of a style sheet: importance, specificity, order.
 * The test DOM applies rules by order alone, so it cannot tell which rule a browser would let win.
 * @param element - The element asked about, attached to the document
 * @param sheet - The style sheet; its media and other group rules are left out
 * @param property - The property, as it is declared (no shorthand is expanded)
 */
type Specificity = readonly [number, number, number];

const NONE: Specificity = [0, 0, 0];
const add = (left: Specificity, right: Specificity): Specificity => [left[0] + right[0], left[1] + right[1], left[2] + right[2]];
const compare = (left: Specificity, right: Specificity): number => left[0] - right[0] || left[1] - right[1] || left[2] - right[2];

const splitList = (selectors: string): string[] => {
  const parts: string[] = [];
  let depth = 0;
  let start = 0;
  for (let index = 0; index < selectors.length; index++) {
    if (selectors[index] === '(') depth++;
    if (selectors[index] === ')') depth--;
    if (selectors[index] === ',' && depth === 0) {
      parts.push(selectors.slice(start, index));
      start = index + 1;
    }
  }
  return [...parts, selectors.slice(start)].map((part) => part.trim());
};

export const specificityOf = (selector: string): Specificity => {
  let result = NONE;
  let rest = selector;
  for (let found = /:(where|not|is|has)\(/.exec(rest); found !== null; found = /:(where|not|is|has)\(/.exec(rest)) {
    let depth = 1;
    let end = found.index + found[0].length;
    for (; depth > 0; end++) depth += rest[end] === '(' ? 1 : rest[end] === ')' ? -1 : 0;
    if (found[1] !== 'where') {
      const inner = splitList(rest.slice(found.index + found[0].length, end - 1)).map(specificityOf);
      result = add(result, inner.sort(compare).at(-1) ?? NONE);
    }
    rest = `${rest.slice(0, found.index)} ${rest.slice(end)}`;
  }
  const count = (pattern: RegExp): number => {
    const matches = rest.match(pattern)?.length ?? 0;
    rest = rest.replace(pattern, ' ');
    return matches;
  };
  const elements = count(/::[\w-]+/g);
  const classes = count(/\[[^\]]*\]|\.[\w-]+|:[\w-]+(\([^)]*\))?/g);
  const ids = count(/#[\w-]+/g);
  return add(result, [ids, classes, elements + count(/[a-z][\w-]*/gi)]);
};

const matches = (element: Element, selector: string): boolean => {
  try {
    return element.matches(selector);
  } catch {
    return false;
  }
};

export const cascadedValue = (element: Element, sheet: CSSStyleSheet, property: string): string => {
  let winner: { value: string; important: number; specificity: Specificity } | null = null;
  for (const rule of Array.from(sheet.cssRules)) {
    if (!(rule instanceof CSSStyleRule)) continue;
    const value = rule.style.getPropertyValue(property);
    if (value === '') continue;
    const important = rule.style.getPropertyPriority(property) === 'important' ? 1 : 0;
    for (const selector of splitList(rule.selectorText)) {
      if (!matches(element, selector)) continue;
      const specificity = specificityOf(selector);
      if (winner === null || (important - winner.important || compare(specificity, winner.specificity)) >= 0) {
        winner = { value, important, specificity };
      }
    }
  }
  return winner?.value ?? '';
};
