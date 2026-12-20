#region

using CinemaTicketingSystem.Application.Contracts;
using CinemaTicketingSystem.Application.Contracts.Contracts;
using CinemaTicketingSystem.Application.Contracts.DependencyInjections;
using System.Net;

#endregion

namespace CinemaTicketingSystem.Presentation.API.Localization;

public class LocalizeErrorService(ILocalizer localizer) : ILocalizeErrorService, IScopedDependency

{
    public AppResult Error(string errorCodeAsTitle, HttpStatusCode httpStatusCode = HttpStatusCode.BadRequest)
    {
        string titleError = LocalizeError(errorCodeAsTitle);

        return AppResult.Error(titleError, httpStatusCode);
    }

    public AppResult Error(string errorCodeAsTitle, string errorCodeAsDescription,
        HttpStatusCode httpStatusCode = HttpStatusCode.BadRequest)
    {
        string titleError = LocalizeError(errorCodeAsTitle);
        string descriptionError = LocalizeError(errorCodeAsDescription);

        return AppResult.Error(titleError, descriptionError, httpStatusCode);
    }

    public AppResult Error(string errorCodeAsTitle, object[]? errorCodeAsTitlePlaceHolder,
        HttpStatusCode statusCode = HttpStatusCode.BadRequest)
    {
        string titleError = LocalizeError(errorCodeAsTitle, errorCodeAsTitlePlaceHolder);

        return AppResult.Error(titleError, statusCode);
    }


    public AppResult Error(string errorCodeAsTitle, object[]? errorCodeAsTitlePlaceHolder,
        string errorCodeAsDescription, object[]? errorCodeAsDescriptionPlaceHolder,
        HttpStatusCode statusCode = HttpStatusCode.BadRequest)
    {
        string titleError = LocalizeError(errorCodeAsTitle, errorCodeAsTitlePlaceHolder);
        string descriptionError = LocalizeError(errorCodeAsDescription, errorCodeAsDescriptionPlaceHolder);

        return AppResult.Error(titleError, descriptionError, statusCode);
    }


    public AppResult<T> Error<T>(string errorCodeAsTitle, HttpStatusCode httpStatusCode = HttpStatusCode.BadRequest)
    {
        string titleError = LocalizeError(errorCodeAsTitle);

        return AppResult<T>.Error(titleError, httpStatusCode);
    }

    public AppResult<T> Error<T>(string errorCodeAsTitle, string errorCodeAsDescription,
        HttpStatusCode httpStatusCode = HttpStatusCode.BadRequest)
    {
        string titleError = LocalizeError(errorCodeAsTitle);
        string descriptionError = LocalizeError(errorCodeAsDescription);

        return AppResult<T>.Error(titleError, descriptionError, httpStatusCode);
    }

    public AppResult<T> Error<T>(string errorCodeAsTitle, object[]? errorCodeAsTitlePlaceHolder,
        HttpStatusCode statusCode = HttpStatusCode.BadRequest)
    {
        string titleError = LocalizeError(errorCodeAsTitle, errorCodeAsTitlePlaceHolder);

        return AppResult<T>.Error(titleError, statusCode);
    }


    public AppResult<T> Error<T>(string errorCodeAsTitle, object[]? errorCodeAsTitlePlaceHolder,
        string errorCodeAsDescription, object[]? errorCodeAsDescriptionPlaceHolder,
        HttpStatusCode statusCode = HttpStatusCode.BadRequest)
    {
        string titleError = LocalizeError(errorCodeAsTitle, errorCodeAsTitlePlaceHolder);
        string descriptionError = LocalizeError(errorCodeAsDescription, errorCodeAsDescriptionPlaceHolder);

        return AppResult<T>.Error(titleError, descriptionError, statusCode);
    }

    private string LocalizeError(string errorCode, object[]? data = null)
    {
        return localizer.L(errorCode, data);
    }
}