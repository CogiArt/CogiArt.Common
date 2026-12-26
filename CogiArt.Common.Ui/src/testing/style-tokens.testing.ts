// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Scanner behind the style-tokens guard: finds every place where a look value (spacing, scroll margin and padding, border
 * spacing, corner radius, border width, outline, shadow, font family, font size, letter spacing, stroke width, colour, background
 * image) is written as a literal instead of a token, and every inline style in a template or component.
 * Counting unit is one declaration (scss), one style attribute or binding (html and inline templates) and one inline styles
 * block or host style binding (ts). Used by style-tokens-only.guard.spec.ts;.
 * A local custom property that holds a literal length or colour counts too, so a token cannot be bypassed through it.
 * Known limits: a Sass variable is counted where a guarded property uses it, not where it is defined; literals passed as mixin
 * arguments, static host style attributes and SVG presentation attributes are not seen.
 * It also lists every var(--name) in a stylesheet whose custom property is defined nowhere the browser could find it (a typo or a
 * missing token makes the declaration fall back or drop silently, whatever fallback is written).
 */
import { readFileSync } from 'fs';
import { join, relative } from 'path';
import { BUILD_OUTPUT_FOLDERS, collectFiles, DEMO_SOURCE_ROOT } from './source-files.testing';
import { ForeignCustomProperty } from './foreign-custom-property.interface';

const STYLE_SCANNED_ROOTS: readonly string[] = ['src', DEMO_SOURCE_ROOT];
const TEST_SUPPORT_FOLDER = 'src/testing/';
const STYLESHEET_EXTENSION = '.scss';
const TEMPLATE_EXTENSION = '.html';
const SCRIPT_EXTENSION = '.ts';
const EXCLUDED_SCRIPT_SUFFIXES: readonly string[] = ['.spec.ts', '.d.ts'];
export const TOKEN_DEFINITION_FILES: readonly string[] = [
  'src/core/styles/standard-styles/standard-tokens.scss',
  'src/core/styles/standard-styles/typography.scss',
  'src/core/styles/standard-styles/kc-fonts.scss',
  'src/core/styles/standard-styles/color-themes.scss',
  'src/core/styles/standard-styles/kc-role-tokens.scss',
  'src/core/styles/standard-styles/kc-action-tokens.scss',
  'src/core/styles/standard-styles/colors.scss',
];

export const GLOBAL_CUSTOM_PROPERTY_FILES: readonly string[] = [
  ...TOKEN_DEFINITION_FILES,
  'src/core/styles/kc-global.scss',
  'src/core/styles/standard-styles/standard-bootstrap-accents.scss',
];

// Third-party rules copied unchanged; the icon rules are checked against the installed package instead.
export const COPIED_STYLE_FILES: readonly string[] = ['src/core/styles/standard-styles/kc-icons.scss'];

export const FOREIGN_CUSTOM_PROPERTIES: readonly ForeignCustomProperty[] = [
  { name: '--kcBarDockSpace', definedIn: 'src/frame/kc-app-frame.component.ts', reason: 'the measured height of the bar dock, set by the app frame' },
  { name: '--kcOuterBarHeight', definedIn: 'src/frame/outer/kc-outer-bar.component.ts', reason: 'the room the bar of a frame outside takes, set on the page by that bar' },
];

export interface NamedStyleException {
  readonly file: string;
  readonly declaration: string;
  readonly reason: string;
}

export const NAMED_STYLE_EXCEPTIONS: readonly NamedStyleException[] = [
  {
    file: 'src/core/styles/kc-global.scss',
    declaration: 'margin: -1px',
    reason: 'the visually hidden .sr-only pattern; it hides an element, it is not a look',
  },
];

export interface PermittedStyleBinding {
  readonly file: string;
  readonly binding: string;
  readonly reason: string;
}

export const PERMITTED_STYLE_BINDINGS: readonly PermittedStyleBinding[] = [
  {
    file: 'src/mcp-client/menu/kc-mcp-client-actions-menu.component.html',
    binding: '[style.max-width.px]',
    reason: 'a measured room in pixels, set only when the open menu fits on neither side of its button in a narrow card; not a look',
  },
];

const SIDE = '(?:-(?:top|right|bottom|left|inline|block)(?:-(?:start|end))?)?';
const GUARDED_PROPERTY = new RegExp(
  '^(?:' +
    [
      '(?:scroll-)?(?:margin|padding)(?:-[a-z-]+)?',
      '(?:row-|column-)?gap',
      'border-spacing',
      'border(?:-[a-z]+)*-radius',
      `border${SIDE}(?:-width|-color)?`,
      'outline(?:-(?:width|offset|color))?',
      '(?:box|text)-shadow',
      'font(?:-size|-family)?',
      '(?:caret-|accent-|text-decoration-)?color',
      'background(?:-color|-image)?',
      'fill',
      'stroke(?:-width)?',
      'letter-spacing',
    ].join('|') +
    ')$',
);
const ALLOWED_WORDS = new Set([
  'none',
  'auto',
  'inherit',
  'initial',
  'unset',
  'revert',
  'currentcolor',
  'transparent',
  'solid',
  'dashed',
  'dotted',
  'double',
  'hidden',
  'inset',
  'important',
  'var',
  'calc',
  'min',
  'max',
  'clamp',
  'color-mix',
  'in',
  'srgb',
  'oklab',
]);
const LENGTH_WITH_UNIT = /(?<![\w-])-?(?:\d+\.?\d*|\.\d+)[a-z]+\b/gi;
const ZERO_LENGTH = /^-?0+(?:\.0+)?[a-z]+$/i;
const HEX_COLOUR = /#[0-9a-f]{3,8}\b/i;
const SASS_VALUE = /\$|#\{/;
const CUSTOM_PROPERTY_NAME = /var\(\s*--[\w-]+/g;
const CUSTOM_PROPERTY_REFERENCE = /var\(\s*(--[\w-]+)(?![\w-]*#\{)/gi;
const INTERPOLATED_REFERENCE = /var\(\s*(?:--)?[\w-]*#\{[^}]*\}/gi;
const WORD = /[a-z][a-z-]*/gi;
const NUMBER_WITH_UNIT = /(?<![\w-])-?(?:\d+\.?\d*|\.\d+)[a-z%]*/gi;
const BLOCK_COMMENT = /\/\*[\s\S]*?\*\//g;
const LINE_COMMENT = /(^|\s)\/\/.*$/gm;
const HTML_COMMENT = /<!--[\s\S]*?-->/g;
const INTERPOLATION = /#\{[^}]*\}/g;
const DECLARATION = /^\s*(--[\w-]+|[a-z][a-z-]*)\s*:\s*([\s\S]+?)\s*$/;
const CUSTOM_PROPERTY_PREFIX = '--';
const LITERAL_IN_CUSTOM_PROPERTY = /\$|#\{|#[0-9a-f]{3,8}\b|\b(?:rgba?|hsla?)\(|(?<![\w-])-?(?:\d*\.)?[1-9]\d*(?:px|rem|em|pt)\b/i;
const WHITESPACE_RUN = /\s+/g;
const STYLE_ATTRIBUTE = /\sstyle\s*=/gi;
const NG_STYLE_BINDING = /\[(?:ngStyle|style|attr\.style)\]\s*=|<style\b/g;
const STYLE_PROPERTY_BINDING = /\[style\.[\w.-]+\]/g;
const INLINE_TEMPLATE = /\btemplate\s*:\s*`([^`]*)`/g;
const INLINE_STYLES_BLOCK = /\bstyles\s*:\s*[`'"[]/g;
const COMPONENT_DECORATOR = '@Component(';
const HOST_STYLE_BINDING = /['"]\[style(?:\.[\w.-]+)?\]['"]\s*:|@HostBinding\(\s*['"]style\b/g;

export interface ScssDeclaration {
  readonly property: string;
  readonly value: string;
}

const toPosix = (value: string): string => value.split('\\').join('/');

export function scssDeclarations(source: string): ScssDeclaration[] {
  const cleaned = source.replace(BLOCK_COMMENT, '').replace(LINE_COMMENT, '$1').replace(INTERPOLATION, '$interpolation');
  const declarations: ScssDeclaration[] = [];
  let segment = '';
  for (const character of cleaned) {
    if (character === '{') {
      segment = '';
    } else if (character === ';' || character === '}') {
      const match = segment.match(DECLARATION);
      if (match) declarations.push({ property: match[1].startsWith(CUSTOM_PROPERTY_PREFIX) ? match[1] : match[1].toLowerCase(), value: match[2].replace(WHITESPACE_RUN, ' ') });
      segment = '';
    } else {
      segment += character;
    }
  }
  return declarations;
}

function isLiteralLookValue(value: string): boolean {
  if (SASS_VALUE.test(value) || HEX_COLOUR.test(value)) return true;
  const lengths = value.match(LENGTH_WITH_UNIT) ?? [];
  if (lengths.some((length) => !ZERO_LENGTH.test(length))) return true;
  const words = value.replace(CUSTOM_PROPERTY_NAME, 'var(').replace(NUMBER_WITH_UNIT, '').match(WORD) ?? [];
  return words.some((word) => !ALLOWED_WORDS.has(word.toLowerCase()));
}

export function scssViolations(source: string, exempt: readonly string[] = []): ScssDeclaration[] {
  return scssDeclarations(source).filter(
    (declaration) =>
      (declaration.property.startsWith(CUSTOM_PROPERTY_PREFIX)
        ? LITERAL_IN_CUSTOM_PROPERTY.test(declaration.value)
        : GUARDED_PROPERTY.test(declaration.property) && isLiteralLookValue(declaration.value)) &&
      !exempt.includes(`${declaration.property}: ${declaration.value}`),
  );
}

export function htmlStyleViolations(template: string, permitted: readonly string[] = []): string[] {
  const source = template.replace(HTML_COMMENT, '');
  const bindings = (source.match(STYLE_PROPERTY_BINDING) ?? []).filter((binding) => !permitted.includes(binding));
  return [...(source.match(STYLE_ATTRIBUTE) ?? []), ...(source.match(NG_STYLE_BINDING) ?? []), ...bindings];
}

export function tsStyleViolations(source: string): string[] {
  const templates = [...source.matchAll(INLINE_TEMPLATE)].flatMap((match) => htmlStyleViolations(match[1]));
  const inlineStyles = source.includes(COMPONENT_DECORATOR) ? (source.match(INLINE_STYLES_BLOCK) ?? []) : [];
  return [...inlineStyles, ...(source.match(HOST_STYLE_BINDING) ?? []), ...templates];
}

/**
 * Lists the custom property references of one stylesheet that are not defined: neither in the given set nor in the stylesheet
 * itself. A fallback does not excuse a reference, and a name built by Sass interpolation is listed because it cannot be checked.
 * @param source - The stylesheet text
 * @param defined - Custom properties defined elsewhere (global token and theme files, runtime and inherited properties)
 */
export function undefinedCustomPropertyReferences(source: string, defined: ReadonlySet<string>): string[] {
  const cleaned = source.replace(BLOCK_COMMENT, '').replace(LINE_COMMENT, '$1');
  const local = new Set(
    scssDeclarations(source)
      .map((declaration) => declaration.property)
      .filter((property) => property.startsWith(CUSTOM_PROPERTY_PREFIX)),
  );
  const unknown = [...cleaned.matchAll(CUSTOM_PROPERTY_REFERENCE)]
    .map((match) => match[1])
    .filter((name) => !defined.has(name) && !local.has(name));
  return [...unknown, ...(cleaned.match(INTERPOLATED_REFERENCE) ?? [])];
}

const isScannedFile = (path: string): boolean => {
  const lower = path.toLowerCase();
  if (lower.endsWith(STYLESHEET_EXTENSION) || lower.endsWith(TEMPLATE_EXTENSION)) return true;
  return lower.endsWith(SCRIPT_EXTENSION) && !EXCLUDED_SCRIPT_SUFFIXES.some((suffix) => lower.endsWith(suffix));
};

function violationCount(file: string, source: string): number {
  if (file.endsWith(STYLESHEET_EXTENSION)) {
    const exempt = NAMED_STYLE_EXCEPTIONS.filter((exception) => exception.file === file).map((exception) => exception.declaration);
    return scssViolations(source, exempt).length;
  }
  if (file.endsWith(TEMPLATE_EXTENSION)) {
    const permitted = PERMITTED_STYLE_BINDINGS.filter((binding) => binding.file === file).map((binding) => binding.binding);
    return htmlStyleViolations(source, permitted).length;
  }
  return tsStyleViolations(source).length;
}

/**
 * Lists the scanned files: stylesheets, templates and production scripts under src and the demo app's src, without the testing folder and the token files.
 * @param uiRoot - Absolute path of the library project root (CogiArt.Common.Ui); returned paths are relative to it in posix form
 */
export function scanStyleTokenFiles(uiRoot: string): string[] {
  return STYLE_SCANNED_ROOTS.flatMap((root) => collectFiles(join(uiRoot, root), isScannedFile, BUILD_OUTPUT_FOLDERS))
    .map((path) => toPosix(relative(uiRoot, path)))
    .filter((file) => !file.startsWith(TEST_SUPPORT_FOLDER) && !TOKEN_DEFINITION_FILES.includes(file) && !COPIED_STYLE_FILES.includes(file))
    .sort();
}

/**
 * Counts the violations per scanned file and returns only the files that have any.
 * @param uiRoot - Absolute path of the library project root (CogiArt.Common.Ui); keys are relative to it in posix form
 */
export function scanStyleTokenViolations(uiRoot: string): Record<string, number> {
  const counts: Record<string, number> = {};
  for (const file of scanStyleTokenFiles(uiRoot)) {
    const count = violationCount(file, readFileSync(join(uiRoot, file), 'utf8'));
    if (count > 0) counts[file] = count;
  }
  return counts;
}

/**
 * Lists every reference to an undefined custom property in the scanned stylesheets and the token files, as "file: name".
 * Defined are the custom properties of GLOBAL_CUSTOM_PROPERTY_FILES (tokens, themes and the Bootstrap variables the app sets), the
 * ones of the same stylesheet and FOREIGN_CUSTOM_PROPERTIES.
 * @param uiRoot - Absolute path of the library project root (CogiArt.Common.Ui); returned paths are relative to it in posix form
 */
export function scanUndefinedCustomProperties(uiRoot: string): string[] {
  const read = (file: string): string => readFileSync(join(uiRoot, file), 'utf8');
  const defined = new Set([
    ...GLOBAL_CUSTOM_PROPERTY_FILES.flatMap((file) =>
      scssDeclarations(read(file))
        .map((declaration) => declaration.property)
        .filter((property) => property.startsWith(CUSTOM_PROPERTY_PREFIX)),
    ),
    ...FOREIGN_CUSTOM_PROPERTIES.map((property) => property.name),
  ]);
  return [...scanStyleTokenFiles(uiRoot), ...TOKEN_DEFINITION_FILES]
    .filter((file) => file.endsWith(STYLESHEET_EXTENSION))
    .flatMap((file) => undefinedCustomPropertyReferences(read(file), defined).map((name) => `${file}: ${name}`));
}
