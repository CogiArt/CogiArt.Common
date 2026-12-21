// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows a UTC timestamp from the API as date and time in the browser's time zone and the UI language. The language is a pipe
 * argument, so the text is rendered again when the language changes; an empty text for null or a value that is no timestamp.
 */
import { Pipe, PipeTransform } from '@angular/core';

@Pipe({ name: 'kcTimestamp' })
export class KcTimestampPipe implements PipeTransform {
  transform(value: string | null, language: string): string {
    if (!value) return '';
    const date = new Date(value);
    return Number.isNaN(date.getTime()) ? '' : new Intl.DateTimeFormat(language, { dateStyle: 'medium', timeStyle: 'short' }).format(date);
  }
}
