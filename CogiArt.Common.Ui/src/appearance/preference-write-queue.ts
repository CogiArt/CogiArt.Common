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
 * A write the server refuses (isRefusal) would be refused again: the choice goes back to the value the server holds, when that is known
 * and no later choice waits, and is not sent again.
 * @param send - Sends one value to the server
 * @param isRefusal - Whether an error is a refusal rather than a passing failure
 * @param goBack - Shows the value the server holds again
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
  private stored: T | undefined;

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
              this.stored = value;
            }),
            catchError((error: unknown) => {
              this.failed = true;
              if (isRefusal(error) && this.pending === 1 && this.stored !== undefined) {
                this.failed = false;
                goBack(this.stored);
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

  markLoad(): number | null {
    return this.pending > 0 ? null : this.queued;
  }

  enqueue(value: T): void {
    this.queued++;
    this.pending++;
    this.last = value;
    this.values.next(value);
  }

  adopt(mark: number | null, stored: string | null, known: T | undefined, current: T, apply: (value: T) => void, shared = false): void {
    if (mark === null || this.pending > 0 || this.queued !== mark) return;
    if (known !== undefined) this.stored = known;
    if (this.failed) {
      this.enqueue(shared ? (this.last ?? current) : current);
      return;
    }
    if (stored === null) {
      if (!shared) this.enqueue(current);
      return;
    }
    if (known !== undefined) apply(known);
  }
}
