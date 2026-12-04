namespace ServiceLib.Helper;

public static class CountryHint
{
    private static readonly HashSet<string> Iso2Codes =
    [
        "AD", "AE", "AF", "AG", "AI", "AL", "AM", "AO", "AQ", "AR", "AS", "AT", "AU", "AW", "AX", "AZ",
        "BA", "BB", "BD", "BE", "BF", "BG", "BH", "BI", "BJ", "BL", "BM", "BN", "BO", "BQ", "BR", "BS",
        "BT", "BV", "BW", "BY", "BZ", "CA", "CC", "CD", "CF", "CG", "CH", "CI", "CK", "CL", "CM", "CN",
        "CO", "CR", "CU", "CV", "CW", "CX", "CY", "CZ", "DE", "DJ", "DK", "DM", "DO", "DZ", "EC", "EE",
        "EG", "EH", "ER", "ES", "ET", "FI", "FJ", "FK", "FM", "FO", "FR", "GA", "GB", "GD", "GE", "GF",
        "GG", "GH", "GI", "GL", "GM", "GN", "GP", "GQ", "GR", "GS", "GT", "GU", "GW", "GY", "HK", "HM",
        "HN", "HR", "HT", "HU", "ID", "IE", "IL", "IM", "IN", "IO", "IQ", "IR", "IS", "IT", "JE", "JM",
        "JO", "JP", "KE", "KG", "KH", "KI", "KM", "KN", "KP", "KR", "KW", "KY", "KZ", "LA", "LB", "LC",
        "LI", "LK", "LR", "LS", "LT", "LU", "LV", "LY", "MA", "MC", "MD", "ME", "MF", "MG", "MH", "MK",
        "ML", "MM", "MN", "MO", "MP", "MQ", "MR", "MS", "MT", "MU", "MV", "MW", "MX", "MY", "MZ", "NA",
        "NC", "NE", "NF", "NG", "NI", "NL", "NO", "NP", "NR", "NU", "NZ", "OM", "PA", "PE", "PF", "PG",
        "PH", "PK", "PL", "PM", "PN", "PR", "PS", "PT", "PW", "PY", "QA", "RE", "RO", "RS", "RU", "RW",
        "SA", "SB", "SC", "SD", "SE", "SG", "SH", "SI", "SJ", "SK", "SL", "SM", "SN", "SO", "SR", "SS",
        "ST", "SV", "SX", "SY", "SZ", "TC", "TD", "TF", "TG", "TH", "TJ", "TK", "TL", "TM", "TN", "TO",
        "TR", "TT", "TV", "TW", "TZ", "UA", "UG", "UM", "US", "UY", "UZ", "VA", "VC", "VE", "VG", "VI",
        "VN", "VU", "WF", "WS", "YE", "YT", "ZA", "ZM", "ZW"
    ];

    private static readonly Regex RemarkTokenSplitRegex = new("[^A-Za-z]+", RegexOptions.Compiled);
    private static readonly Regex AddressLabelSplitRegex = new("[^A-Za-z0-9]+", RegexOptions.Compiled);
    private static readonly Regex RemarkTokenRegex = new("^[A-Z]{2}$|^[A-Z]{2}[0-9]{1,3}$", RegexOptions.Compiled);
    private static readonly Regex Iso2Regex = new("^[A-Z]{2}$", RegexOptions.Compiled);

    public const string Unknown = "Unknown";

    private static readonly Dictionary<string, string> CommonNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["RU"] = "Russia",
        ["KR"] = "South Korea",
        ["IR"] = "Iran",
        ["VN"] = "Vietnam",
        ["HK"] = "Hong Kong",
        ["KP"] = "North Korea",
        ["SY"] = "Syria",
        ["LA"] = "Laos"
    };

    public static string DisplayName(string? code)
    {
        var iso = Normalize(code);
        if (iso.IsNullOrEmpty())
        {
            return string.Empty;
        }
        if (CommonNames.TryGetValue(iso, out var name))
        {
            return name;
        }
        try
        {
            return new System.Globalization.RegionInfo(iso).EnglishName;
        }
        catch
        {
            return iso;
        }
    }

    public static string Display(string? stored, int delay)
    {
        var code = Normalize(stored);
        if (code.IsNotEmpty())
        {
            return code;
        }
        return delay != 0 ? Unknown : string.Empty;
    }

    public static string Normalize(string? value)
    {
        if (value.IsNullOrEmpty())
        {
            return string.Empty;
        }
        var code = value.Trim().ToUpperInvariant();
        return Iso2Regex.IsMatch(code) && Iso2Codes.Contains(code) ? code : string.Empty;
    }

    public static string From(string? remarks, string? address)
    {
        var hint = FromRemarks(remarks);
        if (hint.IsNullOrEmpty())
        {
            hint = FromAddress(address);
        }
        return hint;
    }

    public static string FromRemarks(string? remarks)
    {
        if (remarks.IsNullOrEmpty())
        {
            return string.Empty;
        }
        foreach (var token in RemarkTokenSplitRegex.Split(remarks))
        {
            if (token.IsNullOrEmpty() || !RemarkTokenRegex.IsMatch(token))
            {
                continue;
            }
            var code = token[..2];
            if (Iso2Codes.Contains(code))
            {
                return code;
            }
        }
        return string.Empty;
    }

    public static string FromAddress(string? address)
    {
        if (address.IsNullOrEmpty())
        {
            return string.Empty;
        }
        var host = address;
        var schemeIndex = host.IndexOf("://", StringComparison.Ordinal);
        if (schemeIndex >= 0)
        {
            host = host[(schemeIndex + 3)..];
        }
        var userInfoIndex = host.LastIndexOf('@');
        if (userInfoIndex >= 0)
        {
            host = host[(userInfoIndex + 1)..];
        }
        var bracketIndex = host.IndexOf(']');
        if (bracketIndex >= 0)
        {
            host = host[(bracketIndex + 1)..];
            if (host.StartsWith(':'))
            {
                host = string.Empty;
            }
        }
        else
        {
            var endOfHost = host.IndexOfAny(['/', ':']);
            if (endOfHost >= 0)
            {
                host = host[..endOfHost];
            }
        }
        foreach (var label in AddressLabelSplitRegex.Split(host))
        {
            if (label.Length != 2)
            {
                continue;
            }
            var code = label.ToUpperInvariant();
            if (Iso2Codes.Contains(code))
            {
                return code;
            }
        }
        return string.Empty;
    }

    public static List<string> DistinctCountries(IEnumerable<ProfileItemModel> items)
    {
        return items
            .Select(t => Normalize(t.Country))
            .Where(t => !t.IsNullOrEmpty())
            .Distinct()
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();
    }

    public static bool Matches(string country, string? selected)
    {
        return selected.IsNullOrEmpty() || country.Equals(selected, StringComparison.OrdinalIgnoreCase);
    }
}
