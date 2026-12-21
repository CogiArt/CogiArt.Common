// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Speech.Install;
using CogiArt.Common.Api.Speech.Settings;
using CogiArt.Common.Api.Speech.Status;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Common.Api.Tests.Testing;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Speech;

/// <summary>
/// The installer owns the installation state; the inventory of the status and voice routes only keeps the installed models in step
/// with the service's list. When the list differs from what is known (a model appeared, for example installed by another app or the
/// service's admin, or a model vanished), it wakes the installer, which then decides the state; an unchanged list or no answer wakes
/// nothing. It never installs.
/// </summary>
[TestFixture]
public class SpeechModelInventoryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan NoWake = TimeSpan.FromMilliseconds(50);

    private ILocalSpeechModelsClient _client = null!;
    private SpeechModelInstallStatus _status = null!;
    private SpeechModelInstallTrigger _trigger = null!;
    private SpeechModelInventory _inventory = null!;

    [SetUp]
    public void SetUp()
    {
        _client = Substitute.For<ILocalSpeechModelsClient>();
        _status = new SpeechModelInstallStatus();
        _trigger = new SpeechModelInstallTrigger();
        _inventory = new SpeechModelInventory(_client, TestSpeechTarget.Create(), _status, _trigger, new ManualTimeProvider(Now));
    }

    [TearDown]
    public void TearDown() => _trigger.Dispose();

    [Test]
    public async Task A_model_that_appeared_is_known_at_once_and_wakes_the_installer_without_setting_the_state()
    {
        _status.Set(SpeechModelInstallState.FailedWillRetry);
        _status.SetInstalled(new HashSet<string>([SpeechModelIds.Recognition], StringComparer.Ordinal));
        Listed(SpeechModelIds.Recognition, SpeechModelIds.Voice);

        await _inventory.RefreshAsync(CancellationToken.None);

        _status.Current.ShouldBe(SpeechModelInstallState.FailedWillRetry);
        _status.Explain(SpeechFailureKind.VoiceNotInstalled, SpeechModelIds.Voice).ShouldBe(SpeechFailureKind.VoiceNotInstalled);
        (await Woken()).ShouldBeTrue();
    }

    [Test]
    public async Task A_model_that_vanished_wakes_the_installer_even_when_it_is_ready()
    {
        _status.Set(SpeechModelInstallState.Ready);
        _status.SetInstalled(new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));
        Listed(SpeechModelIds.Recognition);

        await _inventory.RefreshAsync(CancellationToken.None);

        _status.Current.ShouldBe(SpeechModelInstallState.Ready);
        _status.Explain(SpeechFailureKind.VoiceNotInstalled, SpeechModelIds.Voice).ShouldBe(SpeechFailureKind.VoiceNotInstalled);
        (await Woken()).ShouldBeTrue();
    }

    [Test]
    public async Task An_unchanged_list_wakes_nothing_and_never_sets_ready()
    {
        _status.SetInstalled(new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));
        Listed([.. SpeechModelIds.All]);

        await _inventory.RefreshAsync(CancellationToken.None);

        _status.Current.ShouldBe(SpeechModelInstallState.Installing);
        (await Woken()).ShouldBeFalse();
        await _client.DidNotReceiveWithAnyArgs().InstallAsync(default!, default!, default);
    }

    [Test]
    public async Task No_answer_changes_nothing_and_wakes_nothing()
    {
        _client.ListInstalledAsync(default!, default).ReturnsForAnyArgs((IReadOnlySet<string>?)null);

        await _inventory.RefreshAsync(CancellationToken.None);

        (await Woken()).ShouldBeFalse();
    }

    private async Task<bool> Woken()
    {
        using var limit = new CancellationTokenSource(NoWake);
        try
        {
            await _trigger.WaitAsync(limit.Token);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private void Listed(params string[] ids) =>
        _client.ListInstalledAsync(default!, default).ReturnsForAnyArgs((IReadOnlySet<string>?)ids.ToHashSet(StringComparer.Ordinal));
}
