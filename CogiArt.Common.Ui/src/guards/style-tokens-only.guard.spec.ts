// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Guard: look values (spacing, scroll margin and padding, border spacing, corner radius, border width, outline, shadow, font family,
 * font size, letter spacing, stroke width, colour, background image) come only from the global tokens, and no template or component carries inline styles. Layout (grid, flex, width, height, position) may stay in a component.
 * No file is exempt beyond the named exceptions and permitted runtime bindings.
 */
import { existsSync, readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import {
  FOREIGN_CUSTOM_PROPERTIES,
  GLOBAL_CUSTOM_PROPERTY_FILES,
  NAMED_STYLE_EXCEPTIONS,
  PERMITTED_STYLE_BINDINGS,
  TOKEN_DEFINITION_FILES,
  htmlStyleViolations,
  scanStyleTokenFiles,
  scssDeclarations,
  scanStyleTokenViolations,
  scanUndefinedCustomProperties,
  scssViolations,
  tsStyleViolations,
  undefinedCustomPropertyReferences,
} from '../testing/style-tokens.testing';

const APP_ROOT = dirname(fileURLToPath(import.meta.url));
const UI_ROOT = resolve(APP_ROOT, '..', '..');
const RULE =
  'Values of margin, padding, scroll-margin, scroll-padding, gap, border-spacing, border-radius, border width, outline, ' +
  'box-shadow, text-shadow, font-family, font-size, letter-spacing, stroke-width, background-image and colours come only from the ' +
  'custom properties in src/core/styles/standard-styles (standard-tokens.scss, typography.scss, color-themes.scss); a look used by ' +
  'several components is a global class there. No style attribute, [ngStyle] or [style.*] binding in templates and no inline ' +
  'styles in components.';

const count = (css: string): number => scssViolations(css).length;
const source = (file: string): string => readFileSync(join(UI_ROOT, file), 'utf8');

describe('look values come only from the global style tokens', () => {
  const files = scanStyleTokenFiles(UI_ROOT);

  describe('scanner', () => {
    it.each([
      '.a { margin: 0 0 12px; }',
      '.a { padding-inline-start: 1.25rem; }',
      '.a { padding: 10vh; }',
      '.a { gap: 8px }',
      '.a { border-radius: 5px; }',
      '.a { border-bottom: 1px solid var(--cardBorderColor); }',
      '.a { outline-offset: 2px; }',
      '.a { box-shadow: 0 2px 10px rgb(0 0 0 / 14%); }',
      '.a { font-size: 1.05em; }',
      '.a { color: #dc3545; }',
      '.a { color: white; }',
      '.a { background-color: rgba(0, 0, 0, 0.5); }',
      '.a { border-color: var(--x, #ced4da); }',
      '.a { --pad: 13px; padding: var(--pad); }',
      '.a { --tint: #ff0000; }',
      '.a { letter-spacing: 0.15em; }',
      '.a { text-shadow: 0 1px 2px var(--x); }',
      '.a { stroke-width: 2px; }',
      '.a { font-family: monospace; }',
      '.a { font-family: "Roboto", sans-serif; }',
      '.a { background-image: url("x.png"); }',
      '.a { background-image: linear-gradient(var(--x), var(--y)); }',
      '.a { border-spacing: 2px; }',
      '.a { scroll-margin-top: 8px; }',
      '.a { scroll-padding-inline: 1rem; }',
    ])('flags one literal look value in %s', (css) => {
      expect(count(css)).toBe(1);
    });

    it('finds custom property references case-sensitively, as the browser resolves them', () => {
      expect(undefinedCustomPropertyReferences('.a { gap: var(--spaceMD); }', new Set(['--spaceMd']))).toEqual(['--spaceMD']);
      expect(scssDeclarations(':root { --spaceMd: 8px; }').map((declaration) => declaration.property)).toEqual(['--spaceMd']);
    });

    it('flags a reference to an undefined custom property even with a fallback, and a name it cannot read', () => {
      const defined = new Set(['--colorLine']);

      expect(undefinedCustomPropertyReferences('.a { border-bottom-color: var(--colorBorder, transparent); }', defined)).toEqual(['--colorBorder']);
      expect(undefinedCustomPropertyReferences('.a { color: var(--bs-danger); }', defined)).toEqual(['--bs-danger']);
      expect(undefinedCustomPropertyReferences('.a { top: var(#{$name}, 0px); }', defined)).toHaveLength(1);
      expect(undefinedCustomPropertyReferences('.a { top: var(--#{$name}); }', defined)).toHaveLength(1);
      expect(undefinedCustomPropertyReferences('.a { top: var(--notes-#{$name}); }', defined)).toHaveLength(1);
      expect(undefinedCustomPropertyReferences('.a { color: VAR(--nowhere); }', defined)).toEqual(['--nowhere']);
      expect(undefinedCustomPropertyReferences('.a { color: var(--colorLine); }', defined)).toEqual([]);
      expect(undefinedCustomPropertyReferences(':host { --gap: var(--colorLine); }\n.a { gap: var(--gap); }', defined)).toEqual([]);
      expect(undefinedCustomPropertyReferences('// color: var(--nowhere);\n/* var(--nowhere) */ .a { display: block; }', defined)).toEqual([]);
    });

    it('flags Sass variables, interpolation and Sass functions in guarded properties', () => {
      expect(count('$gap: 8px;\n.a { gap: $gap; }')).toBe(1);
      expect(count('.a { padding: page.$main-padding-block 0; }')).toBe(1);
      expect(count('.a { padding-inline-end: calc(#{$size} + 4px); }')).toBe(1);
      expect(count('.a { color: colors.$standartWhiteColor; }')).toBe(1);
    });

    it('allows tokens, keywords, zero, percentages and calc made of tokens', () => {
      expect(count('.a { margin: 0 auto; padding: 0px; gap: var(--spaceMd); }')).toBe(0);
      expect(count('.a { margin: calc(-1 * var(--spaceXl)) 0; }')).toBe(0);
      expect(count('.a { border: var(--borderWidthThin) solid var(--cardBorderColor); border-radius: 50%; }')).toBe(0);
      expect(count('.a { border: none; outline: var(--focusRingWidth) solid var(--colorFocus); }')).toBe(0);
      expect(count('.a { color: currentColor; background: transparent; fill: inherit; }')).toBe(0);
      expect(count('.a { letter-spacing: var(--letterSpacingCode); stroke-width: 2; text-shadow: none; }')).toBe(0);
      expect(count('.a { font-family: var(--fontFamilyMono); background-image: none; border-spacing: 0; }')).toBe(0);
      expect(count('.b { font-family: inherit; scroll-margin-top: calc(var(--notes-sticky-height, 0px) + var(--spaceMd)); }')).toBe(0);
      expect(count('.a { box-shadow: 0 0 0 var(--borderWidthThick) color-mix(in srgb, var(--colorFocus) 30%, transparent); }')).toBe(0);
    });

    it('leaves layout, custom properties without literals, Sass definitions, media queries and comments alone', () => {
      expect(count('.a { width: 34px; height: 2rem; top: -4px; min-height: 1.5em; flex: 0 0 120px; }')).toBe(0);
      expect(count('.a { --local: var(--spaceMd); --columns: repeat(3, 1fr); --none: 0px; }\n$size: 44px;')).toBe(0);
      expect(count('@media (max-width: 600px) { .a { display: none; } }')).toBe(0);
      expect(count('// margin: 4px;\n/* padding: 8px; */\n.a { display: block; }')).toBe(0);
      expect(count('.a { mask-image: url(//cdn.example/x.png); margin: 4px; }')).toBe(1);
      expect(count('.a { font: inherit; caret-color: var(--x); }')).toBe(0);
      expect(count('.a { font: 600 13px Roboto; }')).toBe(1);
    });

    it('applies a named exception only to its exact declaration', () => {
      expect(scssViolations('.a { fill: #ffffff; }', ['fill: #ffffff'])).toEqual([]);
      expect(scssViolations('.a { fill: #fff; }', ['fill: #ffffff'])).toHaveLength(1);
    });

    it('flags inline styles in templates and components', () => {
      expect(htmlStyleViolations('<div style="color: red"></div>')).toHaveLength(1);
      expect(htmlStyleViolations('<div [ngStyle]="s"></div><div [style]="s"></div>')).toHaveLength(2);
      expect(htmlStyleViolations('<div [attr.style]="s"></div><style>.a {}</style>')).toHaveLength(2);
      expect(htmlStyleViolations('<div [style.width.px]="w"></div>')).toHaveLength(1);
      expect(htmlStyleViolations('<div [style.width.px]="w"></div>', ['[style.width.px]'])).toEqual([]);
      expect(htmlStyleViolations('<div class="x" [class.on]="on"></div>')).toEqual([]);
      expect(htmlStyleViolations('<!-- <div style="color: red"></div> -->')).toEqual([]);
      expect(tsStyleViolations('@Component({ styles: `:host { display: block; }` })')).toHaveLength(1);
      expect(tsStyleViolations("@Component({ host: { '[style.color]': 'c' } })")).toHaveLength(1);
      expect(tsStyleViolations('@Component({ template: `<svg [style.color]="color()"></svg>` })')).toHaveLength(1);
      expect(tsStyleViolations("@Component({ styleUrl: './x.scss', host: { '[class.on]': 'on' } })")).toEqual([]);
      expect(tsStyleViolations("const style = 'x';")).toEqual([]);
      expect(tsStyleViolations("const theme = { styles: ['a'] };")).toEqual([]);
    });
  });

  it('scans the stylesheets, templates and components under src but not the token definitions', () => {
    expect(files).toContain('src/core/styles/kc-global.scss');
    expect(files).toContain('src/core/styles/standard-styles/standard-icon-command.scss');
    expect(files).toContain('src/appearance/card/appearance-card.component.ts');
    expect(files).toContain('../demo/CogiArt.Common.Demo.Ui/src/app/settings-page/settings-page.component.scss');
    for (const definition of TOKEN_DEFINITION_FILES) {
      expect(existsSync(join(UI_ROOT, definition)), definition).toBe(true);
      expect(files).not.toContain(definition);
    }
  });

  it('uses every named exception exactly once, so none outlives its declaration or covers a second one', () => {
    for (const exception of NAMED_STYLE_EXCEPTIONS) {
      const uses = scssDeclarations(source(exception.file)).filter(
        (declaration) => `${declaration.property}: ${declaration.value}` === exception.declaration,
      );

      expect(uses, `${exception.file}: ${exception.declaration}`).toHaveLength(1);
    }
  });

  it('uses every permitted style binding exactly once', () => {
    for (const permitted of PERMITTED_STYLE_BINDINGS) {
      expect(source(permitted.file).split(permitted.binding).length - 1, `${permitted.file}: ${permitted.binding}`).toBe(1);
    }
  });

  it('refers only to custom properties that the token, theme and global files, the same stylesheet or the named foreign list define', () => {
    expect(
      scanUndefinedCustomProperties(UI_ROOT),
      'A misspelt or missing custom property makes the declaration fall back or drop silently. Bootstrap variables (--bs-*) count ' +
        'only where src/core/styles/kc-global.scss or standard-bootstrap-accents.scss set them, since the others do not follow the theme.',
    ).toEqual([]);
  });

  it('keeps every global definition file and every foreign custom property where the list says', () => {
    for (const file of GLOBAL_CUSTOM_PROPERTY_FILES) {
      expect(existsSync(join(UI_ROOT, file)), file).toBe(true);
    }
    const stylesheets = files.filter((file) => file.endsWith('.scss')).map(source);
    for (const property of FOREIGN_CUSTOM_PROPERTIES) {
      const definition = property.definedIn.endsWith('.scss')
        ? scssDeclarations(source(property.definedIn)).some((declaration) => declaration.property === property.name)
        : source(property.definedIn).includes(`'${property.name}'`);
      expect(definition, `${property.definedIn}: ${property.name}`).toBe(true);
      expect(
        stylesheets.some((sheet) => sheet.includes(`var(${property.name}`)),
        `${property.name} is used by no stylesheet`,
      ).toBe(true);
    }
  });

  it('finds no literal look value and no inline style in any scanned file', () => {
    const counts = scanStyleTokenViolations(UI_ROOT);
    const offenders = Object.entries(counts).map(([file, found]) => `  ${file}: ${found}`);

    expect(offenders, `${RULE}\n${offenders.join('\n')}`).toEqual([]);
  });
});
