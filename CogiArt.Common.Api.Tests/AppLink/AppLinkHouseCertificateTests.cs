// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using CogiArt.Common.Api.AppLink.Linked;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Shouldly;

namespace CogiArt.Common.Api.Tests.AppLink;

/// <summary>
/// The client of the link against a real TLS server on loopback, on both ways it takes: the normal one and the one that stays on this
/// machine. A wrong certificate is rejected. Each rejection has a control that differs in one thing only and succeeds. Where a test
/// needs a trusted certificate, it trusts it for that one handler; nothing is put into a certificate store.
/// </summary>
[TestFixture]
public class AppLinkHouseCertificateTests
{
    private const string Host = "localhost";
    private const string OtherHost = "house.example.test";

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_self_signed_certificate_is_rejected(bool thisMachineOnly)
    {
        using var certificate = SelfSigned(Host);
        await using var house = TlsHouse.Start(certificate);

        var failure = await Should.ThrowAsync<HttpRequestException>(() => CallAsync(house, thisMachineOnly, trusted: null));

        ShouldBeACertificateFailure(failure, "UntrustedRoot");
        failure.InnerException!.Message.ShouldNotContain(nameof(SslPolicyErrors.RemoteCertificateNameMismatch));
        house.Connections.ShouldBeGreaterThan(0);
        (await CallAsync(house, thisMachineOnly, trusted: certificate)).ShouldBe(HttpStatusCode.OK);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task A_certificate_for_another_host_name_is_rejected(bool thisMachineOnly)
    {
        using var authority = Authority();
        using var wrong = IssuedBy(authority, OtherHost);
        using var right = IssuedBy(authority, Host);
        await using var house = TlsHouse.Start(wrong);
        await using var control = TlsHouse.Start(right);

        var failure = await Should.ThrowAsync<HttpRequestException>(() => CallAsync(house, thisMachineOnly, trusted: authority));

        ShouldBeACertificateFailure(failure, nameof(SslPolicyErrors.RemoteCertificateNameMismatch));
        house.Connections.ShouldBeGreaterThan(0);
        (await CallAsync(control, thisMachineOnly, trusted: authority)).ShouldBe(HttpStatusCode.OK);
    }

    private static void ShouldBeACertificateFailure(HttpRequestException failure, string reason)
    {
        failure.HttpRequestError.ShouldBe(HttpRequestError.SecureConnectionError);
        failure.InnerException.ShouldBeOfType<AuthenticationException>().Message.ShouldContain(reason);
    }

    private static async Task<HttpStatusCode> CallAsync(TlsHouse house, bool thisMachineOnly, X509Certificate2? trusted)
    {
        var resolver = new LoopbackResolver();
        var collection = new ServiceCollection()
            .AddLogging()
            .AddSingleton<AppLinkNameResolver>(resolver)
            .AddAppLinkHttpClient();
        if (trusted is not null)
        {
            foreach (var name in new[] { AppLinkHttpClientNames.Source, AppLinkHttpClientNames.SourceOfThisServer })
            {
                collection.Configure<HttpClientFactoryOptions>(name, options =>
                    options.HttpMessageHandlerBuilderActions.Add(builder => Trust(builder.PrimaryHandler, trusted)));
            }
        }

        await using var services = collection.BuildServiceProvider();
        using var client = services.GetRequiredService<IHttpClientFactory>().CreateClient(AppLinkHttpClientNames.Source);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://" + Host + ":" + house.Port + "/");
        request.Options.Set(AppLinkRequestOptions.ThisMachineOnly, thisMachineOnly);
        try
        {
            using var response = await client.SendAsync(request, CancellationToken.None);
            return response.StatusCode;
        }
        finally
        {
            // The dialer is the only user of the resolver, so this shows which way the call took.
            resolver.Asked.ShouldBe(thisMachineOnly);
        }
    }

    /// <summary>Adds one trusted root to the handler the registration made. The name check and the handler stay as they are.</summary>
    private static void Trust(HttpMessageHandler handler, X509Certificate2 root)
    {
        var ssl = handler.ShouldBeOfType<SocketsHttpHandler>().SslOptions;
        ssl.CertificateChainPolicy.ShouldBeNull();
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck,
        };
        policy.CustomTrustStore.Add(root);
        ssl.CertificateChainPolicy = policy;
    }

    private static X509Certificate2 SelfSigned(string host)
    {
        using var key = RSA.Create(2048);
        var request = ServerRequest(host, key);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return Reloaded(certificate);
    }

    private static X509Certificate2 Authority()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=house test authority", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(2));
    }

    private static X509Certificate2 IssuedBy(X509Certificate2 authority, string host)
    {
        using var key = RSA.Create(2048);
        using var issued = ServerRequest(host, key).Create(
            authority, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1), RandomNumberGenerator.GetBytes(16));
        using var withKey = issued.CopyWithPrivateKey(key);
        return Reloaded(withKey);
    }

    private static CertificateRequest ServerRequest(string host, RSA key)
    {
        var request = new CertificateRequest("CN=" + host, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var names = new SubjectAlternativeNameBuilder();
        names.AddDnsName(host);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        return request;
    }

    /// <summary>The TLS server of Windows takes no key that lives in memory only, so the certificate is loaded from PKCS#12.</summary>
    private static X509Certificate2 Reloaded(X509Certificate2 certificate) =>
        X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pkcs12), password: null);

    private sealed class LoopbackResolver : AppLinkNameResolver
    {
        internal bool Asked { get; private set; }

        internal override Task<IPAddress[]> ResolveAsync(string host, CancellationToken cancellationToken)
        {
            Asked = true;
            return Task.FromResult(new[] { IPAddress.Loopback });
        }
    }

    /// <summary>Answers 200 to whoever completes the handshake.</summary>
    private sealed class TlsHouse : IAsyncDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();
        private readonly X509Certificate2 _certificate;
        private Task _serving = Task.CompletedTask;
        private int _connections;

        private TlsHouse(X509Certificate2 certificate) => _certificate = certificate;

        internal int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        internal int Connections => Volatile.Read(ref _connections);

        internal static TlsHouse Start(X509Certificate2 certificate)
        {
            var house = new TlsHouse(certificate);
            house._listener.Start();
            house._serving = house.ServeAsync();
            return house;
        }

        public async ValueTask DisposeAsync()
        {
            await _stop.CancelAsync();
            await _serving;
            _listener.Dispose();
            _stop.Dispose();
        }

        private async Task ServeAsync()
        {
            try
            {
                while (true)
                {
                    using var connection = await _listener.AcceptTcpClientAsync(_stop.Token);
                    Interlocked.Increment(ref _connections);
                    await AnswerAsync(connection);
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async Task AnswerAsync(TcpClient connection)
        {
            try
            {
                await using var tls = new SslStream(connection.GetStream());
                await tls.AuthenticateAsServerAsync(
                    new SslServerAuthenticationOptions { ServerCertificate = _certificate }, _stop.Token);
                using var reader = new StreamReader(tls, Encoding.ASCII, leaveOpen: true);
                while (!string.IsNullOrEmpty(await reader.ReadLineAsync(_stop.Token)))
                {
                }

                await tls.WriteAsync("HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray(), _stop.Token);
            }
            catch (Exception exception) when (exception is IOException or AuthenticationException)
            {
                // The client that rejects the certificate drops the connection.
            }
        }
    }
}
