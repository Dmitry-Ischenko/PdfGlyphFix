# Changelog

## 1.1.0

- Resolve canonically equivalent characters via NFC and handle known aliases.
- Show a highlighted Windows PDF preview and allow custom glyph assignments.
- Manage saved assignments with Shift at startup or --mappings.
- Add --interactive, per-glyph diagnostics and exit codes 7 and 8.

## 1.0.0

- Restore missing ToUnicode maps from embedded TrueType fonts in Identity-H PDFs.
- Support Windows file dialogs, command-line repair and read-only font diagnostics.
- Save a separate verified copy without overwriting existing files.
- Package managed dependencies in a single executable for .NET Framework 4.8.
