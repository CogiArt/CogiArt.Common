// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { kcDecodeWindowReference, kcEncodeWindowReference } from './llm-window-reference.helper';
import { KC_LLM_WINDOW_REFERENCE } from './llm-window-step.constants';

describe('window step reference', () => {
  it('carries an id with dots and colons and reads it back', () => {
    const reference = kcEncodeWindowReference('vendor.model-4:latest/ü');

    expect(reference).toMatch(KC_LLM_WINDOW_REFERENCE);
    expect(kcDecodeWindowReference(reference)).toBe('vendor.model-4:latest/ü');
  });

  it('reads nothing out of a text that is no reference', () => {
    expect(kcDecodeWindowReference('***')).toBe('');
  });
});
