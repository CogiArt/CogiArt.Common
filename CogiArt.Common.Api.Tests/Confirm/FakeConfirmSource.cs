// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Confirm;

namespace CogiArt.Common.Api.Tests.Confirm;

/// <summary>
/// One thing to confirm under <see cref="Reference"/>, which a test changes or settles.
/// </summary>
internal sealed class FakeConfirmSource : IKcConfirmSource
{
    internal const string Reference = "draft-1";

    internal KcConfirmation? Open { get; set; } = new("Send the draft?", "To: Alex\nHello", "1");

    internal KcConfirmResult Result { get; set; } = KcConfirmResult.Done;

    internal List<KcConfirmation> Confirmed { get; } = [];

    internal List<string> Asked { get; } = [];

    public Task<KcConfirmation?> FindAsync(string reference, CancellationToken cancellationToken)
    {
        Asked.Add(reference);
        return Task.FromResult(reference == Reference ? Open : null);
    }

    public Task<KcConfirmResult> ConfirmAsync(string reference, KcConfirmation shown, CancellationToken cancellationToken)
    {
        Confirmed.Add(shown);
        return Task.FromResult(Result);
    }
}
