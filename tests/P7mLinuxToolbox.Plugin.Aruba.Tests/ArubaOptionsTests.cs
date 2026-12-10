// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

namespace P7mLinuxToolbox.Plugin.Aruba.Tests;

public sealed class ArubaOptionsTests
{
    [Fact]
    public void Applies_consumer_defaults()
    {
        var options = ArubaOptions.Parse(TestSupport.Credentials());

        Assert.Equal(
            "https://arss.arubapec.it/ArubaSignService/ArubaSignService",
            options.BaseUri.ToString());
        Assert.Null(options.SecondaryUri);
        Assert.Equal("firma", options.Domain);
        Assert.Equal("AS0", options.CertId);
        Assert.False(options.CertIdExplicit);
        Assert.Equal("COSIGN", options.TypeHsm);
        Assert.Null(options.Otp);
        Assert.Equal(TimeSpan.FromSeconds(60), options.Timeout);
        Assert.False(options.IsInsecure);
    }

    [Fact]
    public void Normalizes_wsdl_query_and_trailing_slash()
    {
        var options = ArubaOptions.Parse(TestSupport.Credentials(
            ("base-url", "https://example.test/ArubaSignService/ArubaSignService/?wsdl")));

        Assert.Equal(
            "https://example.test/ArubaSignService/ArubaSignService",
            options.BaseUri.ToString());
    }

    [Fact]
    public void Accepts_business_overrides()
    {
        var options = ArubaOptions.Parse(TestSupport.Credentials(
            ("domain", "frUNINA"),
            ("cert-id", "CUSTOM"),
            ("base-url", "https://arss-unina.arubapec.it/ArubaSignService/ArubaSignService"),
            ("server2", "https://backup.example.test/ArubaSignService/ArubaSignService")));

        Assert.Equal("frUNINA", options.Domain);
        Assert.Equal("CUSTOM", options.CertId);
        Assert.True(options.CertIdExplicit);
        Assert.Equal(
            "https://arss-unina.arubapec.it/ArubaSignService/ArubaSignService",
            options.BaseUri.ToString());
        Assert.Equal(
            "https://backup.example.test/ArubaSignService/ArubaSignService",
            options.SecondaryUri!.ToString());
    }

    [Fact]
    public void Flags_http_as_insecure()
    {
        var options = ArubaOptions.Parse(TestSupport.Credentials(
            ("base-url", "http://10.0.0.5:8080/ArubaSignService/ArubaSignService")));

        Assert.True(options.IsInsecure);
    }

    [Theory]
    [InlineData("username")]
    [InlineData("password")]
    public void Rejects_missing_credentials(string missing)
    {
        var options = TestSupport.Credentials();
        options.Remove(missing);

        var exception = Assert.Throws<ArgumentException>(() => ArubaOptions.Parse(options));
        Assert.Contains(missing, exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("1", 5)]
    [InlineData("120", 120)]
    [InlineData("9999", 600)]
    public void Clamps_timeout(string raw, int expectedSeconds)
    {
        var options = ArubaOptions.Parse(TestSupport.Credentials(("timeout-seconds", raw)));

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), options.Timeout);
    }

    [Fact]
    public void Rejects_non_http_endpoint()
    {
        var options = TestSupport.Credentials(("base-url", "ftp://example.test/service"));

        Assert.Throws<ArgumentException>(() => ArubaOptions.Parse(options));
    }

    [Fact]
    public void Reads_otp_for_scripting()
    {
        var options = ArubaOptions.Parse(TestSupport.Credentials(("otp", " 123456 ")));

        Assert.Equal("123456", options.Otp);
    }

    [Fact]
    public void Parses_otp_required_and_account()
    {
        var options = ArubaOptions.Parse(TestSupport.Credentials(("otp-required", "false"), ("account", "company")));

        Assert.False(options.OtpRequired);
        Assert.Equal("company", options.Account);
    }
}
