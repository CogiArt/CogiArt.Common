// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.Sessions;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The device of a sign-in is named from the User-Agent in a closed vocabulary; the order of the checks matters (iPhone before Mac,
/// Android before Linux, Edge before Chrome, Chrome before Safari).
/// </summary>
[TestFixture]
public class UserAgentClassifierTests
{
    [TestCase("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36 Edg/131.0", DevicePlatform.Windows, DeviceBrowser.Edge)]
    [TestCase("Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/18.0 Mobile/15E148 Safari/604.1", DevicePlatform.IPhone, DeviceBrowser.Safari)]
    [TestCase("Mozilla/5.0 (Linux; Android 15) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Mobile Safari/537.36", DevicePlatform.Android, DeviceBrowser.Chrome)]
    [TestCase("Mozilla/5.0 (X11; Linux x86_64; rv:133.0) Gecko/20100101 Firefox/133.0", DevicePlatform.Linux, DeviceBrowser.Firefox)]
    [TestCase(null, DevicePlatform.Unknown, DeviceBrowser.Other)]
    [TestCase("curl/8.5", DevicePlatform.Unknown, DeviceBrowser.Other)]
    public void Names_the_device(string? userAgent, DevicePlatform platform, DeviceBrowser browser) =>
        UserAgentClassifier.Classify(userAgent).ShouldBe((platform, browser));
}