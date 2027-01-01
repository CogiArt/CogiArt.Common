// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Brings the page to an address whose part of the app could not be loaded, by loading it in full, once. It does not load by itself
 * while something unsaved or at work (a recording, a conversation, an unanswered request of the person) would be lost, when the same
 * address was already loaded this way a moment ago (no loop), when the address does not answer (the browser would show its own error
 * page instead of the app) or when it cannot remember the attempt;
 * then a message stands over the page. Its Reload button is the owner's word: it loads without any of these checks. The owner who
 * already agreed to discard input for this navigation is not asked again, and the browser does not ask either. Without a page on
 * screen yet, staying would leave an empty window, so only Reload is offered.
 * Inside a frame the reload takes the other apps along, so what they hold or show typed without reporting it is asked about too, whatever
 * was agreed for this page.
 * @param open - Takes the router address of the failed navigation and the id of that navigation
 * @param openCurrent - The same for the page on screen, e.g. when texts cannot be loaded
 */
import { LocationStrategy } from '@angular/common';
import { ApplicationRef, ComponentRef, createComponent, EnvironmentInjector, inject, Injectable } from '@angular/core';
import { Router } from '@angular/router';
import { kcPageShowsInputOutside } from '../core/page-update/kc-page-shows-work.helper';
import { KcKeepPageService, KcPageHoldService, KcUnsavedInputService } from '../core';
import { KC_SECTIONS_CONFIG } from '../frame/app-sections/kc-sections-config.token';
import { KcLeaveAnswerService } from '../frame/leave-guard/kc-leave-answer.service';
import { KC_FRAME_OUTSIDE } from '../frame/outside/kc-frame-outside.token';
import { KC_PAGE_LOADER } from './kc-page-loader.token';
import { KcReloadNoticeComponent } from './kc-reload-notice.component';
import { KcReloadReason } from './kc-reload-reason.type';
import { KC_RELOAD_GUARD_MS, KC_RELOAD_MARKS_KEY } from './kc-reload.constants';

@Injectable({ providedIn: 'root' })
export class KcReloadAfterUpdateService {
  private readonly loader = inject(KC_PAGE_LOADER);
  private readonly location = inject(LocationStrategy);
  private readonly unsaved = inject(KcUnsavedInputService);
  private readonly sections = inject(KC_SECTIONS_CONFIG);
  private readonly app = inject(ApplicationRef);
  private readonly injector = inject(EnvironmentInjector);
  private readonly router = inject(Router);
  private readonly keptPage = inject(KcKeepPageService);
  private readonly answer = inject(KcLeaveAnswerService);
  private readonly holds = inject(KcPageHoldService);
  private readonly outside = inject(KC_FRAME_OUTSIDE, { optional: true });
  private notice: ComponentRef<KcReloadNoticeComponent> | null = null;
  private target = '';

  openCurrent(): void {
    this.open(this.location.path(true) || '/');
  }

  open(routerUrl: string, navigationId: number | null = null): void {
    const target = new URL(this.location.prepareExternalUrl(routerUrl), this.loader.baseUri);
    if (target.origin !== this.loader.origin) return;
    this.target = target.href;
    const unsaved = this.unsaved.hasUnsavedInput() || this.sections.hasUnsavedInput?.() === true;
    // The answer was given for the input of this page, never for what is at work or stands in another app.
    const loses = (unsaved && !this.answer.given(navigationId)) || this.holds.working() || this.othersLose();
    if (loses) this.show('unsaved');
    else if (this.loadedJustNow(this.target)) this.show('failed');
    else void this.load();
  }

  private othersLose(): boolean {
    if (this.outside === null) return false;
    const own = this.app.components.map((component) => component.location.nativeElement as Element);
    return this.outside.othersUnsaved() || kcPageShowsInputOutside(document, own);
  }

  private async load(): Promise<void> {
    const target = this.target;
    if ((await this.loader.reachable(target)) && this.remember(target)) this.assign(target);
    else this.show('failed');
  }

  private assign(target: string): void {
    this.keptPage.run(() => this.loader.assign(target));
  }

  private marks(): Record<string, number> {
    const stored: unknown = JSON.parse(sessionStorage.getItem(KC_RELOAD_MARKS_KEY) ?? '{}');
    const since = Date.now() - KC_RELOAD_GUARD_MS;
    return Object.fromEntries(Object.entries(stored as Record<string, number>).filter(([, at]) => at > since));
  }

  private loadedJustNow(target: string): boolean {
    try {
      return target in this.marks();
    } catch {
      return true;
    }
  }

  private remember(target: string): boolean {
    try {
      sessionStorage.setItem(KC_RELOAD_MARKS_KEY, JSON.stringify({ ...this.marks(), [target]: Date.now() }));
      return true;
    } catch {
      return false;
    }
  }

  private show(reason: KcReloadReason): void {
    this.notice ??= this.create();
    this.notice.setInput('reason', reason);
  }

  private create(): ComponentRef<KcReloadNoticeComponent> {
    const notice = createComponent(KcReloadNoticeComponent, { environmentInjector: this.injector });
    notice.setInput('canStay', this.router.navigated);
    notice.instance.reload.subscribe(() => this.assign(this.target));
    notice.instance.stay.subscribe(() => this.close());
    this.app.attachView(notice.hostView);
    document.body.appendChild(notice.location.nativeElement as HTMLElement);
    return notice;
  }

  private close(): void {
    this.notice?.destroy();
    this.notice = null;
  }
}
