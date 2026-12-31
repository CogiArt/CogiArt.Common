// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import type { Mock } from 'vitest';
import { SpeechOutput } from '../shared/speech-output.constants';
import { FakeAudioContext, installAudio, removeAudio } from '../../testing/fake-audio.testing';
import { SpeechPlaybackQueueService } from './speech-playback-queue.service';

const wav = (size = 4): ArrayBuffer => new Uint8Array(size).buffer;

describe('SpeechPlaybackQueueService', () => {
  let queue: SpeechPlaybackQueueService;
  let idle: Mock<() => void>;

  beforeEach(() => {
    vi.useFakeTimers();
    installAudio();
    queue = TestBed.inject(SpeechPlaybackQueueService);
    idle = vi.fn<() => void>();
    queue.onIdle(idle);
  });

  afterEach(() => {
    queue.stop();
    removeAudio();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  const context = (): FakeAudioContext => FakeAudioContext.instances[0];

  it('opens and resumes the context at once when it is primed, once', () => {
    expect(queue.prime()).toBe(true);
    expect(queue.prime()).toBe(true);

    expect(FakeAudioContext.instances).toHaveLength(1);
    expect(context().resume).toHaveBeenCalledTimes(1);
  });

  it('says false when the audio cannot be opened', () => {
    FakeAudioContext.failConstructor = true;

    expect(queue.prime()).toBe(false);
  });

  describe('primeRunning', () => {
    it('opens the context in the call itself and answers true once it really runs', async () => {
      const running = queue.primeRunning();

      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(await running).toBe(true);
      expect(context().state).toBe('running');
    });

    it('answers false when the browser keeps the context suspended', async () => {
      FakeAudioContext.staySuspended = true;

      expect(await queue.primeRunning()).toBe(false);
    });

    it('answers false when the browser does not resume the context within the wait, clears its timer, and plays nothing later', async () => {
      FakeAudioContext.resumeHangs = true;
      const running = queue.primeRunning();

      await vi.advanceTimersByTimeAsync(SpeechOutput.AUDIO_RESUME_WAIT_MS - 1);
      expect(vi.getTimerCount()).toBe(1);
      await vi.advanceTimersByTimeAsync(1);

      expect(await running).toBe(false);
      expect(vi.getTimerCount()).toBe(0);
      queue.stop();
      await queue.enqueue(wav());
      expect(context().sources).toEqual([]);
    });

    it('does not keep its timer when the context resumes at once', async () => {
      expect(await queue.primeRunning()).toBe(true);

      expect(vi.getTimerCount()).toBe(0);
    });

    it('answers false when the context cannot be opened', async () => {
      FakeAudioContext.failConstructor = true;

      expect(await queue.primeRunning()).toBe(false);
    });

    it('answers false when it was stopped while it waited', async () => {
      const running = queue.primeRunning();
      queue.stop();

      expect(await running).toBe(false);
    });
  });

  it('ignores a piece when it was never primed', async () => {
    await queue.enqueue(wav());

    expect(FakeAudioContext.instances).toEqual([]);
    expect(queue.playing()).toBe(false);
  });

  it('decodes and plays a piece, then reports idle when it ended', async () => {
    queue.prime();
    await queue.enqueue(wav());

    expect(context().decodeAudioData).toHaveBeenCalledTimes(1);
    expect(context().sources).toHaveLength(1);
    expect(context().sources[0].start).toHaveBeenCalledTimes(1);
    expect(queue.playing()).toBe(true);

    context().sources[0].onended?.();

    expect(queue.playing()).toBe(false);
    expect(idle).toHaveBeenCalledTimes(1);
  });

  it('plays in order with a gap and starts a waiting piece only after the first ended', async () => {
    queue.prime();
    await queue.enqueue(wav(1));
    await queue.enqueue(wav(2));

    expect(context().sources).toHaveLength(1);
    expect(queue.pending()).toBe(1);

    context().sources[0].onended?.();
    expect(context().sources).toHaveLength(1);
    expect(queue.playing()).toBe(true);
    vi.advanceTimersByTime(SpeechOutput.SENTENCE_GAP_MS - 1);
    expect(context().sources).toHaveLength(1);
    vi.advanceTimersByTime(1);

    expect(context().sources).toHaveLength(2);
    expect(context().sources[1].start).toHaveBeenCalledTimes(1);
    expect(queue.pending()).toBe(0);
    expect(idle).not.toHaveBeenCalled();

    context().sources[1].onended?.();
    expect(idle).toHaveBeenCalledTimes(1);
  });

  it('stops at once: ends the source, drops what waits, closes the context and does not report idle', async () => {
    queue.prime();
    await queue.enqueue(wav(1));
    await queue.enqueue(wav(2));
    const [first] = context().sources;

    queue.stop();

    expect(first.stop).toHaveBeenCalled();
    expect(context().closed).toBe(true);
    expect(queue.playing()).toBe(false);
    expect(queue.pending()).toBe(0);
    first.onended?.();
    vi.advanceTimersByTime(1000);
    expect(context().sources).toHaveLength(1);
    expect(idle).not.toHaveBeenCalled();
  });

  it('ignores a piece after stop and a piece whose decoding ended after stop', async () => {
    queue.prime();
    const decoding = queue.enqueue(wav());
    queue.stop();
    await decoding;
    await queue.enqueue(wav());

    expect(context().sources).toHaveLength(0);
    expect(queue.playing()).toBe(false);
  });

  it('drops a piece that cannot be decoded, counts it and goes on with the next one', async () => {
    queue.prime();
    FakeAudioContext.failDecode = true;
    await queue.enqueue(wav());
    FakeAudioContext.failDecode = false;

    expect(queue.dropped()).toBe(1);
    expect(context().sources).toHaveLength(0);
    expect(idle).toHaveBeenCalledTimes(1);

    await queue.enqueue(wav());
    expect(context().sources).toHaveLength(1);
  });

  it('plays a piece that arrives late at once, without a gap', async () => {
    queue.prime();
    await queue.enqueue(wav());
    context().sources[0].onended?.();

    await queue.enqueue(wav());

    expect(context().sources).toHaveLength(2);
  });

  it('counts a piece that is still being decoded as pending', async () => {
    queue.prime();
    const decoding = queue.enqueue(wav());
    expect(queue.pending()).toBe(1);

    await decoding;

    expect(queue.pending()).toBe(0);
    expect(queue.playing()).toBe(true);
  });

  describe('when the audio does not run although a piece was started', () => {
    beforeEach(() => (FakeAudioContext.staySuspended = true));

    it('does not play on for ever: it stops after the limit, drops what waits and tells it, but not as idle', async () => {
      const blocked = vi.fn<() => void>();
      queue.onBlocked(blocked);
      queue.prime();
      await queue.enqueue(wav(1));
      await queue.enqueue(wav(2));
      vi.advanceTimersByTime(SpeechOutput.AUDIO_START_LIMIT_MS - 1);
      expect(queue.playing()).toBe(true);
      vi.advanceTimersByTime(1);

      expect(queue.playing()).toBe(false);
      expect(queue.pending()).toBe(0);
      expect(blocked).toHaveBeenCalledTimes(1);
      expect(idle).not.toHaveBeenCalled();
      expect(context().closed).toBe(true);
      expect(vi.getTimerCount()).toBe(0);
    });

    it('waits out an interruption once the audio ran, also between two pieces', async () => {
      queue.prime();
      await queue.enqueue(wav(1));
      await queue.enqueue(wav(2));
      context().turn('running');
      context().turn('suspended');
      vi.advanceTimersByTime(60_000);
      context().sources[0].onended?.();
      vi.advanceTimersByTime(60_000);

      expect(context().sources).toHaveLength(2);
      expect(queue.playing()).toBe(true);
    });

    it('keeps no timer after a stop', async () => {
      queue.prime();
      await queue.enqueue(wav());
      queue.stop();

      expect(vi.getTimerCount()).toBe(0);
      expect(context().onstatechange).toBeNull();
    });
  });

  it('tells once what became of each piece', async () => {
    const told: string[] = [];
    const tell = (name: string) => (heard: string) => void told.push(`${name} ${heard}`);
    await queue.enqueue(wav(), tell('no audio'));
    queue.prime();
    await queue.enqueue(wav(), tell('first'));
    await queue.enqueue(wav(), tell('second'));
    context().sources[0].onended?.();
    vi.advanceTimersByTime(SpeechOutput.SENTENCE_GAP_MS);
    void queue.enqueue(wav(), tell('decoding'));
    queue.stop();
    await vi.advanceTimersByTimeAsync(0);

    expect(told).toEqual(['no audio unheard', 'first played', 'second stopped', 'decoding stopped']);
  });

  it('does not log anything', async () => {
    const error = vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const warn = vi.spyOn(console, 'warn').mockImplementation(() => undefined);
    queue.prime();
    FakeAudioContext.failDecode = true;
    await queue.enqueue(wav());

    expect(error).not.toHaveBeenCalled();
    expect(warn).not.toHaveBeenCalled();
  });

  it('keeps the audio open over a stop while keepOpen is on, and closes it with keepOpen off', () => {
    queue.keepOpen(true);
    queue.prime();
    queue.stop();

    expect(context().closed).toBe(false);
    queue.prime();
    expect(FakeAudioContext.instances).toHaveLength(1);

    queue.keepOpen(false);

    expect(context().closed).toBe(true);
  });

  it('resumes an audio that was kept open and interrupted meanwhile when it is primed again', () => {
    queue.keepOpen(true);
    queue.prime();
    context().state = 'suspended';

    expect(queue.prime()).toBe(true);

    expect(FakeAudioContext.instances).toHaveLength(1);
    expect(context().resume).toHaveBeenCalledTimes(2);
    expect(context().state).toBe('running');
    queue.keepOpen(false);
  });
});
