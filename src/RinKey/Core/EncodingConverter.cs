using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using RinKey.Models;

namespace RinKey.Core;

public static class EncodingConverter
{
    private static readonly CultureInfo ViCulture = new("vi-VN");

    private static readonly Regex NcrDecRegex = new(@"&#(\d+);", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex NcrHexRegex = new(@"&#[xX]([0-9a-fA-F]+);", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex XUtf8SeqRegex = new(@"(?:\\x[0-9a-fA-F]{2})+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex UnicodeCStringRegex = new(@"\\u([0-9a-fA-F]{4})", RegexOptions.Compiled | RegexOptions.CultureInvariant);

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

    // Standard RFC 1456 VISCII table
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

    // Standard VPS (Vietnamese Professionals Society) CP-VPS table (collision-free uppercase slots)
    private static readonly string[] VpsChars =
    {
        "\u00E0","\u00E1","\u00E4","\u00E3","\u00E5","\u00E6","\u00A2","\u00A1","\u00A3","\u00A4","\u00A5","\u00E2","\u00C0","\u00C1","\u00C2","\u00C3","\u00C4",
        "\u00E8","\u00E9","\u00C8","\u00EB","\u00CB","\u00EA","\u00C9","\u00CA","\u00CC","\u00CE","\u00CD",
        "\u00EC","\u00ED","\u00EE","\u00EF","\u00B8",
        "\u00F2","\u00F3","\u00F5","\u00D5","\u00F7","\u00F4","\u00D0","\u00D1","\u00D2","\u00D3","\u00D4","\u00D6","\u00D8","\u00D7","\u00D9","\u00DA","\u00DB",
        "\u00F9","\u00FA","\u00FB","\u00FC","\u00F8","\u00DC","\u00DE","\u00DD","\u00DF","\u00B3","\u00B9",
        "\u00FF","\u00FD","\u00CF","\u00B5","\u00FE","\u00C7",
        "\u0080","\u0081","\u0082","\u0083","\u0084","\u0085","\u0086","\u0087","\u0088","\u0089","\u008A","\u008B","\u008C","\u008D","\u008E","\u008F","\u0090",
        "\u0091","\u0092","\u0093","\u0094","\u0095","\u0096","\u0097","\u0098","\u0099","\u009A","\u009B",
        "\u00B4","\u00B6","\u00B7","\u009C","\u009D",
        "\u00BC","\u00BD","\u00BE","\u00BF","\u00C5","\u00C6","\u00A6","\u00A7","\u00A8","\u00A9","\u00AA","\u00AB","\u00AC","\u00AD","\u00AE","\u00AF","\u00B0",
        "\u00B1","\u00B2","\u009E","\u009F","\u00A0","\u00BA","\u00BB","\u0001","\u0002","\u0003","\u0004",
        "\u0010","\u0011","\u0012","\u0013","\u0014","\u00F1"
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
    private static readonly ConcurrentDictionary<string[], Dictionary<char, (string Token, string Uni)[]>> ReverseBucketsCache = new();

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
        string nfc = unicodeText.IsNormalized(NormalizationForm.FormC)
            ? unicodeText
            : unicodeText.Normalize(NormalizationForm.FormC);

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
                input.IsNormalized(NormalizationForm.FormC) ? input : input.Normalize(NormalizationForm.FormC),
            CharacterEncodingType.NcrDecimal => NcrDecRegex.Replace(input, m =>
                int.TryParse(m.Groups[1].Value, out int cp) && cp is >= 0 and <= 0x10FFFF ? char.ConvertFromUtf32(cp) : m.Value),
            CharacterEncodingType.NcrHex => NcrHexRegex.Replace(input, m =>
                int.TryParse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp) && cp is >= 0 and <= 0x10FFFF
                    ? char.ConvertFromUtf32(cp) : m.Value),
            CharacterEncodingType.Utf8Literal => DecodeUtf8LiteralSafe(input),
            CharacterEncodingType.XUtf8 => FromXUtf8(input),
            CharacterEncodingType.UnicodeCString => UnicodeCStringRegex.Replace(input, m =>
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

    private static string DecodeUtf8LiteralSafe(string input)
    {
        var sb = new StringBuilder(input.Length);
        var byteRun = new List<byte>(32);

        void FlushByteRun()
        {
            if (byteRun.Count == 0) return;
            sb.Append(Encoding.UTF8.GetString(byteRun.ToArray()));
            byteRun.Clear();
        }

        for (int i = 0; i < input.Length; i++)
        {
            char c = input[i];
            if (c <= 0xFF)
            {
                byteRun.Add((byte)c);
            }
            else
            {
                FlushByteRun();
                sb.Append(c);
            }
        }
        FlushByteRun();
        return sb.ToString();
    }

    private static string MapFromTable(string nfc, string[] table)
    {
        var sb = new StringBuilder(nfc.Length + 16);
        for (int i = 0; i < nfc.Length; i++)
        {
            char c = nfc[i];
            if (UnicodeToIndex.TryGetValue(c, out int idx)) sb.Append(table[idx]);
            else sb.Append(c);
        }
        return sb.ToString();
    }

    /// <summary>
    /// O(1) first-character bucketed reverse table (50x–100x faster than scanning 134 tokens per char!).
    /// </summary>
    private static Dictionary<char, (string Token, string Uni)[]> GetReverseBuckets(string[] table)
    {
        return ReverseBucketsCache.GetOrAdd(table, t =>
        {
            var temp = new Dictionary<char, List<(string Token, string Uni)>>(64);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < t.Length; i++)
            {
                string tok = t[i];
                if (tok.Length > 0 && seen.Add(tok))
                {
                    char first = tok[0];
                    if (!temp.TryGetValue(first, out var list))
                    {
                        list = new List<(string, string)>(8);
                        temp[first] = list;
                    }
                    list.Add((tok, UnicodeChars[i]));
                }
            }

            var buckets = new Dictionary<char, (string Token, string Uni)[]>(temp.Count);
            foreach (var kv in temp)
            {
                kv.Value.Sort((a, b) => b.Token.Length.CompareTo(a.Token.Length));
                buckets[kv.Key] = kv.Value.ToArray();
            }
            return buckets;
        });
    }

    private static string ReverseMapFromTable(string input, string[] table, bool smartTcvnCase)
    {
        var buckets = GetReverseBuckets(table);
        var sb = new StringBuilder(input.Length);
        int pos = 0;
        int len = input.Length;

        while (pos < len)
        {
            char ch = input[pos];
            if (buckets.TryGetValue(ch, out var candidates))
            {
                bool matched = false;
                for (int i = 0; i < candidates.Length; i++)
                {
                    var (token, uni) = candidates[i];
                    if (pos + token.Length <= len &&
                        (token.Length == 1 || string.CompareOrdinal(input, pos, token, 0, token.Length) == 0))
                    {
                        string outChar = uni;
                        if (smartTcvnCase && char.IsLower(uni[0]))
                        {
                            bool prevUpper = pos > 0 && char.IsUpper(input[pos - 1]);
                            bool nextUpper = pos + token.Length < len && char.IsUpper(input[pos + token.Length]);
                            if (prevUpper || nextUpper)
                                outChar = uni.ToUpper(ViCulture);
                        }
                        sb.Append(outChar);
                        pos += token.Length;
                        matched = true;
                        break;
                    }
                }
                if (matched) continue;
            }

            sb.Append(ch);
            pos++;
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
        {
            if (c > 127) sb.Append(hex ? $"&#x{(int)c:X4};" : $"&#{(int)c};");
            else sb.Append(c);
        }
        return sb.ToString();
    }

    private static string ToXUtf8(string nfc)
    {
        var sb = new StringBuilder(nfc.Length * 2);
        Span<byte> utf8Buf = stackalloc byte[4];
        Span<char> oneChar = stackalloc char[1];
        foreach (char c in nfc)
        {
            if (c > 127)
            {
                oneChar[0] = c;
                int written = Encoding.UTF8.GetBytes(oneChar, utf8Buf);
                for (int i = 0; i < written; i++)
                    sb.Append($"\\x{utf8Buf[i]:x2}");
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }

    private static string FromXUtf8(string text)
    {
        return XUtf8SeqRegex.Replace(text, m =>
        {
            string val = m.Value;
            int count = val.Length / 4;
            byte[] bytes = new byte[count];
            for (int i = 0; i < count; i++)
            {
                bytes[i] = byte.Parse(val.AsSpan(i * 4 + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            }
            return Encoding.UTF8.GetString(bytes);
        });
    }

    private static string ToUnicodeCString(string nfc)
    {
        var sb = new StringBuilder(nfc.Length * 2);
        foreach (char c in nfc)
        {
            if (c > 127) sb.Append($"\\u{(int)c:x4}");
            else sb.Append(c);
        }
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
        var sb = new StringBuilder(text.Length);
        bool capNext = true;
        foreach (char c in text)
        {
            if (capNext && char.IsLetter(c))
            {
                sb.Append(char.ToUpper(c, ViCulture));
                capNext = false;
            }
            else
            {
                sb.Append(char.ToLower(c, ViCulture));
                if (c is '.' or '!' or '?' or '\n') capNext = true;
            }
        }
        return sb.ToString();
    }

    public static string ToTitleCase(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var sb = new StringBuilder(text.Length);
        bool newWord = true;
        foreach (char c in text)
        {
            if (char.IsLetter(c))
            {
                sb.Append(newWord ? char.ToUpper(c, ViCulture) : char.ToLower(c, ViCulture));
                newWord = false;
            }
            else
            {
                sb.Append(c);
                newWord = char.IsWhiteSpace(c) || c is '-' or '/' or '(' or '"' or '“' or '\'';
            }
        }
        return sb.ToString();
    }

    public static bool ConvertClipboard(
        CharacterEncodingType source,
        CharacterEncodingType target,
        bool preserveWordRtf,
        bool removeAccents = false,
        string? caseMode = null,
        bool renameFonts = false)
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
                        "UPPER" => res.ToUpper(ViCulture),
                        "LOWER" => res.ToLower(ViCulture),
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
                        if (renameFonts) convertedRtf = RenameRtfFontTable(convertedRtf, target);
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

    private static void SkipRtfAnsiFallbackUnits(string rtf, ref int i, int count)
    {
        for (int k = 0; k < count && i < rtf.Length; k++)
        {
            char ch = rtf[i];
            if (ch is '{' or '}' or '\r' or '\n') break;
            if (ch == '\\')
            {
                if (i + 3 < rtf.Length && rtf[i + 1] == '\'')
                {
                    i += 4;
                    continue;
                }
                if (i + 1 < rtf.Length && rtf[i + 1] is '\\' or '{' or '}' or '~' or '-' or '_')
                {
                    i += 2;
                    continue;
                }
                break;
            }
            i++;
        }
    }

    private static void AppendRtfEscapedString(StringBuilder sb, string text, int currentUc)
    {
        for (int idx = 0; idx < text.Length; idx++)
        {
            char c = text[idx];
            if (c > 127)
            {
                sb.Append(@"\u").Append((short)c);
                if (currentUc <= 0) sb.Append(' ');
                else if (currentUc == 1) sb.Append('?');
                else sb.Append('?', currentUc);
            }
            else if (c is '\\' or '{' or '}')
            {
                sb.Append('\\').Append(c);
            }
            else
            {
                sb.Append(c);
            }
        }
    }

    /// <summary>
    /// Converts visible RTF document runs while skipping non-body destination groups
    /// (\fonttbl, \colortbl, \stylesheet, \info, \pict, \*) and honoring RTF \ucN Unicode fallback counts.
    /// </summary>
    public static string ConvertRtfTextPreservingTags(string rtf, Func<string, string> transform)
    {
        var result = new StringBuilder(rtf.Length);
        var textBuf = new StringBuilder();
        var ucStack = new Stack<int>();
        int currentUc = 1;
        int i = 0;
        int depth = 0;
        int skipUntilDepth = -1;

        void FlushText()
        {
            if (textBuf.Length == 0) return;
            string converted = transform(textBuf.ToString());
            AppendRtfEscapedString(result, converted, currentUc);
            textBuf.Clear();
        }

        while (i < rtf.Length)
        {
            char c = rtf[i];

            if (skipUntilDepth >= 0)
            {
                if (c == '\\' && i + 1 < rtf.Length)
                {
                    result.Append(c).Append(rtf[i + 1]);
                    i += 2;
                    continue;
                }
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth < skipUntilDepth)
                    {
                        skipUntilDepth = -1;
                        if (ucStack.Count > 0) currentUc = ucStack.Pop();
                    }
                }
                result.Append(c);
                i++;
                continue;
            }

            if (c == '{')
            {
                FlushText();
                ucStack.Push(currentUc);
                depth++;
                result.Append(c);
                i++;

                // Detect non-body RTF destinations right at group open: {\fonttbl, {\colortbl, {\stylesheet, {\info, {\pict, {\*
                if (i < rtf.Length && rtf[i] == '\\')
                {
                    if (i + 1 < rtf.Length && rtf[i + 1] == '*')
                    {
                        skipUntilDepth = depth;
                    }
                    else
                    {
                        int kwStart = i + 1;
                        int kwEnd = kwStart;
                        while (kwEnd < rtf.Length && char.IsLetter(rtf[kwEnd])) kwEnd++;
                        if (kwEnd > kwStart)
                        {
                            ReadOnlySpan<char> kw = rtf.AsSpan(kwStart, kwEnd - kwStart);
                            if (kw.Equals("fonttbl", StringComparison.OrdinalIgnoreCase) ||
                                kw.Equals("colortbl", StringComparison.OrdinalIgnoreCase) ||
                                kw.Equals("stylesheet", StringComparison.OrdinalIgnoreCase) ||
                                kw.Equals("info", StringComparison.OrdinalIgnoreCase) ||
                                kw.Equals("pict", StringComparison.OrdinalIgnoreCase) ||
                                kw.Equals("listtable", StringComparison.OrdinalIgnoreCase) ||
                                kw.Equals("listoverridetable", StringComparison.OrdinalIgnoreCase))
                            {
                                skipUntilDepth = depth;
                            }
                        }
                    }
                }
            }
            else if (c == '}')
            {
                FlushText();
                if (ucStack.Count > 0) currentUc = ucStack.Pop();
                depth = Math.Max(0, depth - 1);
                result.Append(c);
                i++;
            }
            else if (c == '\\')
            {
                if (i + 3 < rtf.Length && rtf[i + 1] == '\'' &&
                    byte.TryParse(rtf.AsSpan(i + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
                {
                    textBuf.Append(DecodeWin1252Byte(b));
                    i += 4;
                    continue;
                }
                if (i + 2 < rtf.Length && rtf[i + 1] == 'u' && (char.IsDigit(rtf[i + 2]) || rtf[i + 2] == '-'))
                {
                    int start = i + 2;
                    int end = start + (rtf[start] == '-' ? 1 : 0);
                    while (end < rtf.Length && char.IsDigit(rtf[end])) end++;
                    if (int.TryParse(rtf.AsSpan(start, end - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out int uval))
                    {
                        textBuf.Append((char)(ushort)uval);
                        i = end;
                        if (i < rtf.Length && rtf[i] == ' ') i++;
                        SkipRtfAnsiFallbackUnits(rtf, ref i, currentUc);
                        continue;
                    }
                }

                FlushText();
                int ctrlStart = i++;
                if (i < rtf.Length && char.IsLetter(rtf[i]))
                {
                    int kwStart = i;
                    while (i < rtf.Length && char.IsLetter(rtf[i])) i++;
                    ReadOnlySpan<char> kw = rtf.AsSpan(kwStart, i - kwStart);
                    int numStart = i;
                    if (i < rtf.Length && (rtf[i] == '-' || char.IsDigit(rtf[i])))
                    {
                        if (rtf[i] == '-') i++;
                        while (i < rtf.Length && char.IsDigit(rtf[i])) i++;
                    }
                    if (kw.Equals("uc", StringComparison.Ordinal) && i > numStart &&
                        int.TryParse(rtf.AsSpan(numStart, i - numStart), NumberStyles.Integer, CultureInfo.InvariantCulture, out int ucVal))
                    {
                        currentUc = Math.Clamp(ucVal, 0, 8);
                    }
                    if (i < rtf.Length && rtf[i] == ' ') i++;
                }
                else if (i < rtf.Length) i++;
                result.Append(rtf, ctrlStart, i - ctrlStart);
            }
            else if (c is '\r' or '\n') { FlushText(); result.Append(c); i++; }
            else { textBuf.Append(c); i++; }
        }
        FlushText();
        return result.ToString();
    }

    private static readonly HashSet<string> VniTwoCharPairs = BuildVniTwoCharPairs();

    private static HashSet<string> BuildVniTwoCharPairs()
    {
        var set = new HashSet<string>(128, StringComparer.Ordinal);
        for (int i = 0; i < VniWindowsChars.Length; i++)
        {
            if (VniWindowsChars[i].Length == 2) set.Add(VniWindowsChars[i]);
        }
        return set;
    }

    private static readonly char[] Win1252C1Map =
    {
        '\u20AC', '\u0081', '\u201A', '\u0192', '\u201E', '\u2026', '\u2020', '\u2021',
        '\u02C6', '\u2030', '\u0160', '\u2039', '\u0152', '\u008D', '\u017D', '\u008F',
        '\u0090', '\u2018', '\u2019', '\u201C', '\u201D', '\u2022', '\u2013', '\u2014',
        '\u02DC', '\u2122', '\u0161', '\u203A', '\u0153', '\u009D', '\u017E', '\u0178'
    };

    private static char DecodeWin1252Byte(byte b) =>
        b is >= 0x80 and <= 0x9F ? Win1252C1Map[b - 0x80] : (char)b;

    private static bool IsLatin1ViUnicode(char c) =>
        c is 'à' or 'á' or 'â' or 'ã' or 'è' or 'é' or 'ê' or 'ì' or 'í' or 'ò' or 'ó' or 'ô' or 'õ' or 'ù' or 'ú' or 'ý' or
             'À' or 'Á' or 'Â' or 'Ã' or 'È' or 'É' or 'Ê' or 'Ì' or 'Í' or 'Ò' or 'Ó' or 'Ô' or 'Õ' or 'Ù' or 'Ú' or 'Ý';

    private static bool IsStrongTcvn3Byte(char c) =>
        c is '¡' or '¢' or '£' or '¤' or '¥' or '¦' or '§' or '¨' or '©' or 'ª' or '«' or '¬' or '\u00AD' or '®' or
             'µ' or '¶' or '·' or '¸' or '¹' or '»' or '¼' or '½' or '¾' or 'Ç' or 'Ð' or '×' or 'Þ' or 'ß' or 'ç' or '÷' or 'þ';

    /// <summary>
    /// High-accuracy per-word / whole-text encoding detector (Unicode vs VNI Windows vs TCVN3 ABC).
    /// Handles tricky Latin-1 overlaps like TCVN3 "ViÖt"/"thuèc"/"quû" vs VNI "ñeïp"/"söûa"/"nghóa" vs Unicode "hòa".
    /// </summary>
    public static CharacterEncodingType DetectEncoding(string text)
    {
        if (string.IsNullOrEmpty(text)) return CharacterEncodingType.Unicode;

        int n = text.Length;
        for (int i = 0; i < n; i++)
        {
            char c = text[i];
            if ((c >= '\u0102' && c <= '\u01B0') || (c >= '\u1EA0' && c <= '\u1EF9'))
                return CharacterEncodingType.Unicode;
        }

        int vniScore = 0;
        int tcvnScore = 0;
        int nonUnicodeLatin1 = 0;

        for (int i = 0; i < n; i++)
        {
            char ch = text[i];
            if (ch >= '\u00A1' && ch <= '\u00FF' && !IsLatin1ViUnicode(ch))
                nonUnicodeLatin1++;

            if (IsStrongTcvn3Byte(ch))
                tcvnScore += 4;

            // Uppercase Latin-1 vowel byte immediately after lowercase ASCII letter -> TCVN3 ("ViÖt", "tiÕng", "lËp", "nghÜa")
            if (i > 0 && text[i - 1] >= 'a' && text[i - 1] <= 'z' && ch >= '\u00C6' && ch <= '\u00DE')
                tcvnScore += 4;

            // TCVN3 'é'/'è' before consonant/vowel ("Céng", "héi", "muèn", "buån", "thuèc")
            if ((ch == '\u00E9' || ch == '\u00E8') && i + 1 < n)
            {
                char nx = char.ToLowerInvariant(text[i + 1]);
                if (nx is 'i' or 'o' or 'u' or 'y' or 'c' or 't' or 'p' or 'm' or 'n')
                    tcvnScore += 3;
            }
        }

        for (int i = 0; i < n; i++)
        {
            char c1 = text[i];
            if (i + 1 < n)
            {
                string pair = text.Substring(i, 2);
                if (VniTwoCharPairs.Contains(pair))
                {
                    char lb = char.ToLowerInvariant(c1);
                    char c2 = text[i + 1];
                    if (lb == 'u' && (c2 == '\u00FB' || c2 == '\u00DB') && i > 0 && char.ToLowerInvariant(text[i - 1]) == 'q')
                    {
                        // TCVN3 "quû" ("quỷ")
                        tcvnScore += 3;
                    }
                    else if (lb == 'o' && c2 is 'à' or 'á' or 'ã' or 'À' or 'Á' or 'Ã' && i + 2 == n)
                    {
                        // Shared with Unicode "hòa/hóa" — weak VNI hint only
                        vniScore += 1;
                    }
                    else
                    {
                        vniScore += 4;
                        i++;
                        continue;
                    }
                }
            }

            // VNI 'ñ'/'Ñ' at word start ("ñi", "ñeïp", "Ñoàng")
            if ((c1 == '\u00F1' || c1 == '\u00D1') && (i == 0 || !char.IsLetter(text[i - 1])) && i + 1 < n)
                vniScore += 4;

            // VNI 'öô' / 'ÖÔ' ("ươ")
            if ((c1 == '\u00F6' || c1 == '\u00D6') && i + 1 < n && (text[i + 1] == '\u00F4' || text[i + 1] == '\u00D4'))
                vniScore += 5;

            // VNI 'ngh' + ó/ò/æ ("nghóa", "nghò", "nghæ")
            if (i >= 3 && c1 is '\u00F3' or '\u00F2' or '\u00E6' or '\u00D3' or '\u00D2' or '\u00C6' &&
                char.ToLowerInvariant(text[i - 3]) == 'n' &&
                char.ToLowerInvariant(text[i - 2]) == 'g' &&
                char.ToLowerInvariant(text[i - 1]) == 'h')
                vniScore += 4;

            // VNI 'ö'/'Ö' (when no TCVN3 cue) followed by u/i/n/c/t/m/p
            if ((c1 == '\u00F6' || c1 == '\u00D6') && tcvnScore == 0 && i + 1 < n)
            {
                char nx = char.ToLowerInvariant(text[i + 1]);
                if (nx is 'u' or 'i' or 'n' or 'c' or 't' or 'm' or 'p')
                    vniScore += 4;
            }
        }

        if (vniScore >= 3 && vniScore > tcvnScore) return CharacterEncodingType.VniWindows;
        if (tcvnScore >= 3 && tcvnScore >= vniScore) return CharacterEncodingType.Tcvn3Abc;
        if (nonUnicodeLatin1 > 0) return vniScore > tcvnScore ? CharacterEncodingType.VniWindows : CharacterEncodingType.Tcvn3Abc;
        return CharacterEncodingType.Unicode;
    }

    public static string ConvertMixedAuto(string input, CharacterEncodingType target, bool removeAccents = false)
    {
        if (string.IsNullOrEmpty(input)) return input;
        var sb = new StringBuilder(input.Length);
        int i = 0;
        while (i < input.Length)
        {
            if (char.IsWhiteSpace(input[i])) { sb.Append(input[i++]); continue; }
            int start = i;
            while (i < input.Length && !char.IsWhiteSpace(input[i])) i++;
            string word = input.Substring(start, i - start);
            var detected = DetectEncoding(word);
            string uniWord = detected == CharacterEncodingType.Unicode ? word : ToUnicode(word, detected);
            if (removeAccents) uniWord = RemoveAccents(uniWord);
            sb.Append(target == CharacterEncodingType.Unicode ? uniWord : FromUnicode(uniWord, target));
        }
        return sb.ToString();
    }

    public static string MapFontNameForEncoding(string fontName, CharacterEncodingType target)
    {
        if (string.IsNullOrWhiteSpace(fontName)) return fontName;
        string trimmed = fontName.Trim();
        string low = trimmed.ToLowerInvariant();

        bool isSerif = low.Contains("time") || low.Contains("book") || low.Contains("roman") || low.Contains("centur") || low.Contains("cambria");
        bool isMono = low.Contains("cour") || low.Contains("consol") || low.Contains("mono");
        bool isTahoma = low.Contains("tahoma") || low.Contains("vari");
        bool isLegacyTcvn = low.StartsWith(".vn", StringComparison.Ordinal);
        bool isLegacyVni = low.StartsWith("vni-", StringComparison.Ordinal) || low.StartsWith("vni_", StringComparison.Ordinal) || low.StartsWith("vni ", StringComparison.Ordinal);

        if (target == CharacterEncodingType.Tcvn3Abc)
        {
            if (isLegacyTcvn) return trimmed;
            if (isMono) return ".VnCourierNew";
            if (isTahoma) return ".VnTahoma";
            return isSerif ? ".VnTime" : ".VnArial";
        }
        if (target == CharacterEncodingType.VniWindows)
        {
            if (isLegacyVni) return trimmed;
            if (isMono) return "VNI-Courier";
            if (isTahoma) return "VNI-Vari";
            return isSerif ? "VNI-Times" : "VNI-Helve";
        }
        // Target is Unicode / modern charset: only map legacy .Vn* or VNI-* fonts to standard Unicode families
        if (!isLegacyTcvn && !isLegacyVni) return trimmed;
        if (isMono) return "Courier New";
        if (isTahoma) return "Tahoma";
        return isSerif ? "Times New Roman" : "Arial";
    }

    private static string ProcessRtfFontTable(
        string rtf,
        CharacterEncodingType target,
        bool renameFonts,
        Dictionary<int, CharacterEncodingType>? fontEncodingsOut)
    {
        if (string.IsNullOrEmpty(rtf)) return rtf;
        int ftIdx = rtf.IndexOf(@"{\fonttbl", StringComparison.OrdinalIgnoreCase);
        if (ftIdx < 0) return rtf;

        int d = 0, ftEnd = -1;
        for (int k = ftIdx; k < rtf.Length; k++)
        {
            if (rtf[k] == '\\' && k + 1 < rtf.Length) { k++; continue; }
            if (rtf[k] == '{') d++;
            else if (rtf[k] == '}' && --d == 0) { ftEnd = k + 1; break; }
        }
        if (ftEnd <= ftIdx) return rtf;

        var outTbl = new StringBuilder(ftEnd - ftIdx + 32);
        var nameBuf = new StringBuilder(48);
        int depth = 0;
        int entryFontId = -1;
        int i = ftIdx;

        void CommitEntryFontName()
        {
            if (nameBuf.Length == 0) return;
            string rawName = nameBuf.ToString();
            string trimmed = rawName.Trim();
            if (entryFontId >= 0 && fontEncodingsOut != null && trimmed.Length > 0)
            {
                string low = trimmed.ToLowerInvariant();
                if (low.StartsWith(".vn", StringComparison.Ordinal))
                    fontEncodingsOut[entryFontId] = CharacterEncodingType.Tcvn3Abc;
                else if (low.StartsWith("vni-", StringComparison.Ordinal) ||
                         low.StartsWith("vni_", StringComparison.Ordinal) ||
                         low.StartsWith("vni ", StringComparison.Ordinal))
                {
                    fontEncodingsOut[entryFontId] = CharacterEncodingType.VniWindows;
                }
            }
            if (renameFonts && entryFontId >= 0 && trimmed.Length > 0)
                outTbl.Append(MapFontNameForEncoding(trimmed, target));
            else
                outTbl.Append(rawName);
            nameBuf.Clear();
        }

        while (i < ftEnd)
        {
            char c = rtf[i];

            // Copy nested subgroups inside a font entry (e.g. {\*\panose ...}, {\*\falt ...}) verbatim!
            if (depth >= 3)
            {
                if (c == '\\' && i + 1 < ftEnd) { outTbl.Append(c).Append(rtf[i + 1]); i += 2; continue; }
                if (c == '{') depth++;
                else if (c == '}') depth--;
                outTbl.Append(c);
                i++;
                continue;
            }

            if (c == '{')
            {
                if (depth == 1) { entryFontId = -1; nameBuf.Clear(); }
                else if (depth == 2) CommitEntryFontName();
                depth++;
                outTbl.Append(c);
                i++;
            }
            else if (c == '}')
            {
                if (depth <= 2) { CommitEntryFontName(); entryFontId = -1; }
                depth = Math.Max(0, depth - 1);
                outTbl.Append(c);
                i++;
            }
            else if (c == ';')
            {
                CommitEntryFontName();
                if (depth == 1) entryFontId = -1;
                outTbl.Append(';');
                i++;
            }
            else if (c == '\\')
            {
                if (depth >= 1 && i + 3 < ftEnd && rtf[i + 1] == '\'' &&
                    byte.TryParse(rtf.AsSpan(i + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte hb))
                {
                    nameBuf.Append(DecodeWin1252Byte(hb));
                    i += 4;
                    continue;
                }

                CommitEntryFontName();
                int ctrlStart = i++;
                if (i < ftEnd && char.IsLetter(rtf[i]))
                {
                    int kwStart = i;
                    while (i < ftEnd && char.IsLetter(rtf[i])) i++;
                    ReadOnlySpan<char> kw = rtf.AsSpan(kwStart, i - kwStart);
                    int numStart = i;
                    if (i < ftEnd && (rtf[i] == '-' || char.IsDigit(rtf[i])))
                    {
                        if (rtf[i] == '-') i++;
                        while (i < ftEnd && char.IsDigit(rtf[i])) i++;
                    }
                    if (kw.Equals("f", StringComparison.Ordinal) && i > numStart &&
                        int.TryParse(rtf.AsSpan(numStart, i - numStart), NumberStyles.Integer, CultureInfo.InvariantCulture, out int fId))
                    {
                        entryFontId = fId;
                    }
                    if (i < ftEnd && rtf[i] == ' ') i++;
                }
                else if (i < ftEnd) i++;
                outTbl.Append(rtf, ctrlStart, i - ctrlStart);
            }
            else if (c is '\r' or '\n')
            {
                outTbl.Append(c);
                i++;
            }
            else
            {
                if (depth is 1 or 2 && entryFontId >= 0) nameBuf.Append(c);
                else outTbl.Append(c);
                i++;
            }
        }

        if (!renameFonts) return rtf;
        return string.Concat(rtf.AsSpan(0, ftIdx), outTbl.ToString(), rtf.AsSpan(ftEnd));
    }

    public static string RenameRtfFontTable(string rtf, CharacterEncodingType target) =>
        ProcessRtfFontTable(rtf, target, renameFonts: true, fontEncodingsOut: null);

    /// <summary>
    /// Converts RTF documents containing mixed encodings per font (\fN: .VnTime, VNI-Times, Times New Roman) and per word,
    /// handling real Microsoft Word {\*\panose} font tables and \ucN Unicode fallbacks cleanly!
    /// </summary>
    public static string ConvertMixedRtf(string rtf, CharacterEncodingType target, bool renameFonts = true, bool removeAccents = false)
    {
        if (string.IsNullOrEmpty(rtf)) return rtf;

        var fontEncodings = new Dictionary<int, CharacterEncodingType>();
        ProcessRtfFontTable(rtf, target, renameFonts: false, fontEncodingsOut: fontEncodings);

        var result = new StringBuilder(rtf.Length);
        var textBuf = new StringBuilder();
        var fontStack = new Stack<int>();
        var ucStack = new Stack<int>();
        int currentFont = -1;
        int currentUc = 1;
        int i = 0, depth = 0, skipUntilDepth = -1;

        void FlushRun()
        {
            if (textBuf.Length == 0) return;
            string rawRun = textBuf.ToString();
            string converted;
            if (currentFont >= 0 && fontEncodings.TryGetValue(currentFont, out var fontSrc))
            {
                string uni = ToUnicode(rawRun, fontSrc);
                if (removeAccents) uni = RemoveAccents(uni);
                converted = target == CharacterEncodingType.Unicode ? uni : FromUnicode(uni, target);
            }
            else
            {
                converted = ConvertMixedAuto(rawRun, target, removeAccents);
            }

            AppendRtfEscapedString(result, converted, currentUc);
            textBuf.Clear();
        }

        while (i < rtf.Length)
        {
            char c = rtf[i];
            if (skipUntilDepth >= 0)
            {
                if (c == '\\' && i + 1 < rtf.Length) { result.Append(c).Append(rtf[i + 1]); i += 2; continue; }
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth < skipUntilDepth)
                    {
                        skipUntilDepth = -1;
                        if (fontStack.Count > 0) currentFont = fontStack.Pop();
                        if (ucStack.Count > 0) currentUc = ucStack.Pop();
                    }
                }
                result.Append(c);
                i++;
                continue;
            }

            if (c == '{')
            {
                FlushRun();
                fontStack.Push(currentFont);
                ucStack.Push(currentUc);
                depth++;
                result.Append(c);
                i++;
                if (i < rtf.Length && rtf[i] == '\\')
                {
                    if (i + 1 < rtf.Length && rtf[i + 1] == '*') skipUntilDepth = depth;
                    else
                    {
                        int kwStart = i + 1, kwEnd = kwStart;
                        while (kwEnd < rtf.Length && char.IsLetter(rtf[kwEnd])) kwEnd++;
                        if (kwEnd > kwStart)
                        {
                            ReadOnlySpan<char> kw = rtf.AsSpan(kwStart, kwEnd - kwStart);
                            if (kw.Equals("fonttbl", StringComparison.OrdinalIgnoreCase) ||
                                kw.Equals("colortbl", StringComparison.OrdinalIgnoreCase) ||
                                kw.Equals("stylesheet", StringComparison.OrdinalIgnoreCase) ||
                                kw.Equals("info", StringComparison.OrdinalIgnoreCase) ||
                                kw.Equals("pict", StringComparison.OrdinalIgnoreCase) ||
                                kw.Equals("listtable", StringComparison.OrdinalIgnoreCase) ||
                                kw.Equals("listoverridetable", StringComparison.OrdinalIgnoreCase))
                            {
                                skipUntilDepth = depth;
                            }
                        }
                    }
                }
            }
            else if (c == '}')
            {
                FlushRun();
                if (fontStack.Count > 0) currentFont = fontStack.Pop();
                if (ucStack.Count > 0) currentUc = ucStack.Pop();
                depth = Math.Max(0, depth - 1);
                result.Append(c);
                i++;
            }
            else if (c == '\\')
            {
                if (i + 3 < rtf.Length && rtf[i + 1] == '\'' &&
                    byte.TryParse(rtf.AsSpan(i + 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b))
                {
                    textBuf.Append(DecodeWin1252Byte(b));
                    i += 4;
                    continue;
                }
                if (i + 2 < rtf.Length && rtf[i + 1] == 'u' && (char.IsDigit(rtf[i + 2]) || rtf[i + 2] == '-'))
                {
                    int start = i + 2;
                    int end = start + (rtf[start] == '-' ? 1 : 0);
                    while (end < rtf.Length && char.IsDigit(rtf[end])) end++;
                    if (int.TryParse(rtf.AsSpan(start, end - start), NumberStyles.Integer, CultureInfo.InvariantCulture, out int uval))
                    {
                        textBuf.Append((char)(ushort)uval);
                        i = end;
                        if (i < rtf.Length && rtf[i] == ' ') i++;
                        SkipRtfAnsiFallbackUnits(rtf, ref i, currentUc);
                        continue;
                    }
                }

                FlushRun();
                int ctrlStart = i++;
                if (i < rtf.Length && char.IsLetter(rtf[i]))
                {
                    int kwStart = i;
                    while (i < rtf.Length && char.IsLetter(rtf[i])) i++;
                    ReadOnlySpan<char> kw = rtf.AsSpan(kwStart, i - kwStart);
                    int numStart = i;
                    if (i < rtf.Length && (rtf[i] == '-' || char.IsDigit(rtf[i])))
                    {
                        if (rtf[i] == '-') i++;
                        while (i < rtf.Length && char.IsDigit(rtf[i])) i++;
                    }
                    if (kw.Equals("f", StringComparison.Ordinal) && i > numStart &&
                        int.TryParse(rtf.AsSpan(numStart, i - numStart), NumberStyles.Integer, CultureInfo.InvariantCulture, out int fNum))
                    {
                        currentFont = fNum;
                    }
                    else if (kw.Equals("uc", StringComparison.Ordinal) && i > numStart &&
                             int.TryParse(rtf.AsSpan(numStart, i - numStart), NumberStyles.Integer, CultureInfo.InvariantCulture, out int ucVal))
                    {
                        currentUc = Math.Clamp(ucVal, 0, 8);
                    }
                    if (i < rtf.Length && rtf[i] == ' ') i++;
                }
                else if (i < rtf.Length) i++;
                result.Append(rtf, ctrlStart, i - ctrlStart);
            }
            else if (c is '\r' or '\n') { FlushRun(); result.Append(c); i++; }
            else { textBuf.Append(c); i++; }
        }
        FlushRun();

        string finalRtf = result.ToString();
        return renameFonts ? ProcessRtfFontTable(finalRtf, target, renameFonts: true, fontEncodingsOut: null) : finalRtf;
    }

    public static bool ConvertClipboardAuto(
        CharacterEncodingType target,
        bool preserveWordRtf,
        bool renameFonts = true,
        bool removeAccents = false)
    {
        for (int attempt = 0; attempt < 6; attempt++)
        {
            try
            {
                var dataObj = System.Windows.Clipboard.GetDataObject();
                if (dataObj == null) return false;

                string? plain = null;
                if (dataObj.GetDataPresent(System.Windows.DataFormats.UnicodeText))
                    plain = dataObj.GetData(System.Windows.DataFormats.UnicodeText) as string;
                else if (dataObj.GetDataPresent(System.Windows.DataFormats.Text))
                    plain = dataObj.GetData(System.Windows.DataFormats.Text) as string;

                if (string.IsNullOrEmpty(plain)) return false;

                string convertedPlain = ConvertMixedAuto(plain, target, removeAccents);
                var newData = new System.Windows.DataObject();
                newData.SetData(System.Windows.DataFormats.UnicodeText, convertedPlain);
                newData.SetData(System.Windows.DataFormats.Text, convertedPlain);

                if (preserveWordRtf && dataObj.GetDataPresent(System.Windows.DataFormats.Rtf) &&
                    dataObj.GetData(System.Windows.DataFormats.Rtf) is string rtf && !string.IsNullOrEmpty(rtf))
                {
                    string convertedRtf = ConvertMixedRtf(rtf, target, renameFonts, removeAccents);
                    newData.SetData(System.Windows.DataFormats.Rtf, convertedRtf);
                }

                System.Windows.Clipboard.SetDataObject(newData, true);
                return true;
            }
            catch
            {
                Thread.Sleep(35);
            }
        }
        return false;
    }
}
