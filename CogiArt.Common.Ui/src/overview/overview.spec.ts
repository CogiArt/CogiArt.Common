// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { faCheck } from '@fortawesome/free-solid-svg-icons';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import * as overviewApi from './index';
import {
  KcDayBarChartComponent,
  KcDayCount,
  KcOverviewFigureComponent,
  KcOverviewGridComponent,
  KcOverviewHeadComponent,
  KcOverviewListComponent,
  KcOverviewRow,
  KcOverviewTileComponent,
} from './index';

const INTENDED_RUNTIME_EXPORTS = [
  'KcDayBarChartComponent',
  'KcOverviewFigureComponent',
  'KcOverviewGridComponent',
  'KcOverviewHeadComponent',
  'KcOverviewListComponent',
  'KcOverviewTileComponent',
];

@Component({
  imports: [KcOverviewGridComponent, KcOverviewTileComponent, KcOverviewFigureComponent],
  template: `<kc-overview-grid [wide]="wide()">
    <kc-overview-tile heading="Waiting" headingLink="/drafts" [loading]="loading()" loadingKey="load" [headingQuery]="query()" [errorKey]="errorKey()" retryKey="again" (retry)="retries = retries + 1">
      <kc-overview-figure [icon]="icon" tone="warning" value="3" [calm]="calm()">drafts wait</kc-overview-figure>
    </kc-overview-tile>
  </kc-overview-grid>`,
})
class TileHostComponent {
  readonly icon = faCheck;
  readonly wide = signal(false);
  readonly query = signal<Record<string, string> | undefined>(undefined);
  readonly loading = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly calm = signal(false);
  retries = 0;
}

describe('public API of @cogiart/common/overview', () => {
  it('exports exactly the intended runtime symbols', () => {
    expect(Object.keys(overviewApi).sort()).toEqual([...INTENDED_RUNTIME_EXPORTS].sort());
  });
});

describe('overview head', () => {
  it('is the one level-1 heading of the page', () => {
    const fixture = TestBed.createComponent(KcOverviewHeadComponent);
    fixture.componentRef.setInput('heading', 'Overview');
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('h1')?.textContent?.trim()).toBe('Overview');
  });

  const headWith = (inputs: Record<string, unknown>): { element: HTMLElement; reloads: () => number } => {
    const fixture = TestBed.createComponent(KcOverviewHeadComponent);
    let count = 0;
    fixture.componentRef.setInput('heading', 'Overview');
    for (const [name, value] of Object.entries(inputs)) fixture.componentRef.setInput(name, value);
    fixture.componentInstance.reload.subscribe(() => count++);
    fixture.detectChanges();
    return { element: fixture.nativeElement as HTMLElement, reloads: () => count };
  };

  it('has no command until the app names its reload', () => {
    expect(headWith({}).element.querySelector('button')).toBeNull();
  });

  it('reads the page again with a round icon command beside the title', () => {
    const { element, reloads } = headWith({ reloadLabel: 'Reload' });
    const button = element.querySelector<HTMLButtonElement>('.kc-page-title-commands button.icon-command')!;

    expect(button.getAttribute('aria-label')).toBe('Reload');
    expect(button.getAttribute('title')).toBe('Reload');
    expect(button.querySelector('kc-icon-refresh')).not.toBeNull();
    expect(element.querySelector('h1 button')).toBeNull();
    button.click();
    expect(reloads()).toBe(1);
  });

  it('spins and takes no second click while it reads', () => {
    const button = headWith({ reloadLabel: 'Reload', busy: true }).element.querySelector('button')!;

    expect(button.disabled).toBe(true);
    expect(button.getAttribute('aria-busy')).toBe('true');
    expect(button.querySelector('.fa-spin')).not.toBeNull();
  });
});

describe('overview tile', () => {
  let fixture: ComponentFixture<TileHostComponent>;
  const query = (selector: string): HTMLElement | null => (fixture.nativeElement as HTMLElement).querySelector(selector);
  const text = (selector: string): string | undefined => query(selector)?.textContent?.trim();

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [TranslateModule.forRoot()], providers: [provideRouter([])] });
    fixture = TestBed.createComponent(TileHostComponent);
    fixture.detectChanges();
  });

  it('is a section named by its level-2 heading, which leads to the page', () => {
    const heading = query('h2')!;

    expect(query('section')?.getAttribute('aria-labelledby')).toBe(heading.id);
    expect(query('h2 a')?.getAttribute('href')).toBe('/drafts');
    expect(text('h2 a')).toBe('Waiting');
  });

  it('carries query parameters of the page its heading leads to', () => {
    fixture.componentInstance.query.set({ section: 'ai' });
    fixture.detectChanges();

    expect(query('h2 a')?.getAttribute('href')).toBe('/drafts?section=ai');
  });

  it('shows the figure with its number and short text', () => {
    expect(text('.hero-number')).toBe('3');
    expect(text('.hero-sub')).toBe('drafts wait');
    expect(query('.hero-icon')?.classList).toContain('tone-warning');
    expect(query('.hero')?.classList).not.toContain('calm');
  });

  it('calms the figure when there is nothing to do', () => {
    fixture.componentInstance.calm.set(true);
    fixture.detectChanges();

    expect(query('.hero')?.classList).toContain('calm');
  });

  it('says that it is loading instead of the content', () => {
    fixture.componentInstance.loading.set(true);
    fixture.detectChanges();

    expect(text('[role="status"]')).toBe('load');
    expect(query('.hero')).toBeNull();
  });

  it('shows an error with a retry command instead of the content', () => {
    fixture.componentInstance.errorKey.set('errors.broken');
    fixture.detectChanges();

    expect(text('.error-text')).toBe('errors.broken');
    expect(query('.hero')).toBeNull();
    const retry = query('button.icon-command')!;
    expect(retry.getAttribute('aria-label')).toBe('again');
    retry.click();
    expect(fixture.componentInstance.retries).toBe(1);
  });

  it('lays the cards out as small or as wide ones', () => {
    expect(query('kc-overview-grid')?.classList).not.toContain('wide');
    fixture.componentInstance.wide.set(true);
    fixture.detectChanges();

    expect(query('kc-overview-grid')?.classList).toContain('wide');
  });
});

describe('overview list', () => {
  const rows: KcOverviewRow[] = [{ id: 'a', icon: faCheck, iconLabel: 'Word', title: 'A letter', time: '10:00', path: '/orders/a' }];

  it('makes every row a link to its item, with symbol, title and time', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(KcOverviewListComponent);
    fixture.componentRef.setInput('rows', rows);
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const link = element.querySelector('li a')!;

    expect(link.getAttribute('href')).toBe('/orders/a');
    expect(element.querySelector('.row-title')?.textContent?.trim()).toBe('A letter');
    expect(element.querySelector('.row-time')?.textContent?.trim()).toBe('10:00');
    expect(link.textContent).toContain('Word');
  });

  it('keeps the query parameters of an entry apart from its path', () => {
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    const fixture = TestBed.createComponent(KcOverviewListComponent);
    fixture.componentRef.setInput('rows', [{ ...rows[0], path: '/talk', query: { conversation: 'current' } }]);
    fixture.detectChanges();

    expect((fixture.nativeElement as HTMLElement).querySelector('li a')?.getAttribute('href')).toBe('/talk?conversation=current');
  });
});

describe('day bar chart', () => {
  const days: KcDayCount[] = [
    { dayKey: '2027-01-01', count: 0 },
    { dayKey: '2027-01-02', count: 1 },
    { dayKey: '2027-01-03', count: 4 },
  ];
  const KEYS = { caption: 'c', day: 'd', count: 'n', today: 't', none: 'none', one: 'one', many: 'many' };

  const render = (): HTMLElement => {
    TestBed.configureTestingModule({ imports: [TranslateModule.forRoot()] });
    const translate = TestBed.inject(TranslateService);
    translate.setTranslation('en', { t: 'today', none: '{{date}}: none', one: '{{date}}: one', many: '{{date}}: {{count}}' });
    translate.use('en');
    const fixture = TestBed.createComponent(KcDayBarChartComponent);
    fixture.componentRef.setInput('days', days);
    fixture.componentRef.setInput('todayKey', '2027-01-03');
    fixture.componentRef.setInput('language', 'de');
    fixture.componentRef.setInput('keys', KEYS);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  };

  it('draws one bar per day, a thin line for an empty one, today highlighted with its number', () => {
    const element = render();

    expect(element.querySelectorAll('.bar-empty')).toHaveLength(1);
    expect(element.querySelectorAll('path.bar')).toHaveLength(2);
    expect(element.querySelector('path.bar.today title')?.textContent).toBe('today: 4');
    expect(element.querySelector('path.bar:not(.today) title')?.textContent).toBe('02.01.: one');
    expect(element.querySelector('.bar-value')?.textContent?.trim()).toBe('4');
  });

  it('gives screen readers the same numbers as a table', () => {
    const cells = [...render().querySelectorAll('tbody td')].map((cell) => cell.textContent?.trim());

    expect(cells).toEqual(['0', '1', '4']);
  });
});
