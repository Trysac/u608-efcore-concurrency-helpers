namespace Trysac.EfcoreConcurrencyHelpers;

/// <summary>Describes the three sides of a conflicting column.</summary>
/// <param name="EntityType">The CLR name of the entity type.</param>
/// <param name="Key">The primary key as <c>Name=Value</c> pairs.</param>
/// <param name="Property">The conflicting property.</param>
/// <param name="Original">The value the local context loaded.</param>
/// <param name="Current">The value the local context wants to write.</param>
/// <param name="Store">The value now in the database.</param>
public sealed record ConflictReport(
    string EntityType,
    string Key,
    string Property,
    object? Original,
    object? Current,
    object? Store);
