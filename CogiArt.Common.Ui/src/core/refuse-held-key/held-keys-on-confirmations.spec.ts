// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { KcConfirmDialogComponent } from '../dialog/kc-confirm-dialog.component';
import { pressEnter, pressSpace, releaseSpace } from './press-keys.testing';

describe('held keys on the delete dialog', () => {
  const close = vi.fn();
  const dismiss = vi.fn();

  const buttons = (): HTMLButtonElement[] => {
    TestBed.configureTestingModule({ imports: [KcConfirmDialogComponent, TranslateModule.forRoot()], providers: [{ provide: NgbActiveModal, useValue: { close, dismiss } }] });
    const fixture = TestBed.createComponent(KcConfirmDialogComponent);
    fixture.detectChanges();
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button'));
  };

  beforeEach(() => vi.clearAllMocks());

  it('does not delete with an Enter or a Space that was held when the focus arrived', () => {
    const [cancel, remove] = buttons();

    pressEnter(remove, true);
    pressSpace(cancel);
    releaseSpace(remove);

    expect(close).not.toHaveBeenCalled();
  });

  it('deletes with a fresh press', () => {
    const [, remove] = buttons();

    pressEnter(remove);

    expect(close).toHaveBeenCalledWith(true);
  });
});
