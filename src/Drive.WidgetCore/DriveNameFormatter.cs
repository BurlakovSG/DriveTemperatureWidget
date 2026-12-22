namespace DriveTemperature.Widget;

public static class DriveNameFormatter
{
    private static readonly string[] VendorTokens =
    {
        "samsung",
        "seagate",
        "toshiba",
        "kioxia",
        "kingston",
        "crucial",
        "sandisk",
        "intel",
        "micron",
        "sk",
        "hynix",
        "adata",
        "corsair",
        "transcend",
        "patriot",
        "plextor",
        "western",
        "digital",
        "wd",
        "wdc",
    };

    private static readonly string[] PrefixTokens = { "ssd", "nvme", "pcie", "m.2", "-" };

    public static string Shorten(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "Накопитель";
        }

        var original = name.Trim();
        var tokens = original.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();

        while (tokens.Count > 1 && IsPrefixToken(tokens[0]))
        {
            tokens.RemoveAt(0);
        }

        return tokens.Count == 0 ? original : string.Join(' ', tokens);
    }

    private static bool IsPrefixToken(string token)
    {
        foreach (var prefix in PrefixTokens)
        {
            if (string.Equals(token, prefix, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        foreach (var vendor in VendorTokens)
        {
            if (string.Equals(token, vendor, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
