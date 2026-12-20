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
import { KcBarFieldDirective } from './kc-bar-field.directive';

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
    />
    <textarea
      id="area"
      [kcBarField]="areaText()"
      [value]="areaText()"
      (input)="mirrorArea($event)"
      (typedChange)="typed.push($event)"
    ></textarea>
  `,
})
class HostComponent {
  readonly text = signal('');
  readonly areaText = signal('');
  readonly typed: string[] = [];

  mirror(event: Event): void {
    this.text.set((event.target as Field).value);
  }

  mirrorArea(event: Event): void {
    this.areaText.set((event.target as Field).value);
  }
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
