using Rtm.Domain.Common;

namespace Rtm.Domain.Dictionary;

/// <summary>
/// A list of allowed values (a "domain" in current RTM). Items are effective-dated and retired, never deleted,
/// so old published packages stay reproducible.
/// </summary>
public sealed class CodeList
{
    private CodeList()
    {
        Code = string.Empty;
        Name = string.Empty;
    }

    public CodeList(string code, string name)
    {
        Id = Guid.CreateVersion7();
        Code = Codes.Ensure(code, "Code list");
        Name = Codes.EnsureName(name, "Code list");
    }

    public Guid Id { get; private set; }

    public string Code { get; private set; }

    public string Name { get; private set; }

    public List<CodeListItem> Items { get; private set; } = [];

    public CodeListItem AddItem(string code, string label, DateOnly? validFrom = null, DateOnly? validTo = null)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Length > 255)
        {
            throw new DomainException("Code list item code is required (max 255 characters).");
        }

        if (Items.Any(i => i.Code == code))
        {
            throw new DomainException($"Code list '{Code}' already contains item '{code}'. Retire it instead of re-adding.");
        }

        if (validFrom is not null && validTo is not null && validTo < validFrom)
        {
            throw new DomainException("Item validTo must not be before validFrom.");
        }

        var item = new CodeListItem { Code = code, Label = label, ValidFrom = validFrom, ValidTo = validTo };
        Items = [.. Items, item];
        return item;
    }

    public void RetireItem(string code, DateOnly lastValidDay)
    {
        var index = Items.FindIndex(i => i.Code == code);
        if (index < 0)
        {
            throw new DomainException($"Code list '{Code}' has no item '{code}'.");
        }

        var updated = new List<CodeListItem>(Items) { [index] = Items[index] with { ValidTo = lastValidDay } };
        Items = updated;
    }

    /// <summary>The values in force on <paramref name="date"/>, in definition order. Used when publishing.</summary>
    public CodeListSnapshot SnapshotAt(DateOnly date) =>
        new(Code, Name, Items.Where(i => i.IsValidAt(date)).ToList());
}

public sealed record CodeListItem
{
    public required string Code { get; init; }

    public required string Label { get; init; }

    public DateOnly? ValidFrom { get; init; }

    public DateOnly? ValidTo { get; init; }

    public bool IsValidAt(DateOnly date) =>
        (ValidFrom is null || ValidFrom <= date) && (ValidTo is null || date <= ValidTo);
}

/// <summary>The frozen values of a code list, stored inside a published package (ADR-4).</summary>
public sealed record CodeListSnapshot(string Code, string Name, IReadOnlyList<CodeListItem> Items);
