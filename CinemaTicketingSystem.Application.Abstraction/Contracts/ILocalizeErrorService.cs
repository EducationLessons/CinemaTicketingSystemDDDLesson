#region

using System.Net;

#endregion

namespace CinemaTicketingSystem.Application.Contracts.Contracts;

public interface ILocalizeErrorService
{
    AppResult Error(string errorCodeAsTitle, HttpStatusCode httpStatusCode = HttpStatusCode.BadRequest);

    AppResult Error(string errorCodeAsTitle, string errorCodeAsDescription,
        HttpStatusCode httpStatusCode = HttpStatusCode.BadRequest);

    AppResult Error(string errorCodeAsTitle, object[]? errorCodeAsTitlePlaceHolder,
        HttpStatusCode statusCode = HttpStatusCode.BadRequest);

    AppResult Error(string errorCodeAsTitle, object[]? errorCodeAsTitlePlaceHolder, string errorCodeAsDescription,
        object[]? errorCodeAsDescriptionPlaceHolder, HttpStatusCode statusCode = HttpStatusCode.BadRequest);

    AppResult<T> Error<T>(string errorCodeAsTitle, HttpStatusCode httpStatusCode = HttpStatusCode.BadRequest);

    AppResult<T> Error<T>(string errorCodeAsTitle, string errorCodeAsDescription,
        HttpStatusCode httpStatusCode = HttpStatusCode.BadRequest);

    AppResult<T> Error<T>(string errorCodeAsTitle, object[]? errorCodeAsTitlePlaceHolder,
        HttpStatusCode statusCode = HttpStatusCode.BadRequest);

    AppResult<T> Error<T>(string errorCodeAsTitle, object[]? errorCodeAsTitlePlaceHolder, string errorCodeAsDescription,
        object[]? errorCodeAsDescriptionPlaceHolder, HttpStatusCode statusCode = HttpStatusCode.BadRequest);
}