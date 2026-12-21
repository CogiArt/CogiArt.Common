// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { kcTestTranslation, useEnglish } from '../../testing/kc-translation.testing';
import { KcQrCodeComponent } from './kc-qr-code.component';

const SECRET_URI = 'otpauth://totp/Test%20App:owner?secret=JBSWY3DPEHPK3PXP&issuer=Test%20App';

describe('KcQrCodeComponent', () => {
  it('draws dark modules with a fixed accessible name and never puts the text into the page markup', async () => {
    TestBed.configureTestingModule({ imports: [KcQrCodeComponent], providers: [kcTestTranslation()] });
    useEnglish();
    const fixture = TestBed.createComponent(KcQrCodeComponent);
    fixture.componentRef.setInput('data', SECRET_URI);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;

    expect(host.querySelectorAll('rect.qr-dark').length).toBeGreaterThan(100);
    expect(host.querySelector('svg')?.getAttribute('aria-label')).toBe('QR code for the authenticator app');
    expect(host.innerHTML).not.toContain('JBSWY3DPEHPK3PXP');
    TestBed.resetTestingModule();
  });
});