// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Hosting;

/// <summary>
/// The server mode protects and unprotects a probe with the app's key ring at the start (purpose
/// <see cref="KcKeyRingCheck.RoundTripPurpose"/>): a key ring whose certificate has no private key can encrypt new keys but never read
/// them back (the key it just created stays in memory, so the check decrypts the stored keys afresh), so the start stops; a usable
/// certificate starts.
/// </summary>
[TestFixture]
public class KeyRingRoundTripTests
{
    [Test]
    public async Task A_key_ring_certificate_without_its_private_key_stops_the_server_mode()
    {
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => ServerModeHost.StartAsync(keyRingWithoutPrivateKey: true));

        failure.Message.ShouldStartWith(KcHostingConfigurationCheck.StartRefusedPrefix);
        failure.Message.ShouldContain(KcKeyRingCheck.RoundTripProblem);
    }

    [Test]
    public async Task A_usable_key_ring_passes_the_round_trip()
    {
        await using var host = await ServerModeHost.StartAsync();
    }
}
