// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
  beforeInput,
  compositionEnd,
  compositionStart,
  dropEvent,
  inputEvent,
  pasteEvent,
} from '../testing/input-events.testing';
import { KcBarOrigin } from '../provenance/kc-bar-origin.constants';
import { KcBarOrigin as KcBarOriginType } from '../provenance/kc-bar-origin.type';
import { KcBarRun } from '../provenance/kc-bar-run.interface';
import { TalkKey } from '../../speech/shared/speech-input.constants';
import { KcBarFieldDirective } from './kc-bar-field.directive';
import { KcBarForeignInsertion } from './kc-bar-foreign-insertion.interface';
import { KcBarTextChange } from './kc-bar-text-change.interface';
import { KcBarRestore } from './kc-bar-restore.constants';
import { KcBarRestoreMode } from './kc-bar-restore-mode.type';

const INSERT_TEXT = 'insertText';
const INSERT_COMPOSITION = 'insertCompositionText';
const INSERT_FROM_COMPOSITION = 'insertFromComposition';
const DELETE_BACKWARD = 'deleteContentBackward';
const INSERT_FROM_PASTE = 'insertFromPaste';
const INSERT_FROM_DROP = 'insertFromDrop';

type Field = HTMLInputElement | HTMLTextAreaElement;

@Component({
  selector: 'kc-test-host',
  imports: [KcBarFieldDirective],
  template: `
    <input
      id="line"
      [kcBarField]="text()"
      [value]="text()"
      (input)="mirror($event)"
      (typedChange)="typed.push($event)"
      (textChange)="changes.push($event)"
      (textRestored)="text.set($event)"
    />
    <textarea
      id="area"
      [kcBarField]="areaText()"
      [value]="areaText()"
      (input)="mirrorArea($event)"
      (typedChange)="typed.push($event)"
      (textChange)="changes.push($event)"
    ></textarea>
  `,
})
class HostComponent {
  readonly text = signal('');
  readonly areaText = signal('');
  readonly typed: string[] = [];
  readonly changes: KcBarTextChange[] = [];

  mirror(event: Event): void {
    this.text.set((event.target as Field).value);
  }

  mirrorArea(event: Event): void {
    this.areaText.set((event.target as Field).value);
  }
}

@Component({
  selector: 'kc-divert-host',
  imports: [KcBarFieldDirective],
  template: `
    <input
      id="line"
      kcBarForeign="divert"
      [kcBarField]="text()"
      [value]="text()"
      (typedChange)="text.set($event)"
      (textChange)="changes.push($event)"
      (foreignDiverted)="take($event, text)"
    />
    <textarea
      id="area"
      kcBarForeign="divert"
      [kcBarField]="areaText()"
      [value]="areaText()"
      (typedChange)="areaText.set($event)"
      (textChange)="changes.push($event)"
      (foreignDiverted)="take($event, areaText)"
    ></textarea>
  `,
})
class DivertHostComponent {
  readonly text = signal('');
  readonly areaText = signal('');
  readonly diverted: KcBarForeignInsertion[] = [];
  readonly changes: KcBarTextChange[] = [];

  take(insertion: KcBarForeignInsertion, target: { set(value: string): void }): void {
    this.diverted.push(insertion);
    target.set(insertion.after);
  }
}

function run(origin: KcBarOriginType, text: string): KcBarRun {
  return { origin, text };
}

function insertion(
  before: string,
  inserted: string,
  after: string,
  beforeRuns: KcBarRun[] = [],
  afterRuns: KcBarRun[] = [],
): KcBarForeignInsertion {
  return { before, inserted, after, beforeRuns, afterRuns };
}

function summary(directive: KcBarFieldDirective): string[] {
  return directive.runs().map((run) => `${run.origin}:${run.text}`);
}

function typeOn(field: Field, inputType: string, value: string, data: string | null, beforeData: string | null = data): void {
  field.dispatchEvent(beforeInput(inputType, beforeData));
  field.value = value;
  field.dispatchEvent(inputEvent(inputType, data));
}

describe('KcBarFieldDirective (keeping mode)', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [HostComponent] });
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  function directiveOf(id: string): KcBarFieldDirective {
    const element = fixture.nativeElement.querySelector(`#${id}`) as Field;
    const debug = fixture.debugElement.query((node) => node.nativeElement === element);
    return debug.injector.get(KcBarFieldDirective);
  }

  describe.each([
    ['one-line input', 'line'],
    ['textarea', 'area'],
  ])('on a %s', (_label, id) => {
    let field: Field;
    let directive: KcBarFieldDirective;

    beforeEach(() => {
      field = fixture.nativeElement.querySelector(`#${id}`) as Field;
      directive = directiveOf(id);
    });

    function settle(): void {
      fixture.detectChanges();
    }

    it('gives one Typed run for typing a, b and emits typedChange', () => {
      typeOn(field, INSERT_TEXT, 'a', 'a');
      typeOn(field, INSERT_TEXT, 'ab', 'b');
      settle();

      expect(summary(directive)).toEqual(['Typed:ab']);
      expect(host.typed).toEqual(['a', 'ab']);
    });

    it('shrinks the run on deleteContentBackward', () => {
      typeOn(field, INSERT_TEXT, 'a', 'a');
      typeOn(field, INSERT_TEXT, 'ab', 'b');
      typeOn(field, DELETE_BACKWARD, 'a', null);
      settle();

      expect(summary(directive)).toEqual(['Typed:a']);
    });

    it('keeps a paste in the field as a Foreign run, uncancelled, and types after it as Typed in order', () => {
      typeOn(field, INSERT_TEXT, 'Hi ', 'Hi ');
      field.value = 'Hi ';
      const paste = pasteEvent('Quarterly');
      field.dispatchEvent(paste);
      field.dispatchEvent(beforeInput(INSERT_FROM_PASTE, null));
      field.value = 'Hi Quarterly';
      field.dispatchEvent(inputEvent(INSERT_FROM_PASTE, null));
      typeOn(field, INSERT_TEXT, 'Hi Quarterly!', '!');
      settle();

      expect(paste.defaultPrevented).toBe(false);
      expect(field.value).toBe('Hi Quarterly!');
      expect(summary(directive)).toEqual(['Typed:Hi ', 'Foreign:Quarterly', 'Typed:!']);
    });

    describe('textChange', () => {
      const changed = (): string[] => host.changes.map((change) => `${change.text}|${change.runs.map((part) => `${part.origin}:${part.text}`).join(',')}`);

      it('emits the whole text and its runs after a paste in keep mode while typedChange stays silent for it', () => {
        typeOn(field, INSERT_TEXT, 'Hi ', 'Hi ');
        field.dispatchEvent(pasteEvent('Quarterly'));
        field.dispatchEvent(beforeInput(INSERT_FROM_PASTE, null));
        field.value = 'Hi Quarterly';
        field.dispatchEvent(inputEvent(INSERT_FROM_PASTE, null));
        settle();

        expect(host.typed).toEqual(['Hi ']);
        expect(changed()).toEqual(['Hi |Typed:Hi ', 'Hi Quarterly|Typed:Hi ,Foreign:Quarterly']);
      });

      it('emits for a drop as Foreign and not as typed', () => {
        field.dispatchEvent(dropEvent('Dropped'));
        field.dispatchEvent(beforeInput(INSERT_FROM_DROP, null));
        field.value = 'Dropped';
        field.dispatchEvent(inputEvent(INSERT_FROM_DROP, null));
        settle();

        expect(host.typed).toEqual([]);
        expect(changed()).toEqual(['Dropped|Foreign:Dropped']);
      });

      it('emits next to typedChange for typing and for a typed delete', () => {
        typeOn(field, INSERT_TEXT, 'a', 'a');
        typeOn(field, INSERT_TEXT, 'ab', 'b');
        typeOn(field, DELETE_BACKWARD, 'a', null);
        settle();

        expect(host.typed).toEqual(['a', 'ab', 'a']);
        expect(changed()).toEqual(['a|Typed:a', 'ab|Typed:ab', 'a|Typed:a']);
      });

      it('emits once for a finished composition', () => {
        field.dispatchEvent(compositionStart());
        typeOn(field, INSERT_COMPOSITION, 'k', 'k');
        typeOn(field, INSERT_COMPOSITION, 'か', 'か');
        field.dispatchEvent(compositionEnd('か'));
        settle();

        expect(changed()[changed().length - 1]).toBe('か|Typed:か');
        expect(host.typed[host.typed.length - 1]).toBe('か');
      });

      it('does not emit for a write of the app: the app already holds that text', () => {
        host.text.set('Prefilled');
        host.areaText.set('Prefilled');
        settle();

        expect(host.changes).toEqual([]);
        expect(host.typed).toEqual([]);
      });
    });

    it('does not let a paste pose as typed even when an insertText input follows it directly', () => {
      field.dispatchEvent(pasteEvent('Pasted'));
      field.value = 'Pasted';
      field.dispatchEvent(inputEvent(INSERT_TEXT, 'Pasted'));
      settle();

      expect(summary(directive)).toEqual(['Foreign:Pasted']);
      expect(host.typed).toEqual([]);
    });

    it('keeps a drop with text in the field as a Foreign run', () => {
      const drop = dropEvent('Dropped');
      field.dispatchEvent(drop);
      field.dispatchEvent(beforeInput(INSERT_FROM_DROP, null));
      field.value = 'Dropped';
      field.dispatchEvent(inputEvent(INSERT_FROM_DROP, null));
      settle();

      expect(drop.defaultPrevented).toBe(false);
      expect(field.value).toBe('Dropped');
      expect(summary(directive)).toEqual(['Foreign:Dropped']);
    });

    describe('attributes an edit by the selection', () => {
      const DELETE_FORWARD = 'deleteContentForward';
      const DELETE_CONTENT = 'deleteContent';

      function paste(text: string, value: string): void {
        field.dispatchEvent(pasteEvent(text));
        field.dispatchEvent(beforeInput(INSERT_FROM_PASTE, null));
        field.value = value;
        field.dispatchEvent(inputEvent(INSERT_FROM_PASTE, null));
      }

      function caret(start: number, end = start): void {
        field.setSelectionRange(start, end);
      }

      function typedThenForeignA(): void {
        typeOn(field, INSERT_TEXT, 'a', 'a');
        paste('a', 'aa');
        settle();
        expect(summary(directive)).toEqual(['Typed:a', 'Foreign:a']);
      }

      it('keeps the Foreign character when backspace deletes the first of two equal characters', () => {
        typedThenForeignA();
        caret(1);
        typeOn(field, DELETE_BACKWARD, 'a', null);
        settle();

        expect(summary(directive)).toEqual(['Foreign:a']);
      });

      it('keeps the Typed character when backspace deletes the Foreign one of two equal characters', () => {
        typedThenForeignA();
        caret(2);
        typeOn(field, DELETE_BACKWARD, 'a', null);
        settle();

        expect(summary(directive)).toEqual(['Typed:a']);
      });

      it('keeps the Typed character when forward delete removes the Foreign one', () => {
        typedThenForeignA();
        caret(1);
        typeOn(field, DELETE_FORWARD, 'a', null);
        settle();

        expect(summary(directive)).toEqual(['Typed:a']);
      });

      it('keeps the Foreign character when forward delete removes the Typed one', () => {
        typedThenForeignA();
        caret(0);
        typeOn(field, DELETE_FORWARD, 'a', null);
        settle();

        expect(summary(directive)).toEqual(['Foreign:a']);
      });

      it('deletes a selection that spans runs and keeps the origin of what remains', () => {
        typeOn(field, INSERT_TEXT, 'ab', 'ab');
        paste('cd', 'abcd');
        typeOn(field, INSERT_TEXT, 'abcdef', 'ef');
        caret(1, 5);
        typeOn(field, DELETE_CONTENT, 'af', null);
        settle();

        expect(summary(directive)).toEqual(['Typed:af']);
      });

      it('deletes a selection across the border of two runs with equal characters', () => {
        typeOn(field, INSERT_TEXT, 'ab', 'ab');
        paste('ab', 'abab');
        settle();
        caret(1, 3);
        typeOn(field, DELETE_CONTENT, 'ab', null);
        settle();

        expect(summary(directive)).toEqual(['Typed:a', 'Foreign:b']);
      });

      it('replaces a selection with typing and tags the inserted text Typed at the selection', () => {
        typedThenForeignA();
        caret(0, 1);
        typeOn(field, INSERT_TEXT, 'ba', 'b');
        settle();

        expect(summary(directive)).toEqual(['Typed:b', 'Foreign:a']);
      });

      it('replaces a selected character with the same character and keeps the Typed origin', () => {
        typedThenForeignA();
        caret(1, 2);
        typeOn(field, INSERT_TEXT, 'aa', 'a');
        settle();

        expect(summary(directive)).toEqual(['Typed:aa']);
      });

      it('types a character equal to its neighbours at the caret, not at the first equal position', () => {
        typedThenForeignA();
        caret(1);
        typeOn(field, INSERT_TEXT, 'aaa', 'a');
        settle();

        expect(summary(directive)).toEqual(['Typed:aa', 'Foreign:a']);
      });

      it('separates equal characters across a Dictated and Typed boundary', () => {
        directive.adopt('ab', KcBarOrigin.DICTATED);
        (id === 'line' ? host.text : host.areaText).set('ab');
        settle();
        caret(2);
        typeOn(field, INSERT_TEXT, 'abb', 'b');
        caret(2);
        typeOn(field, DELETE_BACKWARD, 'ab', null);
        settle();

        expect(summary(directive)).toEqual(['Dictated:a', 'Typed:b']);
      });

      it('lets a deletion without any hint about its range leave the least trusted character', () => {
        typedThenForeignA();
        caret(1);
        typeOn(field, DELETE_CONTENT, 'a', null);
        settle();

        expect(summary(directive)).toEqual(['Foreign:a']);
      });

      it('marks the inserted part Foreign when the selection does not explain the new value', () => {
        typeOn(field, INSERT_TEXT, 'abc', 'abc');
        caret(0);
        typeOn(field, INSERT_TEXT, 'abXc', 'X');
        settle();

        expect(summary(directive)).toEqual(['Typed:ab', 'Foreign:X', 'Typed:c']);
      });
    });

    describe('fails closed', () => {
      it('for an input without a typed beforeinput before it', () => {
        typeOn(field, INSERT_TEXT, 'My words ', 'My words ');
        field.value = 'My words Autofilled';
        field.dispatchEvent(new Event('input'));
        settle();

        expect(summary(directive)).toEqual(['Typed:My words ', 'Foreign:Autofilled']);
      });

      it('for a typed input that has no beforeinput of its own', () => {
        field.value = 'x';
        field.dispatchEvent(inputEvent(INSERT_TEXT, 'x'));
        settle();

        expect(summary(directive)).toEqual(['Foreign:x']);
      });

      it('for an input after a typed beforeinput of another input type', () => {
        field.dispatchEvent(beforeInput(DELETE_BACKWARD));
        field.value = 'x';
        field.dispatchEvent(inputEvent(INSERT_TEXT, 'x'));
        settle();

        expect(summary(directive)).toEqual(['Foreign:x']);
      });

      it.each([
        ['an unknown input type', 'insertReplacementText'],
        ['a missing input type', ''],
      ])('for %s', (_name, inputType) => {
        field.dispatchEvent(beforeInput(inputType, 'x'));
        field.value = 'x';
        field.dispatchEvent(inputType === '' ? new Event('input') : inputEvent(inputType, 'x'));
        settle();

        expect(summary(directive)).toEqual(['Foreign:x']);
      });

      it('for an insertText whose inserted part differs from its data', () => {
        typeOn(field, INSERT_TEXT, 'aSNEAK', 'a', 'a');
        settle();

        expect(summary(directive)).toEqual(['Foreign:aSNEAK']);
      });

      it('for an insertText without data', () => {
        typeOn(field, INSERT_TEXT, 'abc', null);
        settle();

        expect(summary(directive)).toEqual(['Foreign:abc']);
      });

      it('for a deletion that comes with an insertion', () => {
        typeOn(field, INSERT_TEXT, 'abc', 'abc');
        typeOn(field, DELETE_BACKWARD, 'abXY', null);
        settle();

        expect(summary(directive)).toEqual(['Typed:ab', 'Foreign:XY']);
      });

      it('resets the flag when a typed beforeinput brings no input', () => {
        field.dispatchEvent(beforeInput(DELETE_BACKWARD));
        typeOn(field, INSERT_TEXT, 'a', 'a');
        settle();

        expect(summary(directive)).toEqual(['Typed:a']);
      });

      it('does not let an untyped input pass as typed after a typed beforeinput that brought none', () => {
        field.dispatchEvent(beforeInput(DELETE_BACKWARD));
        field.value = 'Autofilled';
        field.dispatchEvent(new Event('input'));
        settle();

        expect(summary(directive)).toEqual(['Foreign:Autofilled']);
      });
    });

    describe('composition', () => {
      function compose(before: string, after: string, steps: string[]): void {
        field.dispatchEvent(compositionStart());
        for (const data of steps) {
          typeOn(field, INSERT_COMPOSITION, before + data + after, data);
        }
        field.dispatchEvent(compositionEnd(steps[steps.length - 1]));
      }

      it('counts a multi-step composition as Typed', () => {
        compose('', '', ['k', 'ka', 'か']);
        settle();

        expect(summary(directive)).toEqual(['Typed:か']);
        expect(field.value).toBe('か');
      });

      it('counts a composition in the middle as Typed', () => {
        typeOn(field, INSERT_TEXT, 'Hello world', 'Hello world');
        field.setSelectionRange(6, 6);
        compose('Hello ', 'world', ['k', 'ka', 'か']);
        settle();

        expect(summary(directive)).toEqual(['Typed:Hello かworld']);
      });

      it('counts a composition that replaces a selection as Typed', () => {
        typeOn(field, INSERT_TEXT, 'Hello world', 'Hello world');
        field.setSelectionRange(0, 5);
        compose('', ' world', ['k', 'か']);
        settle();

        expect(summary(directive)).toEqual(['Typed:か world']);
      });

      it('makes foreign text added in a composition step a Foreign run and keeps the typed words Typed', () => {
        field.dispatchEvent(compositionStart());
        typeOn(field, INSERT_COMPOSITION, 'k', 'k');
        typeOn(field, INSERT_COMPOSITION, 'kaFOREIGN', 'ka');
        settle();

        expect(summary(directive)).toEqual(['Typed:ka', 'Foreign:FOREIGN']);
      });

      it('applies the normal rules again after compositionend', () => {
        compose('', '', ['k', 'か']);
        typeOn(field, INSERT_TEXT, 'かx', 'x');
        expect(summary(directive)).toEqual(['Typed:かx']);

        typeOn(field, INSERT_TEXT, 'かxSNEAK', 'y');
        settle();

        expect(summary(directive)).toEqual(['Typed:かx', 'Foreign:SNEAK']);
      });

      it('counts consecutive compositions as Typed', () => {
        let text = '';
        for (const phrase of ['hello', 'hello there', 'hello there friend']) {
          field.dispatchEvent(compositionStart());
          typeOn(field, INSERT_COMPOSITION, text + phrase.slice(0, 2), phrase.slice(0, 2));
          typeOn(field, INSERT_COMPOSITION, text + phrase, phrase);
          field.dispatchEvent(compositionEnd(phrase));
          text += phrase;
        }
        settle();

        expect(summary(directive)).toEqual(['Typed:hellohello therehello there friend']);
      });

      it('keeps a Safari-style final insertFromComposition after compositionend as Typed', () => {
        field.dispatchEvent(compositionStart());
        typeOn(field, INSERT_COMPOSITION, 'か', 'か');
        field.dispatchEvent(compositionEnd('か'));
        typeOn(field, INSERT_FROM_COMPOSITION, 'か', 'か');
        settle();

        expect(summary(directive)).toEqual(['Typed:か']);
      });
    });
  });

  describe('programmatic writes', () => {
    it('tags the changed part of a longer text as Foreign', () => {
      const directive = directiveOf('line');
      const field = fixture.nativeElement.querySelector('#line') as Field;
      typeOn(field, INSERT_TEXT, 'ab', 'ab');
      fixture.detectChanges();

      host.text.set('abPREFILL');
      fixture.detectChanges();

      expect(summary(directive)).toEqual(['Typed:ab', 'Foreign:PREFILL']);
    });

    it('tags a prefill into an empty field as Foreign', () => {
      host.text.set('Prefilled');
      fixture.detectChanges();

      expect(summary(directiveOf('line'))).toEqual(['Foreign:Prefilled']);
    });

    it('gives no runs after a programmatic change to the empty text', () => {
      const directive = directiveOf('line');
      const field = fixture.nativeElement.querySelector('#line') as Field;
      typeOn(field, INSERT_TEXT, 'ab', 'ab');
      fixture.detectChanges();

      host.text.set('');
      fixture.detectChanges();

      expect(directive.runs()).toEqual([]);
    });
  });
});

describe('KcBarFieldDirective (diverting mode)', () => {
  let fixture: ComponentFixture<DivertHostComponent>;
  let host: DivertHostComponent;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [DivertHostComponent] });
    fixture = TestBed.createComponent(DivertHostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
  });

  describe.each([
    ['one-line input', 'line'],
    ['textarea', 'area'],
  ])('on a %s', (_label, id) => {
    let field: Field;
    let directive: KcBarFieldDirective;

    beforeEach(() => {
      field = fixture.nativeElement.querySelector(`#${id}`) as Field;
      const debug = fixture.debugElement.query((node) => node.nativeElement === field);
      directive = debug.injector.get(KcBarFieldDirective);
    });

    function typeText(text: string): void {
      typeOn(field, INSERT_TEXT, text, text);
      fixture.detectChanges();
    }

    function expectDiverted(...insertions: KcBarForeignInsertion[]): void {
      fixture.detectChanges();
      expect(host.diverted).toEqual(insertions);
    }

    it('cancels a paste, rewrites the field to the text after the caret and hands out the insertion', () => {
      typeText('Summarise this: ');
      field.setSelectionRange(16, 16);
      const paste = pasteEvent('Quarterly figures');
      field.dispatchEvent(paste);

      expect(paste.defaultPrevented).toBe(true);
      expect(field.value).toBe('');
      expectDiverted(insertion('Summarise this: ', 'Quarterly figures', '', [run(KcBarOrigin.TYPED, 'Summarise this: ')]));
      expect(directive.runs()).toEqual([]);
    });

    it('emits textChange with the field text after a divert, typedChange stays silent for the paste', () => {
      typeText('Before after');
      field.setSelectionRange(7, 7);
      field.dispatchEvent(pasteEvent('PASTE'));
      fixture.detectChanges();

      const last = host.changes[host.changes.length - 1];
      expect(last).toEqual({ text: 'after', runs: [run(KcBarOrigin.TYPED, 'after')] });
      expect(host.changes.map((change) => change.text)).toEqual(['Before after', 'after']);
    });

    it('keeps the text after the caret in the field when pasting in the middle', () => {
      typeText('Before after');
      field.setSelectionRange(7, 7);
      field.dispatchEvent(pasteEvent('PASTE'));

      expectDiverted(insertion('Before ', 'PASTE', 'after', [run(KcBarOrigin.TYPED, 'Before ')], [run(KcBarOrigin.TYPED, 'after')]));
      expect(field.value).toBe('after');
      expect(summary(directive)).toEqual(['Typed:after']);
    });

    it.each([
      ['a drop', dropEvent],
      ['a paste', pasteEvent],
    ])('never deletes text when %s lands on a selection: the block goes to the selection start', (_name, make) => {
      typeText('Before MARKED after');
      field.setSelectionRange(7, 13);
      const event = make('BLOCK');
      field.dispatchEvent(event);

      expect(event.defaultPrevented).toBe(true);
      expectDiverted(insertion('Before ', 'BLOCK', 'MARKED after', [run(KcBarOrigin.TYPED, 'Before ')], [run(KcBarOrigin.TYPED, 'MARKED after')]));
      expect(field.value).toBe('MARKED after');
    });

    it('cancels and diverts a drop with text', () => {
      const drop = dropEvent('Dragged text');
      field.dispatchEvent(drop);

      expect(drop.defaultPrevented).toBe(true);
      expectDiverted(insertion('', 'Dragged text', ''));
    });

    it.each([
      ['a drop without text', dropEvent, ''],
      ['a drop of spaces', dropEvent, '   '],
      ['a paste of line breaks', pasteEvent, '\n\n'],
    ])('only cancels %s: the draft and the selection stay', (_name, make, text) => {
      typeText('My words here');
      field.setSelectionRange(3, 8);
      const event = make(text);
      field.dispatchEvent(event);

      expect(event.defaultPrevented).toBe(true);
      expectDiverted();
      expect(field.value).toBe('My words here');
      expect(field.selectionStart).toBe(3);
      expect(field.selectionEnd).toBe(8);
      expect(summary(directive)).toEqual(['Typed:My words here']);
    });

    it('diverts an input type outside the allow-list', () => {
      const replacement = beforeInput('insertReplacementText', 'the');
      field.dispatchEvent(replacement);

      expect(replacement.defaultPrevented).toBe(true);
      expectDiverted(insertion('', 'the', ''));
    });

    it('diverts an untyped input', () => {
      typeText('My words ');
      field.value = 'My words Autofilled';
      field.dispatchEvent(new Event('input'));

      expectDiverted(insertion('My words ', 'Autofilled', '', [run(KcBarOrigin.TYPED, 'My words ')]));
      expect(field.value).toBe('');
      expect(directive.runs()).toEqual([]);
    });

    it('fails closed after a typed beforeinput that brought no input', () => {
      field.dispatchEvent(beforeInput(DELETE_BACKWARD));
      field.value = 'Autofilled';
      field.dispatchEvent(new Event('input'));

      expectDiverted(insertion('', 'Autofilled', ''));
      expect(field.value).toBe('');
    });

    it('diverts text that changed the value without any event once the next typed input comes', () => {
      typeText('ab');
      field.value = 'abFOREIGN';
      typeOn(field, INSERT_TEXT, 'abFOREIGNc', 'c');

      expectDiverted(insertion('ab', 'FOREIGNc', '', [run(KcBarOrigin.TYPED, 'ab')]));
      expect(field.value).toBe('');
      expect(directive.runs()).toEqual([]);
    });

    it('diverts an insertText whose inserted part differs from its data', () => {
      typeOn(field, INSERT_TEXT, 'Hello', 'H');

      expectDiverted(insertion('', 'Hello', ''));
    });

    it('diverts an insertText without data', () => {
      typeOn(field, INSERT_TEXT, 'x', null, 'x');

      expectDiverted(insertion('', 'x', ''));
    });

    it('diverts the insertion of a deletion that comes with an insertion', () => {
      typeText('abc');
      typeOn(field, DELETE_BACKWARD, 'abXY', null);

      expectDiverted(insertion('ab', 'XY', '', [run(KcBarOrigin.TYPED, 'ab')]));
      expect(field.value).toBe('');
    });

    it('emits typedChange for a typed change and does not divert it', () => {
      typeText('a');
      typeOn(field, INSERT_TEXT, 'ab', 'b');
      typeOn(field, DELETE_BACKWARD, 'a', null);
      fixture.detectChanges();

      expectDiverted();
      expect(field.value).toBe('a');
      expect(summary(directive)).toEqual(['Typed:a']);
    });

    it('never diverts a multi-step composition', () => {
      field.dispatchEvent(compositionStart());
      for (const data of ['k', 'ka', 'か']) {
        typeOn(field, INSERT_COMPOSITION, data, data);
      }
      field.dispatchEvent(compositionEnd('か'));

      expectDiverted();
      expect(field.value).toBe('か');
      expect(summary(directive)).toEqual(['Typed:か']);
    });

    it('diverts foreign text added in a composition step and keeps the typed words', () => {
      field.dispatchEvent(compositionStart());
      typeOn(field, INSERT_COMPOSITION, 'k', 'k');
      typeOn(field, INSERT_COMPOSITION, 'kaFOREIGN', 'ka');

      expectDiverted(insertion('ka', 'FOREIGN', '', [run(KcBarOrigin.TYPED, 'ka')]));
      expect(field.value).toBe('');
    });

    it('keeps tracking typed text after a diversion', () => {
      field.dispatchEvent(pasteEvent('Pasted'));
      typeText('x');

      expect(summary(directive)).toEqual(['Typed:x']);
    });

    describe('origin runs of the text around the insertion', () => {
      const typed = (text: string): KcBarRun => run(KcBarOrigin.TYPED, text);
      const foreign = (text: string): KcBarRun => run(KcBarOrigin.FOREIGN, text);
      const dictated = (text: string): KcBarRun => run(KcBarOrigin.DICTATED, text);
      const textOf = (): { set(value: string): void } => (id === 'line' ? host.text : host.areaText);

      function prefill(text: string): void {
        textOf().set(text);
        fixture.detectChanges();
      }

      function dictate(text: string): void {
        directive.adopt(text, KcBarOrigin.DICTATED);
        textOf().set(text);
        fixture.detectChanges();
      }

      it('keeps a programmatic prefill Foreign in the words before a paste at the end', () => {
        prefill('Words PREFILL');
        field.setSelectionRange(13, 13);
        field.dispatchEvent(pasteEvent('PASTED'));

        expectDiverted(insertion('Words PREFILL', 'PASTED', '', [foreign('Words PREFILL')]));
      });

      it('keeps a programmatic prefill Foreign in the words before a paste in the middle', () => {
        prefill('Words PREFILL');
        field.setSelectionRange(6, 6);
        field.dispatchEvent(pasteEvent('PASTED'));

        expectDiverted(insertion('Words ', 'PASTED', 'PREFILL', [foreign('Words ')], [foreign('PREFILL')]));
      });

      it('counts a write without any event as Foreign before the divert is computed', () => {
        field.value = 'Words PREFILL';
        field.setSelectionRange(13, 13);
        field.dispatchEvent(pasteEvent('PASTED'));

        expectDiverted(insertion('Words PREFILL', 'PASTED', '', [foreign('Words PREFILL')]));
      });

      it('gives Typed for typed parts and Foreign for the prefill around a paste', () => {
        typeText('ab');
        prefill('abPREFILL');
        field.setSelectionRange(2, 2);
        field.dispatchEvent(pasteEvent('PASTED'));

        expectDiverted(insertion('ab', 'PASTED', 'PREFILL', [typed('ab')], [foreign('PREFILL')]));
        expect(summary(directive)).toEqual(['Foreign:PREFILL']);
      });

      it('splits a run in the middle: both halves keep its origin', () => {
        typeText('abcd');
        field.setSelectionRange(2, 2);
        field.dispatchEvent(pasteEvent('PASTED'));

        expectDiverted(insertion('ab', 'PASTED', 'cd', [typed('ab')], [typed('cd')]));
      });

      it('keeps the Dictated origin of adopted text on both sides of a drop', () => {
        typeText('ab');
        dictate('abcd');
        field.setSelectionRange(3, 3);
        field.dispatchEvent(dropEvent('DROPPED'));

        expectDiverted(insertion('abc', 'DROPPED', 'd', [typed('ab'), dictated('c')], [dictated('d')]));
      });

      it('spans several runs for a paste over a selection that crosses their borders', () => {
        typeText('ab');
        dictate('abcd');
        prefill('abcdef');
        field.setSelectionRange(1, 5);
        field.dispatchEvent(pasteEvent('PASTED'));

        expectDiverted(insertion('a', 'PASTED', 'bcdef', [typed('a')], [typed('b'), dictated('cd'), foreign('ef')]));
      });

      it('keeps the exact origins of an untyped input that is diverted', () => {
        typeText('ab');
        prefill('abPRE');
        field.value = 'abPREAutofilled';
        field.dispatchEvent(new Event('input'));

        expectDiverted(insertion('abPRE', 'Autofilled', '', [typed('ab'), foreign('PRE')]));
      });

      it('keeps the origins exact for equal characters of different origins', () => {
        typeText('a');
        prefill('aa');
        field.setSelectionRange(1, 1);
        field.dispatchEvent(pasteEvent('PASTED'));

        expectDiverted(insertion('a', 'PASTED', 'a', [typed('a')], [foreign('a')]));
      });

      it('keeps the origins exact for equal characters when the paste lands before them', () => {
        typeText('a');
        prefill('aa');
        field.setSelectionRange(0, 0);
        field.dispatchEvent(pasteEvent('PASTED'));

        expectDiverted(insertion('', 'PASTED', 'aa', [], [typed('a'), foreign('a')]));
      });

      it.each([0, 1, 2, 3, 4, 5, 6])('lets the runs of before and after spell exactly their texts at caret %i', (caret) => {
        typeText('ab');
        dictate('abcd');
        prefill('abcdef');
        field.setSelectionRange(caret, caret);
        field.dispatchEvent(pasteEvent('PASTED'));
        fixture.detectChanges();

        const emitted = host.diverted[0];
        const origins = ['Typed', 'Typed', 'Dictated', 'Dictated', 'Foreign', 'Foreign'];
        const perCharacter = (runs: readonly KcBarRun[]): string[] => runs.flatMap((part) => Array.from(part.text, () => part.origin));
        expect(emitted.beforeRuns.map((part) => part.text).join('')).toBe(emitted.before);
        expect(emitted.afterRuns.map((part) => part.text).join('')).toBe(emitted.after);
        expect(perCharacter(emitted.beforeRuns)).toEqual(origins.slice(0, caret));
        expect(perCharacter(emitted.afterRuns)).toEqual(origins.slice(caret));
      });
    });

    it('leaves a write of the app as it is: Foreign, not diverted', () => {
      (id === 'line' ? host.text : host.areaText).set('Prefilled');
      fixture.detectChanges();

      expectDiverted();
      expect(summary(directive)).toEqual(['Foreign:Prefilled']);
    });
  });
});

describe('KcBarFieldDirective (writes of the app)', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HostComponent;
  let field: Field;
  let directive: KcBarFieldDirective;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [HostComponent] });
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.componentInstance;
    fixture.detectChanges();
    field = fixture.nativeElement.querySelector('#line') as Field;
    directive = fixture.debugElement.query((node) => node.nativeElement === field).injector.get(KcBarFieldDirective);
  });

  function write(text: string): void {
    host.text.set(text);
    fixture.detectChanges();
  }

  it('tags the next write with the announced origin when it matches the announced text', () => {
    directive.adopt('Hello', KcBarOrigin.DICTATED);
    write('Hello');

    expect(summary(directive)).toEqual(['Dictated:Hello']);
  });

  it('tags a write that differs from the announced text as Foreign', () => {
    directive.adopt('Hello', KcBarOrigin.DICTATED);
    write('Hallo');

    expect(summary(directive)).toEqual(['Foreign:Hallo']);
  });

  it('never lets a different write carry the announced Dictated origin', () => {
    directive.adopt('Hello', KcBarOrigin.DICTATED);
    write('Hello world');

    expect(summary(directive)).toEqual(['Foreign:Hello world']);
  });

  it('keeps a paste Foreign even right after an announcement', () => {
    directive.adopt('Pasted', KcBarOrigin.DICTATED);
    field.dispatchEvent(pasteEvent('Pasted'));
    field.value = 'Pasted';
    field.dispatchEvent(inputEvent(INSERT_FROM_PASTE, null));
    fixture.detectChanges();

    expect(summary(directive)).toEqual(['Foreign:Pasted']);
  });

  it('announces one write only', () => {
    directive.adopt('Hello', KcBarOrigin.DICTATED);
    write('Hello');
    write('Hello again');

    expect(summary(directive)).toEqual(['Dictated:Hello', 'Foreign: again']);
  });

  it('expires an announcement that no write follows at the next change', () => {
    directive.adopt('Hello', KcBarOrigin.DICTATED);
    typeOn(field, INSERT_TEXT, 'x', 'x');
    fixture.detectChanges();
    write('Hello');

    expect(summary(directive)).toEqual(['Foreign:Hello']);
  });

  it('expires an announcement at the next pass even when no write and no change followed', () => {
    directive.adopt('Hello', KcBarOrigin.DICTATED);
    fixture.detectChanges();
    write('Hello');

    expect(summary(directive)).toEqual(['Foreign:Hello']);
  });

  it.each(['focus', 'blur'])('expires an announcement on %s', (eventName) => {
    directive.adopt('Hello', KcBarOrigin.DICTATED);
    field.dispatchEvent(new Event(eventName));
    write('Hello');

    expect(summary(directive)).toEqual(['Foreign:Hello']);
  });

  it('tags only the changed part of an announced write', () => {
    typeOn(field, INSERT_TEXT, 'Hi ', 'Hi ');
    fixture.detectChanges();
    directive.adopt('Hi there', KcBarOrigin.DICTATED);
    write('Hi there');

    expect(summary(directive)).toEqual(['Typed:Hi ', 'Dictated:there']);
  });

  it('writes no text itself when something is announced', () => {
    directive.adopt('Hello', KcBarOrigin.DICTATED);
    fixture.detectChanges();

    expect(field.value).toBe('');
    expect(directive.runs()).toEqual([]);
  });

  it('restores exactly by default when the app binds no restore mode', () => {
    expect(directive.kcBarRestore()).toBe(KcBarRestore.EXACT);
  });

  describe('restore', () => {
    function textWithRuns(): void {
      directive.adopt('ab', KcBarOrigin.DICTATED);
      write('ab');
    }

    it('gives back the runs of the snapshot taken before the typed space', () => {
      textWithRuns();
      directive.snapshotBeforeSpace();
      typeOn(field, INSERT_TEXT, 'abc', 'c');
      typeOn(field, DELETE_BACKWARD, 'bc', null);
      fixture.detectChanges();
      directive.restoreBeforeSpace();
      fixture.detectChanges();

      expect(field.value).toBe('ab');
      expect(summary(directive)).toEqual(['Dictated:ab']);
    });

    it('announces the text through textRestored and leaves the writing to the app', () => {
      textWithRuns();
      directive.snapshotBeforeSpace();
      typeOn(field, INSERT_TEXT, 'ab ', ' ');
      fixture.detectChanges();
      const restored: string[] = [];
      directive.textRestored.subscribe((text) => restored.push(text));
      directive.restoreBeforeSpace();

      expect(restored).toEqual(['ab']);
      expect(field.value).toBe('ab ');
    });

    it('tags a restore write that does not equal the snapshot text as Foreign', () => {
      textWithRuns();
      directive.snapshotBeforeSpace();
      typeOn(field, INSERT_TEXT, 'ab ', ' ');
      fixture.detectChanges();
      directive.restoreBeforeSpace();
      write('other');

      expect(summary(directive)).toEqual(['Foreign:other']);
    });

    it('restores the runs at once when the text already equals the snapshot text', () => {
      textWithRuns();
      directive.snapshotBeforeSpace();
      directive.restoreBeforeSpace();
      write('ab again');

      expect(summary(directive)).toEqual(['Dictated:ab', 'Foreign: again']);
    });

    function armRestoreOfTypedA(): void {
      typeOn(field, INSERT_TEXT, 'a', 'a');
      directive.snapshotBeforeSpace();
      field.dispatchEvent(pasteEvent('a'));
      field.dispatchEvent(beforeInput(INSERT_FROM_PASTE, null));
      field.value = 'aa';
      field.dispatchEvent(inputEvent(INSERT_FROM_PASTE, null));
      fixture.detectChanges();
      directive.restoreBeforeSpace();
      host.text.set('aa');
    }

    it('expires a restore at the next pass even when no write followed', () => {
      armRestoreOfTypedA();
      fixture.detectChanges();
      write('a');

      expect(summary(directive)).toEqual(['Foreign:a']);
    });

    it.each(['focus', 'blur'])('expires a restore on %s', (eventName) => {
      armRestoreOfTypedA();
      field.dispatchEvent(new Event(eventName));
      write('a');

      expect(summary(directive)).toEqual(['Foreign:a']);
    });

    it('reconciles the runs with the field before restoring', () => {
      textWithRuns();
      directive.snapshotBeforeSpace();
      field.value = 'xy';
      directive.restoreBeforeSpace();

      expect(summary(directive)).toEqual(['Foreign:xy']);
    });

    it('does nothing without a snapshot', () => {
      const restored: string[] = [];
      directive.textRestored.subscribe((text) => restored.push(text));
      directive.restoreBeforeSpace();

      expect(restored).toEqual([]);
    });
  });
});

@Component({
  selector: 'kc-talk-host',
  imports: [KcBarFieldDirective],
  template: `
    <input
      id="line"
      [kcBarField]="text()"
      [value]="text()"
      [kcBarTalk]="talk()"
      [kcBarRestore]="restore()"
      (typedChange)="text.set($event)"
      (textRestored)="text.set($event)"
      (talkStart)="log.push('start')"
      (talkEnd)="log.push('end')"
      (talkCancel)="log.push('cancel')"
    />
  `,
})
class TalkHostComponent {
  readonly text = signal('');
  readonly talk = signal(true);
  readonly restore = signal<KcBarRestoreMode>(KcBarRestore.EXACT);
  readonly log: string[] = [];
}

describe('KcBarFieldDirective (hold-to-talk)', () => {
  let fixture: ComponentFixture<TalkHostComponent>;
  let host: TalkHostComponent;
  let field: Field;
  let directive: KcBarFieldDirective;

  const press = (type: 'keydown' | 'keyup', init: KeyboardEventInit = {}): KeyboardEvent => {
    const event = new KeyboardEvent(type, { key: ' ', bubbles: true, cancelable: true, ...init });
    field.dispatchEvent(event);
    return event;
  };

  beforeEach(() => {
    vi.useFakeTimers();
    TestBed.configureTestingModule({ imports: [TalkHostComponent] });
    fixture = TestBed.createComponent(TalkHostComponent);
    document.body.appendChild(fixture.nativeElement);
    host = fixture.componentInstance;
    fixture.detectChanges();
    field = fixture.nativeElement.querySelector('#line') as Field;
    directive = fixture.debugElement.query((node) => node.nativeElement === field).injector.get(KcBarFieldDirective);
  });

  afterEach(() => {
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  it('talks at once in the empty field without the app binding the hold-to-talk directive', () => {
    expect(press('keydown').defaultPrevented).toBe(true);
    press('keyup');

    expect(host.log).toEqual(['start', 'end']);
  });

  it('restores the text and the runs when the held key takes its space back, so dictated text never becomes Typed', () => {
    directive.adopt('ab', KcBarOrigin.DICTATED);
    host.text.set('ab');
    fixture.detectChanges();

    press('keydown');
    typeOn(field, INSERT_TEXT, 'ab ', ' ');
    fixture.detectChanges();
    expect(summary(directive)).toEqual(['Dictated:ab', 'Typed: ']);

    vi.advanceTimersByTime(TalkKey.HOLD_MS);
    fixture.detectChanges();

    expect(field.value).toBe('ab');
    expect(host.text()).toBe('ab');
    expect(summary(directive)).toEqual(['Dictated:ab']);
    expect(host.log).toEqual(['start']);
  });

  describe('restore mode', () => {
    function holdAfterDictation(): void {
      directive.adopt('ab', KcBarOrigin.DICTATED);
      host.text.set('ab');
      fixture.detectChanges();
      press('keydown');
      typeOn(field, INSERT_TEXT, 'ab ', ' ');
      fixture.detectChanges();
      typeOn(field, INSERT_TEXT, 'ab x', 'x');
      fixture.detectChanges();
      vi.advanceTimersByTime(TalkKey.HOLD_MS);
      fixture.detectChanges();
    }

    it('leaves a field the person changed during the hold alone by default (exact)', () => {
      holdAfterDictation();

      expect(field.value).toBe('ab x');
      expect(summary(directive)).toEqual(['Dictated:ab', 'Typed: x']);
      expect(host.log).toEqual(['start']);
    });

    it('restores the pre-space text and the runs of the snapshot even after a change, when always', () => {
      host.restore.set(KcBarRestore.ALWAYS);
      fixture.detectChanges();
      holdAfterDictation();

      expect(field.value).toBe('ab');
      expect(host.text()).toBe('ab');
      expect(summary(directive)).toEqual(['Dictated:ab']);
      expect(host.log).toEqual(['start']);
    });

    it('tags the restored text Foreign when the app writes something else than the snapshot text, when always', () => {
      host.restore.set(KcBarRestore.ALWAYS);
      fixture.detectChanges();
      holdAfterDictation();
      host.text.set('other');
      fixture.detectChanges();

      expect(summary(directive)).toEqual(['Foreign:other']);
    });
  });

  it('keeps the typed space and its run when the key is only tapped', () => {
    directive.adopt('ab', KcBarOrigin.DICTATED);
    host.text.set('ab');
    fixture.detectChanges();

    press('keydown');
    typeOn(field, INSERT_TEXT, 'ab ', ' ');
    press('keyup');
    vi.advanceTimersByTime(TalkKey.HOLD_MS);
    fixture.detectChanges();

    expect(summary(directive)).toEqual(['Dictated:ab', 'Typed: ']);
    expect(host.log).toEqual([]);
  });

  it('does not talk while kcBarTalk is off', () => {
    host.talk.set(false);
    fixture.detectChanges();

    expect(press('keydown').defaultPrevented).toBe(false);
    expect(host.log).toEqual([]);
  });
});

@Component({
  selector: 'kc-send-host',
  imports: [KcBarFieldDirective],
  template: `
    <input id="line" [kcBarField]="''" (sendRequested)="sends.push('line')" />
    <textarea id="area" [kcBarField]="''" (sendRequested)="sends.push('area')"></textarea>
  `,
})
class SendHostComponent {
  readonly sends: string[] = [];
}

describe('KcBarFieldDirective (send request)', () => {
  let fixture: ComponentFixture<SendHostComponent>;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [SendHostComponent] });
    fixture = TestBed.createComponent(SendHostComponent);
    fixture.detectChanges();
  });

  const press = (id: string, init: KeyboardEventInit): KeyboardEvent => {
    const event = new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true, ...init });
    (fixture.nativeElement.querySelector(`#${id}`) as Field).dispatchEvent(event);
    return event;
  };

  it.each(['line', 'area'])('asks to send on a plain Enter in %s and prevents the default', (id) => {
    const event = press(id, {});

    expect(fixture.componentInstance.sends).toEqual([id]);
    expect(event.defaultPrevented).toBe(true);
  });

  it.each([
    ['Shift', { shiftKey: true }],
    ['Ctrl', { ctrlKey: true }],
    ['Alt', { altKey: true }],
    ['Meta', { metaKey: true }],
    ['composition', { isComposing: true }],
    ['key code 229', { keyCode: 229 }],
  ])('does not ask to send with %s', (_label, init) => {
    const event = press('area', init);

    expect(fixture.componentInstance.sends).toEqual([]);
    expect(event.defaultPrevented).toBe(false);
  });

  it('ignores other keys', () => {
    fixture.nativeElement.querySelector('#line').dispatchEvent(new KeyboardEvent('keydown', { key: 'a', bubbles: true, cancelable: true }));

    expect(fixture.componentInstance.sends).toEqual([]);
  });
});

describe('KcBarFieldDirective (held Enter)', () => {
  let fixture: ComponentFixture<SendHostComponent>;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [SendHostComponent] });
    fixture = TestBed.createComponent(SendHostComponent);
    fixture.detectChanges();
  });

  const element = (id: string) => fixture.nativeElement.querySelector(`#${id}`) as Field;
  const directive = (id: string) =>
    fixture.debugElement.query((node) => node.nativeElement === element(id)).injector.get(KcBarFieldDirective);
  const dispatch = (id: string, type: 'keydown' | 'keyup', init: KeyboardEventInit = {}): KeyboardEvent => {
    const event = new KeyboardEvent(type, { key: 'Enter', bubbles: true, cancelable: true, ...init });
    element(id).dispatchEvent(event);
    return event;
  };
  const sends = () => fixture.componentInstance.sends;
  const handOver = (id = 'area') => directive(id).takeOver([{ origin: KcBarOrigin.TYPED, text: 'handed over' }]);

  it.each(['line', 'area'])('sends on the release after the app armed the guard of %s, without any text taken over', (id) => {
    directive(id).awaitEnterRelease();

    dispatch(id, 'keydown');
    expect(sends()).toEqual([]);
    dispatch(id, 'keyup');

    expect(sends()).toHaveLength(1);
  });

  it.each(['line', 'area'])('does not send for a repeated Enter in %s, and still lets no line break through', (id) => {
    const event = dispatch(id, 'keydown', { repeat: true });

    expect(sends()).toEqual([]);
    expect(event.defaultPrevented).toBe(true);
  });

  it('sends the first Enter after a take over when the key is let go', () => {
    handOver();

    const down = dispatch('area', 'keydown');
    expect(sends()).toEqual([]);
    expect(down.defaultPrevented).toBe(true);
    dispatch('area', 'keyup');

    expect(sends()).toEqual(['area']);
  });

  it('never sends a key held since before the take over, whose first keydown does not say it repeats', () => {
    handOver();

    dispatch('area', 'keydown');
    dispatch('area', 'keydown', { repeat: true });
    dispatch('area', 'keyup');

    expect(sends()).toEqual([]);
  });

  it('sends at once again after the key was let go', () => {
    handOver();
    dispatch('area', 'keyup');
    expect(sends()).toEqual([]);

    dispatch('area', 'keydown');

    expect(sends()).toEqual(['area']);
  });

  it('sends at once again after the deferred send', () => {
    handOver();
    dispatch('area', 'keydown');
    dispatch('area', 'keyup');

    dispatch('area', 'keydown');

    expect(sends()).toEqual(['area', 'area']);
  });

  it('leaves a held Shift+Enter its line breaks', () => {
    const event = dispatch('area', 'keydown', { repeat: true, shiftKey: true });

    expect(event.defaultPrevented).toBe(false);
  });

  it('forgets a press whose release went elsewhere', () => {
    handOver();
    dispatch('area', 'keydown');
    element('area').dispatchEvent(new FocusEvent('blur'));
    dispatch('area', 'keyup');

    expect(sends()).toEqual([]);
  });

  it('forgets a press that was running when the text arrived', () => {
    handOver();
    dispatch('area', 'keydown');
    handOver();
    dispatch('area', 'keyup');

    expect(sends()).toEqual([]);
  });

  it('waits for the release after the window gained the focus, before any text was taken over', () => {
    window.dispatchEvent(new Event('focus'));

    dispatch('area', 'keydown');
    dispatch('area', 'keydown', { repeat: true });
    dispatch('area', 'keyup');

    expect(sends()).toEqual([]);
  });

  it('does not send on the release of another key', () => {
    handOver();
    dispatch('area', 'keydown');
    dispatch('area', 'keyup', { key: 'Shift' });

    expect(sends()).toEqual([]);
  });
});
