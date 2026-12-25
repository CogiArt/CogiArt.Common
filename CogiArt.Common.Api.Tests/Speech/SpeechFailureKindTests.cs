// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Status;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// Two reasons with one number are one reason: the answer would carry either name and the page could show the wrong text.
/// </summary>
[TestFixture]
public class SpeechFailureKindTests
{
    [Test]
    public void No_value_occurs_twice() =>
        Enum.GetNames<SpeechFailureKind>()
            .GroupBy(name => (int)Enum.Parse<SpeechFailureKind>(name))
            .Where(group => group.Count() > 1)
            .Select(group => $"{group.Key}: {string.Join(", ", group)}")
            .ShouldBeEmpty();
}
