namespace Helix.Application.Core.Errors;

public static class FileErrors
{
    public static readonly Error PathRequired = Error.Problem(
        "Files.PathRequired",
        "Choose a folder.");

    public static readonly Error PathInvalid = Error.Problem(
        "Files.PathInvalid",
        "This is not a valid folder path.");

    public static readonly Error FolderUnavailable = Error.NotFound(
        "Files.FolderUnavailable",
        "The folder could not be found. If it is on a drive, connect the drive first.");

    public static readonly Error SourceUnavailable = Error.NotFound(
        "Files.SourceUnavailable",
        "The source folder could not be found. If it is on a drive, connect the drive first.");

    public static readonly Error SameOrNested = Error.Problem(
        "Files.SameOrNested",
        "The source and destination are the same folder, or one is inside the other.");

    public static readonly Error MirrorOfEmptySource = Error.Problem(
        "Files.MirrorOfEmptySource",
        "The source folder is empty, so mirroring it would delete everything in the destination. Nothing was changed.");

    public static readonly Error Cancelled = Error.Problem(
        "Files.Cancelled",
        "The operation was cancelled.");

    public static readonly Error OutsideFolder = Error.Problem(
        "Files.OutsideFolder",
        "A file to delete is not inside the scanned folder.");

    public static readonly Error NothingSelected = Error.Problem(
        "Files.NothingSelected",
        "Nothing was selected.");
}
