// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Text;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CogiArt.Common.Api.AppLink.Protocol;
using CogiArt.Common.Api.AppLink.SignIn;
using CogiArt.Common.Api.AppLink.Wire;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink.SignIn;

[TestFixture]
public class SignInAnswerTests
{
    private const string Nulls = "\"remainingSeconds\":null,\"secondsSinceSignOutEverywhere\":null";
    private const string EndedContent = "{\"state\":\"ended\",\"sessionReference\":null," + Nulls + "}";
    private const string AliveStatus =
        "{\"state\":\"alive\",\"sessionReference\":null,\"remainingSeconds\":120,\"secondsSinceSignOutEverywhere\":null}";

    private static readonly byte[] LinkKey = Base64Url.DecodeFromChars(SignInVectors.LinkKey);
    private static readonly byte[] Number = Base64Url.DecodeFromChars(SignInVectors.RequestNumber);
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);

    [Test]
    public void The_approval_of_the_vector_opens()
    {
        var result = Read(SignInAnswerPurpose.Approval, Collect(), SignInVectors.Approval);

        result.Kind.ShouldBe(SignInResultKind.Alive);
        result.SessionReference.ShouldBe(SignInVectors.Reference);
        result.Remaining.ShouldBe(Hour);
        result.SinceSignOutEverywhere.ShouldBeNull();
    }

    [Test]
    public void The_status_and_the_sign_off_of_the_vector_open()
    {
        var status = Read(SignInAnswerPurpose.Status, Session(), SignInVectors.Status);
        var signOff = Read(SignInAnswerPurpose.SignOff, Session(), SignInVectors.SignOff);

        status.Kind.ShouldBe(SignInResultKind.Alive);
        status.Remaining.ShouldBe(TimeSpan.FromSeconds(120));
        status.SinceSignOutEverywhere.ShouldBe(TimeSpan.FromSeconds(45));
        signOff.Kind.ShouldBe(SignInResultKind.Ended);
    }

    [TestCase(SignInResultKind.Alive)]
    [TestCase(SignInResultKind.Ended)]
    [TestCase(SignInResultKind.Revoked)]
    public void A_sealed_answer_reads_back(SignInResultKind kind)
    {
        var approval = kind switch
        {
            SignInResultKind.Alive => SignInResult.Alive(SignInVectors.Reference, Hour),
            SignInResultKind.Ended => SignInResult.Ended(),
            _ => SignInResult.Revoked(),
        };

        var read = Read(SignInAnswerPurpose.Approval, Collect(), Sealed(SignInAnswerPurpose.Approval, Collect(), approval));

        read.Kind.ShouldBe(kind);
        read.SessionReference.ShouldBe(approval.SessionReference);
        read.Remaining.ShouldBe(approval.Remaining);
    }

    [TestCase(SignInResultKind.Alive)]
    [TestCase(SignInResultKind.Ended)]
    [TestCase(SignInResultKind.Revoked)]
    public void A_status_can_carry_the_number_of_the_credentials(SignInResultKind kind)
    {
        const long version = (1L << 48) + 7;
        var context = new SignInAnswerContext(SignInVectors.LinkId, SignInKind.Open, Guid.Empty, null, Number);
        var plain = kind switch
        {
            SignInResultKind.Alive => SignInResult.Alive(),
            SignInResultKind.Ended => SignInResult.Ended(),
            _ => SignInResult.Revoked(),
        };

        var read = Read(SignInAnswerPurpose.Status, context, Sealed(SignInAnswerPurpose.Status, context, plain.WithCredentialVersion(version)));

        read.Kind.ShouldBe(kind);
        read.CredentialVersion.ShouldBe(version);
        Read(SignInAnswerPurpose.Status, context, Sealed(SignInAnswerPurpose.Status, context, plain)).CredentialVersion.ShouldBeNull();
    }

    [TestCase(null)]
    [TestCase(7L)]
    public void A_status_without_the_number_does_not_name_it_at_all(long? version)
    {
        var wire = JsonSerializer.Deserialize<AppLinkSealedResponse>(
            Sealed(SignInAnswerPurpose.Status, Session(), SignInResult.Ended().WithCredentialVersion(version)), AppLinkJson.Options)!;
        var plain = AppLinkCrypto.Open(
            Key(SignInProtocol.StatusLabel),
            new AppLinkSealed(
                Base64Url.DecodeFromChars(wire.Nonce), Base64Url.DecodeFromChars(wire.Cipher), Base64Url.DecodeFromChars(wire.Tag)),
            AssociatedData(Session()))!;

        using var content = JsonDocument.Parse(plain);

        string[] known = ["state", "sessionReference", "remainingSeconds", "secondsSinceSignOutEverywhere"];
        content.RootElement.EnumerateObject().Select(property => property.Name)
            .ShouldBe(version is null ? known : [.. known, "credentialVersion"]);
    }

    [Test]
    public void Only_a_status_carries_the_number_of_the_credentials()
    {
        Should.Throw<ArgumentException>(() => Sealed(
            SignInAnswerPurpose.Approval, Collect(), SignInResult.Alive(SignInVectors.Reference, Hour).WithCredentialVersion(7)));
        Should.Throw<ArgumentException>(() => Sealed(SignInAnswerPurpose.SignOff, Session(), SignInResult.Ended().WithCredentialVersion(7)));
    }

    [Test]
    public void A_status_without_a_session_reference_carries_only_the_sign_out()
    {
        var context = new SignInAnswerContext(SignInVectors.LinkId, SignInKind.Open, Guid.Empty, null, Number);
        var answer = SignInResult.Alive(sinceSignOutEverywhere: TimeSpan.FromSeconds(1.9));

        var read = Read(SignInAnswerPurpose.Status, context, Sealed(SignInAnswerPurpose.Status, context, answer));

        read.Kind.ShouldBe(SignInResultKind.Alive);
        read.Remaining.ShouldBeNull();
        read.SinceSignOutEverywhere.ShouldBe(TimeSpan.FromSeconds(1));
    }

    [Test]
    public void Never_signed_out_everywhere_is_not_zero_seconds()
    {
        var never = SignInResult.Alive(remaining: Hour);
        var justNow = SignInResult.Alive(remaining: Hour, sinceSignOutEverywhere: TimeSpan.Zero);

        Read(SignInAnswerPurpose.Status, Session(), Sealed(SignInAnswerPurpose.Status, Session(), never))
            .SinceSignOutEverywhere.ShouldBeNull();
        Read(SignInAnswerPurpose.Status, Session(), Sealed(SignInAnswerPurpose.Status, Session(), justNow))
            .SinceSignOutEverywhere.ShouldBe(TimeSpan.Zero);
    }

    [Test]
    public void The_approval_says_nothing_about_the_age_of_the_sign_in()
    {
        var body = Sealed(SignInAnswerPurpose.Approval, Collect(), SignInResult.Alive(SignInVectors.Reference, Hour));
        var wire = JsonSerializer.Deserialize<AppLinkSealedResponse>(body, AppLinkJson.Options)!;
        var plain = AppLinkCrypto.Open(
            Key(SignInProtocol.ApprovalLabel),
            new AppLinkSealed(
                Base64Url.DecodeFromChars(wire.Nonce), Base64Url.DecodeFromChars(wire.Cipher), Base64Url.DecodeFromChars(wire.Tag)),
            AssociatedData(Collect()))!;

        using var content = JsonDocument.Parse(plain);

        content.RootElement.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["state", "sessionReference", "remainingSeconds", "secondsSinceSignOutEverywhere"]);
    }

    [Test]
    public void Another_link_kind_attempt_reference_request_number_or_key_does_not_open()
    {
        var body = Sealed(SignInAnswerPurpose.Status, Session(), SignInResult.Alive(remaining: Hour));
        var otherKey = LinkKey.ToArray();
        otherKey[0] ^= 1;
        var older = Number.ToArray();
        older[0] ^= 1;
        SignInAnswerContext[] others =
        [
            new(Guid.NewGuid(), SignInKind.Open, SignInVectors.AttemptId, SignInVectors.Reference, Number),
            new(SignInVectors.LinkId, SignInKind.Confirm, SignInVectors.AttemptId, SignInVectors.Reference, Number),
            new(SignInVectors.LinkId, SignInKind.Open, Guid.NewGuid(), SignInVectors.Reference, Number),
            new(SignInVectors.LinkId, SignInKind.Open, SignInVectors.AttemptId, SignInSessionReference.Create(), Number),
            new(SignInVectors.LinkId, SignInKind.Open, SignInVectors.AttemptId, null, Number),
            new(SignInVectors.LinkId, SignInKind.Open, SignInVectors.AttemptId, SignInVectors.Reference, older),
        ];

        foreach (var other in others)
        {
            Read(SignInAnswerPurpose.Status, other, body).Kind.ShouldBe(SignInResultKind.Unreadable);
        }

        SignInAnswers.Read(SignInAnswerPurpose.Status, otherKey, Session(), Encoding.UTF8.GetBytes(body)).Kind.ShouldBe(SignInResultKind.Unreadable);
    }

    [Test]
    public void A_yes_for_opening_never_answers_a_confirmation_and_the_reverse()
    {
        foreach (var (sealedFor, askedFor) in new[] { (SignInKind.Open, SignInKind.Confirm), (SignInKind.Confirm, SignInKind.Open) })
        {
            var body = Sealed(
                SignInAnswerPurpose.Approval, Collect(sealedFor), SignInResult.Alive(SignInVectors.Reference, Hour));

            Read(SignInAnswerPurpose.Approval, Collect(askedFor), body).Kind.ShouldBe(SignInResultKind.Unreadable);
            Read(SignInAnswerPurpose.Approval, Collect(sealedFor), body).Kind.ShouldBe(SignInResultKind.Alive);
        }
    }

    [Test]
    public void The_labels_of_the_three_answers_are_not_interchangeable()
    {
        var labels = new (SignInAnswerPurpose Purpose, string Label)[]
        {
            (SignInAnswerPurpose.Approval, SignInProtocol.ApprovalLabel),
            (SignInAnswerPurpose.Status, SignInProtocol.StatusLabel),
            (SignInAnswerPurpose.SignOff, SignInProtocol.SignOffLabel),
        };

        foreach (var (purpose, context) in new[]
        {
            (SignInAnswerPurpose.Approval, Collect()), (SignInAnswerPurpose.Status, Session()), (SignInAnswerPurpose.SignOff, Session()),
        })
        {
            foreach (var (owner, label) in labels)
            {
                var content = purpose == SignInAnswerPurpose.Approval
                    ? "{\"state\":\"alive\",\"sessionReference\":\"" + SignInVectors.Reference
                        + "\",\"remainingSeconds\":1,\"secondsSinceSignOutEverywhere\":null}"
                    : purpose == SignInAnswerPurpose.Status ? AliveStatus : EndedContent;

                var kind = Read(purpose, context, Forged(label, context, content)).Kind;

                (kind != SignInResultKind.Unreadable).ShouldBe(owner == purpose, $"{purpose} under the label of {owner}");
            }
        }
    }

    [Test]
    public void No_label_of_the_link_protocol_is_used_twice()
    {
        var signIn = Labels(typeof(SignInProtocol));

        signIn.Count.ShouldBe(3);
        signIn.ShouldBeUnique();
        signIn.Intersect(Labels(typeof(AppLinkProtocol))).ShouldBeEmpty();
    }

    [Test]
    public void The_answer_of_a_provider_section_is_no_sign_in_answer()
    {
        var sealedSection = AppLinkCrypto.Seal(
            AppLinkCrypto.SectionKey(LinkKey, Number), Encoding.UTF8.GetBytes(AliveStatus), AssociatedData(Session()));

        Read(SignInAnswerPurpose.Status, Session(), Wire(AppLinkSealedResponse.From(sealedSection)))
            .Kind.ShouldBe(SignInResultKind.Unreadable);
    }

    [Test]
    public void A_changed_or_cut_answer_is_unreadable()
    {
        var wire = JsonSerializer.Deserialize<AppLinkSealedResponse>(SignInVectors.Status, AppLinkJson.Options)!;

        foreach (var changed in new[]
        {
            new AppLinkSealedResponse { Version = 2, Nonce = wire.Nonce, Cipher = wire.Cipher, Tag = wire.Tag },
            new AppLinkSealedResponse { Version = 1, Nonce = Flip(wire.Nonce), Cipher = wire.Cipher, Tag = wire.Tag },
            new AppLinkSealedResponse { Version = 1, Nonce = wire.Nonce, Cipher = Flip(wire.Cipher), Tag = wire.Tag },
            new AppLinkSealedResponse { Version = 1, Nonce = wire.Nonce, Cipher = wire.Cipher, Tag = Flip(wire.Tag) },
            new AppLinkSealedResponse { Version = 1, Nonce = wire.Nonce, Cipher = wire.Cipher, Tag = "!!" },
        })
        {
            Read(SignInAnswerPurpose.Status, Session(), Wire(changed)).Kind.ShouldBe(SignInResultKind.Unreadable);
        }
    }

    [TestCase("")]
    [TestCase("null")]
    [TestCase("[]")]
    [TestCase("<html>proxy</html>")]
    [TestCase("{\"state\":\"alive\"}")]
    [TestCase("{\"version\":1,\"nonce\":null,\"cipher\":null,\"tag\":null}")]
    public void A_body_that_is_not_sealed_is_never_a_yes(string body) =>
        Read(SignInAnswerPurpose.Status, Session(), body).Kind.ShouldBe(SignInResultKind.Unreadable);

    [Test]
    public void An_oversized_body_is_unreadable() =>
        Read(SignInAnswerPurpose.Status, Session(), SignInVectors.Status + new string(' ', SignInLimits.MaxAnswerBytes))
            .Kind.ShouldBe(SignInResultKind.Unreadable);

    [TestCase("{\"state\":\"ALIVE\",\"sessionReference\":null,\"remainingSeconds\":120,\"secondsSinceSignOutEverywhere\":null}")]
    [TestCase("{\"state\":\"yes\",\"sessionReference\":null,\"remainingSeconds\":120,\"secondsSinceSignOutEverywhere\":null}")]
    [TestCase("{\"state\":null,\"sessionReference\":null,\"remainingSeconds\":120,\"secondsSinceSignOutEverywhere\":null}")]
    [TestCase("{\"state\":\"alive\",\"sessionReference\":null,\"remainingSeconds\":-1,\"secondsSinceSignOutEverywhere\":null}")]
    [TestCase("{\"state\":\"alive\",\"sessionReference\":null,\"remainingSeconds\":0,\"secondsSinceSignOutEverywhere\":null}")]
    [TestCase("{\"state\":\"alive\",\"sessionReference\":null,\"remainingSeconds\":\"120\",\"secondsSinceSignOutEverywhere\":null}")]
    [TestCase("{\"state\":\"alive\",\"sessionReference\":null,\"remainingSeconds\":null,\"secondsSinceSignOutEverywhere\":null}")]
    [TestCase("{\"state\":\"alive\",\"sessionReference\":null,\"remainingSeconds\":120,\"secondsSinceSignOutEverywhere\":-1}")]
    [TestCase("{\"state\":\"alive\",\"sessionReference\":null,\"remainingSeconds\":120}")]
    [TestCase("{\"state\":\"alive\",\"sessionReference\":null,\"remainingSeconds\":120,\"secondsSinceSignOutEverywhere\":null,\"age\":1}")]
    [TestCase("{\"state\":\"ended\",\"state\":\"alive\",\"sessionReference\":null,\"remainingSeconds\":120,\"secondsSinceSignOutEverywhere\":null}")]
    [TestCase("{\"state\":\"alive\",\"State\":\"alive\",\"sessionReference\":null,\"remainingSeconds\":120,\"secondsSinceSignOutEverywhere\":null}")]
    [TestCase("{\"state\":\"alive\",\"sessionReference\":\"x\",\"remainingSeconds\":120,\"secondsSinceSignOutEverywhere\":null}")]
    [TestCase("{\"state\":\"ended\",\"sessionReference\":null,\"remainingSeconds\":5,\"secondsSinceSignOutEverywhere\":null}")]
    [TestCase("{\"state\":\"yes\",\"sessionReference\":null," + Nulls + "}")]
    [TestCase("null")]
    [TestCase("not json")]
    public void A_sealed_status_that_breaks_the_format_is_unreadable(string content) =>
        Read(SignInAnswerPurpose.Status, Session(), Forged(SignInProtocol.StatusLabel, Session(), content))
            .Kind.ShouldBe(SignInResultKind.Unreadable);

    [Test]
    public void A_sign_off_is_never_answered_with_alive()
    {
        var content = "{\"state\":\"alive\",\"sessionReference\":null," + Nulls + "}";

        Read(SignInAnswerPurpose.SignOff, Session(), Forged(SignInProtocol.SignOffLabel, Session(), content))
            .Kind.ShouldBe(SignInResultKind.Unreadable);
    }

    [Test]
    public void The_source_cannot_seal_what_the_other_side_would_not_read()
    {
        Should.Throw<ArgumentException>(() => Sealed(SignInAnswerPurpose.Approval, Collect(), SignInResult.Alive(remaining: Hour)));
        Should.Throw<ArgumentException>(() => Sealed(
            SignInAnswerPurpose.Approval, Collect(), SignInResult.Alive(SignInVectors.Reference, TimeSpan.FromSeconds(0.5))));
        Should.Throw<ArgumentException>(() => Sealed(SignInAnswerPurpose.SignOff, Session(), SignInResult.Alive()));
        Should.Throw<ArgumentException>(() => Sealed(SignInAnswerPurpose.Status, Session(), SignInResult.Unreachable));
        Should.Throw<ArgumentException>(() => Sealed(SignInAnswerPurpose.Status, Session(), SignInResult.Unreadable));
    }

    [Test]
    public void A_context_or_key_of_the_wrong_shape_is_refused()
    {
        Should.Throw<ArgumentException>(
            () => new SignInAnswerContext(SignInVectors.LinkId, SignInKind.Open, Guid.Empty, null, Number[..^1]));
        Should.Throw<ArgumentException>(
            () => new SignInAnswerContext(SignInVectors.LinkId, SignInKind.Open, Guid.Empty, "short", Number));
        Should.Throw<ArgumentException>(
            () => SignInAnswers.Seal(SignInAnswerPurpose.SignOff, [], Session(), SignInResult.Ended()));
    }

    [TestCase(null, SignInResultKind.Unreachable)]
    [TestCase(HttpStatusCode.RequestTimeout, SignInResultKind.Unreachable)]
    [TestCase(HttpStatusCode.Forbidden, SignInResultKind.Unreachable)]
    [TestCase(HttpStatusCode.InternalServerError, SignInResultKind.Unreachable)]
    [TestCase(HttpStatusCode.BadGateway, SignInResultKind.Unreachable)]
    [TestCase(HttpStatusCode.GatewayTimeout, SignInResultKind.Unreachable)]
    [TestCase(HttpStatusCode.Unauthorized, SignInResultKind.Ended)]
    [TestCase(HttpStatusCode.OK, SignInResultKind.Unreadable)]
    [TestCase(HttpStatusCode.NoContent, SignInResultKind.Unreadable)]
    [TestCase(HttpStatusCode.Redirect, SignInResultKind.Unreadable)]
    [TestCase(HttpStatusCode.NotFound, SignInResultKind.Unreadable)]
    [TestCase(HttpStatusCode.TooManyRequests, SignInResultKind.Unreadable)]
    public void A_failed_call_is_classified_and_never_a_yes(HttpStatusCode? status, SignInResultKind expected) =>
        SignInResult.FromFailedCall(status).Kind.ShouldBe(expected);

    private static List<string> Labels(Type protocol) =>
        protocol.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.Name.EndsWith("Label", StringComparison.Ordinal))
            .Select(field => (string)field.GetRawConstantValue()!)
            .ToList();

    private static SignInAnswerContext Collect(SignInKind kind = SignInKind.Open) =>
        new(SignInVectors.LinkId, kind, SignInVectors.AttemptId, null, Number);

    private static SignInAnswerContext Session() =>
        new(SignInVectors.LinkId, SignInKind.Open, SignInVectors.AttemptId, SignInVectors.Reference, Number);

    private static SignInResult Read(SignInAnswerPurpose purpose, SignInAnswerContext context, string body) =>
        SignInAnswers.Read(purpose, LinkKey, context, Encoding.UTF8.GetBytes(body));

    private static string Sealed(SignInAnswerPurpose purpose, SignInAnswerContext context, SignInResult result) =>
        Wire(SignInAnswers.Seal(purpose, LinkKey, context, result));

    private static string Wire(AppLinkSealedResponse response) => JsonSerializer.Serialize(response, AppLinkJson.Options);

    private static byte[] Key(string label) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, LinkKey, AppLinkProtocol.KeyBytes, Number, Encoding.UTF8.GetBytes(label));

    private static byte[] AssociatedData(SignInAnswerContext context) =>
        AppLinkFields.Join(
            AppLinkFields.Text("1"), AppLinkFields.Text(context.LinkId.ToString("D")),
            AppLinkFields.Text(context.Kind == SignInKind.Open ? "open" : "confirm"),
            AppLinkFields.Text(context.AttemptId.ToString("D")), AppLinkFields.Text(context.SessionReference ?? string.Empty),
            Number);

    private static string Forged(string label, SignInAnswerContext context, string content) =>
        Wire(AppLinkSealedResponse.From(
            AppLinkCrypto.Seal(Key(label), Encoding.UTF8.GetBytes(content), AssociatedData(context))));

    private static string Flip(string value)
    {
        var bytes = Base64Url.DecodeFromChars(value);
        bytes[0] ^= 1;
        return Base64Url.EncodeToString(bytes);
    }
}
