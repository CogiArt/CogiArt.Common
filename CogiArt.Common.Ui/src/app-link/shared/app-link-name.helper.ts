// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads an enum value of the API: a number (the default JSON form) or its name in any letter case (an app that registers a
 * string enum converter, also with a naming policy).
 * @param value - What the API sent
 * @param names - The names in C# declaration order
 * @param fallback - For anything else
 */
export function appLinkName<TName extends string>(value: unknown, names: readonly TName[], fallback: TName): TName {
  if (typeof value === 'number') return names[value] ?? fallback;
  if (typeof value === 'string') return names.find((name) => name.toLowerCase() === value.toLowerCase()) ?? fallback;
  return fallback;
}
