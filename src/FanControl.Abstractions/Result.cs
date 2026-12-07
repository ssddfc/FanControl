namespace FanControl.Abstractions;

/// <summary>
/// 错误等级，与 docs/OBSERVABILITY.md 的 S0–S3 对应：
/// Safety=S0 安全/不可逆，Fault=S1 功能中断，Warning=S2 可恢复，Rejected=S3 拒绝非法输入。
/// </summary>
public enum ErrorSeverity
{
    Safety = 0,
    Fault = 1,
    Warning = 2,
    Rejected = 3,
}

/// <summary>所有可预期失败都通过它返回，不抛异常。</summary>
public sealed class AppError
{
    public AppError(string code, ErrorSeverity severity, string message, string? detail = null)
    {
        Code = code;
        Severity = severity;
        Message = message;
        Detail = detail;
    }

    /// <summary>稳定错误码，如 FC-5002。文档见 docs/OBSERVABILITY.md。</summary>
    public string Code { get; }

    public ErrorSeverity Severity { get; }

    /// <summary>给用户看的中文描述。</summary>
    public string Message { get; }

    /// <summary>给排查用的细节（Win32 错误码、寄存器值等）。</summary>
    public string? Detail { get; }

    public override string ToString() =>
        Detail is null ? $"{Code} {Message}" : $"{Code} {Message} ({Detail})";
}

/// <summary>无返回值的成功结果占位。</summary>
public readonly struct Unit
{
    public static Unit Value => default;
}

public readonly struct Result
{
    private Result(AppError? error) => Error = error;

    public AppError? Error { get; }

    public bool IsOk => Error is null;

    public static Result Ok() => new(null);

    public static Result Fail(AppError error) => new(error);
}

public readonly struct Result<T>
{
    private Result(T value, AppError? error)
    {
        Value = value;
        Error = error;
    }

    public T Value { get; }

    public AppError? Error { get; }

    public bool IsOk => Error is null;

    public static Result<T> Ok(T value) => new(value, null);

    public static Result<T> Fail(AppError error) => new(default!, error);
}
