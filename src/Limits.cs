namespace Trysac.EfcoreConcurrencyHelpers;

internal static class Limits
{
    internal const int MaxNameLength = 100;

    internal static string Clip(string value) =>
        value.Length <= MaxNameLength ? value : value[..MaxNameLength];
}
