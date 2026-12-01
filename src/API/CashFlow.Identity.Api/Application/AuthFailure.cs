namespace CashFlow.Identity.Api.Application;

public enum AuthFailure
{
    InvalidRequest,
    RefreshTokenRequired,
    InvalidCredentials,
    LockedOut,
    InvalidRefreshToken,
    RefreshTokenReused,
}
