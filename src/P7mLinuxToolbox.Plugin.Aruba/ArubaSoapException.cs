// SPDX-License-Identifier: MIT
// Copyright (c) 2026 Cristian Antonioli (crisim)

namespace P7mLinuxToolbox.Plugin.Aruba;

/// <summary>Raised when ArubaSignService returns a SOAP fault or a non-success business code.</summary>
public sealed class ArubaSoapException : Exception
{
    public ArubaSoapException(
        string message,
        string? returnCode = null,
        string? status = null,
        string? description = null,
        Exception? innerException = null)
        : base(BuildMessage(message, description), innerException)
    {
        ReturnCode = returnCode;
        Status = status;
        Description = description;
    }

    public string? ReturnCode { get; }

    public string? Status { get; }

    public string? Description { get; }

    private static string BuildMessage(string message, string? description)
        => string.IsNullOrWhiteSpace(description) ? message : $"{message} {description}";
}
