using System.Text.RegularExpressions;

namespace Frosto.Entities;

/// <summary>Addresses of Azure Tables requests, as recorded by the technical logs.</summary>
public static partial class TableUrl
{
    /// <summary>
    /// Hides the keys of an entity address, e.g. <c>/device(PartitionKey='…',RowKey='…')</c>: some keys are personal data
    /// (email address). The table name stays. Text without keys is returned as is.
    /// </summary>
    public static string? MaskKeys(string? text) => text is null ? null : EntityKeys().Replace(text, "(REDACTED)");

    // Up to the last parenthesis before the query string: a key may itself contain parentheses
    [GeneratedRegex(@"\((?:PartitionKey|RowKey)=[^?\s]*\)", RegexOptions.CultureInvariant)]
    private static partial Regex EntityKeys();
}
