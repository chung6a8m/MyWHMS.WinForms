using System;
using System.Net;

namespace MyWHMS.WinForms.Integration;

internal enum BackendFailure
{
    Configuration,
    Connection,
    Timeout,
    Protocol,
    Credentials,
    Expired,
    Inactive,
    AccountChanged,
    Antiforgery,
    AuthorizationStale,
    Denied,
    Unavailable,
    Conflict,
    Validation,
    Busy,
    ObsoleteContext
}

internal sealed class BackendException(BackendFailure failure, HttpStatusCode? status = null,
    string? code = null, TimeSpan? retryAfter = null, bool stockOperationRejected = false) : Exception(failure.ToString())
{
    internal BackendFailure Failure { get; } = failure;
    internal HttpStatusCode? Status { get; } = status;
    internal string? Code { get; } = code;
    internal TimeSpan? RetryAfter { get; } = retryAfter;
    internal bool StockOperationRejected { get; } = stockOperationRejected;
}
