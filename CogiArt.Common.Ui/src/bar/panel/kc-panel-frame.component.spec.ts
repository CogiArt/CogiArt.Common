// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { KC_FRAME_OUTSIDE } from '../../frame/outside/kc-frame-outside.token';
import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { readFileSync } from 'fs';
import { join } from 'path';
import { KcShellNoticeService } from '../../core';
import { kcTestConfig } from '../../testing/kc-test-config.testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcBarRole } from '../kc-bar-role.constants';
import { KcBarRoleName } from '../kc-bar-role.type';
import { KC_PANEL_FOLLOW_THRESHOLD } from './kc-panel-frame.constants';
import { KcPanelFrameComponent } from './kc-panel-frame.component';

@Component({
  selector: 'kc-panel-test-host',
  imports: [KcPanelFrameComponent],
  template: `
    <kc-panel-frame
      [role]="role()"
      roleName="Listener"
      [showNew]="showNew()"
      [newDisabled]="newDisabled()"
      [showClose]="showClose()"
      [showNotice]="showNotice()"
      [follow]="follow()"
      (cleared)="cleared()"
      (closed)="closed()"
    >
      <button kcPanelActions type="button" id="own-action">own</button>
      <div id="content"><p>first</p></div>
    </kc-panel-frame>
  `,
})
class HostComponent {
  readonly role = signal<KcBarRoleName>(KcBarRole.LISTEN);
  readonly showNew = signal(true);
  readonly newDisabled = signal(false);
  readonly showClose = signal(true);
  readonly showNotice = signal(true);
  readonly follow = signal(true);
  readonly cleared = vi.fn();
  readonly closed = vi.fn();
}

const HEIGHT = 1000;
const VIEW = 200;

describe('KcPanelFrameComponent', () => {
  const setup = () => {
    TestBed.configureTestingModule({ imports: [HostComponent], providers: [kcTestConfig(), kcTestTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const part = <T extends Element>(selector: string) => root.querySelector(selector) as T;
    const scroll = part<HTMLElement>('.kc-panel-scroll');
    Object.defineProperty(scroll, 'scrollHeight', { configurable: true, value: HEIGHT });
    Object.defineProperty(scroll, 'clientHeight', { configurable: true, value: VIEW });
    const settle = () => new Promise<void>((resolve) => setTimeout(resolve));
    const add = async () => {
      part('#content').appendChild(document.createElement('p'));
      await settle();
    };
    const scrollTo = (top: number) => {
      scroll.scrollTop = top;
      scroll.dispatchEvent(new Event('scroll'));
    };
    return { fixture, host: fixture.componentInstance, root, part, scroll, add, scrollTo };
  };

  afterEach(() => TestBed.resetTestingModule());

  it('shows what the shell could not do as an alert until the panel is closed or cleared', () => {
    const { fixture, part } = setup();
    const notice = TestBed.inject(KcShellNoticeService);
    expect(part('[role="alert"]')).toBeNull();

    for (const command of ['.kc-panel-close', '.kc-panel-new']) {
      notice.text.set('frame.item-jump-failed');
      fixture.detectChanges();
      expect(part('[role="alert"]')).not.toBeNull();

      part<HTMLButtonElement>(command).click();
      fixture.detectChanges();
      expect(part('[role="alert"]')).toBeNull();
    }
  });

  it('is a region named by the role name and carries the card class and no inline style', () => {
    const { part, root } = setup();
    const frame = part<HTMLElement>('kc-panel-frame');

    expect(frame.getAttribute('role')).toBe('region');
    expect(frame.getAttribute('aria-label')).toBe('Listener');
    expect(frame.classList).toContain('card-outline');
    expect(root.querySelectorAll('[style]').length).toBe(0);
  });

  it.each([
    [KcBarRole.LISTEN, 'kc-icon-ear'],
    [KcBarRole.WRITE, 'kc-icon-mouth'],
    [KcBarRole.CONDUCT, 'kc-icon-brain'],
  ])('shows the icon and name of the %s role in the head, without a stripe', (role, iconTag) => {
    const { host, fixture, part } = setup();
    host.role.set(role);
    fixture.detectChanges();
    const head = part<HTMLElement>('.kc-panel-head');

    expect(head.getAttribute('class')).toBe('kc-panel-head');
    expect(head.querySelector(`.kc-panel-role-icon ${iconTag} svg`)).not.toBeNull();
    expect(head.querySelector('.kc-panel-role-name')!.textContent).toBe('Listener');
    expect(head.querySelector('.kc-panel-role-icon')!.getAttribute('title')).toBe('Listener');
  });

  it('offers all conversations only where the window around can list them', () => {
    expect(setup().part<HTMLButtonElement>('.kc-panel-all')).toBeNull();
    TestBed.resetTestingModule();
    const showAll = vi.fn();
    TestBed.overrideProvider(KC_FRAME_OUTSIDE, { useValue: { chat: { showAll } } });

    setup().part<HTMLButtonElement>('.kc-panel-all').click();

    expect(showAll).toHaveBeenCalledOnce();
  });

  it('puts the commands of the app before the new-conversation command and the cross', () => {
    const { part } = setup();

    const commands = Array.from(part<HTMLElement>('.kc-panel-head').querySelectorAll('button'));

    expect(commands.map((command) => command.id || command.className.split(' ').find((name) => name.startsWith('kc-panel-')))).toEqual(['own-action', 'kc-panel-new', 'kc-panel-close']);
  });

  it('marks the new-conversation command as a deletion and switches it off when asked', () => {
    const { part, host, fixture } = setup();
    const clear = part<HTMLButtonElement>('.kc-panel-new');
    expect(clear.classList).toContain('tone-danger');
    expect(clear.disabled).toBe(false);

    host.newDisabled.set(true);
    fixture.detectChanges();

    expect(clear.disabled).toBe(true);
  });

  it('draws no cross and ignores Escape without showClose', () => {
    const { part, host, fixture } = setup();
    host.showClose.set(false);
    fixture.detectChanges();

    part<HTMLElement>('#content').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

    expect(part('.kc-panel-close')).toBeNull();
    expect(host.closed).not.toHaveBeenCalled();
  });

  it('does not close on a held Escape', () => {
    const { part, host } = setup();

    part<HTMLElement>('#content').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, repeat: true }));

    expect(host.closed).not.toHaveBeenCalled();
  });

  it('leaves the shell notice to the app without showNotice', () => {
    const { fixture, host, part } = setup();
    const notice = TestBed.inject(KcShellNoticeService);
    host.showNotice.set(false);
    notice.text.set('frame.item-jump-failed');
    fixture.detectChanges();
    expect(part('[role="alert"]')).toBeNull();

    part<HTMLButtonElement>('.kc-panel-new').click();
    part<HTMLButtonElement>('.kc-panel-close').click();

    expect(notice.text()).toBe('frame.item-jump-failed');
  });

  it('names its role on the host, so the bubble of the owner takes the role colour', () => {
    const { host, fixture, part } = setup();
    host.role.set(KcBarRole.WRITE);
    fixture.detectChanges();
    const styles = readFileSync(join(process.cwd(), 'src', 'bar', 'panel', 'kc-panel-frame.component.scss'), 'utf8');

    expect(part<HTMLElement>('kc-panel-frame').getAttribute('data-role')).toBe(KcBarRole.WRITE);
    for (const role of ['write', 'conduct']) {
      const fill = `var(--kcRoleFill${role[0].toUpperCase()}${role.slice(1)})`;
      const rule = new RegExp(`:host\\(\\[data-role='${role}'\\]\\)\\s*\\{([^}]*)\\}`).exec(styles)?.[1] ?? '';
      expect(rule).toContain(`--assistantOwnBubbleBackground: ${fill};`);
      expect(rule).toContain('--assistantOwnBubbleText: var(--kcRoleFillText);');
    }
    expect(styles).not.toContain("data-role='listen'");
  });

  it('draws its scrollbar in the colours of the theme', () => {
    const styles = readFileSync(join(process.cwd(), 'src', 'bar', 'panel', 'kc-panel-frame.component.scss'), 'utf8');

    expect(styles).toMatch(/\.kc-panel-scroll\s*\{[^}]*scrollbar-color:\s*var\(--colorInactive\) var\(--backgroundColorCard\);/);
  });

  it('throws a clear error for an unknown role', () => {
    TestBed.configureTestingModule({ imports: [HostComponent], providers: [kcTestConfig(), kcTestTranslation()] });
    const fixture = TestBed.createComponent(HostComponent);
    fixture.componentInstance.role.set('pilot' as KcBarRoleName);

    expect(() => fixture.detectChanges()).toThrow(/Unknown bar role "pilot"/);
  });

  it('closes with the cross and names it', () => {
    const { part, host } = setup();
    const close = part<HTMLButtonElement>('.kc-panel-close');

    expect(close.getAttribute('aria-label')).toBe('Close');
    close.click();

    expect(host.closed).toHaveBeenCalledTimes(1);
    expect(host.cleared).not.toHaveBeenCalled();
  });

  it('clears with the new command and draws it only with showNew', () => {
    const { part, host, fixture } = setup();
    const clear = part<HTMLButtonElement>('.kc-panel-new');

    expect(clear.getAttribute('aria-label')).toBe('New conversation');
    clear.click();
    expect(host.cleared).toHaveBeenCalledTimes(1);
    expect(host.closed).not.toHaveBeenCalled();

    host.showNew.set(false);
    fixture.detectChanges();
    expect(part('.kc-panel-new')).toBeNull();
  });

  it('closes on Escape inside the panel and ignores other keys', () => {
    const { part, host } = setup();
    const content = part<HTMLElement>('#content');

    content.dispatchEvent(new KeyboardEvent('keydown', { key: 'a', bubbles: true }));
    expect(host.closed).not.toHaveBeenCalled();

    content.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    expect(host.closed).toHaveBeenCalledTimes(1);
  });

  it.each([
    ['isComposing', { isComposing: true }],
    ['key code 229', { keyCode: 229 }],
  ])('does not close on Escape during an input-method composition (%s)', (_name, init) => {
    const { part, host } = setup();

    part<HTMLElement>('#content').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true, ...init }));

    expect(host.closed).not.toHaveBeenCalled();
  });

  it('does not close on Escape outside the panel', () => {
    const { host } = setup();

    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));

    expect(host.closed).not.toHaveBeenCalled();
  });

  describe('scroll area', () => {
    it('follows new content to the end', async () => {
      const { scroll, add } = setup();

      await add();

      expect(scroll.scrollTop).toBe(HEIGHT);
    });

    it('keeps its position without follow', async () => {
      const { host, fixture, scroll, add } = setup();
      host.follow.set(false);
      fixture.detectChanges();

      await add();

      expect(scroll.scrollTop).toBe(0);
    });

    it('stops following when scrolled up beyond the threshold', async () => {
      const { scroll, add, scrollTo } = setup();
      scrollTo(HEIGHT - VIEW - KC_PANEL_FOLLOW_THRESHOLD - 1);
      const kept = scroll.scrollTop;

      await add();

      expect(scroll.scrollTop).toBe(kept);
    });

    it('still follows when scrolled up by no more than the threshold', async () => {
      const { scroll, add, scrollTo } = setup();
      scrollTo(HEIGHT - VIEW - KC_PANEL_FOLLOW_THRESHOLD);

      await add();

      expect(scroll.scrollTop).toBe(HEIGHT);
    });

    it('follows again after the person scrolled back to the end', async () => {
      const { scroll, add, scrollTo } = setup();
      scrollTo(0);
      await add();
      expect(scroll.scrollTop).toBe(0);

      scrollTo(HEIGHT - VIEW);
      await add();

      expect(scroll.scrollTop).toBe(HEIGHT);
    });
  });

  describe('shown again after it was hidden', () => {
    let resized: () => void;
    const hideAndShow = async (part: ReturnType<typeof setup>, between: () => Promise<void>) => {
      const height = (value: number, view: number) => {
        Object.defineProperty(part.scroll, 'scrollHeight', { configurable: true, value });
        Object.defineProperty(part.scroll, 'clientHeight', { configurable: true, value: view });
      };
      height(0, 0);
      resized();
      part.scroll.dispatchEvent(new Event('scroll'));
      await between();
      height(HEIGHT, VIEW);
      resized();
    };

    beforeEach(() =>
      vi.stubGlobal(
        'ResizeObserver',
        class {
          constructor(callback: () => void) {
            resized = callback;
          }
          observe(): void {}
          disconnect(): void {}
        },
      ),
    );
    afterEach(() => vi.unstubAllGlobals());

    it('stands at the end of what came meanwhile', async () => {
      const panel = setup();

      await hideAndShow(panel, panel.add);

      expect(panel.scroll.scrollTop).toBe(HEIGHT);
    });

    it('keeps its position without follow', async () => {
      const panel = setup();
      panel.host.follow.set(false);
      panel.fixture.detectChanges();
      panel.scrollTo(100);

      await hideAndShow(panel, panel.add);

      expect(panel.scroll.scrollTop).toBe(100);
    });

    it('keeps the position the person had scrolled up to', async () => {
      const panel = setup();
      panel.scrollTo(100);

      await hideAndShow(panel, panel.add);

      expect(panel.scroll.scrollTop).toBe(100);
    });

    it('does not move when only its size changes', () => {
      const { scroll } = setup();
      scroll.scrollTop = 100;

      resized();

      expect(scroll.scrollTop).toBe(100);
    });
  });

  it('has no inline style in its component sources', () => {
    const dir = join(process.cwd(), 'src', 'bar', 'panel');
    const html = readFileSync(join(dir, 'kc-panel-frame.component.html'), 'utf8');
    const ts = readFileSync(join(dir, 'kc-panel-frame.component.ts'), 'utf8');

    expect(html).not.toMatch(/\bstyle\s*=|\[style|ngStyle/);
    expect(ts).not.toMatch(/\bstyles\s*:/);
  });
});
