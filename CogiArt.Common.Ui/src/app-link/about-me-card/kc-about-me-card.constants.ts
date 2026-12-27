// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AboutMeFieldLook } from './kc-about-me-field-look.interface';

export const ABOUT_ME_FIELD_LOOKS: Readonly<Record<string, AboutMeFieldLook>> = {
  addressForm: { labelKey: 'app-link.about-me.field.address-form', control: 'choice' },
  callName: { labelKey: 'app-link.about-me.field.call-name', control: 'line' },
  salutation: { labelKey: 'app-link.about-me.field.salutation', control: 'line' },
  occupation: { labelKey: 'app-link.about-me.field.occupation', control: 'line' },
  homeTown: { labelKey: 'app-link.about-me.field.home-town', control: 'line' },
  interests: { labelKey: 'app-link.about-me.field.interests', control: 'area' },
  notes: { labelKey: 'app-link.about-me.field.notes', control: 'area' },
};

export const ABOUT_ME_ADDRESS_CHOICES: readonly { readonly value: string; readonly labelKey: string }[] = [
  { value: '', labelKey: 'app-link.about-me.address.none' },
  { value: 'informal', labelKey: 'app-link.about-me.address.informal' },
  { value: 'formal', labelKey: 'app-link.about-me.address.formal' },
];
