// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The app's toast as the library sees it: error shows an error text, success (optional) a confirmation such as common.saved; an
 * app without success shows no confirmation.
 * @param textKey - The i18n key of the text to show
 */
export interface KcNotifier {
  error(textKey: string): void;
  success?(textKey: string): void;
  /** The three kinds of the shared toasts (KcToastService); error and success stand for alarm and message. */
  message?(textKey: string): void;
  hint?(textKey: string): void;
  alarm?(textKey: string): void;
}
