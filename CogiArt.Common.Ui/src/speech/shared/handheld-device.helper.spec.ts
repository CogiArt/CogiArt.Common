// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isHandheldDevice } from './handheld-device.helper';

describe('isHandheldDevice', () => {
  it.each([
    ['a Windows computer with a touch screen', 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/143.0 Safari/537.36', 10, false],
    ['a Mac', 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 Safari/605.1.15', 0, false],
    ['a Linux computer', 'Mozilla/5.0 (X11; Linux x86_64; rv:140.0) Gecko/20100101 Firefox/140.0', 0, false],
    ['an iPad, which calls itself a Mac', 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 Safari/604.1', 5, true],
    ['an iPhone', 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Mobile/15E148 Safari/604.1', 5, true],
    ['an Android tablet', 'Mozilla/5.0 (Linux; Android 15) AppleWebKit/537.36 Chrome/143.0 Safari/537.36', 10, true],
  ])('%s', (_name, userAgent, maxTouchPoints, expected) => {
    expect(isHandheldDevice(userAgent, maxTouchPoints)).toBe(expected);
  });
});
