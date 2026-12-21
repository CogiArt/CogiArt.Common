// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcConfirmDialogComponent } from './kc-confirm-dialog.component';

describe('KcConfirmDialogComponent', () => {
  const create = () => {
    const activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [KcConfirmDialogComponent],
      providers: [{ provide: NgbActiveModal, useValue: activeModal }, kcTestTranslation()],
    });
    useEnglish();
    const fixture = TestBed.createComponent(KcConfirmDialogComponent);
    fixture.componentInstance.configure({
      titleKey: 'common.delete',
      messageKey: 'errors.unreachable',
      messageParams: { appName: 'X' },
      confirmKey: 'common.delete',
    });
    fixture.detectChanges();
    return { activeModal, host: fixture.nativeElement as HTMLElement };
  };

  it('shows the translated title and the translated message after configure()', () => {
    const { host } = create();

    expect(host.querySelector('.modal-title')?.textContent).toBe('Delete');
    expect(host.querySelector('.modal-body p')?.textContent).toBe('TestApp does not answer. Is the program still running?');
    expect(host.querySelector('.modal-title')?.id).toBe('kc-confirm-dialog-title');
  });

  it('closes with true on confirm', () => {
    const { activeModal, host } = create();

    (host.querySelector('.btn-danger') as HTMLButtonElement).click();

    expect(activeModal.close).toHaveBeenCalledWith(true);
    expect(activeModal.dismiss).not.toHaveBeenCalled();
  });

  it('dismisses on cancel', () => {
    const { activeModal, host } = create();

    (host.querySelector('.cancel-btn') as HTMLButtonElement).click();

    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    expect(activeModal.close).not.toHaveBeenCalled();
  });
});
