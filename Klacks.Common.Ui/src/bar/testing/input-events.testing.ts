// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Input events for specs, built on plain events because jsdom lacks parts of InputEvent, ClipboardEvent and DragEvent: a beforeinput
 * with an input type and data, the input event that follows it (with the same input type, as browsers send it), a paste with
 * clipboard text, a drop with dragged text. All bubble; all but the input event can be cancelled.
 * @param inputType - The input type the browser would report
 * @param data - The inserted text the browser would report, or null; the composition text of a compositionstart or compositionend
 * @param text - The plain text on the clipboard or in the drag
 */
export function beforeInput(inputType: string, data: string | null = null): Event {
  const event = new Event('beforeinput', { bubbles: true, cancelable: true });
  Object.defineProperty(event, 'inputType', { value: inputType });
  Object.defineProperty(event, 'data', { value: data });
  Object.defineProperty(event, 'dataTransfer', { value: null });
  return event;
}

export function inputEvent(inputType: string, data: string | null = null): Event {
  const event = new Event('input', { bubbles: true });
  Object.defineProperty(event, 'inputType', { value: inputType });
  Object.defineProperty(event, 'data', { value: data });
  return event;
}

export function pasteEvent(text: string): Event {
  const event = new Event('paste', { bubbles: true, cancelable: true });
  Object.defineProperty(event, 'clipboardData', { value: { getData: () => text } });
  return event;
}

export function dropEvent(text: string): Event {
  const event = new Event('drop', { bubbles: true, cancelable: true });
  Object.defineProperty(event, 'dataTransfer', { value: { getData: () => text } });
  return event;
}

export function compositionStart(data = ''): Event {
  const event = new Event('compositionstart', { bubbles: true });
  Object.defineProperty(event, 'data', { value: data });
  return event;
}

export function compositionEnd(data = ''): Event {
  const event = new Event('compositionend', { bubbles: true });
  Object.defineProperty(event, 'data', { value: data });
  return event;
}
