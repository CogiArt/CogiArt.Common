// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { existsSync, readFileSync, statSync } from 'fs';
import { basename, dirname, join, relative, resolve, sep } from 'path';
import { fileURLToPath } from 'url';

const SOURCE_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const CORE_ENTRY = join(SOURCE_ROOT, 'core', 'index.ts');
const APPEARANCE_ENTRY = join(SOURCE_ROOT, 'appearance', 'index.ts');
const SECONDARY_ENTRIES = [
  join(SOURCE_ROOT, 'core', 'forms'),
  join(SOURCE_ROOT, 'core', 'dialog'),
  join(SOURCE_ROOT, 'core', 'explanation'),
  join(SOURCE_ROOT, 'core', 'icons'),
  join(SOURCE_ROOT, 'appearance', 'card'),
  join(SOURCE_ROOT, 'auth'),
  join(SOURCE_ROOT, 'mcp-client'),
  join(SOURCE_ROOT, 'bar'),
  join(SOURCE_ROOT, 'app-link'),
];
const SHELL_FOLDER = join(SOURCE_ROOT, 'core', 'shell');
const SHELL_ALLOWED_PACKAGES = ['@angular/core', '@angular/common'];
const FORBIDDEN_PACKAGES = ['@angular/forms', '@ng-bootstrap/ng-bootstrap', 'uqr'];
const IMPORT_PATTERN = /(?:import|export)\s+(?:type\s+)?(?:[^'"]*?\s+from\s+)?['"]([^'"]+)['"]/g;
const RULE =
  'Every app imports @cogiart/common/core and @cogiart/common/appearance into its first bundle, so nothing reachable from core/index.ts ' +
  'or appearance/index.ts may import @angular/forms or ng-bootstrap or uqr, or a file of the secondary entries ' +
  '@cogiart/common/core/forms, @cogiart/common/core/dialog, @cogiart/common/core/explanation, @cogiart/common/core/icons, ' +
  '@cogiart/common/appearance/card, @cogiart/common/auth, @cogiart/common/mcp-client, @cogiart/common/bar and @cogiart/common/app-link.';

function resolveRelative(fromFile: string, specifier: string): string | null {
  const base = resolve(dirname(fromFile), specifier);
  for (const candidate of [`${base}.ts`, join(base, 'index.ts')]) {
    if (existsSync(candidate) && statSync(candidate).isFile()) return candidate;
  }
  return null;
}

function reachableFrom(entry: string): Map<string, string[]> {
  const imports = new Map<string, string[]>();
  const pending = [entry];
  while (pending.length > 0) {
    const file = pending.pop() as string;
    if (imports.has(file)) continue;
    const specifiers = [...readFileSync(file, 'utf8').matchAll(IMPORT_PATTERN)].map((match) => match[1]);
    imports.set(file, specifiers);
    for (const specifier of specifiers.filter((value) => value.startsWith('.'))) {
      const target = resolveRelative(file, specifier);
      if (target) pending.push(target);
    }
  }
  return imports;
}

describe('the core and appearance entries stay free of forms, dialogs and lazily loaded components', () => {
  const reachable = new Map([...reachableFrom(CORE_ENTRY), ...reachableFrom(APPEARANCE_ENTRY)]);
  const name = (file: string): string => relative(SOURCE_ROOT, file).replaceAll('\\', '/');

  it('walks the files behind core/index.ts', () => {
    expect([...reachable.keys()].map((file) => basename(file))).toEqual(
      expect.arrayContaining(['index.ts', 'kc-tokens.ts', 'provide-cogiart-common.ts', 'preference-sync.service.ts', 'kc-shell-host.service.ts', 'kc-shell-host.helper.ts', 'kc-shell.constants.ts']),
    );
  });

  it('lets the shell detection import only angular core, angular common and its own folder', () => {
    const shellImports = [...reachable.entries()].filter(([file]) => file.startsWith(SHELL_FOLDER + sep));
    const offenders = shellImports.flatMap(([file, specifiers]) =>
      specifiers
        .filter((specifier) => !specifier.startsWith('./') && !SHELL_ALLOWED_PACKAGES.includes(specifier))
        .map((specifier) => `${name(file)} -> ${specifier}`),
    );

    expect(shellImports.length).toBeGreaterThan(0);
    expect(offenders).toEqual([]);
  });

  it('reaches no forbidden package', () => {
    const offenders = [...reachable.entries()]
      .filter(([, specifiers]) => specifiers.some((specifier) => FORBIDDEN_PACKAGES.includes(specifier)))
      .map(([file]) => name(file));

    expect({ offenders, rule: RULE }).toEqual({ offenders: [], rule: RULE });
  });

  it('reaches no file of the secondary entries', () => {
    const offenders = [...reachable.keys()]
      .filter((file) => SECONDARY_ENTRIES.some((folder) => file.startsWith(folder + sep)))
      .map((file) => name(file));

    expect({ offenders, rule: RULE }).toEqual({ offenders: [], rule: RULE });
  });
});
