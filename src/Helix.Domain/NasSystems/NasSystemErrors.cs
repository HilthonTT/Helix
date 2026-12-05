namespace Helix.Domain.NasSystems;

public static class NasSystemErrors
{
    public static Error NotFound(Guid id) => Error.NotFound(
        "NasSystem.NotFound",
        $"The NAS with the specified Id = '{id}' was not found.",
        id);

    public static readonly Error InvalidPort = Error.Problem(
        "NasSystem.InvalidPort",
        "The port must be a number between 1 and 65535.");

    public static readonly Error CredentialsRequired = Error.Problem(
        "NasSystem.CredentialsRequired",
        "Enter the user name and password of an administrator account on the NAS.");

    public static readonly Error NoCredentials = Error.Problem(
        "NasSystem.NoCredentials",
        "None of the drives on this NAS has a user name and password Helix can sign in with. Enter an administrator account for it.");

    public static readonly Error UnknownVendor = Error.Problem(
        "NasSystem.UnknownVendor",
        "This kind of NAS is not supported.");
}
