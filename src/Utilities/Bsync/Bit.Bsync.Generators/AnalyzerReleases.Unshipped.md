; Unshipped analyzer releases; see https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
BSYNC001 | Bsync | Warning | No JSON context serializes the document
BSYNC002 | Bsync | Error | A synchronized document must be a partial top-level class
BSYNC003 | Bsync | Info | No generated cloner
BSYNC004 | Bsync | Warning | Merge member needs a JSON name
BSYNC005 | Bsync | Error | A synchronized document needs Id, UpdatedAt and Deleted
BSYNC006 | Bsync | Warning | Give the document its collection name
