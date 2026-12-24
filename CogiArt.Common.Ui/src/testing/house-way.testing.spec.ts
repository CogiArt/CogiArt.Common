// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { fakeHouseWay } from './house-way.testing';

describe('fakeHouseWay', () => {
  it('plays the given answers in order: proof asked, cancelled, right', async () => {
    const fake = fakeHouseWay({ kind: 'fresh', answers: [{ status: 'ask', appName: 'Notes' }, new Error('cancelled'), { status: 'paused' }] });

    expect(fake.way.takeFromAddress()).toBe(true);
    await expect(fake.way.approve()).resolves.toEqual({ status: 'ask', appName: 'Notes' });
    await expect(fake.way.approveFresh()).rejects.toThrow('cancelled');
    await expect(fake.way.approveFresh()).resolves.toEqual({ status: 'paused' });
    expect(fake.calls).toEqual(['approve', 'approveFresh', 'approveFresh']);
  });

  it('leaves only as the real service does: with the very answer, or refused after refuse, and keeps a held request', async () => {
    const fake = fakeHouseWay({ answers: [{ status: 'paused' }] });
    fake.way.takeFromAddress();
    const answer = await fake.way.approve();

    fake.way.leave({ status: 'paused' });
    fake.way.leave('refused');
    expect(fake.left).toEqual([]);
    fake.way.leave(answer);
    await fake.way.refuse();
    fake.way.leave('refused');

    expect(fake.left).toEqual([answer, 'refused']);
    expect(fake.way.takeFromAddress()).toBe(false);
  });

  it('plays a request from Ianus, its end, and one that replaces it until it is held', () => {
    const fake = fakeHouseWay({ from: 'https://app.example' });
    const first = fake.way.shown();

    expect(fake.way.takeFromAddress()).toBe(false);
    expect(first?.ask).toEqual({ request: expect.any(String), askingOrigin: 'https://app.example' });
    fake.expire();
    expect(fake.way.shown()).toBeNull();
    expect(fake.arrive('fresh')).toBe(true);
    expect(fake.way.shown()?.kind).toBe('fresh');
    expect(fake.way.shown()?.ask.request).not.toBe(first?.ask.request);
    fake.way.hold();
    expect(fake.arrive('open')).toBe(false);
  });

  it('drops the late answer of a replaced request', async () => {
    let settle: (answer: { status: 'paused' }) => void = () => undefined;
    const fake = fakeHouseWay({ from: 'https://app.example', answers: [new Promise((resolve) => (settle = resolve))] });
    const late = fake.way.approve();

    fake.arrive('open');
    settle({ status: 'paused' });

    await expect(late).rejects.toThrow();
  });
});
