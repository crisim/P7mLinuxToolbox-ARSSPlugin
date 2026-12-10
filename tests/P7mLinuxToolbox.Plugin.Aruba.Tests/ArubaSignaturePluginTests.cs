// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using P7mLinuxToolbox.Core.Abstractions;

namespace P7mLinuxToolbox.Plugin.Aruba.Tests;

public sealed class ArubaSignaturePluginTests
{
    [Fact]
    public async Task Connect_lists_certificates_and_selects_default_id()
    {
        using var cert = TestSupport.CreateRsaCertificate();
        var der = Convert.ToBase64String(cert.Export(X509ContentType.Cert));
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Xml(
            TestSupport.ListCertResponse(der)));
        using var http = new HttpClient(handler);
        var plugin = new ArubaSignaturePlugin(() => http, TempPath());

        var signer = await plugin.ConnectAsync(TestSupport.Credentials());

        Assert.Equal("aruba-sign", plugin.Id);
        Assert.Equal(cert.Thumbprint, signer.Certificate.Thumbprint);
        var envelope = Assert.Single(handler.Requests);
        Assert.Contains("<aru:listCert>", envelope, StringComparison.Ordinal);
        Assert.Contains("<aru:user>user</aru:user>", envelope, StringComparison.Ordinal);
        Assert.Contains("<aru:typeOtpAuth>firma</aru:typeOtpAuth>", envelope, StringComparison.Ordinal);
        Assert.Single(handler.RequestUris);
        Assert.Equal(
            "https://arss.arubapec.it/ArubaSignService/ArubaSignService",
            handler.RequestUris[0].ToString());
    }

    [Fact]
    public async Task Persisted_settings_are_used_and_explicit_options_win()
    {
        using var cert = TestSupport.CreateRsaCertificate();
        var der = Convert.ToBase64String(cert.Export(X509ContentType.Cert));
        var settingsPath = TempPath();
        try
        {
            ArubaSettingsStore.Save(new ArubaSettings
            {
                BaseUrl = "https://arss-unina.arubapec.it/ArubaSignService/ArubaSignService",
                Domain = "frUNINA"
            }, settingsPath);

            // Persisted values apply when the caller passes only credentials.
            var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Xml(
                TestSupport.ListCertResponse(der)));
            using var http = new HttpClient(handler);
            var plugin = new ArubaSignaturePlugin(() => http, settingsPath);

            await plugin.ConnectAsync(TestSupport.Credentials());

            Assert.Equal(
                "https://arss-unina.arubapec.it/ArubaSignService/ArubaSignService",
                handler.RequestUris[0].ToString());
            Assert.Contains("<aru:typeOtpAuth>frUNINA</aru:typeOtpAuth>", handler.Requests[0], StringComparison.Ordinal);

            // Explicit CLI options override the persisted file.
            var overrideHandler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Xml(
                TestSupport.ListCertResponse(der)));
            using var overrideHttp = new HttpClient(overrideHandler);
            var overridePlugin = new ArubaSignaturePlugin(() => overrideHttp, settingsPath);

            await overridePlugin.ConnectAsync(TestSupport.Credentials(("domain", "firma")));

            Assert.Contains("<aru:typeOtpAuth>firma</aru:typeOtpAuth>", overrideHandler.Requests[0], StringComparison.Ordinal);
        }
        finally
        {
            Delete(settingsPath);
        }
    }

    [Fact]
    public async Task Falls_back_to_first_certificate_when_default_id_missing()
    {
        using var cert = TestSupport.CreateRsaCertificate();
        var der = Convert.ToBase64String(cert.Export(X509ContentType.Cert));
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Xml(
            TestSupport.ListCertResponse(der, id: "OTHER")));
        using var http = new HttpClient(handler);
        var plugin = new ArubaSignaturePlugin(() => http, TempPath());

        var signer = await plugin.ConnectAsync(TestSupport.Credentials());

        Assert.Equal(cert.Thumbprint, signer.Certificate.Thumbprint);
    }

    [Fact]
    public async Task Explicit_cert_id_missing_from_service_is_an_error()
    {
        using var cert = TestSupport.CreateRsaCertificate();
        var der = Convert.ToBase64String(cert.Export(X509ContentType.Cert));
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Xml(
            TestSupport.ListCertResponse(der, id: "OTHER")));
        using var http = new HttpClient(handler);
        var plugin = new ArubaSignaturePlugin(() => http, TempPath());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            plugin.ConnectAsync(TestSupport.Credentials(("cert-id", "MISSING"))).AsTask());
        Assert.Contains("MISSING", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sign_hashes_payload_sends_only_digest_and_returns_signature()
    {
        using var cert = TestSupport.CreateRsaCertificate();
        var der = Convert.ToBase64String(cert.Export(X509ContentType.Cert));
        var expectedSignature = new byte[] { 1, 2, 3, 4 };
        var handler = new FakeHttpMessageHandler(body => FakeHttpMessageHandler.Xml(
            body.Contains("listCert", StringComparison.Ordinal)
                ? TestSupport.ListCertResponse(der)
                : TestSupport.SignHashResponse(Convert.ToBase64String(expectedSignature), der)));
        using var http = new HttpClient(handler);
        var plugin = new ArubaSignaturePlugin(() => http, TempPath());

        var signer = await plugin.ConnectAsync(TestSupport.Credentials(("otp", "123456")));
        var payload = new byte[] { 9, 8, 7 };
        var signature = await signer.SignAsync(new RemoteSignRequest(
            payload, HashAlgorithmName.SHA256, "1.2.840.113549.1.1.1"));

        Assert.Equal(expectedSignature, signature);
        var signEnvelope = handler.Requests[1];
        Assert.Contains(Convert.ToBase64String(SHA256.HashData(payload)), signEnvelope, StringComparison.Ordinal);
        Assert.Contains("<aru:hashtype>SHA256</aru:hashtype>", signEnvelope, StringComparison.Ordinal);
        Assert.Contains("<aru:otpPwd>123456</aru:otpPwd>", signEnvelope, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sign_prompts_for_otp_when_no_option_given()
    {
        using var cert = TestSupport.CreateRsaCertificate();
        var der = Convert.ToBase64String(cert.Export(X509ContentType.Cert));
        var handler = new FakeHttpMessageHandler(body => FakeHttpMessageHandler.Xml(
            body.Contains("listCert", StringComparison.Ordinal)
                ? TestSupport.ListCertResponse(der)
                : TestSupport.SignHashResponse(Convert.ToBase64String(new byte[] { 5 }))));
        using var http = new HttpClient(handler);
        var plugin = new ArubaSignaturePlugin(() => http, TempPath());

        var signer = await plugin.ConnectAsync(TestSupport.Credentials());
        PluginPromptHandler prompt = (_, _) => new ValueTask<string?>("654321");
        // Same certificate/options, but with the prompt wired so SignAsync can ask for the OTP.
        var direct = new ArubaRemoteSigner(
            signer.Certificate, [signer.Certificate],
            new ArubaSoapClient(http),
            ArubaOptions.Parse(TestSupport.Credentials()),
            prompt, otp: null);

        var signature = await direct.SignAsync(new RemoteSignRequest(
            new byte[] { 1 }, HashAlgorithmName.SHA256, "1.2.840.113549.1.1.1"));

        Assert.Equal(new byte[] { 5 }, signature);
        Assert.Contains("<aru:otpPwd>654321</aru:otpPwd>", handler.Requests[^1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sign_rejects_rsa_pss_and_non_rsa_keys()
    {
        using var cert = TestSupport.CreateRsaCertificate();
        var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Xml(
            TestSupport.ListCertResponse(Convert.ToBase64String(cert.Export(X509ContentType.Cert)))));
        using var http = new HttpClient(handler);
        var plugin = new ArubaSignaturePlugin(() => http, TempPath());
        var signer = await plugin.ConnectAsync(TestSupport.Credentials(("otp", "1")));

        await Assert.ThrowsAsync<NotSupportedException>(() => signer.SignAsync(new RemoteSignRequest(
            new byte[] { 1 }, HashAlgorithmName.SHA256, "1.2.840.113549.1.1.10")).AsTask());

        using var ec = TestSupport.CreateEcCertificate();
        var ecSigner = new ArubaRemoteSigner(
            ec, [ec], new ArubaSoapClient(http),
            ArubaOptions.Parse(TestSupport.Credentials()), prompt: null, otp: "1");
        await Assert.ThrowsAsync<NotSupportedException>(() => ecSigner.SignAsync(new RemoteSignRequest(
            new byte[] { 1 }, HashAlgorithmName.SHA256, "1.2.840.113549.1.1.1")).AsTask());
    }

    [Fact]
    public async Task Sign_detects_certificate_mismatch()
    {
        using var cert = TestSupport.CreateRsaCertificate();
        using var other = TestSupport.CreateRsaCertificate();
        var handler = new FakeHttpMessageHandler(body => FakeHttpMessageHandler.Xml(
            body.Contains("listCert", StringComparison.Ordinal)
                ? TestSupport.ListCertResponse(Convert.ToBase64String(cert.Export(X509ContentType.Cert)))
                : TestSupport.SignHashResponse(
                    Convert.ToBase64String(new byte[] { 9 }),
                    Convert.ToBase64String(other.Export(X509ContentType.Cert)))));
        using var http = new HttpClient(handler);
        var plugin = new ArubaSignaturePlugin(() => http, TempPath());

        var signer = await plugin.ConnectAsync(TestSupport.Credentials(("otp", "1")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => signer.SignAsync(new RemoteSignRequest(
            new byte[] { 1 }, HashAlgorithmName.SHA256, "1.2.840.113549.1.1.1")).AsTask());
    }

    private static string TempPath()
        => Path.Combine(Path.GetTempPath(), "p7m-aruba-plugin-" + Guid.NewGuid().ToString("N"), "aruba-sign.json");

    [Fact]
    public async Task Selects_account_by_option_and_uses_endpoint_and_username()
    {
        using var cert = TestSupport.CreateRsaCertificate();
        var der = Convert.ToBase64String(cert.Export(X509ContentType.Cert));
        var settingsPath = TempPath();
        try
        {
            ArubaSettingsStore.Save(new ArubaSettingsDocument
            {
                Endpoints = [
                    new ArubaEndpointSettings { Id = "e1", Name = "Prod", BaseUrl = "https://prod.example/ArubaSignService/ArubaSignService", TimeoutSeconds = 60 },
                    new ArubaEndpointSettings { Id = "e2", Name = "Biz", BaseUrl = "https://biz.example/ArubaSignService/ArubaSignService", TimeoutSeconds = 60 }
                ],
                Accounts = [
                    new ArubaAccountSettings { Id = "a1", Name = "Personal", EndpointId = "e1", Username = "alice", Domain = "firma", CertId = "AS0", TypeHsm = "COSIGN", OtpRequired = true },
                    new ArubaAccountSettings { Id = "a2", Name = "Company", EndpointId = "e2", Username = "svc", Domain = "frBIZ", CertId = "AS1", TypeHsm = "COSIGN", OtpRequired = false }
                ],
                DefaultAccountId = "a1"
            }, settingsPath);

            var handler = new FakeHttpMessageHandler(_ => FakeHttpMessageHandler.Xml(TestSupport.ListCertResponse(der, id: "AS1")));
            using var http = new HttpClient(handler);
            var plugin = new ArubaSignaturePlugin(() => http, settingsPath);

            await plugin.ConnectAsync(new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["account"] = "a2",
                ["password"] = "secret"
            });

            Assert.Equal("https://biz.example/ArubaSignService/ArubaSignService", handler.RequestUris[0].ToString());
            Assert.Contains("<aru:user>svc</aru:user>", handler.Requests[0], StringComparison.Ordinal);
            Assert.Contains("<aru:typeOtpAuth>frBIZ</aru:typeOtpAuth>", handler.Requests[0], StringComparison.Ordinal);
        }
        finally { Delete(settingsPath); }
    }

    [Fact]
    public async Task Otp_not_required_does_not_prompt_and_omits_otppwd()
    {
        using var cert = TestSupport.CreateRsaCertificate();
        var der = Convert.ToBase64String(cert.Export(X509ContentType.Cert));
        var handler = new FakeHttpMessageHandler(body => FakeHttpMessageHandler.Xml(
            body.Contains("listCert", StringComparison.Ordinal)
                ? TestSupport.ListCertResponse(der)
                : TestSupport.SignHashResponse(Convert.ToBase64String(new byte[] { 7 }))));
        using var http = new HttpClient(handler);
        var plugin = new ArubaSignaturePlugin(() => http, TempPath());

        var signer = await plugin.ConnectAsync(TestSupport.Credentials(("otp-required", "false")));
        var signature = await signer.SignAsync(new RemoteSignRequest(new byte[] { 1 }, HashAlgorithmName.SHA256, "1.2.840.113549.1.1.1"));

        Assert.Equal(new byte[] { 7 }, signature);
        Assert.DoesNotContain("<aru:otpPwd>", handler.Requests[^1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Otp_required_without_prompt_or_option_fails_clearly()
    {
        using var cert = TestSupport.CreateRsaCertificate();
        var der = Convert.ToBase64String(cert.Export(X509ContentType.Cert));
        var handler = new FakeHttpMessageHandler(body => FakeHttpMessageHandler.Xml(
            body.Contains("listCert", StringComparison.Ordinal)
                ? TestSupport.ListCertResponse(der)
                : TestSupport.SignHashResponse(Convert.ToBase64String(new byte[] { 7 }))));
        using var http = new HttpClient(handler);
        var plugin = new ArubaSignaturePlugin(() => http, TempPath());

        var signer = await plugin.ConnectAsync(TestSupport.Credentials());
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => signer.SignAsync(new RemoteSignRequest(new byte[] { 1 }, HashAlgorithmName.SHA256, "1.2.840.113549.1.1.1")).AsTask());
        Assert.Contains("otp", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static void Delete(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (dir is not null && Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }
}
