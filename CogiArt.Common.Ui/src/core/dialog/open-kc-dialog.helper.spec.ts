// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChangeDetectionStrategy, Component, inject, Injector, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal, NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { modalAccessibleName, modalIsOpen, noAnimationProvider, pressEscapeInModal, renderAll } from '../../testing/real-modal.testing';
import { KC_DIALOG_OPENER } from './kc-dialog-opener.token';
import { KcDialogOptions } from './kc-dialog-options.interface';
import { openKcDialog } from './open-kc-dialog.helper';

@Component({
  selector: 'kc-test-dialog',
  template: '<h2 id="test-dialog-title">Test dialog</h2>',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class TestDialogComponent {
  readonly activeModal = inject(NgbActiveModal);
  readonly busy = signal(false);
  readonly label = signal('');
}

@Component({
  selector: 'kc-test-opener',
  template: '',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
class TestOpenerComponent {
  readonly modal = inject(NgbModal);
  readonly injector = inject(Injector);
}

type Extra = Partial<Pick<KcDialogOptions<TestDialogComponent>, 'canLeave' | 'dismissWhenOwnerEnds'>>;

describe('openKcDialog', () => {
  let fixture: ComponentFixture<TestOpenerComponent>;

  const options = (extra: Extra): KcDialogOptions<TestDialogComponent> => ({
    injector: fixture.componentInstance.injector,
    titleId: 'test-dialog-title',
    configure: (dialog) => dialog.label.set('configured'),
    ...extra,
  });

  const open = async (extra: Extra = {}): Promise<NgbModalRef> => {
    const ref = openKcDialog(fixture.componentInstance.modal, TestDialogComponent, options(extra));
    await renderAll(fixture);
    return ref;
  };
  const dialogOf = (ref: NgbModalRef): TestDialogComponent => ref.componentInstance as TestDialogComponent;

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [TestOpenerComponent], providers: [noAnimationProvider] });
    fixture = TestBed.createComponent(TestOpenerComponent);
    fixture.detectChanges();
  });

  afterEach(() => {
    TestBed.inject(NgbModal).dismissAll();
    TestBed.resetTestingModule();
  });

  it('names the dialog by its title and hands the inputs over', async () => {
    const ref = await open();

    expect(modalAccessibleName()).toBe('Test dialog');
    expect(dialogOf(ref).label()).toBe('configured');
  });

  it('closes with Esc while the dialog is not busy', async () => {
    await open();

    await pressEscapeInModal(fixture);

    expect(modalIsOpen()).toBe(false);
  });

  it('refuses Esc and a dismiss while the dialog is busy', async () => {
    const ref = await open();
    dialogOf(ref).busy.set(true);

    await pressEscapeInModal(fixture);
    ref.dismiss();
    await renderAll(fixture);

    expect(modalIsOpen()).toBe(true);
  });

  it('the default opener refuses a dismiss while busy and allows it after', async () => {
    const ref = TestBed.runInInjectionContext(() => TestBed.inject(KC_DIALOG_OPENER)).open(TestDialogComponent, options({}));
    await renderAll(fixture);
    dialogOf(ref).busy.set(true);

    ref.dismiss();
    await renderAll(fixture);
    expect(modalIsOpen()).toBe(true);

    dialogOf(ref).busy.set(false);
    ref.dismiss();
    await renderAll(fixture);
    expect(modalIsOpen()).toBe(false);
  });

  it('asks canLeave instead of busy when the opener gives one', async () => {
    const canLeave = vi.fn(() => false);
    await open({ canLeave });

    await pressEscapeInModal(fixture);

    expect(canLeave).toHaveBeenCalled();
    expect(modalIsOpen()).toBe(true);
  });

  it('dismisses the dialog when the opener ends, also while busy', async () => {
    const ref = await open();
    dialogOf(ref).busy.set(true);
    const dismissed = vi.fn();
    ref.result.then(undefined, dismissed);

    fixture.destroy();
    await renderAll(fixture);

    expect(modalIsOpen()).toBe(false);
    expect(dismissed).toHaveBeenCalled();
  });

  it('only lets the dismiss through after the opener ended when the dialog closes itself', async () => {
    const ref = await open({ dismissWhenOwnerEnds: false });
    dialogOf(ref).busy.set(true);

    fixture.destroy();
    await renderAll(fixture);
    expect(modalIsOpen()).toBe(true);

    dialogOf(ref).activeModal.dismiss();
    await renderAll(fixture);
    expect(modalIsOpen()).toBe(false);
  });

  it('no longer watches the opener once the dialog is closed', async () => {
    const ref = await open();
    ref.close();
    await renderAll(fixture);
    const second = await open();

    fixture.destroy();
    await renderAll(fixture);

    expect(modalIsOpen()).toBe(false);
    await expect(second.result).rejects.toBeUndefined();
  });
});
