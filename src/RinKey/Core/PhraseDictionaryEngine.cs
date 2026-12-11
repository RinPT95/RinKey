using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using RinKey.Models;

namespace RinKey.Core;

public readonly struct PhraseMatchResult
{
    public readonly int StartIndex;
    public readonly int Length;
    public readonly int TrailingChars;
    public readonly string WrongPhrase;
    public readonly string Replacement;

    public PhraseMatchResult(int startIndex, int length, int trailingChars, string wrongPhrase, string replacement)
    {
        StartIndex = startIndex; Length = length; TrailingChars = trailingChars;
        WrongPhrase = wrongPhrase; Replacement = replacement;
    }
}

public static class PhraseDictionaryEngine
{
    private static readonly CultureInfo ViCulture = new("vi-VN");
    private static readonly object SyncLock = new();

    private sealed class DictSnapshot
    {
        public readonly List<PhraseRuleEntry> Rules;
        public readonly Dictionary<string, string> Index;
        public readonly int MaxWords;
        public DictSnapshot(List<PhraseRuleEntry> rules, Dictionary<string, string> index, int maxWords)
        { Rules = rules; Index = index; MaxWords = maxWords; }
    }

    private static volatile DictSnapshot? _snapshot;

    public static readonly (string Wrong, string Right)[] DefaultRules =
    {
        ("sắp sếp", "sắp xếp"),
        ("vô hình chung", "vô hình trung"),
        ("chín mùi", "chín muồi"),
        ("đắc giá", "đắt giá"),
        ("sáng lạn", "xán lạn"),
        ("sáng lạng", "xán lạn"),
        ("bàng quang", "bàng quan"),
        ("bàn quan", "bàng quan"),
        ("chuẩn đoán", "chẩn đoán"),
        ("dành giật", "giành giật"),
        ("thăm quan", "tham quan"),
        ("xúc tích", "súc tích"),
        ("bắt trước", "bắt chước"),
        ("chấp vá", "chắp vá"),
        ("cọ sát", "cọ xát"),
        ("giữ tợn", "dữ tợn"),
        ("điểm xuyến", "điểm xuyết"),
        ("đường xá", "đường sá"),
        ("phố sá", "phố xá"),
        ("hàm xúc", "hàm súc"),
        ("khắc khe", "khắt khe"),
        ("lãng mạng", "lãng mạn"),
        ("mâu thuẩn", "mâu thuẫn"),
        ("nhận chức", "nhậm chức"),
        ("sát nhập", "sáp nhập"),
        ("trau truốt", "trau chuốt"),
        ("chau chuốt", "trau chuốt"),
        ("xoay sở", "xoay xở"),
        ("soay xở", "xoay xở"),
        ("xuất sứ", "xuất xứ"),
        ("yếu điểm", "điểm yếu"),
        ("tựu chung", "tựu trung"),
        ("sử lý", "xử lý"),
        ("xử dụng", "sử dụng"),
        ("sử phạt", "xử phạt"),
        ("sử sự", "xử sự"),
        ("sử thế", "xử thế"),
        ("sử án", "xử án"),
        ("sét duyệt", "xét duyệt"),
        ("sét nghiệm", "xét nghiệm"),
        ("xem sét", "xem xét"),
        ("sản suất", "sản xuất"),
        ("suất sắc", "xuất sắc"),
        ("xác xuất", "xác suất"),
        ("sác xuất", "xác suất"),
        ("năng xuất", "năng suất"),
        ("hiệu xuất", "hiệu suất"),
        ("công xuất", "công suất"),
        ("tần xuất", "tần suất"),
        ("lãi xuất", "lãi suất"),
        ("áp xuất", "áp suất"),
        ("sơ xuất", "sơ suất"),
        ("khinh xuất", "khinh suất"),
        ("xáng kiến", "sáng kiến"),
        ("xáng suốt", "sáng suốt"),
        ("chia xẻ", "chia sẻ"),
        ("suôn xẻ", "suôn sẻ"),
        ("xuôn sẻ", "suôn sẻ"),
        ("sôn xao", "xôn xao"),
        ("xôn sao", "xôn xao"),
        ("xâu sắc", "sâu sắc"),
        ("sâu chuỗi", "xâu chuỗi"),
        ("sâu xé", "xâu xé"),
        ("súi giục", "xúi giục"),
        ("xúi dục", "xúi giục"),
        ("súc phạm", "xúc phạm"),
        ("cảm súc", "cảm xúc"),
        ("tiếp súc", "tiếp xúc"),
        ("bức súc", "bức xúc"),
        ("súc tiến", "xúc tiến"),
        ("súc động", "xúc động"),
        ("xơ sài", "sơ sài"),
        ("sơ xài", "sơ sài"),
        ("sơ xác", "xơ xác"),
        ("xứ xở", "xứ sở"),
        ("sứ sở", "xứ sở"),
        ("bổ xung", "bổ sung"),
        ("sung phong", "xung phong"),
        ("sung đột", "xung đột"),
        ("xung túc", "sung túc"),
        ("sắc xảo", "sắc sảo"),
        ("xắc sảo", "sắc sảo"),
        ("sảo quyệt", "xảo quyệt"),
        ("xám hối", "sám hối"),
        ("sám ngoét", "xám ngoét"),
        ("sấc xược", "xấc xược"),
        ("xấc sược", "xấc xược"),
        ("sập sệ", "xập xệ"),
        ("xập sệ", "xập xệ"),
        ("sô bồ", "xô bồ"),
        ("sô đẩy", "xô đẩy"),
        ("sối xả", "xối xả"),
        ("xối sả", "xối xả"),
        ("xa sỉ", "xa xỉ"),
        ("sa xỉ", "xa xỉ"),
        ("sa xôi", "xa xôi"),
        ("xa săm", "xa xăm"),
        ("xa đọa", "sa đọa"),
        ("xa lầy", "sa lầy"),
        ("xa sút", "sa sút"),
        ("xa cơ", "sa cơ"),
        ("tiêu sài", "tiêu xài"),
        ("sài phí", "xài phí"),
        ("kiểm xoát", "kiểm soát"),
        ("rà xoát", "rà soát"),
        ("xoát xét", "soát xét"),
        ("chăn trối", "trăng trối"),
        ("trăn trối", "trăng trối"),
        ("trân thành", "chân thành"),
        ("chân trọng", "trân trọng"),
        ("trân chính", "chân chính"),
        ("chân quý", "trân quý"),
        ("chân châu", "trân châu"),
        ("trăm chú", "chăm chú"),
        ("trăm sóc", "chăm sóc"),
        ("trậm trễ", "chậm trễ"),
        ("chậm chễ", "chậm trễ"),
        ("trắc chắn", "chắc chắn"),
        ("chắc trắn", "chắc chắn"),
        ("trật chội", "chật chội"),
        ("chật trội", "chật chội"),
        ("trống chải", "trống trải"),
        ("chống trải", "trống trải"),
        ("tràn chề", "tràn trề"),
        ("chàn trề", "tràn trề"),
        ("tròn chịa", "tròn trịa"),
        ("chòn trịa", "tròn trịa"),
        ("trải chuốt", "chải chuốt"),
        ("chải truốt", "chải chuốt"),
        ("trập chùng", "trập trùng"),
        ("chập trùng", "trập trùng"),
        ("trằn chọc", "trằn trọc"),
        ("chằn trọc", "trằn trọc"),
        ("trơ chẽn", "trơ trẽn"),
        ("chơ trẽn", "trơ trẽn"),
        ("trưng diện", "chưng diện"),
        ("chưng bày", "trưng bày"),
        ("chuyền thống", "truyền thống"),
        ("truyên nghiệp", "chuyên nghiệp"),
        ("truyên môn", "chuyên môn"),
        ("trương trình", "chương trình"),
        ("chách nhiệm", "trách nhiệm"),
        ("trấp nhận", "chấp nhận"),
        ("trấp hành", "chấp hành"),
        ("giành dụm", "dành dụm"),
        ("giành riêng", "dành riêng"),
        ("dành chiến thắng", "giành chiến thắng"),
        ("dành độc lập", "giành độc lập"),
        ("tranh dành", "tranh giành"),
        ("dữ gìn", "giữ gìn"),
        ("giữ dội", "dữ dội"),
        ("che dấu", "che giấu"),
        ("cất dấu", "cất giấu"),
        ("dấu diếm", "giấu giếm"),
        ("giấu diếm", "giấu giếm"),
        ("giun rẩy", "run rẩy"),
        ("dun dẩy", "run rẩy"),
        ("rễ dàng", "dễ dàng"),
        ("giễ dàng", "dễ dàng"),
        ("rõ dàng", "rõ ràng"),
        ("dõ ràng", "rõ ràng"),
        ("rực dỡ", "rực rỡ"),
        ("dực rỡ", "rực rỡ"),
        ("rộn dàng", "rộn ràng"),
        ("dộn ràng", "rộn ràng"),
        ("dằng co", "giằng co"),
        ("dằng xé", "giằng xé"),
        ("dải quyết", "giải quyết"),
        ("dải thích", "giải thích"),
        ("dản dị", "giản dị"),
        ("da đình", "gia đình"),
        ("dáo dục", "giáo dục"),
        ("dục giã", "giục giã"),
        ("thúc dục", "thúc giục"),
        ("sữa chữa", "sửa chữa"),
        ("sửa chửa", "sửa chữa"),
        ("bão dưỡng", "bảo dưỡng"),
        ("nghĩ ngơi", "nghỉ ngơi"),
        ("suy nghỉ", "suy nghĩ"),
        ("ngẫm nghỉ", "ngẫm nghĩ"),
        ("vững chải", "vững chãi"),
        ("vửng chãi", "vững chãi"),
        ("rãnh rỗi", "rảnh rỗi"),
        ("rảnh rổi", "rảnh rỗi"),
        ("lỉnh vực", "lĩnh vực"),
        ("kỷ năng", "kỹ năng"),
        ("kỷ thuật", "kỹ thuật"),
        ("kỹ niệm", "kỷ niệm"),
        ("kỹ luật", "kỷ luật"),
        ("cũng cố", "củng cố"),
        ("nhẩn nại", "nhẫn nại"),
        ("dủng cảm", "dũng cảm"),
        ("sẳn sàng", "sẵn sàng"),
        ("vẽ vang", "vẻ vang"),
        ("bổ bã", "bỗ bã"),
        ("chất phát", "chất phác"),
        ("mang mác", "man mác"),
        ("bàn hoàng", "bàng hoàng"),
        ("rất đổi", "rất đỗi"),
        ("chân ướt chân giáo", "chân ướt chân ráo"),
        ("giở khóc giở cười", "dở khóc dở cười"),
    };

    public static int BuiltInRuleCount => DefaultRules.Length;

    public static string GetDictionaryFilePath()
    {
        try
        {
            string exeDir = Services.SystemService.GetApplicationDirectory();
            string besideExe = Path.Combine(exeDir, "RinKey_ChinhTa2Tu.txt");
            if (File.Exists(besideExe)) return besideExe;
            string probe = Path.Combine(exeDir, ".rinkey_dict_probe");
            try { File.WriteAllText(probe, ""); File.Delete(probe); return besideExe; } catch { }
        }
        catch { }
        string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RinKey");
        Directory.CreateDirectory(appData);
        return Path.Combine(appData, "RinKey_ChinhTa2Tu.txt");
    }

    public static void EnsureLoaded()
    {
        if (_snapshot != null) return;
        lock (SyncLock)
        {
            if (_snapshot != null) return;
            string path = GetDictionaryFilePath();
            if (File.Exists(path))
            {
                try
                {
                    var parsed = ParseFileText(File.ReadAllText(path, Encoding.UTF8));
                    if (parsed.Count > 0) { RebuildLocked(parsed); return; }
                }
                catch { }
            }
            var defaults = BuildDefaultList();
            RebuildLocked(defaults);
            try { SaveFileLocked(defaults, path); } catch { }
        }
    }

    public static List<PhraseRuleEntry> GetRulesSnapshot()
    {
        EnsureLoaded();
        lock (SyncLock) { return new List<PhraseRuleEntry>(_snapshot!.Rules); }
    }

    public static void AddOrUpdateRule(string wrong, string right, bool enabled = true)
    {
        string w = NormalizeSpaces(wrong).ToLower(ViCulture);
        string r = NormalizeSpaces(right);
        if (string.IsNullOrWhiteSpace(w) || string.IsNullOrWhiteSpace(r)) return;
        EnsureLoaded();
        lock (SyncLock)
        {
            var list = new List<PhraseRuleEntry>(_snapshot!.Rules);
            int idx = list.FindIndex(x => string.Equals(x.Wrong, w, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0) { list[idx].Right = r; list[idx].Enabled = enabled; }
            else { list.Add(new PhraseRuleEntry { Wrong = w, Right = r, Enabled = enabled }); }
            RebuildLocked(list);
            try { SaveFileLocked(list, GetDictionaryFilePath()); } catch { }
        }
    }

    public static void RemoveRule(string wrong)
    {
        string w = NormalizeSpaces(wrong).ToLower(ViCulture);
        EnsureLoaded();
        lock (SyncLock)
        {
            var list = new List<PhraseRuleEntry>(_snapshot!.Rules);
            list.RemoveAll(x => string.Equals(x.Wrong, w, StringComparison.OrdinalIgnoreCase));
            RebuildLocked(list);
            try { SaveFileLocked(list, GetDictionaryFilePath()); } catch { }
        }
    }

    public static void ReloadFromFile()
    {
        lock (SyncLock)
        {
            string path = GetDictionaryFilePath();
            if (File.Exists(path))
            {
                var parsed = ParseFileText(File.ReadAllText(path, Encoding.UTF8));
                if (parsed.Count > 0) { RebuildLocked(parsed); return; }
            }
            RebuildLocked(BuildDefaultList());
        }
    }

    public static void ResetToDefaults()
    {
        lock (SyncLock)
        {
            var defaults = BuildDefaultList();
            RebuildLocked(defaults);
            try { SaveFileLocked(defaults, GetDictionaryFilePath()); } catch { }
        }
    }

    public static bool TryFindAtEnd(string recentTyped, out PhraseMatchResult match)
    {
        match = default;
        if (string.IsNullOrWhiteSpace(recentTyped)) return false;

        var snap = _snapshot;
        if (snap == null) { EnsureLoaded(); snap = _snapshot; if (snap == null) return false; }

        int end = recentTyped.Length;
        while (end > 0 && (recentTyped[end - 1] == ' ' || recentTyped[end - 1] == ',' || recentTyped[end - 1] == '.'))
            end--;
        if (end == 0) return false;

        int trailing = recentTyped.Length - end;
        var wordStarts = new List<int>(6);
        int pos = end;
        while (pos > 0 && wordStarts.Count < snap.MaxWords)
        {
            while (pos > 0 && recentTyped[pos - 1] == ' ') pos--;
            int wEnd = pos;
            while (pos > 0 && char.IsLetter(recentTyped[pos - 1])) pos--;
            int wStart = pos;
            if (wStart == wEnd) break;
            if (wStart > 0 && char.IsLetterOrDigit(recentTyped[wStart - 1])) break;
            wordStarts.Add(wStart);
            if (pos > 0 && recentTyped[pos - 1] != ' ') break;
        }
        if (wordStarts.Count < 2) return false;

        for (int nWords = wordStarts.Count; nWords >= 2; nWords--)
        {
            int spanStart = wordStarts[nWords - 1];
            int spanLen = end - spanStart;
            string rawSpan = recentTyped.Substring(spanStart, spanLen);
            string key = NormalizeSpaces(rawSpan).ToLower(ViCulture);

            if (snap.Index.TryGetValue(key, out string? right))
            {
                string cased = ApplyCasePattern(rawSpan, right);
                match = new PhraseMatchResult(spanStart, spanLen, trailing, rawSpan, cased);
                return true;
            }
        }
        return false;
    }

    public static string ApplyCasePattern(string sample, string replacement)
    {
        if (string.IsNullOrEmpty(sample) || string.IsNullOrEmpty(replacement)) return replacement;

        bool hasLetter = false, allUpper = true;
        for (int i = 0; i < sample.Length; i++)
        {
            if (char.IsLetter(sample[i])) { hasLetter = true; if (!char.IsUpper(sample[i])) { allUpper = false; break; } }
        }
        if (hasLetter && allUpper) return replacement.ToUpper(ViCulture);

        string[] sWords = sample.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string[] rWords = replacement.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (sWords.Length > 0 && sWords.Length == rWords.Length)
        {
            bool anyUpper = false;
            var sb = new StringBuilder(replacement.Length);
            for (int i = 0; i < rWords.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                string rw = rWords[i];
                if (sWords[i].Length > 0 && char.IsUpper(sWords[i][0]))
                {
                    anyUpper = true;
                    sb.Append(char.ToUpper(rw[0], ViCulture));
                    if (rw.Length > 1) sb.Append(rw.Substring(1));
                }
                else sb.Append(rw);
            }
            if (anyUpper) return sb.ToString();
        }
        if (char.IsUpper(sample[0]))
            return char.ToUpper(replacement[0], ViCulture) + (replacement.Length > 1 ? replacement.Substring(1) : "");
        return replacement;
    }

    private static List<PhraseRuleEntry> BuildDefaultList()
    {
        var list = new List<PhraseRuleEntry>(DefaultRules.Length);
        for (int i = 0; i < DefaultRules.Length; i++)
            list.Add(new PhraseRuleEntry { Wrong = DefaultRules[i].Wrong, Right = DefaultRules[i].Right, Enabled = true });
        return list;
    }

    private static List<PhraseRuleEntry> ParseFileText(string text)
    {
        var list = new List<PhraseRuleEntry>(220);
        foreach (string rawLine in text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || (line.StartsWith('#') && !line.StartsWith("#!", StringComparison.Ordinal))) continue;
            bool enabled = true;
            if (line.StartsWith("#!", StringComparison.Ordinal)) { enabled = false; line = line.Substring(2).TrimStart(); }
            int arrow = line.IndexOf("=>", StringComparison.Ordinal);
            if (arrow <= 0) continue;
            string wrong = NormalizeSpaces(line.Substring(0, arrow)).ToLower(ViCulture);
            string right = NormalizeSpaces(line.Substring(arrow + 2));
            if (wrong.Length > 0 && right.Length > 0)
                list.Add(new PhraseRuleEntry { Wrong = wrong, Right = right, Enabled = enabled });
        }
        return list;
    }

    private static void SaveFileLocked(List<PhraseRuleEntry> rules, string path)
    {
        var sb = new StringBuilder(rules.Count * 36);
        sb.AppendLine("# RinKey_ChinhTa2Tu.txt (UTF-8) — Từ điển sửa cụm từ 2–4 từ (nhấn Ctrl+Space khi gõ để sửa nhanh)");
        sb.AppendLine("# Định dạng: cụm_sai => cụm_đúng");
        sb.AppendLine();
        foreach (var r in rules)
        {
            if (string.IsNullOrWhiteSpace(r.Wrong) || string.IsNullOrWhiteSpace(r.Right)) continue;
            string prefix = r.Enabled ? "" : "#!";
            sb.AppendLine($"{prefix}{r.Wrong} => {r.Right}");
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    private static void RebuildLocked(List<PhraseRuleEntry> rules)
    {
        var map = new Dictionary<string, string>(rules.Count, StringComparer.Ordinal);
        int maxW = 2;
        for (int i = 0; i < rules.Count; i++)
        {
            var r = rules[i];
            if (!r.Enabled || string.IsNullOrWhiteSpace(r.Wrong)) continue;
            string k = NormalizeSpaces(r.Wrong).ToLower(ViCulture);
            map[k] = r.Right;
            int wc = k.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
            if (wc > maxW && wc <= 6) maxW = wc;
        }
        _snapshot = new DictSnapshot(rules, map, maxW);
    }

    private static string NormalizeSpaces(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return string.Empty;
        var sb = new StringBuilder(s.Length);
        bool prevSpace = false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (char.IsWhiteSpace(c)) { if (sb.Length > 0 && !prevSpace) { sb.Append(' '); prevSpace = true; } }
            else { sb.Append(c); prevSpace = false; }
        }
        if (sb.Length > 0 && sb[^1] == ' ') sb.Length--;
        return sb.ToString();
    }
}
