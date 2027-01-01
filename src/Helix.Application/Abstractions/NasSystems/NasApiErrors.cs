namespace Helix.Application.Abstractions.NasSystems;

public static class NasApiErrors
{
    public static readonly Error Unreachable = Error.Problem(
        "NasApi.Unreachable",
        "Helix could not reach the web interface of the NAS. Check the address, the port and whether HTTPS is on.");

    public static Error CertificateChanged(string fingerprint) => Error.Problem(
        "NasApi.CertificateChanged",
        "The NAS is showing a different security certificate than before, so nothing was sent to it.",
        fingerprint);

    public static readonly Error NotEncrypted = Error.Problem(
        "NasApi.NotEncrypted",
        "This NAS only answered without encryption, so no password was sent to it. Turn on HTTPS on the NAS and Helix switches to it by itself, or accept the unencrypted connection in the sign-in settings.");

    public static readonly Error SignInRejected = Error.Unauthorized(
        "NasApi.SignInRejected",
        "The NAS refused the user name or password.");

    public static readonly Error TwoStepVerification = Error.Problem(
        "NasApi.TwoStepVerification",
        "This account signs in with two-step verification, which Helix cannot complete. Use an account without it.");

    public static readonly Error UnexpectedResponse = Error.Problem(
        "NasApi.UnexpectedResponse",
        "The NAS answered in a way Helix does not understand. Check that the address points at its web interface.");

    public static readonly Error ActionRefused = Error.Problem(
        "NasApi.ActionRefused",
        "The NAS refused the request. The account may not be an administrator.");

    public static readonly Error NotSupported = Error.Problem(
        "NasApi.NotSupported",
        "This NAS does not offer that action to Helix.");

    public static readonly Error AddressBlocked = Error.Problem(
        "NasApi.AddressBlocked",
        "The NAS has blocked this computer after too many failed sign-ins. Unblock it on the NAS, then search again.");
}
