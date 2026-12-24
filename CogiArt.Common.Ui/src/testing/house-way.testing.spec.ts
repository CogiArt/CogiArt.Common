// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { fakeHouseWay } from './house-way.testing';

describe('fakeHouseWay', () => {
  it('plays the given answers in order: proof asked, cancelled, right', async () => {
    const fake = fakeHouseWay({ kind: 'fresh', answers: [{ status: 'ask', appName: 'Notes' }, new Error('cancelled'), { status: 'paused' }] });

    expect(fake.way.takeFromAddress()).toBe(true);
    await expect(fake.way.approve()).resolves.toEqual({ status: 'ask', appName: 'Notes' });
    await expect(fake.way.approveFresh()).rejects.toThrow('cancelled');
    expect(fake.way.held()).toBe(true);
    await expect(fake.way.approveFresh()).resolves.toEqual({ status: 'paused' });

    expect(fake.calls).toEqual(['approve', 'approveFresh', 'approveFresh']);
  });

  it('plays a request from the client shell, which only the same origin replaces and only until it is held', () => {
    const fake = fakeHouseWay({ from: 'https://app.example' });
    const first = fake.way.shown();

    expect(fake.way.takeFromAddress()).toBe(false);
    expect(first?.ask).toEqual({ request: expect.any(String), askingOrigin: 'https://app.example' });
    expect(fake.arrive('fresh', 'https://other.example')).toBe(false);
    expect(fake.arrive('fresh')).toBe(true);
    expect(fake.way.shown()?.kind).toBe('fresh');
    expect(fake.way.shown()?.ask.request).not.toBe(first?.ask.request);
    fake.way.hold();
    expect(fake.arrive('open')).toBe(false);
    fake.expire();
    expect(fake.arrive('open', 'https://other.example')).toBe(true);
    expect(fake.way.expired()).toBe(false);
  });

  it('lets nobody take the place of a paused request that is tried again', async () => {
    const fake = fakeHouseWay({ from: 'https://app.example', answers: [{ status: 'paused' }, { status: 'paused' }] });
    await fake.way.approve();

    const again = fake.way.approveFresh();

    expect(fake.arrive('open', 'https://other.example')).toBe(false);
    expect(fake.arrive('open')).toBe(false);
    await again;
  });

  it('lets nobody take the place of a paused request that is being refused', async () => {
    const fake = fakeHouseWay({ from: 'https://app.example', answers: [{ status: 'paused' }] });
    await fake.way.approve();

    const refusal = fake.way.refuse();

    expect(fake.arrive('open', 'https://other.example')).toBe(false);
    expect(fake.arrive('open')).toBe(false);
    await refusal;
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
