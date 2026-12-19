using System.Text.RegularExpressions;

namespace Rtm.Domain.Common;

/// <summary>
/// D-01: every code (report, form, table, ordinate, field, code list...) becomes an XML element or type name,
/// so it must be XML-safe. Dots are not allowed because the rule language uses them as separators.
/// </summary>
public static partial class Codes
{
    public const int MaxLength = 64;

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_-]{0,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    public static bool IsValid(string? code) => code is not null && Pattern().IsMatch(code);

    public static string Ensure(string? code, string what)
    {
        if (!IsValid(code))
        {
            throw new DomainException(
                $"{what} code '{code}' is invalid. Use 1-{MaxLength} characters: letters, digits, '_' or '-', starting with a letter or '_'.");
        }

        return code!;
    }

    public static string EnsureName(string? name, string what)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException($"{what} name is required.");
        }

        return name.Trim();
    }

    /// <summary>Throws if <paramref name="codes"/> contains duplicates (case-sensitive, as XML is).</summary>
    public static void EnsureUnique(IEnumerable<string> codes, string what)
    {
        var duplicates = codes.GroupBy(c => c, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (duplicates.Count > 0)
        {
            throw new DomainException($"Duplicate {what} code(s): {string.Join(", ", duplicates)}.");
        }
    }
}
