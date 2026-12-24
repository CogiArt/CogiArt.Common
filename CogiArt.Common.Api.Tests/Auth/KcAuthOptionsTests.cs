// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>
/// The Auth area is off by default and, when on, names no app: the app gives the Data Protection purpose of the authenticator secret and
/// the issuer the authenticator app shows; the scheme, cookie and claim names have neutral defaults the app may replace. A setup code
/// needs an absolute file. The switch is honoured only inside the <c>AddCogiArtCommon</c> callback. The session cookie joins the Origin
/// rule's cookie list when the app declared one (an empty list keeps "every cookie counts").
/// </summary>
[TestFixture]
public class KcAuthOptionsTests
{
    internal const string TestPurpose = "CogiArt.Common.Tests.Auth.v1";
    internal const string TestIssuer = "Test App";

    [Test]
    public void The_area_is_off_by_default_with_neutral_names()
    {
        var options = new KcAuthOptions();

        options.Enabled.ShouldBeFalse();
        options.SchemeName.ShouldBe("CogiArtCommonOwner");
        options.CookieName.ShouldBe("owner_session");
        options.SessionClaimType.ShouldBe("kc:sid");
        options.SetupPagePath.ShouldBe("/setup");
        options.RequireSetupCode.ShouldBeFalse();
        options.AllowPasswordOnlyInServerMode.ShouldBeFalse();
        options.FreshSignInForMcpTokens.ShouldBeTrue();
        options.SecretPurpose.ShouldBeEmpty();
        options.TotpIssuer.ShouldBeEmpty();
        options.StrikeBudgetPerLock.ShouldBe(10);
        options.KnownAddressDays.ShouldBe(30);
    }

    [Test]
    public void A_zero_strike_budget_or_known_address_time_stops_the_start()
    {
        StartFails(options => options.StrikeBudgetPerLock = 0).ShouldContain(KcAuthOptions.InvalidNumberMessage);
        StartFails(options => options.KnownAddressDays = 0).ShouldContain(KcAuthOptions.InvalidNumberMessage);
    }

    [Test]
    public void A_valid_configuration_starts() => Value(_ => { }).Auth.Enabled.ShouldBeTrue();

    [Test]
    public void Off_with_nothing_named_starts() => Value(_ => { }, enabled: false).Auth.Enabled.ShouldBeFalse();

    [Test]
    public void A_missing_secret_purpose_stops_the_start() =>
        StartFails(options => options.SecretPurpose = " ").ShouldContain(KcAuthOptions.MissingSecretPurposeMessage);

    [TestCase("")]
    [TestCase("Issuer:with colon")]
    public void A_malformed_issuer_stops_the_start(string issuer) =>
        StartFails(options => options.TotpIssuer = issuer).ShouldContain(KcAuthOptions.InvalidIssuerMessage);

    [TestCase("")]
    [TestCase("__Host-session")]
    [TestCase("my session")]
    public void A_malformed_cookie_name_stops_the_start(string name) =>
        StartFails(options => options.CookieName = name).ShouldContain(KcAuthOptions.InvalidNameMessage);

    [Test]
    public void A_blank_scheme_or_claim_stops_the_start()
    {
        StartFails(options => options.SchemeName = "").ShouldContain(KcAuthOptions.InvalidNameMessage);
        StartFails(options => options.SessionClaimType = " ").ShouldContain(KcAuthOptions.InvalidNameMessage);
    }

    [TestCase("setup")]
    [TestCase("")]
    public void A_setup_page_path_must_be_absolute(string path) =>
        StartFails(options => options.SetupPagePath = path).ShouldContain(KcAuthOptions.InvalidSetupPagePathMessage);

    [Test]
    public void A_required_setup_code_needs_an_absolute_file()
    {
        StartFails(options => options.RequireSetupCode = true).ShouldContain(KcAuthOptions.SetupCodeFileMessage);
        StartFails(options =>
        {
            options.RequireSetupCode = true;
            options.SetupCodeFile = "setup-code.txt";
        }).ShouldContain(KcAuthOptions.SetupCodeFileMessage);
        Value(options =>
        {
            options.RequireSetupCode = true;
            options.SetupCodeFile = Path.Combine(Path.GetTempPath(), "kc-setup-code.txt");
        }).Auth.RequireSetupCode.ShouldBeTrue();
    }

    [Test]
    public void Switching_the_area_on_outside_the_callback_stops_the_start()
    {
        using var services = Services(_ => { }, enabled: false)
            .Configure<CogiArtCommonOptions>(options =>
            {
                options.Auth.Enabled = true;
                Valid(options.Auth);
            })
            .BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value)
            .Message.ShouldContain(KcAuthOptions.EnabledOutsideCallbackMessage);
    }

    [Test]
    public void The_session_cookie_joins_a_declared_cookie_list_once()
    {
        var options = Value(_ => { }, hosting: hosting => hosting.OriginRuleCookieNames = ["app_antiforgery"]);

        options.Hosting.OriginRuleCookieNames.ShouldBe(["app_antiforgery", "owner_session"]);
        Value(_ => { }, hosting: hosting => hosting.OriginRuleCookieNames = ["owner_session"]).Hosting.OriginRuleCookieNames
            .ShouldBe(["owner_session"]);
    }

    [Test]
    public void An_empty_cookie_list_stays_empty_so_every_cookie_keeps_counting() =>
        Value(_ => { }).Hosting.OriginRuleCookieNames.ShouldBeEmpty();

    [Test]
    public void With_the_area_off_the_cookie_list_is_untouched() =>
        Value(_ => { }, enabled: false, hosting: hosting => hosting.OriginRuleCookieNames = ["app_session"]).Hosting.OriginRuleCookieNames
            .ShouldBe(["app_session"]);

    [Test]
    public void The_own_proof_without_the_auth_area_is_refused_at_start()
    {
        using var services = Services(options => options.OwnProofPerAction = true, enabled: false).BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value)
            .Message.ShouldContain(KcAuthOptions.OwnProofWithoutAuthMessage);
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public void The_proof_for_linked_apps_needs_the_own_proof_and_a_source(bool ownProof, bool source)
    {
        var collection = new ServiceCollection();
        collection.AddLogging().AddDataProtection();
        collection.AddSingleton<CogiArt.Common.Api.AppLink.ISharedAiProviderReader>(new AppLink.FakeSharedProviders());
        collection.AddSingleton<CogiArt.Common.Api.AppLink.IAppLinkEvents>(new AppLink.FakeAppLinkEvents());
        collection.AddCogiArtCommon<AuthOnlyTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Auth.Enabled = true;
            Valid(options.Auth);
            options.Auth.OwnProofPerAction = ownProof;
            options.AppLink.SourceEnabled = source;
            AppLink.AppLinkSourceHost.Valid(options.AppLink);
            options.AppLink.FreshProofEnabled = true;
        });
        using var services = collection.BuildServiceProvider();

        Should.Throw<OptionsValidationException>(() => services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value)
            .Message.ShouldBe(CogiArt.Common.Api.AppLink.KcAppLinkOptions.FreshProofWithoutOwnProofMessage);
    }

    internal static void Valid(KcAuthOptions options)
    {
        options.SecretPurpose = TestPurpose;
        options.TotpIssuer = TestIssuer;
    }

    private static string StartFails(Action<KcAuthOptions> configure) =>
        Should.Throw<OptionsValidationException>(() => Value(configure)).Message;

    private static CogiArtCommonOptions Value(Action<KcAuthOptions> configure, bool enabled = true, Action<KcHostingOptions>? hosting = null)
    {
        using var services = Services(configure, enabled, hosting).BuildServiceProvider();
        return services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
    }

    private static IServiceCollection Services(Action<KcAuthOptions> configure, bool enabled, Action<KcHostingOptions>? hosting = null) =>
        new ServiceCollection()
            .AddLogging()
            .AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider())
            .AddCogiArtCommon<AuthTestDbContext>(options =>
            {
                options.Auth.Enabled = enabled;
                if (enabled)
                {
                    Valid(options.Auth);
                }

                hosting?.Invoke(options.Hosting);
                configure(options.Auth);
            });
}
