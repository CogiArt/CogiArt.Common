// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal, viewChild } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { KC_FRAME_MAIN_ID } from '../../frame/kc-frame.constants';
import { KcShellHostService } from '../../core/shell/kc-shell-host.service';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcBarRole } from '../kc-bar-role.constants';
import { KcBarComponent } from '../kc-bar.component';
import { KcBarFieldDirective } from '../field/kc-bar-field.directive';
import { KC_BAR_GRIP_STEP } from '../kc-bar.constants';
import { KcBarDockAboveDirective } from './kc-bar-dock-above.directive';
import { KcBarDockContentDirective } from './kc-bar-dock-content.directive';
import { KcBarDockOverlayDirective } from './kc-bar-dock-overlay.directive';
import { KcBarDockSpaceService } from './kc-bar-dock-space.service';
import { KcBarDockComponent } from './kc-bar-dock.component';

const OFFSET_KEY = 'app.assistant-bar-offset';
const COLLAPSED_KEY = 'app.assistant-bar-collapsed';
const created = { count: 0 };

/** Stands for a composer of an app: the shared bar sits inside its own view, not directly in the dock. */
@Component({
  selector: 'kc-test-composer',
  imports: [KcBarComponent, KcBarFieldDirective],
  template: `<kc-bar role="listen" roleName="Listener"><textarea id="field" [kcBarField]="''"></textarea></kc-bar>`,
})
class ComposerComponent {
  constructor() {
    created.count++;
  }
}

@Component({
  imports: [KcBarDockComponent, KcBarDockContentDirective, KcBarDockAboveDirective, KcBarDockOverlayDirective, ComposerComponent],
  template: `
    <kc-bar-dock role="listen" roleName="Listener" [overDialog]="overDialog()" (folded)="events.push('folded')" (unfolded)="events.push('unfolded')">
      <button *kcBarDockAbove type="button" id="small">Small</button>
      <div *kcBarDockOverlay id="overlay"></div>
      <kc-test-composer *kcBarDockContent />
    </kc-bar-dock>
  `,
})
class HostComponent {
  readonly overDialog = signal(false);
  readonly events: string[] = [];
  readonly dock = viewChild.required(KcBarDockComponent);
}

@Component({ template: '' })
class PageComponent {}

interface Box {
  left: number;
  top: number;
  width: number;
  height: number;
}

describe('KcBarDockComponent', () => {
  let fixture: ComponentFixture<HostComponent>;
  let host: HTMLElement;
  let main: HTMLElement;
  let area: Box;
  let row: Box;
  let hostHeight: number;
  let watched: { readonly callback: () => void; readonly targets: Set<Element> }[];

  const rect = (box: Box, dx = 0, dy = 0): DOMRect => new DOMRect(box.left + dx, box.top + dy, box.width, box.height);
  const dockElement = (): HTMLElement => host.querySelector('kc-bar-dock') as HTMLElement;
  const offsetOfDock = (): [number, number] => {
    const match = /translate\((-?\d+)px, (-?\d+)px\)/.exec(dockElement().style.transform);
    return match === null ? [0, 0] : [Number(match[1]), Number(match[2])];
  };
  const one = <T extends Element = HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const grip = (): HTMLElement => one('.kc-bar-grip');
  const bubble = (): HTMLButtonElement | null => host.querySelector('.kc-bar-dock-bubble');
  const settle = async (): Promise<void> => {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };
  const create = async (options: { hosted?: boolean; url?: string } = {}): Promise<void> => {
    TestBed.configureTestingModule({
      providers: [
        kcTestConfig({ storagePrefix: 'app.' }),
        kcTestTranslation(),
        provideRouter([{ path: '**', component: PageComponent }]),
        ...(options.hosted ? [{ provide: KcShellHostService, useValue: { isHosted: signal(true), contract: signal(1) } }] : []),
      ],
    });
    useEnglish();
    await TestBed.inject(Router).navigateByUrl(options.url ?? '/notes');
    fixture = TestBed.createComponent(HostComponent);
    host = fixture.nativeElement as HTMLElement;
    document.body.appendChild(host);
    await settle();
  };
  const pointer = (type: string, x: number, y: number, buttons = 1): PointerEvent => {
    const event = new MouseEvent(type, { bubbles: true, cancelable: true, clientX: x, clientY: y, button: 0, buttons });
    Object.defineProperty(event, 'pointerId', { value: 7 });
    return event as PointerEvent;
  };
  const drag = async (dx: number, dy: number): Promise<PointerEvent> => {
    const down = pointer('pointerdown', 500, 700);
    grip().dispatchEvent(down);
    grip().dispatchEvent(pointer('pointermove', 500 + dx, 700 + dy));
    grip().dispatchEvent(pointer('pointerup', 500 + dx, 700 + dy, 0));
    await settle();
    return down;
  };
  const key = async (name: string): Promise<void> => {
    grip().dispatchEvent(new KeyboardEvent('keydown', { key: name, bubbles: true, cancelable: true }));
    await settle();
  };

  /** What the browser does after a size change: tells every observer that still watches something. */
  const resized = async (): Promise<void> => {
    for (const observer of watched) if (observer.targets.size > 0) observer.callback();
    await settle();
  };
  const space = (): number | null => TestBed.inject(KcBarDockSpaceService).height();

  beforeEach(() => {
    created.count = 0;
    hostHeight = 76;
    watched = [];
    vi.stubGlobal(
      'ResizeObserver',
      class {
        private readonly entry: { callback: () => void; targets: Set<Element> };
        constructor(callback: () => void) {
          this.entry = { callback, targets: new Set<Element>() };
          watched.push(this.entry);
        }
        observe(target: Element): void {
          this.entry.targets.add(target);
        }
        disconnect(): void {
          this.entry.targets.clear();
        }
      },
    );
    globalThis.localStorage.clear();
    area = { left: 100, top: 65, width: 1180, height: 711 };
    row = { left: 250, top: 700, width: 880, height: 60 };
    main = document.createElement('main');
    main.id = KC_FRAME_MAIN_ID;
    document.body.appendChild(main);
    vi.spyOn(Element.prototype, 'getBoundingClientRect').mockImplementation(function (this: Element) {
      if (this === main) return rect(area);
      if (this.tagName === 'KC-BAR-DOCK') return rect({ left: area.left, top: 0, width: area.width, height: this.children.length === 0 ? 0 : hostHeight });
      const [dx, dy] = fixture === undefined || host.querySelector('kc-bar-dock') === null ? [0, 0] : offsetOfDock();
      if (this.classList.contains('kc-bar-row')) return rect(row, dx, dy);
      if (this.classList.contains('kc-bar-dock-bubble')) return rect({ left: area.left + area.width - 76, top: row.top, width: 44, height: 44 }, dx, dy);
      return new DOMRect();
    });
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
    host.remove();
    main.remove();
    globalThis.localStorage.clear();
  });

  it('draws the content, the small buttons above it and the overlay from the templates of the app', async () => {
    await create();

    expect(host.querySelector('.kc-bar-dock-content kc-bar')).not.toBeNull();
    expect(host.querySelector('.kc-bar-dock-above #small')).not.toBeNull();
    expect(host.querySelector('.kc-bar-dock-overlay #overlay')).not.toBeNull();
    expect(created.count).toBe(1);
  });

  it.each([
    ['in a window of the client', { hosted: true }],
    ['on the bar page of the client', { url: '/bar' }],
    ['on the panel page of the client', { url: '/panel?order=1' }],
  ])('draws nothing and creates none of the content %s', async (_name, options) => {
    await create(options);

    expect(dockElement().children).toHaveLength(0);
    expect(dockElement().classList.contains('kc-bar-dock-off')).toBe(true);
    expect(created.count).toBe(0);
    expect(fixture.componentInstance.dock().shown()).toBe(false);
  });

  it('follows the navigation between the pages of the client and the other pages', async () => {
    await create();
    await TestBed.inject(Router).navigateByUrl('/panel');
    await settle();
    expect(dockElement().children).toHaveLength(0);

    await TestBed.inject(Router).navigateByUrl('/notes');
    await settle();

    expect(host.querySelector('kc-bar')).not.toBeNull();
  });

  it('moves with the dragged grip of a bar that sits inside a composer, cancels the press and remembers the place', async () => {
    await create();

    const down = await drag(30, -40);

    expect(down.defaultPrevented).toBe(true);
    expect(offsetOfDock()).toEqual([30, -40]);
    expect(globalThis.localStorage.getItem(OFFSET_KEY)).toBe('30,-40');
  });

  it('leaves a press that is not on the grip alone', async () => {
    await create();
    const down = pointer('pointerdown', 1, 1);

    one('#field').dispatchEvent(down);
    one('#field').dispatchEvent(pointer('pointermove', 50, 50));
    await settle();

    expect(down.defaultPrevented).toBe(false);
    expect(dockElement().style.transform).toBe('');
  });

  it.each([
    [2400, { left: 100, top: 65, width: 2300, height: 1200 }, { left: 810, top: 1180, width: 880, height: 60 }, [-710, -1115], [710, 25]],
    [1280, { left: 100, top: 65, width: 1180, height: 711 }, { left: 250, top: 700, width: 880, height: 60 }, [-150, -635], [150, 16]],
    [420, { left: 0, top: 65, width: 420, height: 711 }, { left: 8, top: 700, width: 404, height: 60 }, [-8, -635], [8, 16]],
  ])('stays inside the main area at a width of %i', async (_width, mainBox, rowBox, topLeft, bottomRight) => {
    area = mainBox;
    row = rowBox;
    await create();

    await drag(-5000, -5000);
    expect(offsetOfDock()).toEqual(topLeft);
    await drag(9000, 9000);
    expect(offsetOfDock()).toEqual(bottomRight);
  });

  it('moves by the step of the frame with the arrow keys and goes home with Home', async () => {
    await create();

    await key('ArrowLeft');
    await key('ArrowUp');
    expect(offsetOfDock()).toEqual([-KC_BAR_GRIP_STEP, -KC_BAR_GRIP_STEP]);
    expect(globalThis.localStorage.getItem(OFFSET_KEY)).toBe(`${-KC_BAR_GRIP_STEP},${-KC_BAR_GRIP_STEP}`);

    await key('Home');
    expect(dockElement().style.transform).toBe('');
    expect(globalThis.localStorage.getItem(OFFSET_KEY)).toBeNull();
  });

  it('goes home on a double click, but not on one that ends a drag', async () => {
    await create();
    await drag(30, -40);

    grip().dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
    await settle();
    expect(offsetOfDock()).toEqual([30, -40]);

    grip().dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
    await settle();
    expect(dockElement().style.transform).toBe('');
  });

  it('takes the stored place at the start and clamps it to a smaller window without forgetting the choice', async () => {
    globalThis.localStorage.setItem(OFFSET_KEY, '-100,-200');
    await create();
    expect(offsetOfDock()).toEqual([-100, -200]);

    area = { left: 200, top: 600, width: 1080, height: 176 };
    window.dispatchEvent(new Event('resize'));
    await settle();

    expect(offsetOfDock()).toEqual([-50, -100]);
    expect(globalThis.localStorage.getItem(OFFSET_KEY)).toBe('-100,-200');
  });

  it('puts the overlay on the side with more room and says how much room there is', async () => {
    await create();
    expect(fixture.componentInstance.dock().overlaySide()).toBe('above');
    expect(dockElement().style.getPropertyValue('--kcBarDockOverlaySpace')).toBe('635px');

    await drag(0, -600);

    expect(fixture.componentInstance.dock().overlaySide()).toBe('below');
    expect(one('.kc-bar-dock-overlay').classList.contains('kc-bar-dock-overlay-below')).toBe(true);
  });

  it('folds to a round button that takes the focus, keeps the content alive and hidden, and unfolds into the field', async () => {
    await create();
    await drag(-30, -40);

    one<HTMLButtonElement>('.kc-bar-fold').click();
    await settle();

    expect(document.activeElement).toBe(bubble());
    expect(bubble()?.getAttribute('aria-expanded')).toBe('false');
    expect(bubble()?.getAttribute('aria-label')).toBe('Ianus, role Listener, open the bar');
    expect(bubble()?.classList.contains('kc-bar-role-listen')).toBe(true);
    expect(one('.kc-bar-dock-expanded').hidden).toBe(true);
    expect(created.count).toBe(1);
    expect(dockElement().style.transform).toBe('');
    expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBe('collapsed');

    bubble()?.click();
    await settle();

    expect(bubble()).toBeNull();
    expect(one('.kc-bar-dock-expanded').hidden).toBe(false);
    expect(document.activeElement).toBe(one('#field'));
    expect(offsetOfDock()).toEqual([-30, -40]);
    expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBeNull();
    expect(fixture.componentInstance.events).toEqual(['folded', 'unfolded']);
  });

  it('starts folded when it was folded, and unfolds for the app without taking the focus', async () => {
    globalThis.localStorage.setItem(COLLAPSED_KEY, 'collapsed');
    await create();
    expect(bubble()).not.toBeNull();
    expect(fixture.componentInstance.dock().collapsed()).toBe(true);

    fixture.componentInstance.dock().expand();
    await settle();

    expect(bubble()).toBeNull();
    expect(document.activeElement).not.toBe(one('#field'));
    expect(fixture.componentInstance.events).toEqual(['unfolded']);
  });

  it('lies above a dialog only while the app says so', async () => {
    await create();
    expect(dockElement().classList.contains('kc-bar-dock-over-dialog')).toBe(false);

    fixture.componentInstance.overDialog.set(true);
    await settle();

    expect(dockElement().classList.contains('kc-bar-dock-over-dialog')).toBe(true);
  });

  it('stays inside the main area while the text makes the bar grow near the top, and returns when it shrinks', async () => {
    await create();
    await drag(0, -620);
    expect(offsetOfDock()).toEqual([0, -620]);

    row = { left: 250, top: 580, width: 880, height: 180 };
    await resized();

    expect(row.top + offsetOfDock()[1]).toBe(area.top);
    expect(globalThis.localStorage.getItem(OFFSET_KEY)).toBe('0,-620');

    row = { left: 250, top: 700, width: 880, height: 60 };
    await resized();

    expect(offsetOfDock()).toEqual([0, -620]);
  });

  it('says how much room the bar takes at the end of the page, and follows its height', async () => {
    await create();
    expect(space()).toBe(76);

    hostHeight = 196;
    await resized();
    expect(space()).toBe(196);

    hostHeight = 67.2;
    await resized();
    expect(space()).toBe(68);
  });

  it('takes no room where it is not shown', async () => {
    await create({ url: '/panel' });
    await resized();

    expect(space()).toBeNull();
  });

  it('gives the room back and stops watching when it goes away', async () => {
    await create();
    const service = TestBed.inject(KcBarDockSpaceService);

    fixture.destroy();

    expect(service.height()).toBeNull();
    expect(watched.every((observer) => observer.targets.size === 0)).toBe(true);
  });

  it('works in a browser without ResizeObserver', async () => {
    vi.stubGlobal('ResizeObserver', undefined);
    await create();

    expect(space()).toBe(76);
  });

  it('uses the shared role constant for the role input', () => {
    expect(KcBarRole.LISTEN).toBe('listen');
  });
});
