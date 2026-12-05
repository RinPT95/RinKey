using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using RinKey.Models;

namespace RinKey.Core;

public static class SelfTestRunner
{
    public static (bool AllPassed, int Passed, int Total, string Report) RunAll()
    {
        var sw = Stopwatch.StartNew();
        var sb = new StringBuilder();
        int passed = 0;
        int total = 0;
        var failures = new List<string>();

        void Check(string label, string expected, string actual)
        {
            total++;
            if (expected == actual) passed++;
            else failures.Add($"[FAIL] {label}: expected '{expected}', got '{actual}'");
        }

        void CheckBool(string label, bool expected, bool actual)
        {
            total++;
            if (expected == actual) passed++;
            else failures.Add($"[FAIL] {label}: expected {expected}, got {actual}");
        }

        string TypeWord(string keys, InputMethodType method = InputMethodType.Telex, bool modern = true)
        {
            var eng = new VietnameseEngine();
            var opt = new EngineOptions(method, CharacterEncodingType.Unicode, modern, true, true, false, new CustomKeyMap());
            foreach (char c in keys) eng.ProcessChar(c, in opt);
            return eng.CurrentUnicodeWord;
        }

        string TypeWordAndRestoreIfInvalid(string keys, InputMethodType method = InputMethodType.Telex)
        {
            var eng = new VietnameseEngine();
            var opt = new EngineOptions(method, CharacterEncodingType.Unicode, true, true, true, false, new CustomKeyMap());
            foreach (char c in keys) eng.ProcessChar(c, in opt);
            if (!eng.IsCurrentWordValidVietnamese())
            {
                var res = eng.RestoreCurrentWordToRaw(CharacterEncodingType.Unicode);
                if (res.Handled) return eng.CurrentUnicodeWord;
            }
            return eng.CurrentUnicodeWord;
        }

        // 1. Core Vietnamese Phonology, Post-Word Diacritics & Bidirectional ươ / gi+w (Telex)
        var telexCases = new (string In, string Out)[]
        {
            ("suawr", "sửa"), ("suarw", "sửa"), ("suwar", "sửa"), ("swar", "sửa"),
            ("luuw", "lưu"), ("tuurw", "tửu"), ("huuxw", "hữu"),
            ("duongfwd", "đường"), ("duocjwd", "được"), ("nguoifw", "người"),
            ("nuwocs", "nước"), ("nuwsoc", "nước"), ("duwocj", "dược"),
            ("dduwocj", "được"), ("nguwoif", "người"), ("trwongf", "trường"),
            ("huwou", "hươu"), ("ruwouj", "rượu"), ("ruoujw", "rượu"),
            ("nguyenxe", "nguyễn"), ("khuyense", "khuyến"), ("quyetes", "quyết"),
            ("hoacjw", "hoặc"), ("quanjw", "quặn"), ("quocso", "quốc"),
            ("khuayas", "khuấy"), ("khuaysa", "khuấy"), ("nguayas", "nguấy"),
            ("giuawx", "giữa"), ("giwx", "giữ"), ("giwf", "giừ"), ("giwa", "giưa"),
            ("giwongf", "giường"), ("giuongwf", "giường"), ("giengse", "giếng"),
            ("gifa", "già"), ("ngoeof", "ngoèo"), ("khuyur", "khuỷu"),
            ("buoior", "buổi"), ("thuese", "thuế"), ("chuotjo", "chuột"),
            ("thuowr", "thuở"), ("huow", "huơ"), ("quowr", "quở"),
            ("buongwo", "buông"), // Prevents Frankenstein "ưô" when switching ươ -> uô!
            ("n][cs", "nước"), ("t[s", "tớ"), ("nh]f", "nhừ")
        };
        foreach (var (inp, exp) in telexCases) Check($"Telex({inp})", exp, TypeWord(inp));

        // 1b. Classic vs Modern Tone Placement
        Check("ModernTone(hoa+f)", "hoà", TypeWord("hoaf", modern: true));
        Check("ClassicTone(hoa+f)", "hòa", TypeWord("hoaf", modern: false));
        Check("ModernTone(thuy+r)", "thuỷ", TypeWord("thuyr", modern: true));
        Check("ClassicTone(thuy+r)", "thủy", TypeWord("thuyr", modern: false));
        Check("QuyToneAlwaysY(quy+s)", "quý", TypeWord("quys", modern: false));

        // 2. Double/Triple Key Undo, Code Bracket Protection & English Word Auto-Restore
        var undoCases = new (string In, string Out)[]
        {
            ("w", "ư"), ("W", "Ư"), ("ww", "w"), ("WW", "W"), ("Ww", "W"), ("www", "ww"),
            ("tww", "tw"), ("trww", "trw"), ("giww", "giw"), ("fw", "fw"), ("jw", "jw"),
            ("[", "ơ"), ("[[", "["), ("]", "ư"), ("]]", "]"),
            ("aa", "â"), ("aaa", "aa"), ("aaaa", "aaa"),
            ("ee", "ê"), ("eee", "ee"), ("oo", "ô"), ("ooo", "oo"),
            ("dd", "đ"), ("ddd", "dd"), ("ass", "as"), ("asss", "ass"),
            ("aww", "aw"), ("uww", "uw"), ("add", "add"), ("odd", "odd"),
            ("wwindows", "windows"), ("wword", "word"), ("facebook", "facebook")
        };
        foreach (var (inp, exp) in undoCases) Check($"Undo({inp})", exp, TypeWord(inp));

        // Code expression protection: arr[0] and list[i] must NEVER turn '[' into 'ơ'!
        {
            var eng = new VietnameseEngine();
            var opt = new EngineOptions(InputMethodType.Telex, CharacterEncodingType.Unicode, true, true, true, false, new CustomKeyMap());
            eng.ProcessChar('a', in opt);
            eng.ProcessChar('r', in opt);
            eng.ProcessChar('r', in opt);
            var bracketRes = eng.ProcessChar('[', in opt);
            CheckBool("CodeBracket(arr[)", false, bracketRes.Handled);
        }

        // Smart English Phonotactic Auto-Restore on Word Boundary
        var englishRestoreCases = new[]
        {
            "win", "wit", "wim", "window", "with", "law", "raw", "saw", "paw",
            "teams", "beans", "means", "trains", "mains", "rains", "coins", "pains"
        };
        foreach (string enWord in englishRestoreCases)
            Check($"EnglishRestore({enWord})", enWord, TypeWordAndRestoreIfInvalid(enWord));

        // 3. VNI & VIQR Mode Tests
        var vniCases = new (string In, string Out)[]
        {
            ("sua73", "sửa"), ("sua37", "sửa"), ("duong729", "đường"),
            ("nguyen64", "nguyễn"), ("hoac85", "hoặc"), ("a11", "a1"), ("d99", "d9")
        };
        foreach (var (inp, exp) in vniCases) Check($"VNI({inp})", exp, TypeWord(inp, InputMethodType.Vni));

        var viqrCases = new (string In, string Out)[]
        {
            ("a(", "ă"), ("a('", "ắ"), ("ddu+o+`ng", "đường"), ("Vie^.t", "Việt")
        };
        foreach (var (inp, exp) in viqrCases) Check($"VIQR({inp})", exp, TypeWord(inp, InputMethodType.Viqr));

        // 4. Retroactive Accenting & Backspace Ghost-RawKey Clearance
        var retroCases = new (string Existing, string Keys, string Expected)[]
        {
            ("sua", "wr", "sửa"), ("di", "d", "đi"), ("hoc", "j", "học"),
            ("duong", "wfd", "đường"), ("bán", "f", "bàn"), ("bán", "z", "ban")
        };
        foreach (var (existing, keys, exp) in retroCases)
        {
            var eng = new VietnameseEngine();
            eng.LoadExistingWord(existing);
            var opt = new EngineOptions(InputMethodType.Telex, CharacterEncodingType.Unicode, true, true, true, false, new CustomKeyMap());
            foreach (char c in keys) eng.ProcessChar(c, in opt);
            Check($"Retro({existing}+{keys})", exp, eng.CurrentUnicodeWord);
        }

        // Backspace all slots of "việt" ("vieetj") -> must leave zero ghost _rawKeys so "vn" macro matches cleanly!
        {
            var eng = new VietnameseEngine();
            var opt = new EngineOptions(InputMethodType.Telex, CharacterEncodingType.Unicode, true, true, true, false, new CustomKeyMap());
            foreach (char c in "vieetj") eng.ProcessChar(c, in opt);
            for (int i = 0; i < 4; i++) eng.ProcessBackspace();
            Check("BackspaceClearRaw(vieetj->empty)", "", eng.CurrentRawWord);
            eng.ProcessChar('v', in opt);
            eng.ProcessChar('n', in opt);
            Check("BackspaceThenMacro(vn)", "vn", eng.CurrentRawWord);
        }

        // 5. Encoding Round-Trip & Word RTF Header Safety Tests
        string sample = "Cộng hòa xã hội chủ nghĩa Việt Nam - Độc lập Tự do Hạnh phúc";
        foreach (var enc in new[]
        {
            CharacterEncodingType.VniWindows, CharacterEncodingType.Tcvn3Abc, CharacterEncodingType.Viqr,
            CharacterEncodingType.Viscii, CharacterEncodingType.Vps, CharacterEncodingType.BkHcm1,
            CharacterEncodingType.BkHcm2, CharacterEncodingType.NcrDecimal, CharacterEncodingType.NcrHex,
            CharacterEncodingType.XUtf8, CharacterEncodingType.UnicodeCString, CharacterEncodingType.Utf8Literal,
            CharacterEncodingType.UnicodeCompound
        })
        {
            string encoded = EncodingConverter.FromUnicode(sample, enc);
            string decoded = EncodingConverter.ToUnicode(encoded, enc);
            if (enc is CharacterEncodingType.Tcvn3Abc or CharacterEncodingType.BkHcm1)
                Check($"Encoding({enc})", sample.ToLowerInvariant(), decoded.ToLowerInvariant());
            else
                Check($"Encoding({enc})", sample, decoded);
        }

        // Word RTF Font-Table Protection Test
        {
            string sampleRtf = @"{\rtf1\ansi{\fonttbl{\f0\fnil\fcharset0 .VnTime;}{\f1 Arial;}}\pard\f0 Cộng hòa\par}";
            string upperRtf = EncodingConverter.ConvertRtfTextPreservingTags(sampleRtf, s => s.ToUpperInvariant());
            CheckBool("RtfPreservesFontTable(.VnTime)", true, upperRtf.Contains(".VnTime;") && upperRtf.Contains("Arial;"));
        }

        // 6. ALL-CAPS & Mixed-Case Diacritics
        var capsCases = new (string In, string Out)[]
        {
            ("SUAWR", "SỬA"), ("SUARW", "SỬA"), ("VIETEJ", "VIỆT"), ("DUONGFWD", "ĐƯỜNG"),
            ("NGUYENXE", "NGUYỄN"), ("KHUAYAS", "KHUẤY"), ("QUOCSO", "QUỐC"),
            ("Hoacjw", "Hoặc"), ("Truongwf", "Trường"), ("LuU", "LuU")
        };
        foreach (var (inp, exp) in capsCases) Check($"Caps({inp})", exp, TypeWord(inp));

        // 7. Lock-Free O(1) Macro Engine & CAD Font Classifier Tests
        var testSettings = new AppSettings { MacroEnabled = true };
        MacroEngine.InvalidateCache(testSettings);
        Check("Macro(vn)", "Việt Nam", MacroEngine.TryMatch("vn", testSettings, out string r1) ? r1 : "");
        Check("Macro(VN_Upper)", "VIỆT NAM", MacroEngine.TryMatch("VN", testSettings, out string r2) ? r2 : "");
        Check("Macro(Dn_Title)", "TP. Đồng Nai", MacroEngine.TryMatch("Dn", testSettings, out string r3) ? r3 : "");

        var cadCfg = new CadSettings();
        Check("CadFont(.VnTime)", "Tcvn3Abc", CadFontEngine.ClassifyFontName(".VnTime", cadCfg)?.ToString() ?? "");
        Check("CadFont(Font 105)", "Tcvn3Abc", CadFontEngine.ClassifyFontName("Font 105", cadCfg)?.ToString() ?? "");
        Check("CadFont(VNI-Times)", "VniWindows", CadFontEngine.ClassifyFontName("VNI-Times", cadCfg)?.ToString() ?? "");
        Check("CadFont(Arial)", "Unicode", CadFontEngine.ClassifyFontName("Arial", cadCfg)?.ToString() ?? "");

        // 9. v2.7.0: E -> V Word & Sentence Retroactive Restore + RestoreExceptions
        var telexOpt = new EngineOptions(InputMethodType.Telex, CharacterEncodingType.Unicode, true, true, true, false, new CustomKeyMap());
        Check("EV_Word(Tooi)", "Tôi", VietnameseEngine.ReplayRawWord("Tooi", in telexOpt));
        Check("EV_Word(cumj)", "cụm", VietnameseEngine.ReplayRawWord("cumj", in telexOpt));
        Check("EV_Sentence(Tooi gox cumj.)", "Tôi gõ cụm.", VietnameseEngine.ReplayRawSentence("Tooi gox cumj.", in telexOpt));
        Check("EV_Sentence(Chaof buooir sangs!)", "Chào buổi sáng!", VietnameseEngine.ReplayRawSentence("Chaof buooir sangs!", in telexOpt));
        Check("EV_Exception(win)", "True", VietnameseEngine.IsInRestoreExceptions("win", "ko, win, dc").ToString());

        // 10. v2.7.0: 201-Rule Phrase Dictionary & Case Preservation
        PhraseDictionaryEngine.EnsureLoaded();
        Check("PhraseCount201", "201", PhraseDictionaryEngine.BuiltInRuleCount.ToString());
        Check("Phrase(sắp sếp)", "sắp xếp", PhraseDictionaryEngine.TryFindAtEnd("đang sắp sếp ", out var pm1) ? pm1.Replacement : "");
        Check("Phrase(Vô Hình Chung)", "Vô Hình Trung", PhraseDictionaryEngine.TryFindAtEnd("Vô Hình Chung", out var pm2) ? pm2.Replacement : "");
        Check("Phrase(CHÍN MÙI)", "CHÍN MUỒI", PhraseDictionaryEngine.TryFindAtEnd("CHÍN MÙI.", out var pm3) ? pm3.Replacement : "");
        Check("Phrase(đắc giá)", "đắt giá", PhraseDictionaryEngine.TryFindAtEnd("rất đắc giá ", out var pm4) ? pm4.Replacement : "");
        Check("Phrase(chân ướt chân giáo)", "chân ướt chân ráo", PhraseDictionaryEngine.TryFindAtEnd("mới chân ướt chân giáo", out var pm5) ? pm5.Replacement : "");

        // 11. v2.7.0: Mixed-Encoding Per-Word Auto-Detection & Conversion
        string tcvnWord = EncodingConverter.FromUnicode("Việt", CharacterEncodingType.Tcvn3Abc);
        string vniWord2 = EncodingConverter.FromUnicode("đẹp", CharacterEncodingType.VniWindows);
        Check("Detect(TCVN3)", "Tcvn3Abc", EncodingConverter.DetectEncoding(tcvnWord).ToString());
        Check("Detect(VNI)", "VniWindows", EncodingConverter.DetectEncoding(vniWord2).ToString());
        Check("Detect(Unicode)", "Unicode", EncodingConverter.DetectEncoding("Tiếng Việt").ToString());
        Check("MixedAuto(TCVN+VNI+Uni)", "việt đẹp lắm", EncodingConverter.ConvertMixedAuto($"{tcvnWord} {vniWord2} lắm", CharacterEncodingType.Unicode).ToLowerInvariant());

        // 12. v2.7.0: Font Manager Protected System Fonts & Google Fonts Catalog
        Check("ProtectedFont(Segoe UI)", "True", Services.FontManagerService.IsProtectedSystemFont("Segoe UI Bold").ToString());
        Check("ProtectedFont(BeVietnamPro)", "False", Services.FontManagerService.IsProtectedSystemFont("Be Vietnam Pro").ToString());
        Check("GoogleFontsCatalog(18)", "18", Services.FontManagerService.GoogleFontsCatalog.Length.ToString());
        Check("FontClassify(.VnTime)", "Tcvn3Abc", Services.FontManagerService.ClassifyFontEncoding(".VnTime", "vntime.ttf").ToString());
        Check("FontClassify(VNI-Times)", "VniWindows", Services.FontManagerService.ClassifyFontEncoding("VNI-Times", "vnitime.ttf").ToString());

        sw.Stop();
        sb.AppendLine($"=== RINKEY v{Services.SystemService.CurrentVersion} AUTOMATED SELF-TEST ===");
        sb.AppendLine($"Kết quả: {passed}/{total} bài kiểm tra ĐẠT ({(failures.Count == 0 ? "100% PASS" : $"{failures.Count} FAILED")}) · Thời gian: {sw.Elapsed.TotalMilliseconds:F2} ms");
        if (failures.Count > 0)
        {
            sb.AppendLine();
            foreach (string f in failures) sb.AppendLine(f);
        }
        return (failures.Count == 0, passed, total, sb.ToString());
    }
}
