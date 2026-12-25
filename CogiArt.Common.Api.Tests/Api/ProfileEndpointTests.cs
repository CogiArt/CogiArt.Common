// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.AspNetCore.Routing;
using CogiArt.Common.Api.Hosting;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CogiArt.Common.Api.AppLink;
using CogiArt.Common.Api.AppLink.Sections;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Profile;
using CogiArt.Common.Api.Tests.AppLink;
using CogiArt.Common.Api.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Api;

[TestFixture]
[NonParallelizable]
public class ProfileEndpointTests
{
    private const string Profile = "/api/profile";
    private const string Name = Profile + "/name";
    private const string Picture = Profile + "/picture";

    private WebApplication _app = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddDbContext<ProfileTestDbContext>(
            options => options.UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention());
        builder.Services.AddCogiArtCommon<ProfileTestDbContext>(options =>
        {
            options.Speech.Enabled = false;
            options.Profile.Enabled = true;
        });
        _app = builder.Build();
        _app.MapCogiArtCommonProfile((_, _) => { });
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    [TearDown]
    public async Task TearDown()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Test]
    public void Every_writing_route_states_its_kind() =>
        KcWriteKinds.Unclassified(_app.Services.GetRequiredService<EndpointDataSource>().Endpoints).ShouldBeEmpty();

    [Test]
    public void The_table_has_a_name_that_no_app_uses_for_its_own()
    {
        using var context = new ProfileTestDbContext(
            new DbContextOptionsBuilder<ProfileTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).Options);

        context.Model.FindEntityType(typeof(OwnerProfile))!.GetTableName().ShouldBe("owner_profile_setting");
    }

    [Test]
    public async Task Name_and_picture_are_stored_and_handed_to_linked_apps()
    {
        var picture = TestPictures.Jpeg();
        (await _client.PutAsJsonAsync(Name, new { name = " Alex Example " })).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await PutPictureAsync(picture, "image/jpeg")).ShouldBe(HttpStatusCode.NoContent);

        (await _client.GetFromJsonAsync<ProfileSummary>(Profile)).ShouldBe(new ProfileSummary("Alex Example", true));
        using (var fetched = await _client.GetAsync(Picture))
        {
            fetched.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
        }

        (await _client.GetByteArrayAsync(Picture)).ShouldBe(picture);
        using var scope = _app.Services.CreateScope();
        var shared = await scope.ServiceProvider.GetRequiredService<ISharedProfileReader>().ReadAsync(CancellationToken.None);
        shared.Name.ShouldBe("Alex Example");
        shared.Picture.ShouldBe(picture);

        (await _client.DeleteAsync(Picture)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await _client.GetFromJsonAsync<ProfileSummary>(Profile)).ShouldBe(new ProfileSummary("Alex Example", false));
        (await _client.GetAsync(Picture)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_picture_that_is_no_acceptable_jpeg_is_refused()
    {
        (await PutPictureAsync([1, 2, 3, 4], "image/jpeg")).ShouldBe(HttpStatusCode.BadRequest);
        (await PutPictureAsync(TestPictures.Jpeg(), "image/svg+xml")).ShouldBe(HttpStatusCode.UnsupportedMediaType);
        (await PutPictureAsync(new byte[SharedPictureRules.MaxBytes + 1], "image/jpeg")).ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await _client.GetFromJsonAsync<ProfileSummary>(Profile)).ShouldBe(new ProfileSummary(string.Empty, false));
    }

    private async Task<HttpStatusCode> PutPictureAsync(byte[] content, string type)
    {
        using var body = new ByteArrayContent(content);
        body.Headers.ContentType = new MediaTypeHeaderValue(type);
        using var answer = await _client.PutAsync(Picture, body);
        return answer.StatusCode;
    }
}
