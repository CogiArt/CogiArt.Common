// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using CogiArt.Common.Api.AppLink.Linked;
using CogiArt.Common.Api.AppLink.Source;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>The enums of the link's answers are text, whatever JSON converters the app registers.</summary>
[TestFixture]
public class AppLinkEnumTextTests
{
    private static readonly JsonSerializerOptions AppWithoutConverter = new(JsonSerializerDefaults.Web);

    [Test]
    public void State_problem_and_entry_kind_of_the_linked_answers_are_text()
    {
        var notes = new AppLinkNotes { Providers = [new AppLinkEntry("p", "P", AppLinkEntryKind.AwaitsConfirmation, null)] };
        var status = new AppLinkStatus(AppLinkLinkState.Active, null, null, null, null, AppLinkProblem.ReconnectNeeded, notes);

        var json = JsonSerializer.Serialize(status, AppWithoutConverter);

        json.ShouldContain("\"state\":\"Active\"");
        json.ShouldContain("\"problem\":\"ReconnectNeeded\"");
        json.ShouldContain("\"kind\":\"AwaitsConfirmation\"");
    }

    [Test]
    public void The_state_of_a_connected_app_is_text()
    {
        var list = new AppLinkClientList(
            false, false, [new AppLinkClientSummary(Guid.Empty, "a", AppLinkClientState.Revoked, default, null, null, null, true, [])], []);

        JsonSerializer.Serialize(list, AppWithoutConverter).ShouldContain("\"state\":\"Revoked\"");
    }
}
