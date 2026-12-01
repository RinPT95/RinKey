using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using RinKey.Models;

namespace RinKey.Core;

public static class EncodingConverter
{
    public static readonly string[] UnicodeChars =
    {
        "à","á","ả","ã","ạ","ă","ằ","ắ","ẳ","ẵ","ặ","â","ầ","ấ","ẩ","ẫ","ậ",
        "è","é","ẻ","ẽ","ẹ","ê","ề","ế","ể","ễ","ệ",
        "ì","í","ỉ","ĩ","ị",
        "ò","ó","ỏ","õ","ọ","ô","ồ","ố","ổ","ỗ","ộ","ơ","ờ","ớ","ở","ỡ","ợ",
        "ù","ú","ủ","ũ","ụ","ư","ừ","ứ","ử","ữ","ự",
        "ỳ","ý","ỷ","ỹ","ỵ","đ",
        "À","Á","Ả","Ã","Ạ","Ă","Ằ","Ắ","Ẳ","Ẵ","Ặ","Â","Ầ","Ấ","Ẩ","Ẫ","Ậ",
        "È","É","Ẻ","Ẽ","Ẹ","Ê","Ề","Ế","Ể","Ễ","Ệ",
        "Ì","Í","Ỉ","Ĩ","Ị",
        "Ò","Ó","Ỏ","Õ","Ọ","Ô","Ồ","Ố","Ổ","Ỗ","Ộ","Ơ","Ờ","Ớ","Ở","Ỡ","Ợ",
        "Ù","Ú","Ủ","Ũ","Ụ","Ư","Ừ","Ứ","Ử","Ữ","Ự",
        "Ỳ","Ý","Ỷ","Ỹ","Ỵ","Đ"
    };

    private static readonly string[] VniWindowsChars =
    {
        "aø","aù","aû","aõ","aï","aê","aè","aé","aú","aü","aë","aâ","aà","aá","aå","aã","aä",
        "eø","eù","eû","eõ","eï","eâ","eà","eá","eå","eã","eä",
        "ì","í","æ","ó","ò",
        "oø","où","oû","oõ","oï","oâ","oà","oá","oå","oã","oä","ô","ôø","ôù","ôû","ôõ","ôï",
        "uø","uù","uû","uõ","uï","ö","öø","öù","öû","öõ","öï",
        "yø","yù","yû","yõ","î","ñ",
        "AØ","AÙ","AÛ","AÕ","AÏ","AÊ","AÈ","AÉ","AÚ","AÜ","AË","AÂ","AÀ","AÁ","AÅ","AÃ","AÄ",
        "EØ","EÙ","EÛ","EÕ","EÏ","EÂ","EÀ","EÁ","EÅ","EÃ","EÄ",
        "Ì","Í","Æ","Ó","Ò",
        "OØ","OÙ","OÛ","OÕ","OÏ","OÂ","OÀ","OÁ","OÅ","OÃ","OÄ","Ô","ÔØ","ÔÙ","ÔÛ","ÔÕ","ÔÏ",
        "UØ","UÙ","UÛ","UÕ","UÏ","Ö","ÖØ","ÖÙ","ÖÛ","ÖÕ","ÖÏ",
        "YØ","YÙ","YÛ","YÕ","Î","Ñ"
    };

    private static readonly string[] Tcvn3Chars =
    {
        "µ","¸","¶","·","¹","¨","»","¾","¼","½","Æ","©","Ç","Ê","È","É","Ë",
        "Ì","Ð","Î","Ï","Ñ","ª","Ò","Õ","Ó","Ô","Ö",
        "×","Ý","Ø","Ü","Þ",
        "ß","ã","á","â","ä","«","å","è","æ","ç","é","¬","ê","í","ë","ì","î",
        "ï","ó","ñ","ò","ô","­","õ","ø","ö","÷","ù",
        "ú","ý","û","ü","þ","®",
        "µ","¸","¶","·","¹","¡","»","¾","¼","½","Æ","¢","Ç","Ê","È","É","Ë",
        "Ì","Ð","Î","Ï","Ñ","£","Ò","Õ","Ó","Ô","Ö",
        "×","Ý","Ø","Ü","Þ",
        "ß","ã","á","â","ä","¤","å","è","æ","ç","é","¥","ê","í","ë","ì","î",
        "ï","ó","ñ","ò","ô","¦","õ","ø","ö","÷","ù",
        "ú","ý","û","ü","þ","§"
    };

    private static readonly string[] ViqrChars =
    {
        "a`","a'","a?","a~","a.","a(","a(`","a('","a(?","a(~","a(.","a^","a^`","a^'","a^?","a^~","a^.",
        "e`","e'","e?","e~","e.","e^","e^`","e^'","e^?","e^~","e^.",
        "i`","i'","i?","i~","i.",
        "o`","o'","o?","o~","o.","o^","o^`","o^'","o^?","o^~","o^.","o+","o+`","o+'","o+?","o+~","o+.",
        "u`","u'","u?","u~","u.","u+","u+`","u+'","u+?","u+~","u+.",
        "y`","y'","y?","y~","y.","dd",
        "A`","A'","A?","A~","A.","A(","A(`","A('","A(?","A(~","A(.","A^","A^`","A^'","A^?","A^~","A^.",
        "E`","E'","E?","E~","E.","E^","E^`","E^'","E^?","E^~","E^.",
        "I`","I'","I?","I~","I.",
        "O`","O'","O?","O~","O.","O^","O^`","O^'","O^?","O^~","O^.","O+","O+`","O+'","O+?","O+~","O+.",
        "U`","U'","U?","U~","U.","U+","U+`","U+'","U+?","U+~","U+.",
        "Y`","Y'","Y?","Y~","Y.","DD"
    };

    // Standard RFC 1456 VISCII table (duplicate fixed: Ỳ = 0x19/0x9F, Ụ = 0x9E)
    private static readonly string[] VisciiChars =
    {
        "\u00E0","\u00E1","\u00E4","\u00E3","\u00D5","\u00E5","\u00A2","\u00A1","\u00C6","\u00C7","\u00A3","\u00E2","\u00A5","\u00A4","\u00A6","\u00E7","\u00A7",
        "\u00E8","\u00E9","\u00EB","\u00A8","\u00A9","\u00EA","\u00AB","\u00AA","\u00AC","\u00AD","\u00AE",
        "\u00EC","\u00ED","\u00EF","\u00EE","\u00B8",
        "\u00F2","\u00F3","\u00F6","\u00F5","\u00F7","\u00F4","\u00B0","\u00AF","\u00B1","\u00B2","\u00B5","\u00BD","\u00B6","\u00BE","\u00B7","\u00DE","\u00FE",
        "\u00F9","\u00FA","\u00FC","\u00FB","\u00F8","\u00DF","\u00D7","\u00D1","\u00D8","\u00E6","\u00F1",
        "\u00CF","\u00FD","\u00D6","\u00DB","\u00DC","\u00F0",
        "\u00C0","\u00C1","\u00C4","\u00C3","\u0080","\u00C5","\u0082","\u0081","\u0002","\u0005","\u0083","\u00C2","\u0085","\u0084","\u0086","\u0006","\u0087",
        "\u00C8","\u00C9","\u00CB","\u0088","\u0089","\u00CA","\u008B","\u008A","\u008C","\u008D","\u008E",
        "\u00CC","\u00CD","\u009B","\u00CE","\u0098",
        "\u00D2","\u00D3","\u0099","\u009A","\u009F","\u00D4","\u0090","\u008F","\u0091","\u0092","\u0093","\u00B4","\u0096","\u0095","\u0097","\u00B3","\u0094",
        "\u00D9","\u00DA","\u009C","\u009D","\u009E","\u00BF","\u00BB","\u00BA","\u00BC","\u00FF","\u00B9",
        "\u0019","\u00DD","\u0014","\u001E","\u001F","\u00D0"
    };

    private static readonly string[] VpsChars =
    {
        "\u00E0","\u00E1","\u00E4","\u00E3","\u00E5","\u00E6","\u00A2","\u00A1","\u00A3","\u00A4","\u00A5","\u00E2","\u00C0","\u00C1","\u00C2","\u00C3","\u00C4",
        "\u00E8","\u00E9","\u00C8","\u00EB","\u00CB","\u00EA","\u00C9","\u00CA","\u00CC","\u00CE","\u00CF",
        "\u00EC","\u00ED","\u00EE","\u00EF","\u00B8",
        "\u00F2","\u00F3","\u00F5","\u00D5","\u00F7","\u00F4","\u00D0","\u00D1","\u00D2","\u00D3","\u00D4","\u00D6","\u00D8","\u00D7","\u00D9","\u00DA","\u00DB",
        "\u00F9","\u00FA","\u00FB","\u00FC","\u00F8","\u00DC","\u00DE","\u00DD","\u00DF","\u00B3","\u00B9",
        "\u00FF","\u00FD","\u00CF","\u00B5","\u00FE","\u00C7",
        "\u0080","\u0081","\u0082","\u0083","\u0084","\u0085","\u0086","\u0087","\u0088","\u0089","\u008A","\u008B","\u008C","\u008D","\u008E","\u008F","\u0090",
        "\u0091","\u0092","\u0093","\u0094","\u0095","\u0096","\u0097","\u0098","\u0099","\u009A","\u009B",
        "\u00B4","\u00B5","\u00B6","\u00B7","\u00B8",
        "\u00BC","\u00BD","\u00BE","\u00BF","\u00C5","\u00C6","\u00A6","\u00A7","\u00A8","\u00A9","\u00AA","\u00AB","\u00AC","\u00AD","\u00AE","\u00AF","\u00B0",
        "\u00B1","\u00B2","\u00B3","\u00B4","\u00B5","\u00B6","\u00B7","\u00B8","\u00B9","\u00BA","\u00BB",
        "\u00D0","\u00D1","\u00D2","\u00D3","\u00D4","\u00F1"
    };

    private static readonly string[] BkHcm2Chars =
    {
        "aØ","aÙ","aÛ","aÕ","aÏ","aÊ","aÈ","aÉ","aÚ","aÜ","aË","aÂ","aÀ","aÁ","aÅ","aÃ","aÄ",
        "eØ","eÙ","eÛ","eÕ","eÏ","eÂ","eÀ","eÁ","eÅ","eÃ","eÄ",
        "ì","í","æ","ó","ò",
        "oØ","oÙ","oÛ","oÕ","oÏ","oÂ","oÀ","oÁ","oÅ","oÃ","oÄ","ô","ôØ","ôÙ","ôÛ","ôÕ","ôÏ",
        "uØ","uÙ","uÛ","uÕ","uÏ","ö","öØ","öÙ","öÛ","öÕ","öÏ",
        "yØ","yÙ","yÛ","yÕ","î","ñ",
        "AØ","AÙ","AÛ","AÕ","AÏ","AÊ","AÈ","AÉ","AÚ","AÜ","AË","AÂ","AÀ","AÁ","AÅ","AÃ","AÄ",
        "EØ","EÙ","EÛ","EÕ","EÏ","EÂ","EÀ","EÁ","EÅ","EÃ","EÄ",
        "Ì","Í","Æ","Ó","Ò",
        "OØ","OÙ","OÛ","OÕ","OÏ","OÂ","OÀ","OÁ","OÅ","OÃ","OÄ","Ô","ÔØ","ÔÙ","ÔÛ","ÔÕ","ÔÏ",
        "UØ","UÙ","UÛ","UÕ","UÏ","Ö","ÖØ","ÖÙ","ÖÛ","ÖÕ","ÖÏ",
        "YØ","YÙ","YÛ","YÕ","Î","Ñ"
    };

    private static readonly string[] BkHcm1Chars =
    {
        "\u00C1","\u00C0","\u00C2","\u00C3","\u00C4","\u00C5","\u00C7","\u00C6","\u00C8","\u00C9","\u00CA","\u00CB","\u00CD","\u00CC","\u00CE","\u00CF","\u00D0",
        "\u00D2","\u00D1","\u00D3","\u00D4","\u00D5","\u00D6","\u00D8","\u00D7","\u00D9","\u00DA","\u00DB",
        "\u00DD","\u00DC","\u00DE","\u00DF","\u00E0",
        "\u00E2","\u00E1","\u00E3","\u00E4","\u00E5","\u00E6","\u00E8","\u00E7","\u00E9","\u00EA","\u00EB","\u00EC","\u00EE","\u00ED","\u00EF","\u00F0","\u00F1",
        "\u00F3","\u00F2","\u00F4","\u00F5","\u00F6","\u00F7","\u00F9","\u00F8","\u00FA","\u00FB","\u00FC",
        "\u00FE","\u00FD","\u00FF","\u00A1","\u00A2","\u00BF",
        "\u00C1","\u00C0","\u00C2","\u00C3","\u00C4","\u00A3","\u00C7","\u00C6","\u00C8","\u00C9","\u00CA","\u00A4","\u00CD","\u00CC","\u00CE","\u00CF","\u00D0",
        "\u00D2","\u00D1","\u00D3","\u00D4","\u00D5","\u00A5","\u00D8","\u00D7","\u00D9","\u00DA","\u00DB",
        "\u00DD","\u00DC","\u00DE","\u00DF","\u00E0",
        "\u00E2","\u00E1","\u00E3","\u00E4","\u00E5","\u00A6","\u00E8","\u00E7","\u00E9","\u00EA","\u00EB","\u00A7","\u00EE","\u00ED","\u00EF","\u00F0","\u00F1",
        "\u00F3","\u00F2","\u00F4","\u00F5","\u00F6","\u00A8","\u00F9","\u00F8","\u00FA","\u00FB","\u00FC",
        "\u00FE","\u00FD","\u00FF","\u00A1","\u00A2","\u00A9"
    };

    private static readonly string[] VietwareXChars = VniWindowsChars;
    private static readonly string[] VietwareFChars = Tcvn3Chars;
    private static readonly string[] VnuChars = VniWindowsChars;

    private static readonly Dictionary<char, int> UnicodeToIndex = BuildUnicodeIndex();

    private static Dictionary<char, int> BuildUnicodeIndex()
    {
        var map = new Dictionary<char, int>(UnicodeChars.Length);
        for (int i = 0; i < UnicodeChars.Length; i++) map[UnicodeChars[i][0]] = i;
        return map;
    }

    public static string GetEncodingDisplayName(CharacterEncodingType enc) => enc switch
    {
        CharacterEncodingType.Unicode => "Unicode",
        CharacterEncodingType.VniWindows => "VNI Windows",
        CharacterEncodingType.Tcvn3Abc => "TCVN3 (ABC)",
        CharacterEncodingType.Viqr => "VIQR",
        CharacterEncodingType.Utf8Literal => "UTF-8 Literal",
        CharacterEncodingType.UnicodeCompound => "Unicode tổ hợp",
        CharacterEncodingType.Cp1258 => "Vietnamese locale CP 1258",
        CharacterEncodingType.NcrDecimal => "NCR Decimal",
        CharacterEncodingType.NcrHex => "NCR Hex",
        CharacterEncodingType.Viscii => "VISCII",
        CharacterEncodingType.Vps => "VPS",
        CharacterEncodingType.BkHcm2 => "BK HCM 2",
        CharacterEncodingType.BkHcm1 => "BK HCM 1",
        CharacterEncodingType.VietwareX => "Vietware X",
        CharacterEncodingType.VietwareF => "Vietware F",
        CharacterEncodingType.XUtf8 => "X UTF-8",
        CharacterEncodingType.UnicodeCString => "Unicode C String",
        CharacterEncodingType.Vnu => "VNU",
        _ => enc.ToString()
    };

    public static string FromUnicode(string unicodeText, CharacterEncodingType target)
    {
        if (string.IsNullOrEmpty(unicodeText)) return unicodeText;
        string nfc = unicodeText.IsNormalized(NormalizationForm.FormC) ? unicodeText : unicodeText.Normalize(NormalizationForm.FormC);

        return target switch
        {
            CharacterEncodingType.Unicode => nfc,
            CharacterEncodingType.UnicodeCompound => nfc.Normalize(NormalizationForm.FormD),
            CharacterEncodingType.Cp1258 => ToCp1258(nfc),
            CharacterEncodingType.NcrDecimal => ToNcr(nfc, hex: false),
            CharacterEncodingType.NcrHex => ToNcr(nfc, hex: true),
            CharacterEncodingType.Utf8Literal => Encoding.Latin1.GetString(Encoding.UTF8.GetBytes(nfc)),
            CharacterEncodingType.XUtf8 => ToXUtf8(nfc),
            CharacterEncodingType.UnicodeCString => ToUnicodeCString(nfc),
            CharacterEncodingType.VniWindows => MapFromTable(nfc, VniWindowsChars),
            CharacterEncodingType.Tcvn3Abc => MapFromTable(nfc, Tcvn3Chars),
            CharacterEncodingType.Viqr => MapFromTable(nfc, ViqrChars),
            CharacterEncodingType.Viscii => MapFromTable(nfc, VisciiChars),
            CharacterEncodingType.Vps => MapFromTable(nfc, VpsChars),
            CharacterEncodingType.BkHcm2 => MapFromTable(nfc, BkHcm2Chars),
            CharacterEncodingType.BkHcm1 => MapFromTable(nfc, BkHcm1Chars),
            CharacterEncodingType.VietwareX => MapFromTable(nfc, VietwareXChars),
            CharacterEncodingType.VietwareF => MapFromTable(nfc, VietwareFChars),
            CharacterEncodingType.Vnu => MapFromTable(nfc, VnuChars),
            _ => nfc
        };
    }

    public static string ToUnicode(string input, CharacterEncodingType source)
    {
        if (string.IsNullOrEmpty(input)) return input;

        return source switch
        {
            CharacterEncodingType.Unicode or CharacterEncodingType.UnicodeCompound or CharacterEncodingType.Cp1258 =>
                input.Normalize(NormalizationForm.FormC),
            CharacterEncodingType.NcrDecimal => Regex.Replace(input, @"&#(\d+);", m =>
                int.TryParse(m.Groups[1].Value, out int cp) ? char.ConvertFromUtf32(cp) : m.Value),
            CharacterEncodingType.NcrHex => Regex.Replace(input, @"&#[xX]([0-9a-fA-F]+);", m =>
                int.TryParse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp)
                    ? char.ConvertFromUtf32(cp) : m.Value),
            CharacterEncodingType.Utf8Literal => Encoding.UTF8.GetString(Encoding.Latin1.GetBytes(input)),
            CharacterEncodingType.XUtf8 => FromXUtf8(input),
            CharacterEncodingType.UnicodeCString => Regex.Replace(input, @"\\u([0-9a-fA-F]{4})", m =>
                ((char)System.Convert.ToInt32(m.Groups[1].Value, 16)).ToString()),
            CharacterEncodingType.VniWindows => ReverseMapFromTable(input, VniWindowsChars, false),
            CharacterEncodingType.Tcvn3Abc => ReverseMapFromTable(input, Tcvn3Chars, smartTcvnCase: true),
            CharacterEncodingType.Viqr => ReverseMapFromTable(input, ViqrChars, false),
            CharacterEncodingType.Viscii => ReverseMapFromTable(input, VisciiChars, false),
            CharacterEncodingType.Vps => ReverseMapFromTable(input, VpsChars, false),
            CharacterEncodingType.BkHcm2 => ReverseMapFromTable(input, BkHcm2Chars, false),
            CharacterEncodingType.BkHcm1 => ReverseMapFromTable(input, BkHcm1Chars, false),
            CharacterEncodingType.VietwareX => ReverseMapFromTable(input, VietwareXChars, false),
            CharacterEncodingType.VietwareF => ReverseMapFromTable(input, VietwareFChars, smartTcvnCase: true),
            CharacterEncodingType.Vnu => ReverseMapFromTable(input, VnuChars, false),
            _ => input
        };
    }

    public static string Convert(string text, CharacterEncodingType source, CharacterEncodingType target)
    {
        if (string.IsNullOrEmpty(text) || source == target) return text;
        string uni = ToUnicode(text, source);
        return FromUnicode(uni, target);
    }

    private static string MapFromTable(string nfc, string[] table)
    {
        var sb = new StringBuilder(nfc.Length + 16);
        foreach (char c in nfc)
        {
            if (UnicodeToIndex.TryGetValue(c, out int idx)) sb.Append(table[idx]);
            else sb.Append(c);
        }
        return sb.ToString();
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string[], (string Token, string Uni)[]> ReverseCache = new();

    private static (string Token, string Uni)[] GetSortedReversePairs(string[] table)
    {
        return ReverseCache.GetOrAdd(table, t =>
        {
            var pairs = new List<(string Token, string Uni)>(t.Length);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < t.Length; i++)
            {
                if (seen.Add(t[i]))
                    pairs.Add((t[i], UnicodeChars[i]));
            }
            pairs.Sort((a, b) => b.Token.Length.CompareTo(a.Token.Length));
            return pairs.ToArray();
        });
    }

    private static string ReverseMapFromTable(string input, string[] table, bool smartTcvnCase)
    {
        var pairs = GetSortedReversePairs(table);

        var sb = new StringBuilder(input.Length);
        var vi = new CultureInfo("vi-VN");
        int pos = 0;
        while (pos < input.Length)
        {
            bool matched = false;
            foreach (var (token, uni) in pairs)
            {
                if (token.Length > 0 && pos + token.Length <= input.Length &&
                    string.CompareOrdinal(input, pos, token, 0, token.Length) == 0)
                {
                    string outChar = uni;
                    if (smartTcvnCase && char.IsLower(uni[0]))
                    {
                        bool prevUpper = pos > 0 && char.IsUpper(input[pos - 1]);
                        bool nextUpper = pos + token.Length < input.Length && char.IsUpper(input[pos + token.Length]);
                        if (prevUpper || nextUpper)
                            outChar = uni.ToUpper(vi);
                    }
                    sb.Append(outChar);
                    pos += token.Length;
                    matched = true;
                    break;
                }
            }
            if (!matched)
            {
                sb.Append(input[pos]);
                pos++;
            }
        }
        return sb.ToString();
    }

    private static string ToCp1258(string nfc)
    {
        var sb = new StringBuilder(nfc.Length * 2);
        foreach (char c in nfc)
        {
            if (UnicodeToIndex.ContainsKey(c) && "âăêôơưđÂĂÊÔƠƯĐ".IndexOf(c) < 0)
                sb.Append(c.ToString().Normalize(NormalizationForm.FormD));
            else
                sb.Append(c);
        }
        return sb.ToString();
    }

    private static string ToNcr(string nfc, bool hex)
    {
        var sb = new StringBuilder(nfc.Length * 2);
        foreach (char c in nfc)
            sb.Append(c > 127 ? (hex ? $"&#x{(int)c:X4};" : $"&#{(int)c};") : c.ToString());
        return sb.ToString();
    }

    private static string ToXUtf8(string nfc)
    {
        var sb = new StringBuilder();
        foreach (char c in nfc)
        {
            if (c > 127)
            {
                foreach (byte b in Encoding.UTF8.GetBytes(c.ToString()))
                    sb.Append($"\\x{b:x2}");
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }

    private static string FromXUtf8(string text)
    {
        return Regex.Replace(text, @"(?:\\x[0-9a-fA-F]{2})+", m =>
        {
            var matches = Regex.Matches(m.Value, @"\\x([0-9a-fA-F]{2})");
            byte[] bytes = matches.Select(x => System.Convert.ToByte(x.Groups[1].Value, 16)).ToArray();
            return Encoding.UTF8.GetString(bytes);
        });
    }

    private static string ToUnicodeCString(string nfc)
    {
        var sb = new StringBuilder();
        foreach (char c in nfc)
            sb.Append(c > 127 ? $"\\u{(int)c:x4}" : c.ToString());
        return sb.ToString();
    }

    public static string RemoveAccents(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        string nfd = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(nfd.Length);
        foreach (char c in nfd)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c switch { 'đ' => 'd', 'Đ' => 'D', _ => c });
        }
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    public static string ToSentenceCase(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var vi = new CultureInfo("vi-VN");
        var sb = new StringBuilder(text.Length);
        bool capNext = true;
        foreach (char c in text)
        {
            if (capNext && char.IsLetter(c))
            {
                sb.Append(char.ToUpper(c, vi));
                capNext = false;
            }
            else
            {
                sb.Append(char.ToLower(c, vi));
                if (c is '.' or '!' or '?' or '\n') capNext = true;
            }
        }
        return sb.ToString();
    }

    public static string ToTitleCase(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var vi = new CultureInfo("vi-VN");
        var sb = new StringBuilder(text.Length);
        bool newWord = true;
        foreach (char c in text)
        {
            if (char.IsLetter(c))
            {
                sb.Append(newWord ? char.ToUpper(c, vi) : char.ToLower(c, vi));
                newWord = false;
            }
            else
            {
                sb.Append(c);
                newWord = char.IsWhiteSpace(c) || c is '-' or '/' or '(' or '"';
            }
        }
        return sb.ToString();
    }

    public static bool ConvertClipboard(
        CharacterEncodingType source,
        CharacterEncodingType target,
        bool preserveWordRtf,
        bool removeAccents = false,
        string? caseMode = null)
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                var dataObj = Clipboard.GetDataObject();
                if (dataObj == null) return false;

                string? plainText = null;
                if (dataObj.GetDataPresent(DataFormats.UnicodeText))
                    plainText = dataObj.GetData(DataFormats.UnicodeText) as string;
                else if (dataObj.GetDataPresent(DataFormats.Text))
                    plainText = dataObj.GetData(DataFormats.Text) as string;

                if (string.IsNullOrEmpty(plainText)) return false;

                string Transform(string s)
                {
                    string res = Convert(s, source, target);
                    if (removeAccents) res = RemoveAccents(res);
                    res = caseMode switch
                    {
                        "UPPER" => res.ToUpper(new CultureInfo("vi-VN")),
                        "LOWER" => res.ToLower(new CultureInfo("vi-VN")),
                        "SENTENCE" => ToSentenceCase(res),
                        "TITLE" => ToTitleCase(res),
                        _ => res
                    };
                    return res;
                }

                string convertedPlain = Transform(plainText);
                var newData = new DataObject();
                newData.SetData(DataFormats.UnicodeText, convertedPlain);
                newData.SetData(DataFormats.Text, convertedPlain);

                if (preserveWordRtf && dataObj.GetDataPresent(DataFormats.Rtf))
                {
                    if (dataObj.GetData(DataFormats.Rtf) is string rtf && !string.IsNullOrEmpty(rtf))
                    {
                        string convertedRtf = ConvertRtfTextPreservingTags(rtf, Transform);
                        newData.SetData(DataFormats.Rtf, convertedRtf);
                    }
                }

                Clipboard.SetDataObject(newData, true);
                return true;
            }
            catch
            {
                Thread.Sleep(35);
            }
        }
        return false;
    }

    private static string ConvertRtfTextPreservingTags(string rtf, Func<string, string> transform)
    {
        var result = new StringBuilder(rtf.Length);
        var textBuf = new StringBuilder();
        int i = 0;

        void FlushText()
        {
            if (textBuf.Length == 0) return;
            string converted = transform(textBuf.ToString());
            foreach (char c in converted)
            {
                if (c > 127) result.Append($@"\u{(short)c}?");
                else if (c == '\\' || c == '{' || c == '}') result.Append('\\').Append(c);
                else result.Append(c);
            }
            textBuf.Clear();
        }

        while (i < rtf.Length)
        {
            char c = rtf[i];
            if (c == '{' || c == '}') { FlushText(); result.Append(c); i++; }
            else if (c == '\\')
            {
                if (i + 3 < rtf.Length && rtf[i + 1] == '\'' &&
                    byte.TryParse(rtf.Substring(i + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
                {
                    textBuf.Append((char)b);
                    i += 4;
                    continue;
                }
                if (i + 2 < rtf.Length && rtf[i + 1] == 'u' && (char.IsDigit(rtf[i + 2]) || rtf[i + 2] == '-'))
                {
                    int start = i + 2;
                    int end = start + (rtf[start] == '-' ? 1 : 0);
                    while (end < rtf.Length && char.IsDigit(rtf[end])) end++;
                    if (short.TryParse(rtf.Substring(start, end - start), out short uval))
                    {
                        textBuf.Append((char)uval);
                        i = end;
                        if (i < rtf.Length && rtf[i] == ' ') i++;
                        if (i < rtf.Length && rtf[i] == '?') i++;
                        continue;
                    }
                }

                FlushText();
                int ctrlStart = i++;
                if (i < rtf.Length && char.IsLetter(rtf[i]))
                {
                    while (i < rtf.Length && char.IsLetter(rtf[i])) i++;
                    if (i < rtf.Length && (rtf[i] == '-' || char.IsDigit(rtf[i])))
                    {
                        if (rtf[i] == '-') i++;
                        while (i < rtf.Length && char.IsDigit(rtf[i])) i++;
                    }
                    if (i < rtf.Length && rtf[i] == ' ') i++;
                }
                else if (i < rtf.Length) i++;
                result.Append(rtf, ctrlStart, i - ctrlStart);
            }
            else if (c == '\r' || c == '\n') { FlushText(); result.Append(c); i++; }
            else { textBuf.Append(c); i++; }
        }
        FlushText();
        return result.ToString();
    }
}
