// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

using P7mLinuxToolbox.Core.Abstractions;

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>RFC 3161 timestamper backed by ArubaSignService <c>tsr</c> (MarkRequest).</summary>
/// <remarks>No OTP is required/sent: ARSS TSR uses only user/password credentials.</remarks>
internal sealed class ArubaTimestamper : ITimestamper
{
    private readonly ArubaSoapClient _client;
    private readonly ArubaOptions _options;

    public ArubaTimestamper(ArubaSoapClient client, ArubaOptions options)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public ValueTask<byte[]> TimestampAsync(byte[] timestampQuery, CancellationToken cancellationToken = default)
        => new(_client.TimestampAsync(_options, timestampQuery, cancellationToken));
}
