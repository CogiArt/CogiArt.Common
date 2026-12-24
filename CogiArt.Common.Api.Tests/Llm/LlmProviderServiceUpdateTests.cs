// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm;
using CogiArt.Common.Api.Llm.Audit;
using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Common.Api.Llm.Secrets;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Tests.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Llm;

/// <summary>
/// Changing a stored provider (ported from the app's update handler tests): key, endpoint, switch and the fields left out; the service
/// reports an endpoint on another scheme, host or port and leaves the audit to the endpoint.
/// </summary>
[TestFixture]
public class LlmProviderServiceUpdateTests
{
    private const string ApiKey = "llm-test-key";
    private const string NewApiKey = "llm-new-key";
    private const string StoredBaseUrl = "https://api.deepseek.com/v1/";
    private const string HomeNetworkUrl = "http://192.168.1.20:11434/v1/";
    private const char WidestSecretCharacter = '€';

    private ILlmSettingsRepository _repository = null!;
    private ISecretProtector _protector = null!;
    private LlmProviderSetting _provider = null!;
    private ILlmProviderRest _rest = null!;
    private LlmProviderService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _rest = Substitute.For<ILlmProviderRest>();
        _repository = Substitute.For<ILlmSettingsRepository>();
        _protector = LlmFactoryBuilder.Protector();
        _provider = new LlmProviderSetting
        {
            Id = Guid.NewGuid(), ProviderId = LlmProviderIds.DeepSeek, ProviderName = "DeepSeek",
            BaseUrl = StoredBaseUrl, RequiresApiKey = true,
        };
        _repository.FindProviderAsync(LlmProviderIds.DeepSeek, Arg.Any<CancellationToken>()).Returns(_provider);
        _service = Service(allowKeyOverPlainHttp: false);
    }

    [Test]
    public async Task Only_an_endpoint_on_another_host_is_reported_as_changed()
    {
        var same = await _service.UpdateAsync(
            LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = StoredBaseUrl, IsEnabled = true }, CancellationToken.None);
        var moved = await _service.UpdateAsync(
            LlmProviderIds.DeepSeek,
            new LlmProviderUpdateInput { BaseUrl = "https://llm.example.net/v1/", ApiKey = NewApiKey, IsEnabled = true },
            CancellationToken.None);

        same.ShouldBe(new LlmProviderWriteOutcome<UpdateLlmProviderResult>(UpdateLlmProviderResult.Updated, false));
        moved.ShouldBe(new LlmProviderWriteOutcome<UpdateLlmProviderResult>(UpdateLlmProviderResult.Updated, true));
    }

    [Test]
    public async Task A_new_address_set_by_the_owner_ends_a_rest()
    {
        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "https://own.example.com/v1/", ApiKey = NewApiKey, IsEnabled = true });

        await _rest.Received(1).ForgetAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Deleting_a_provider_ends_its_rest_and_a_refused_delete_does_not()
    {
        _repository.RemoveProviderAsync("gone", Arg.Any<CancellationToken>()).Returns(DeleteLlmProviderResult.Deleted);
        _repository.RemoveProviderAsync("kept", Arg.Any<CancellationToken>()).Returns(DeleteLlmProviderResult.HoldsDefaultModel);

        await _service.DeleteAsync("gone", CancellationToken.None);
        await _service.DeleteAsync("kept", CancellationToken.None);

        await _rest.Received(1).ForgetAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>());
        await _rest.Received(1).ForgetAsync(Arg.Is<IEnumerable<string>>(ids => ids.Single() == "gone"), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_refused_change_reports_no_endpoint_change()
    {
        var refused = await _service.UpdateAsync(
            LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "http://llm.example.org/v1/", ApiKey = NewApiKey, IsEnabled = true },
            CancellationToken.None);

        refused.ShouldBe(new LlmProviderWriteOutcome<UpdateLlmProviderResult>(UpdateLlmProviderResult.InvalidBaseUrl, false));
    }

    [Test]
    public async Task The_service_reports_an_endpoint_change_and_never_calls_an_audit_itself()
    {
        var audit = Substitute.For<ILlmProviderChangeAudit>();
        await using var services = new ServiceCollection()
            .AddSingleton(_repository)
            .AddSingleton(_protector)
            .AddSingleton(audit)
            .AddSingleton(Options.Create(LlmFactoryBuilder.Options()))
            .AddSingleton<LlmEndpointPolicy>()
            .AddLogging()
            .AddSingleton<UnreadableKeyLog>()
            .AddScoped<LlmModelUsability>()
            .AddSingleton<ILlmProviderRest, NoLlmProviderRest>()
            .AddScoped<LlmProviderService>()
            .BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();

        var outcome = await scope.ServiceProvider.GetRequiredService<LlmProviderService>().UpdateAsync(
            LlmProviderIds.DeepSeek,
            new LlmProviderUpdateInput { BaseUrl = "https://llm.example.net/v1/", ApiKey = NewApiKey, IsEnabled = true },
            CancellationToken.None);

        outcome.EndpointChanged.ShouldBeTrue();
        audit.ReceivedCalls().ShouldBeEmpty();
    }

    [Test]
    public async Task By_default_a_key_over_plain_http_to_a_lan_gateway_is_refused()
    {
        var result = await Update(
            LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = HomeNetworkUrl, ApiKey = NewApiKey, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.InvalidBaseUrl);
        _provider.BaseUrl.ShouldBe(StoredBaseUrl);
    }

    [Test]
    public async Task With_AllowKeyOverPlainHttp_a_keyed_lan_gateway_over_plain_http_is_stored_with_its_key()
    {
        _service = Service(allowKeyOverPlainHttp: true);

        var result = await Update(
            LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = HomeNetworkUrl, ApiKey = NewApiKey, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe(HomeNetworkUrl);
        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(NewApiKey);
    }

    [Test]
    public async Task The_key_is_stored_encrypted_and_round_trips()
    {
        var updated = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = ApiKey, IsEnabled = true });

        updated.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.IsEnabled.ShouldBeTrue();
        _provider.ProtectedApiKey.ShouldNotBeNull();
        _provider.ProtectedApiKey.ShouldNotContain(ApiKey);
        _protector.Unprotect(_provider.ProtectedApiKey).ShouldBe(ApiKey);
        await _repository.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_key_sent_for_a_provider_that_needs_none_is_not_stored()
    {
        _provider.RequiresApiKey = false;

        var updated = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = ApiKey, IsEnabled = true });

        updated.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.ProtectedApiKey.ShouldBeNull();
        _provider.RequiresApiKey.ShouldBeFalse();
    }

    [Test]
    public async Task Without_a_new_key_the_stored_key_and_endpoint_stay()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { IsEnabled = false });

        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(ApiKey);
        _provider.BaseUrl.ShouldBe(StoredBaseUrl);
        _provider.IsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task Clearing_removes_the_key()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ClearApiKey = true, IsEnabled = true });

        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task An_unknown_provider_is_reported_and_nothing_is_saved()
    {
        var updated = await Update("nonexistent", new LlmProviderUpdateInput { ApiKey = ApiKey, IsEnabled = true });

        updated.ShouldBe(UpdateLlmProviderResult.UnknownProvider);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [TestCase("ftp://llm.example.org/v1/")]
    [TestCase("http://llm.example.org/v1/")]
    [TestCase("https://user:pass@llm.example.org/v1/")]
    [TestCase("/relative/v1/")]
    public async Task A_base_url_the_rule_refuses_is_reported_and_nothing_changes_or_is_saved(string baseUrl)
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var result = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = baseUrl, ApiKey = NewApiKey, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.InvalidBaseUrl);
        _provider.BaseUrl.ShouldBe(StoredBaseUrl);
        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(ApiKey);
        _provider.IsEnabled.ShouldBeFalse();
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_stored_url_the_rule_refuses_is_reported_when_the_request_does_not_replace_it()
    {
        _provider.BaseUrl = "http://llm.example.org/v1/";

        var result = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = ApiKey, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.InvalidBaseUrl);
        _provider.ProtectedApiKey.ShouldBeNull();
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_stored_bad_url_is_repaired_by_a_request_that_brings_a_valid_one()
    {
        _provider.BaseUrl = "ftp://llm.example.org/v1/";

        var result = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "  https://llm.example.org/v1/  ", IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe("https://llm.example.org/v1/");
    }

    [Test]
    public async Task A_key_free_provider_may_use_plain_http_to_another_machine_while_it_has_no_key()
    {
        _provider.RequiresApiKey = false;

        var result = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = HomeNetworkUrl, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe(HomeNetworkUrl);
    }

    [Test]
    public async Task A_key_sent_with_plain_http_to_another_machine_for_a_key_free_provider_is_dropped_and_never_stored()
    {
        _provider.RequiresApiKey = false;

        var result = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = HomeNetworkUrl, ApiKey = ApiKey, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe(HomeNetworkUrl);
        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task A_stored_key_of_a_key_free_provider_is_deleted_by_any_change_so_plain_http_stays_valid()
    {
        _provider.RequiresApiKey = false;
        _provider.BaseUrl = HomeNetworkUrl;
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var changed = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { IsEnabled = true });

        changed.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.ProtectedApiKey.ShouldBeNull();
        _provider.BaseUrl.ShouldBe(HomeNetworkUrl);
    }

    [Test]
    public async Task A_stored_key_is_cleared_when_the_endpoint_moves_to_plain_http_on_another_machine()
    {
        _provider.RequiresApiKey = false;
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var result = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = HomeNetworkUrl, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe(HomeNetworkUrl);
        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [TestCase("https://llm.example.org/v1/")]
    [TestCase("http://localhost:11434/v1/")]
    [TestCase("https://api.deepseek.com:8443/v1/")]
    public async Task Moving_to_another_host_scheme_or_port_clears_the_stored_key_unless_a_key_comes_with_it(string baseUrl)
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var cleared = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = baseUrl, IsEnabled = true });

        cleared.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe(baseUrl);
        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task Changing_only_the_scheme_of_the_same_host_clears_the_stored_key()
    {
        _provider.BaseUrl = "http://localhost:11434/v1/";
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "https://localhost:11434/v1/", IsEnabled = true });

        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task A_key_in_the_same_request_replaces_the_cleared_key_when_the_host_changes()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var result = await Update(LlmProviderIds.DeepSeek,
                new LlmProviderUpdateInput { BaseUrl = "https://llm.example.org/v1/", ApiKey = NewApiKey, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(NewApiKey);
    }

    [TestCase("https://api.deepseek.com/v2/other")]
    [TestCase("HTTPS://API.DEEPSEEK.COM/v1/")]
    [TestCase("https://api.deepseek.com:443/v1/")]
    public async Task Changing_only_the_path_keeps_the_stored_key(string baseUrl)
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = baseUrl, IsEnabled = true });

        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(ApiKey);
    }

    [Test]
    public async Task A_first_endpoint_for_a_provider_without_one_clears_the_stored_key()
    {
        _provider.BaseUrl = null;
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "https://llm.example.org/v1/", IsEnabled = true });

        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task The_stored_key_is_kept_when_no_endpoint_is_sent()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "  ", IsEnabled = true });

        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(ApiKey);
    }


    [Test]
    public async Task Plain_http_to_this_machine_is_accepted_with_a_key()
    {
        var result = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "http://localhost:11434/v1/", ApiKey = ApiKey, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.BaseUrl.ShouldBe("http://localhost:11434/v1/");
    }

    [Test]
    public async Task Name_key_requirement_version_and_priority_are_stored_when_sent()
    {
        var result = await Update(LlmProviderIds.DeepSeek,
                new LlmProviderUpdateInput
                {
                    ProviderName = " Deep\u202eSeek\u0007 ", RequiresApiKey = false, ApiVersion = "v2", Priority = 3, IsEnabled = true,
                });

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        (_provider.ProviderName, _provider.RequiresApiKey, _provider.ApiVersion, _provider.Priority)
            .ShouldBe(("DeepSeek", false, "v2", 3));
    }

    [Test]
    public async Task Name_key_requirement_version_and_priority_stay_when_not_sent()
    {
        _provider.ApiVersion = "v1";
        _provider.Priority = 9;

        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { IsEnabled = true });

        (_provider.ProviderName, _provider.RequiresApiKey, _provider.ApiVersion, _provider.Priority)
            .ShouldBe(("DeepSeek", true, "v1", 9));
    }

    [Test]
    public async Task Setting_the_key_requirement_to_false_deletes_the_stored_key_and_stores_no_new_one()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var cleared = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { RequiresApiKey = false, IsEnabled = true });
        var notStored = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { RequiresApiKey = false, ApiKey = NewApiKey, IsEnabled = true });

        (cleared, notStored).ShouldBe((UpdateLlmProviderResult.Updated, UpdateLlmProviderResult.Updated));
        _provider.ProtectedApiKey.ShouldBeNull();
    }

    [Test]
    public async Task Turning_the_key_requirement_off_allows_plain_http_in_the_home_network_because_the_key_goes()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);

        var result = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { RequiresApiKey = false, BaseUrl = HomeNetworkUrl, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        (_provider.BaseUrl, _provider.ProtectedApiKey).ShouldBe((HomeNetworkUrl, (string?)null));
    }

    [TestCase("https://llm.example.org/v1/?key=abc")]
    [TestCase("https://llm.example.org/v1/#part")]
    public async Task A_sent_endpoint_with_a_query_or_fragment_is_refused(string baseUrl)
    {
        var result = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = baseUrl, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.InvalidBaseUrl);
        _provider.BaseUrl.ShouldBe(StoredBaseUrl);
    }

    [Test]
    public async Task A_sent_endpoint_is_stored_with_a_trailing_slash()
    {
        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { BaseUrl = "https://api.deepseek.com/v2", IsEnabled = true });

        _provider.BaseUrl.ShouldBe("https://api.deepseek.com/v2/");
    }

    [Test]
    public async Task An_empty_api_version_clears_the_stored_one()
    {
        _provider.ApiVersion = "v1";

        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiVersion = string.Empty, IsEnabled = true });

        _provider.ApiVersion.ShouldBeNull();
    }

    [Test]
    public async Task A_name_that_is_empty_after_cleaning_is_refused_and_nothing_is_saved()
    {
        var result = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ProviderName = "\u202e\u200b", Priority = 3, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.InvalidProviderName);
        (_provider.ProviderName, _provider.Priority).ShouldBe(("DeepSeek", 0));
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Requiring_a_key_on_plain_http_to_another_machine_is_refused_by_the_endpoint_rule()
    {
        _provider.RequiresApiKey = false;
        _provider.BaseUrl = HomeNetworkUrl;

        var result = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { RequiresApiKey = true, IsEnabled = true });

        result.ShouldBe(UpdateLlmProviderResult.InvalidBaseUrl);
        _provider.RequiresApiKey.ShouldBeFalse();
    }

    [Test]
    public async Task Saving_a_new_key_switches_the_provider_on_also_when_it_was_switched_off_by_hand()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);
        _provider.IsEnabled = false;

        var result = await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = NewApiKey, IsEnabled = false });

        result.ShouldBe(UpdateLlmProviderResult.Updated);
        _provider.IsEnabled.ShouldBeTrue();
        _protector.Unprotect(_provider.ProtectedApiKey!).ShouldBe(NewApiKey);
    }

    [Test]
    public async Task Saving_without_a_new_key_keeps_a_provider_switched_off()
    {
        _provider.ProtectedApiKey = _protector.Protect(ApiKey);
        _provider.IsEnabled = false;

        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ProviderName = "DeepSeek EU", ApiKey = "   ", IsEnabled = false });

        _provider.IsEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task A_key_that_is_not_stored_does_not_switch_the_provider_on()
    {
        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = NewApiKey, ClearApiKey = true, IsEnabled = false });
        _provider.IsEnabled.ShouldBeFalse();

        await Update(LlmProviderIds.DeepSeek, new LlmProviderUpdateInput { ApiKey = NewApiKey, RequiresApiKey = false, IsEnabled = false });
        _provider.IsEnabled.ShouldBeFalse();
    }

    [Test]
    public void The_longest_accepted_secret_still_fits_the_column_once_encrypted()
    {
        var longest = new string(WidestSecretCharacter, LlmFieldLimits.SecretInputLength);

        _protector.Protect(longest).Length.ShouldBeLessThanOrEqualTo(LlmFieldLimits.SecretLength);
    }

    private async Task<UpdateLlmProviderResult> Update(string providerId, LlmProviderUpdateInput input) =>
        (await _service.UpdateAsync(providerId, input, CancellationToken.None)).Result;

    private LlmProviderService Service(bool allowKeyOverPlainHttp)
    {
        var options = LlmFactoryBuilder.Options();
        options.Llm.AllowKeyOverPlainHttp = allowKeyOverPlainHttp;
        var policy = new LlmEndpointPolicy(Options.Create(options));
        return new LlmProviderService(
            _repository, _protector, policy,
            new LlmModelUsability(policy, _protector, new UnreadableKeyLog(), Microsoft.Extensions.Logging.Abstractions.NullLogger<LlmModelUsability>.Instance), _rest);
    }
}
