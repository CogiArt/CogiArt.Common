// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Auth.SignInLog;
using CogiArt.Common.Api.Core;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace CogiArt.Common.Api.Tests.Auth;

/// <summary>Every agreement to a cloud service is one row of the sign-in log.</summary>
[TestFixture]
public class CloudConsentLogTests
{
    [TestCase(true, 1)]
    [TestCase(false, 0)]
    public async Task An_agreement_is_written_once_where_there_is_a_log(bool auth, int rows)
    {
        var repository = Substitute.For<ISignInEventRepository>();
        var options = new CogiArtCommonOptions();
        options.Auth.Enabled = auth;
        var http = new DefaultHttpContext
        {
            RequestServices = new ServiceCollection()
                .AddSingleton(Options.Create(options))
                .AddSingleton(new SignInEventRecorder(repository, TimeProvider.System, NullLogger<SignInEventRecorder>.Instance))
                .BuildServiceProvider(),
        };

        await CloudConsentLog.RecordAsync(http);

        await repository.Received(rows).AddAsync(Arg.Is<SignInEvent>(entry => entry.Kind == SignInEventKind.CloudConsentGiven));
    }
}
