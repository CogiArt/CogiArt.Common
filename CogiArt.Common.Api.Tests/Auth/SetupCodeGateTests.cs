// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Auth.Setup;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The one-time setup code, ported from the reference app's tests: an issued code is written to the file only (0600 outside Windows) and
/// accepted in any case and grouping; the log never holds it; six wrong codes block every check for fifteen minutes; retiring deletes the
/// file; a restart keeps a code younger than seven days and replaces an older one; without a required code nothing is issued or written.
/// </summary>
[TestFixture]
public class SetupCodeGateTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 18, 9, 0, 0, TimeSpan.Zero);
    private string _folder = null!;
    private string _file = null!;
    private ManualTimeProvider _time = null!;
    private LogCapture _log = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "kc-setup-" + Guid.NewGuid().ToString("N"));
        _file = Path.Combine(_folder, "setup-code.txt");
        _time = new ManualTimeProvider(Start);
        _log = new LogCapture();
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Test]
    public void An_issued_code_is_in_the_file_and_is_accepted_in_any_case_and_grouping()
    {
        var gate = Gate();

        gate.Issue();

        var shown = File.ReadAllText(_file).Trim();
        shown.Length.ShouldBe(19);
        gate.Verify(shown.ToLowerInvariant().Replace("-", " ")).Result.ShouldBe(SetupCodeCheck.Accepted);
        SetupCodeFile.ReadCode(_file).ShouldBe(shown);
        if (!OperatingSystem.IsWindows())
        {
            File.GetUnixFileMode(_file).ShouldBe(UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    [Test]
    public void The_log_never_holds_the_code()
    {
        var gate = Gate();
        gate.Issue();
        var code = File.ReadAllText(_file).Trim();
        gate.Verify("WRONG-CODE-0000-0000");

        _log.AllText.ShouldNotContain(text => text.Contains(code) || text.Contains(code.Replace("-", string.Empty)));
        _log.Messages.ShouldContain(message => message.Contains("--setup-link"));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("ABCD-EFGH")]
    public void A_missing_or_malformed_code_is_refused(string? candidate)
    {
        var gate = Gate();
        gate.Issue();

        gate.Verify(candidate).Result.ShouldBe(SetupCodeCheck.Refused);
    }

    [Test]
    public void Six_wrong_codes_block_every_check_for_fifteen_minutes()
    {
        var gate = Gate();
        gate.Issue();
        var code = File.ReadAllText(_file).Trim();
        for (var attempt = 0; attempt < 6; attempt++)
        {
            gate.Verify("AAAA-AAAA-AAAA-AAAA").Result.ShouldBe(SetupCodeCheck.Refused);
        }

        var blocked = gate.Verify(code);
        blocked.Result.ShouldBe(SetupCodeCheck.Blocked);
        blocked.RetryAfter.ShouldBe(TimeSpan.FromMinutes(15));
        _time.Advance(TimeSpan.FromMinutes(15));
        gate.Verify(code).Result.ShouldBe(SetupCodeCheck.Accepted);
    }

    [Test]
    public void Retiring_deletes_the_file_and_refuses_the_old_code()
    {
        var gate = Gate();
        gate.Issue();
        var code = File.ReadAllText(_file).Trim();

        gate.Retire();

        File.Exists(_file).ShouldBeFalse();
        gate.Verify(code).Result.ShouldBe(SetupCodeCheck.Refused);
    }

    [Test]
    public void A_new_gate_keeps_the_code_still_in_the_file_so_a_restart_keeps_the_setup_link()
    {
        Gate().Issue();
        var code = File.ReadAllText(_file).Trim();
        _time.Advance(TimeSpan.FromDays(6));

        var restarted = Gate();
        restarted.Issue();

        File.ReadAllText(_file).Trim().ShouldBe(code);
        restarted.Verify(code).Result.ShouldBe(SetupCodeCheck.Accepted);
    }

    [Test]
    public void A_code_eight_days_old_is_replaced_at_the_start_and_at_the_next_check()
    {
        var gate = Gate();
        gate.Issue();
        var code = File.ReadAllText(_file).Trim();
        _time.Advance(TimeSpan.FromDays(8));

        gate.Verify(code).Result.ShouldBe(SetupCodeCheck.Refused);
        var renewed = File.ReadAllText(_file).Trim();
        renewed.ShouldNotBe(code);
        gate.Verify(renewed).Result.ShouldBe(SetupCodeCheck.Accepted);
    }

    [Test]
    public void Without_a_required_code_nothing_is_issued_written_or_accepted()
    {
        var gate = Gate(required: false);

        gate.Issue();

        gate.IsRequired.ShouldBeFalse();
        File.Exists(_file).ShouldBeFalse();
        gate.Verify("AAAA-AAAA-AAAA-AAAA").Result.ShouldBe(SetupCodeCheck.Refused);
    }

    private SetupCodeGate Gate(bool required = true)
    {
        var options = new CogiArtCommonOptions();
        options.Auth.Enabled = true;
        options.Auth.RequireSetupCode = required;
        options.Auth.SetupCodeFile = _file;
        options.Hosting.Mode = KcHostingMode.Local;
        return new SetupCodeGate(Options.Create(options), _time, new CapturingLogger<SetupCodeGate>(_log));
    }
}