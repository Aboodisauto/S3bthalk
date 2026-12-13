using System;
using System.Collections.Generic;
using System.Text;

namespace S3bthalkServiceLayer.Common;

public class ServiceResult
{
    public bool IsSuccess { get; protected set; }
    public int? ErrorCode { get; protected set; }
    public string? ErrorMessage { get; protected set; }

    public static ServiceResult Success() => new() { IsSuccess = true };

    public static ServiceResult Failure(int errorCode, string errorMessage) => new()
    {
        IsSuccess = false,
        ErrorCode = errorCode,
        ErrorMessage = errorMessage
    };
}

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; private set; }

    public static ServiceResult<T> Success(T data) => new()
    {
        IsSuccess = true,
        Data = data
    };

    public new static ServiceResult<T> Failure(int errorCode, string errorMessage) => new()
    {
        IsSuccess = false,
        ErrorCode = errorCode,
        ErrorMessage = errorMessage
    };
}
