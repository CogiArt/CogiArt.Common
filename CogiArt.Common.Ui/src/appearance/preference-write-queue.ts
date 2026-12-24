// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The write queue of one stored preference (theme or UI language), owned by the root PreferenceSyncService so that it lives as long
 * as the app: queued values are sent one after the other, so the last choice is the one that stays. A load takes a mark when its
 * request leaves (markLoad): none while a write is under way, else the count of queued values. adopt decides what the load answer
 * does: nothing without a mark, while a write waits or when a choice was made after the request left (the answer may be older than
 * the write, also when it has already finished); the current value is sent again when the last write failed (the owner's choice
 * wins, also over a value the UI does not know) or the server holds no value yet; a value the server holds and the UI knows is
 * applied; a value the UI does not know (written by a newer version) is otherwise neither shown nor overwritten.
 * While the client shell shares the appearance (shared), a missing value is not sent, and a failed write sends the owner's last
 * choice again instead of the value on display, which may be the shell's.
 * A write the server refuses (isRefusal) would be refused again: it is never sent again by itself, and unless a later choice waits the
 * display goes back to what it showed before the choice (inside a shell that may be another value than the server's).
 * @param send - Sends one value to the server
 * @param isRefusal - Whether an error is a refusal rather than a passing failure
 * @param goBack - Shows the value from before the refused choice again
 * @param onFailure - Receives the error of a failed write; the value is sent again by the next load
 * @param markLoad - The mark a load keeps from the moment its request leaves; null while a write is under way
 */
import { catchError, concatMap, defer, EMPTY, finalize, Observable, Subject, tap } from 'rxjs';

export class PreferenceWriteQueue<T> {
  private readonly values = new Subject<T>();
  private pending = 0;
  private failed = false;
  private queued = 0;
  private last: T | undefined;
  private fallback: T | undefined;
  private readonly refused = new Set<T>();

  constructor(
    send: (value: T) => Observable<void>,
    onFailure: (error: unknown) => void,
    isRefusal: (error: unknown) => boolean,
    goBack: (value: T) => void,
  ) {
    this.values
      .pipe(
        concatMap((value) =>
          defer(() => send(value)).pipe(
            tap(() => {
              this.failed = false;
              this.refused.delete(value);
              this.fallback = this.pending > 1 ? value : undefined;
            }),
            catchError((error: unknown) => {
              this.failed = !isRefusal(error);
              if (!this.failed) {
                this.refused.add(value);
                if (this.pending === 1 && this.fallback !== undefined) {
                  goBack(this.fallback);
                  this.fallback = undefined;
                }
              }
              onFailure(error);
              return EMPTY;
            }),
            finalize(() => this.pending--),
          ),
        ),
      )
      .subscribe();
  }

  /** Drops what belongs to the owner's session: which values the server refused and what to go back to. */
  forgetSession(): void {
    this.refused.clear();
    this.fallback = undefined;
  }

  markLoad(): number | null {
    return this.pending > 0 ? null : this.queued;
  }

  /**
   * @param value - The value to store
   * @param before - What was on display before the owner chose it; left out for a value sent without a choice
   */
  enqueue(value: T, before?: T): void {
    this.fallback ??= before;
    this.queued++;
    this.pending++;
    this.last = value;
    this.values.next(value);
  }

  adopt(mark: number | null, stored: string | null, known: T | undefined, current: T, apply: (value: T) => void, shared = false): void {
    if (mark === null || this.pending > 0 || this.queued !== mark) return;
    if (this.failed) {
      this.enqueue(shared ? (this.last ?? current) : current);
      return;
    }
    if (stored === null) {
      if (!shared && !this.refused.has(current)) this.enqueue(current);
      return;
    }
    if (known !== undefined) apply(known);
  }
}
