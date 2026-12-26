namespace PdfGlyphFix
{
    internal enum ExitCode
    {
        Success = 0,
        Error = 1,
        InputNotFound = 2,
        UnsupportedPdf = 3,
        NoRepairNeeded = 4,
        SaveFailed = 5,
        InvalidArguments = 6
    }
}
