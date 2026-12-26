# PdfGlyphFix

PdfGlyphFix is a Windows utility in development for restoring missing `ToUnicode` maps in PDF files. These maps help PDF readers copy and search text that displays correctly but pastes as garbled characters.

## Status

The project currently builds and exits without opening a window. PDF repair, file dialogs and command-line processing are planned.

## Build

1. Install Visual Studio with the **.NET desktop development** workload and the .NET Framework 4.8 targeting pack.
2. Open `PdfGlyphFix.slnx` in a version that supports SLNX, or open `PdfGlyphFix.csproj` directly.
3. Select **Release | Any CPU** and build the project.

The executable is written to `bin\Release\PdfGlyphFix.exe`.

## License

[MIT](LICENSE)
