// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.SignIn.Linked;
using CogiArt.Common.Api.AppLink.Source;
using CogiArt.Common.Api.Auth.Accounts;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Auth.Passkeys;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Auth.Sessions;
using CogiArt.Common.Api.Auth.Throttle;
using CogiArt.Common.Api.Devices.Store;
using CogiArt.Common.Api.Llm.Settings;
using CogiArt.Common.Api.Llm.Tasks;
using CogiArt.Common.Api.Mcp.Tokens;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Common.Api.Profile;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Common.Api.Tests.Integration;

/// <summary>
/// The way back from the house takes the ways in and nothing the owner made: nothing but the listed tables may lose a row, and
/// nothing else hangs on the owner row.
/// </summary>
[TestFixture]
[NonParallelizable]
public class OwnerWayBackTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

    private static readonly string[] MayLoseRows =
    [
        "owner_account", "owner_recovery_code", "owner_passkey", "owner_session", "auth_throttle", "mcp_access_token", "paired_device",
        "app_sign_in_session", "app_link_source", "app_link_shared_section", "app_link_client",
    ];

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TestCase(true)]
    [TestCase(false)]
    public async Task Exactly_the_ways_in_lose_rows_also_for_an_owner_with_a_password_and_no_mark(bool marked)
    {
        await using (var context = Context())
        {
            var shared = Provider("shared", isShared: true);
            var model = Model("shared", "inherited");
            context.AddRange(shared, Provider("own", isShared: false), model, Model("own", "mine"));
            context.Add(new LlmTaskModel { TaskKey = "correction", ModelSettingId = model.Id });
            context.Add(new OwnerAccount
            {
                Id = SingleOwnerId.OwnerId, SignInAtHouse = marked, PasswordHash = marked ? string.Empty : "hash", CreatedUtc = Now,
                PasswordChangedUtc = Now,
            });
            context.Add(new AppLinkSource
            {
                Id = AppLinkSource.SingleId, LinkId = Guid.NewGuid(), SourceAddress = "https://source.example.com/",
                SourceName = "Source", ProtectedToken = "token", ProtectedLinkKey = "key", State = AppLinkLinkState.Active,
            });
            context.Add(new AppLinkClient
            {
                Id = Guid.NewGuid(), State = AppLinkClientState.Active, CreatedUtc = Now, AllowedSections = "ai-providers",
                ProtectedLinkKey = "key", TokenHash = new string('a', 64),
            });
            await context.SaveChangesAsync();
            SeedWaysInAndKeptHistory(context);
            await context.SaveChangesAsync();
        }

        var before = await CountAsync();
        await using (var context = Context())
        {
            await new OwnerReset<FullTestDbContext>(context).ReturnFromHouseAsync(Now);
        }

        var after = await CountAsync();
        before.Keys.Where(table => after[table] < before[table]).ShouldBe(MayLoseRows, ignoreOrder: true);
        await using var left = Context();
        (await left.Set<OwnerAccount>().AnyAsync()).ShouldBeFalse();
        (await left.Set<AppLinkSource>().AnyAsync()).ShouldBeFalse();
        (await left.Set<LlmProviderSetting>().CountAsync(provider => provider.ProtectedApiKey != null && !provider.IsShared)).ShouldBe(2);
        (await left.Set<LlmModelSetting>().CountAsync()).ShouldBe(2);
        (await left.Set<AppLinkClient>().SingleAsync()).State.ShouldBe(AppLinkClientState.Active);
    }

    // One row in every table that may lose rows, and in those of the history that must not.
    private static void SeedWaysInAndKeptHistory(FullTestDbContext context)
    {
        var session = new OwnerSession
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, TokenHash = new string('b', 64), CreatedUtc = Now,
            LastSeenUtc = Now, AuthenticatedUtc = Now, IdleExpiresUtc = Now.AddHours(1), AbsoluteExpiresUtc = Now.AddDays(1),
        };
        var connection = new McpClientConnection
        {
            Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Key = "other", Name = "Other", BaseUrl = "https://other.example.com/",
            TokenProtected = "token", DisplaySuffix = "1234", TokenSetUtc = Now, CreatedUtc = Now, UpdatedUtc = Now,
        };
        context.AddRange(
            session,
            new SignInDerivedSession
            {
                SessionId = session.Id, LinkId = Guid.NewGuid(), AttemptId = Guid.NewGuid(), Kind = SignInKind.Open,
                VerifierHash = "hash", ProtectedReference = "reference", ConfirmedUtc = Now, SourceEndsUtc = Now.AddDays(1),
            },
            new OwnerRecoveryCode { Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, CodeHash = "hash", CreatedUtc = Now },
            new OwnerPasskey
            {
                Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, CredentialId = [1], PublicKey = [1], UserHandle = [1], Name = "Laptop",
                CreatedUtc = Now,
            },
            new AuthThrottleEntry { Key = "sign-in", Failures = 1, WindowStartUtc = Now },
            Token('c', issuedFor: null), Token('d', issuedFor: "other"),
            new PairedDevice
            {
                Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Name = "Phone", TokenHash = new string('e', 64),
                DisplaySuffix = "1234", Scope = "voice", CreatedUtc = Now,
            },
            new DeviceEvent { Id = Guid.NewGuid(), OccurredUtc = Now, Kind = DeviceEventKind.CodeBurnt },
            new AppLinkSharedSection { Section = "ai-providers", State = AppLinkSharedSectionState.Held },
            connection,
            new McpClientTool
            {
                Id = Guid.NewGuid(), ConnectionId = connection.Id, Name = "tool", InputSchema = "{}", SeenFingerprint = "hash",
                FirstSeenUtc = Now, LastSeenUtc = Now,
            },
            new McpClientCall
            {
                OwnerId = SingleOwnerId.OwnerId, OccurredUtc = Now, ConnectionId = connection.Id, ConnectionName = "Other",
            },
            new AppLinkClient
            {
                Id = Guid.NewGuid(), State = AppLinkClientState.Waiting, CreatedUtc = Now, AllowedSections = "ai-providers",
                CodeHash = "hash", CodeExpiresUtc = Now.AddMinutes(5),
            },
            new OwnerProfile { Id = SingleOwnerId.OwnerId, Name = "Owner", UpdatedUtc = Now });
    }

    private static McpAccessToken Token(char hash, string? issuedFor) => new()
    {
        Id = Guid.NewGuid(), OwnerId = SingleOwnerId.OwnerId, Label = "token", TokenHash = new string(hash, 64), DisplaySuffix = "1234",
        IssuedFor = issuedFor, CreatedUtc = Now, ExpiresUtc = Now.AddDays(30),
    };

    [Test]
    public async Task Nothing_but_the_ways_in_hangs_on_the_owner_row()
    {
        await using var context = Context();
        var dependents = await context.Database.SqlQueryRaw<string>(
            """
            WITH RECURSIVE hanging(table_oid) AS (
                SELECT 'owner_account'::regclass::oid
                UNION
                SELECT c.conrelid FROM pg_constraint c JOIN hanging h ON c.confrelid = h.table_oid WHERE c.contype = 'f')
            SELECT table_oid::regclass::text AS "Value" FROM hanging
            """).ToListAsync();

        dependents.Except(MayLoseRows).ShouldBeEmpty();
    }

    private static async Task<Dictionary<string, long>> CountAsync()
    {
        await using var context = Context();
        var tables = await context.Database.SqlQueryRaw<string>(
            """SELECT tablename::text AS "Value" FROM pg_tables WHERE schemaname = 'public'""").ToListAsync();
        var counts = new Dictionary<string, long>();
        foreach (var table in tables)
        {
#pragma warning disable EF1002 // The name comes from the database's own catalogue.
            counts[table] = await context.Database.SqlQueryRaw<long>($"""SELECT count(*) AS "Value" FROM "{table}" """).SingleAsync();
#pragma warning restore EF1002
        }

        return counts;
    }

    private static FullTestDbContext Context() => new(
        new DbContextOptionsBuilder<FullTestDbContext>().UseNpgsql(TestDatabase.ConnectionString).UseSnakeCaseNamingConvention().Options);

    private static LlmProviderSetting Provider(string providerId, bool isShared) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ProviderName = providerId, BaseUrl = "https://models.example.com/v1/",
        RequiresApiKey = true, IsEnabled = true, ProtectedApiKey = "protected", IsShared = isShared,
    };

    private static LlmModelSetting Model(string providerId, string modelId) => new()
    {
        Id = Guid.NewGuid(), ProviderId = providerId, ModelId = modelId, ModelName = modelId, ApiModelId = modelId, IsEnabled = true,
    };
}
