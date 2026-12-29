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

        // 13. v2.8.0: Split CustomKeyMap (Horn vs Breve + Circumflex + StrokeD + Tones) & Standalone Undo
        {
            var customMap = new CustomKeyMap
            {
                Acute = '1', Grave = '2', HookAbove = '3', Tilde = '4', DotBelow = '5', RemoveTone = '0',
                CircumflexA = '6', CircumflexE = '6', CircumflexO = '6',
                Horn = '7', Breve = '8', StrokeD = '9'
            };
            var customOpt = new EngineOptions(InputMethodType.Custom, CharacterEncodingType.Unicode, true, true, true, false, customMap, enableBracketShortcut: true);
            string TypeCustom(string keys, in EngineOptions opt)
            {
                var eng = new VietnameseEngine();
                var screen = new StringBuilder();
                foreach (char c in keys)
                {
                    var r = eng.ProcessChar(c, in opt);
                    if (r.Handled)
                    {
                        if (r.BackspaceCount > 0 && r.BackspaceCount <= screen.Length)
                            screen.Length -= r.BackspaceCount;
                        screen.Append(r.ReplacementText);
                    }
                    else
                    {
                        screen.Append(c);
                    }
                }
                return screen.ToString();
            }
            Check("CustomSplit_Breve(a81)", "ắ", TypeCustom("a81", in customOpt));
            Check("CustomSplit_HornO(o71)", "ớ", TypeCustom("o71", in customOpt));
            Check("CustomSplit_HornU(u72)", "ừ", TypeCustom("u72", in customOpt));
            Check("CustomSplit_BreveRejectO(o8)", "o8", TypeCustom("o8", in customOpt));
            Check("CustomSplit_HornRejectA(a7)", "a7", TypeCustom("a7", in customOpt));
            Check("CustomSplit_CircStroke(d9uong72)", "đường", TypeCustom("d9uong72", in customOpt));
            Check("CustomSplit_Bracket([1)", "ớ", TypeCustom("[1", in customOpt));
            Check("CustomSplit_BracketUndo([[)", "[", TypeCustom("[[", in customOpt));

            var letterMap = new CustomKeyMap { Horn = 'w', Breve = 'q' };
            var letterOpt = new EngineOptions(InputMethodType.Custom, CharacterEncodingType.Unicode, true, true, true, false, letterMap, enableBracketShortcut: true);
            Check("CustomLetter_Breve(aqn)", "ăn", TypeCustom("aqn", in letterOpt));
            Check("CustomLetter_Horn(uowng)", "ương", TypeCustom("uowng", in letterOpt));
            Check("CustomLetter_HornUndo(uww)", "uw", TypeCustom("uww", in letterOpt));
            Check("CustomLetter_BreveUndo(aqq)", "aq", TypeCustom("aqq", in letterOpt));
            Check("CustomLetter_BreveRejectO(oq)", "oq", TypeCustom("oq", in letterOpt));
            Check("CustomLetter_HornRejectA(aw)", "aw", TypeCustom("aw", in letterOpt));
        }

        // 14. v2.8.0: EnableBracketShortcut Toggle (true vs false)
        {
            var optBracketOff = new EngineOptions(InputMethodType.Telex, CharacterEncodingType.Unicode, true, true, true, false, new CustomKeyMap(), enableBracketShortcut: false);
            var engOff = new VietnameseEngine();
            var rL = engOff.ProcessChar('[', in optBracketOff);
            var rR = engOff.ProcessChar(']', in optBracketOff);
            CheckBool("BracketDisabled([)", false, rL.Handled);
            CheckBool("BracketDisabled(])", false, rR.Handled);
        }

        // 15. Default Hotkeys (Ctrl+Shift for Toggle E/V, Alt+Z for E->V Restore+Toggle, Ctrl+Shift+Space for Word Restore, Ctrl+Space for PhraseFix)
        {
            var defCfg = new AppSettings();
            CheckBool("DefaultEvRestoreHotkey_AltZ", true, defCfg.EvRestoreHotkey.Alt && !defCfg.EvRestoreHotkey.Ctrl && defCfg.EvRestoreHotkey.VirtualKey == 0x5A);
            CheckBool("DefaultToggleEvHotkey_CtrlShift", true, defCfg.ToggleEvHotkey.Ctrl && defCfg.ToggleEvHotkey.Shift && !defCfg.ToggleEvHotkey.Alt && defCfg.ToggleEvHotkey.VirtualKey == 0);
            CheckBool("DefaultRestore_NoPhraseCollision", true,
                !(defCfg.RestoreWordHotkey.Ctrl == defCfg.PhraseFixHotkey.Ctrl &&
                  defCfg.RestoreWordHotkey.Shift == defCfg.PhraseFixHotkey.Shift &&
                  defCfg.RestoreWordHotkey.Alt == defCfg.PhraseFixHotkey.Alt &&
                  defCfg.RestoreWordHotkey.VirtualKey == defCfg.PhraseFixHotkey.VirtualKey));
            Check("AppRule_UseClipboardMode", "6", ((int)AppRuleAction.UseClipboardMode).ToString());
        }

        // 16. v2.8.0: Macros with Digits & Symbols (k/c, m2, đ/c) & Case Preservation + IgnoreEnabledFlag
        {
            var symSettings = new AppSettings { MacroEnabled = false };
            symSettings.Macros.Add(new MacroEntry { Trigger = "k/c", Replacement = "kết cấu", Enabled = true });
            symSettings.Macros.Add(new MacroEntry { Trigger = "m2", Replacement = "m²", Enabled = true });
            symSettings.Macros.Add(new MacroEntry { Trigger = "đ/c", Replacement = "địa chỉ", Enabled = true });
            MacroEngine.InvalidateCache(symSettings);

            CheckBool("MacroDisabledGuard", false, MacroEngine.TryMatch("k/c", symSettings, out _));
            Check("MacroRemoteIgnoreFlag(k/c)", "kết cấu", MacroEngine.TryMatch("k/c", symSettings, out string mr1, ignoreEnabledFlag: true) ? mr1 : "");
            symSettings.MacroEnabled = true;
            Check("MacroSymbol_Lower(k/c)", "kết cấu", MacroEngine.TryMatch("k/c", symSettings, out string mr2) ? mr2 : "");
            Check("MacroSymbol_Title(K/c)", "Kết cấu", MacroEngine.TryMatch("K/c", symSettings, out string mr3) ? mr3 : "");
            Check("MacroSymbol_Upper(K/C)", "KẾT CẤU", MacroEngine.TryMatch("K/C", symSettings, out string mr4) ? mr4 : "");
            Check("MacroDigit(m2)", "m²", MacroEngine.TryMatch("m2", symSettings, out string mr5) ? mr5 : "");
            Check("MacroUnicodeSymbol(đ/c)", "địa chỉ", MacroEngine.TryMatch("đ/c", symSettings, out string mr6) ? mr6 : "");
        }

        // 17. v2.8.0: RTF Font Renaming (.VnTime <-> Times New Roman <-> VNI-Times), Mixed \fN RTF Conversion & Strip Accents
        {
            Check("MapFont(.VnTime->Uni)", "Times New Roman", EncodingConverter.MapFontNameForEncoding(".VnTime", CharacterEncodingType.Unicode));
            Check("MapFont(.VnArialH->Uni)", "Arial", EncodingConverter.MapFontNameForEncoding(".VnArialH", CharacterEncodingType.Unicode));
            Check("MapFont(VNI-Helve->Uni)", "Arial", EncodingConverter.MapFontNameForEncoding("VNI-Helve", CharacterEncodingType.Unicode));
            Check("MapFont(Times New Roman->TCVN3)", ".VnTime", EncodingConverter.MapFontNameForEncoding("Times New Roman", CharacterEncodingType.Tcvn3Abc));
            Check("MapFont(Times New Roman->VNI)", "VNI-Times", EncodingConverter.MapFontNameForEncoding("Times New Roman", CharacterEncodingType.VniWindows));

            string tcvnSample = EncodingConverter.FromUnicode("cộng hòa", CharacterEncodingType.Tcvn3Abc);
            string vniSample = EncodingConverter.FromUnicode("Việt Nam", CharacterEncodingType.VniWindows);

            // Escape non-ASCII bytes as RTF \'hh hex escapes just like Microsoft Word puts on Clipboard!
            static string ToWordRtfAnsi(string s)
            {
                var b = Encoding.Latin1.GetBytes(s);
                var r = new StringBuilder();
                foreach (byte x in b)
                {
                    if (x < 0x80 && x != '\\' && x != '{' && x != '}') r.Append((char)x);
                    else r.Append($"\\'{x:x2}");
                }
                return r.ToString();
            }

            string mixedRtf = @"{\rtf1\ansi{\fonttbl{\f0\fnil\fcharset0 .VnTime;}{\f1\fnil\fcharset0 VNI-Times;}{\f2\fnil Arial;}}\pard\f0 "
                              + ToWordRtfAnsi(tcvnSample) + @" \'96 \f1 " + ToWordRtfAnsi(vniSample) + @" \f2 \u272?\u7897?c l\u7853?p\par}";

            string convertedRtf = EncodingConverter.ConvertMixedRtf(mixedRtf, CharacterEncodingType.Unicode, renameFonts: true, removeAccents: false);
            CheckBool("MixedRtf_FontRenamedToTNR", true, convertedRtf.Contains("Times New Roman;") && !convertedRtf.Contains(".VnTime;") && !convertedRtf.Contains("VNI-Times;"));
            CheckBool("MixedRtf_ContainsCongHoaUnicode", true, convertedRtf.Contains(@"\u7897?") && convertedRtf.Contains(@"h\u242?a"));
            CheckBool("MixedRtf_PreservesWin1252EnDash", true, convertedRtf.Contains(@"\u8211?"));
            CheckBool("MixedRtf_ContainsVietNamUnicode", true, convertedRtf.Contains(@"Vi\u7879?t Nam"));

            string stripped = EncodingConverter.RemoveAccents("Cộng hòa Xã hội Chủ nghĩa Việt Nam — Độc lập");
            Check("RemoveAccents_Full", "Cong hoa Xa hoi Chu nghia Viet Nam — Doc lap", stripped);
        }

        // 18. v2.8.0: Google Fonts Catalog Integrity (All 18 entries have valid 64-hex SHA-256 & OFL/Apache License)
        {
            bool allValidHashes = true;
            foreach (var gf in Services.FontManagerService.GoogleFontsCatalog)
            {
                if (string.IsNullOrWhiteSpace(gf.RepoPath) ||
                    (gf.License != "OFL" && gf.License != "Apache") ||
                    gf.Sha256 == null || gf.Sha256.Length != 64)
                {
                    allValidHashes = false;
                    break;
                }
            }
            CheckBool("GoogleFonts_All18ValidLicenseAndSha256", true, allValidHashes);
        }

        // 19. v2.8.0 Cross-Review Regression Suite (JSON CustomKeyMap, Real Word \panose+\uc1/\uc0 RTF, SHA256SUMS x86/x64, Remote/Electron Non-Game)
        {
            // 19a. CustomKeyMap JSON round-trip preserves split Horn ('7') vs Breve ('8') AND migrates legacy v2.7.0 BreveHorn
            var cfgOrig = new AppSettings();
            cfgOrig.CustomKeys.Horn = '7';
            cfgOrig.CustomKeys.Breve = '8';
            string json = System.Text.Json.JsonSerializer.Serialize(cfgOrig);
            CheckBool("CustomKeyJson_OmitsLegacyBreveHorn", false, json.Contains("BreveHorn", StringComparison.Ordinal));
            var cfgReload = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json)!;
            Check("CustomKeyJson_PreservesHorn", "7", cfgReload.CustomKeys.Horn.ToString());
            Check("CustomKeyJson_PreservesBreve", "8", cfgReload.CustomKeys.Breve.ToString());

            var legacyReload = System.Text.Json.JsonSerializer.Deserialize<CustomKeyMap>("{\"BreveHorn\":\"+\"}")!;
            Check("CustomKeyLegacy_MigratesHorn", "+", legacyReload.Horn.ToString());
            Check("CustomKeyLegacy_MigratesBreve", "+", legacyReload.Breve.ToString());

            // 19b. Real Microsoft Word RTF {\*\panose ...}.VnTime; + \uc1 \'hh fallback (\u272\'d0) + \uc0 question mark preservation
            string tcvnViet = EncodingConverter.FromUnicode("Việt", CharacterEncodingType.Tcvn3Abc);
            var bViet = Encoding.Latin1.GetBytes(tcvnViet);
            var hexViet = new StringBuilder();
            foreach (byte bx in bViet) hexViet.Append(bx < 0x80 ? ((char)bx).ToString() : $"\\'{bx:x2}");

            string realWordRtf = @"{\rtf1\ansi\ansicpg1252\uc1{\fonttbl{\f0\froman\fcharset0\fprq2{\*\panose 02020603050405020304}.VnTime;}{\f1\fswiss\fcharset0{\*\panose 020b0604020202020204}Calibri;}}"
                               + @"\pard\f0 " + hexViet + @" \f1 \u272\'d0\u7891\'f2ng Nai {\uc0 Sao th\u7871 ?}\par}";
            string convWordRtf = EncodingConverter.ConvertMixedRtf(realWordRtf, CharacterEncodingType.Unicode, renameFonts: true, removeAccents: false);
            CheckBool("WordPanoseRtf_RenamedVnTime", true, convWordRtf.Contains(@"{\*\panose 02020603050405020304}Times New Roman;") && !convWordRtf.Contains(".VnTime;"));
            CheckBool("WordUc1Rtf_NoDuplicateFallbackByte", true, convWordRtf.Contains(@"\u272?\u7891?ng Nai") && !convWordRtf.Contains(@"\'d0") && !convWordRtf.Contains(@"\u208?"));
            CheckBool("WordUc0Rtf_PreservesQuestionMark", true, convWordRtf.Contains(@"Sao th\u7871 ?"));

            // 19c. Exact SHA256SUMS.txt token matching (never confuses x64 vs _x86 installer!)
            string sampleSums =
                "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa  RinKey_Setup_2.8.0.exe\n" +
                "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb *RinKey_Setup_2.8.0_x86.exe\n";
            Check("Sha256Match_x64", new string('a', 64), Services.SystemService.ExtractExactSha256ForAsset(sampleSums, "RinKey_Setup_2.8.0.exe") ?? "");
            Check("Sha256Match_x86", new string('b', 64), Services.SystemService.ExtractExactSha256ForAsset(sampleSums, "RinKey_Setup_2.8.0_x86.exe") ?? "");
            Check("Sha256Match_Missing", "", Services.SystemService.ExtractExactSha256ForAsset(sampleSums, "RinKey_Setup_9.9.9.exe") ?? "");

            // 19d. Remote Desktop & Electron apps are never misclassified as fullscreen games
            var defSettings = new AppSettings();
            CheckBool("NonGame_Rdp(mstsc.exe)", true, CompatibilityEngine.IsNonGameProductivityOrRemoteApp("mstsc.exe", "TscShellContainerClass", defSettings));
            CheckBool("NonGame_AnyDesk", true, CompatibilityEngine.IsNonGameProductivityOrRemoteApp("AnyDesk.exe", "ad_win", defSettings));
            CheckBool("NonGame_Zalo", true, CompatibilityEngine.IsNonGameProductivityOrRemoteApp("Zalo.exe", "Chrome_WidgetWin_1", defSettings));
            CheckBool("KnownGame_CS2", true, CompatibilityEngine.IsGame("cs2.exe"));

            // 19e. Custom bracket & symbol modifier recognition in ReplayRawSentence
            var symCk = new CustomKeyMap { Horn = '+', Breve = '(', Acute = '\'' };
            var symOpt = new EngineOptions(InputMethodType.Custom, CharacterEncodingType.Unicode, true, true, true, false, symCk, enableBracketShortcut: true);
            Check("CustomSymbolReplay(du+o+'ng -> dương/đường)", "dướng", VietnameseEngine.ReplayRawSentence("du+o+'ng", in symOpt));
            Check("CustomBracketReplay(n][c' -> nước)", "nước", VietnameseEngine.ReplayRawSentence("n][c'", in symOpt));

            // 20. v2.8.1: Safe C: Drive Stale .NET Single-File Bundle Cache Cleaner
            string testBundleRoot = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rinkey_selftest_bundles_{Guid.NewGuid():N}");
            try
            {
                string activeDir = System.IO.Path.Combine(testBundleRoot, "active_hash_current");
                string staleDir1 = System.IO.Path.Combine(testBundleRoot, "old_hash_v270");
                string staleDir2 = System.IO.Path.Combine(testBundleRoot, "old_hash_v280");
                System.IO.Directory.CreateDirectory(activeDir);
                System.IO.Directory.CreateDirectory(staleDir1);
                System.IO.Directory.CreateDirectory(staleDir2);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(activeDir, "coreclr.dll"), new byte[1024]);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(staleDir1, "old1.dll"), new byte[2048]);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(staleDir2, "old2.dll"), new byte[4096]);

                var (remCount, freedB) = Services.SystemService.CleanBundleRootSafe(testBundleRoot, activeDir + System.IO.Path.DirectorySeparatorChar, skipVeryRecent: false);
                CheckBool("CleanCache_RemovesOnlyStaleDirs(2)", true, remCount == 2 && freedB == 6144);
                CheckBool("CleanCache_PreservesActiveBundleDir", true, System.IO.Directory.Exists(activeDir) && System.IO.File.Exists(System.IO.Path.Combine(activeDir, "coreclr.dll")));
                CheckBool("CleanCache_DeletesOldDirs", true, !System.IO.Directory.Exists(staleDir1) && !System.IO.Directory.Exists(staleDir2));
            }
            finally
            {
                try { if (System.IO.Directory.Exists(testBundleRoot)) System.IO.Directory.Delete(testBundleRoot, recursive: true); } catch { }
            }

            // 21. v2.8.2: Typing Stability Regression (Opera Neon / Chromium Window Class Non-Game & Per-App Tray/Self Protection)
            CheckBool("NonGame_OperaNeon(neon.exe)", true, CompatibilityEngine.IsBrowser("neon.exe") && CompatibilityEngine.IsNonGameProductivityOrRemoteApp("neon.exe", "Chrome_WidgetWin_1", defSettings));
            CheckBool("NonGame_UnknownChromiumBrowser", true, CompatibilityEngine.IsNonGameProductivityOrRemoteApp("custom_browser.exe", "Chrome_WidgetWin_1", defSettings));
            CheckBool("NonGame_UnknownFirefoxFork", true, CompatibilityEngine.IsNonGameProductivityOrRemoteApp("custom_gecko.exe", "MozillaWindowClass", defSettings));
            CheckBool("KnownGame_SteamWebHelperStillGame", false, CompatibilityEngine.IsNonGameProductivityOrRemoteApp("steamwebhelper.exe", "Chrome_WidgetWin_1", defSettings));
            CheckBool("TraySelfGuard_RinKeyExe", true, KeyboardHookService.IsShellTrayOrSelfWindow("RinKey.exe", "HwndWrapper[RinKey]"));
            CheckBool("TraySelfGuard_ShellTrayWnd", true, KeyboardHookService.IsShellTrayOrSelfWindow("explorer.exe", "Shell_TrayWnd"));
            CheckBool("TraySelfGuard_NormalExplorerFolder", false, KeyboardHookService.IsShellTrayOrSelfWindow("explorer.exe", "CabinetWClass"));
            CheckBool("TraySelfGuard_OperaNeon", false, KeyboardHookService.IsShellTrayOrSelfWindow("neon.exe", "Chrome_WidgetWin_1"));

            // 22. v2.8.3: Dual Hotkeys (Ctrl+Shift + Alt+Z), Chrome & Universal Multi-App Vie/Eng Sync, Clean Labels & Tray Menu Edge Clamp
            Check("DefaultToggleEvHotkey_CtrlShift", "Ctrl + Shift", defSettings.ToggleEvHotkey.ToDisplayString());
            Check("DefaultEvRestoreHotkey_AltZ", "Alt + Z", defSettings.EvRestoreHotkey.ToDisplayString());
            Check("GoogleFontCleanLabel_NoParentheses", "Be Vietnam Pro", Services.FontManagerService.GoogleFontsCatalog[0].DisplayLabel);
            Check("AppRuleLabel_ForceVie", "✅ Luôn bật Vie", new AppRule { Action = AppRuleAction.ForceVietnamese }.ActionDisplay);
            Check("AppRuleLabel_ForceEng", "🔤 Luôn dùng Eng", new AppRule { Action = AppRuleAction.ForceEnglish }.ActionDisplay);

            // 22a. Chrome initial focus, excluded-game recovery on transient empty proc, and universal multi-app Vie/Eng sync
            var syncCfg = new AppSettings { VietnameseEnabled = true, AutoRememberPerAppState = false };
            using (var hookSim = new KeyboardHookService(syncCfg))
            {
                hookSim.SimulateWindowFocusForTest("RinKey.exe", "RinKey", "HwndWrapper[RinKey]");
                hookSim.SimulateWindowFocusForTest("chrome.exe", "New Tab - Google Chrome", "Chrome_WidgetWin_1");
                CheckBool("ChromeInitialFocus_VieActive", true, hookSim.IsEffectiveVietnamese && hookSim.ActiveProcessName == "chrome.exe");

                // Focus excluded game -> drops to Eng (false)
                hookSim.SimulateWindowFocusForTest("TslGame.exe", "PUBG", "UnrealWindow");
                CheckBool("ExcludedGame_ForcesEng", false, hookSim.IsEffectiveVietnamese);

                // Focus transient child/elevated window with empty proc -> MUST immediately recover global Vie (true)!
                hookSim.SimulateWindowFocusForTest(string.Empty, "Google Chrome", "Chrome_WidgetWin_1");
                CheckBool("TransientEmptyProc_RecoversGlobalVie", true, hookSim.IsEffectiveVietnamese);

                // Global sync across Chrome, Notepad, VS Code, Word, Zalo
                syncCfg.VietnameseEnabled = false;
                hookSim.SimulateWindowFocusForTest("chrome.exe", "Google", "Chrome_WidgetWin_1");
                CheckBool("GlobalSync_ChromeEng", false, hookSim.IsEffectiveVietnamese);
                hookSim.SimulateWindowFocusForTest("notepad.exe", "Untitled", "Notepad");
                CheckBool("GlobalSync_NotepadEng", false, hookSim.IsEffectiveVietnamese);

                syncCfg.VietnameseEnabled = true;
                hookSim.SimulateWindowFocusForTest("Zalo.exe", "Zalo", "Chrome_WidgetWin_1");
                CheckBool("GlobalSync_ZaloVie", true, hookSim.IsEffectiveVietnamese);
                hookSim.SimulateWindowFocusForTest("Code.exe", "Visual Studio Code", "Chrome_WidgetWin_1");
                CheckBool("GlobalSync_VsCodeVie", true, hookSim.IsEffectiveVietnamese);

                // Per-App memory mode isolation (Tray/RinKey UI clicks never overwrite external app memory)
                syncCfg.AutoRememberPerAppState = true;
                syncCfg.RememberedAppStates["chrome.exe"] = true;
                syncCfg.RememberedAppStates["Code.exe"] = false;

                hookSim.SimulateWindowFocusForTest("Code.exe", "VS Code", "Chrome_WidgetWin_1");
                CheckBool("PerApp_VsCodeRecallsEng", false, hookSim.IsEffectiveVietnamese);
                hookSim.SimulateWindowFocusForTest("explorer.exe", "", "Shell_TrayWnd");
                hookSim.SimulateWindowFocusForTest("chrome.exe", "Chrome", "Chrome_WidgetWin_1");
                CheckBool("PerApp_ChromeRecallsVieAfterTray", true, hookSim.IsEffectiveVietnamese);
            }

            // 22a-2. v2.10.1: a slow (stale) CAD font detection must NEVER leak TCVN3/clipboard into Word after a fast CAD -> Word switch
            var cadSwCfg = new AppSettings { VietnameseEnabled = true, Encoding = CharacterEncodingType.Unicode };
            using (var cadSim = new KeyboardHookService(cadSwCfg))
            {
                var tcvnDet = new CadDetectionResult(true, "acad.exe", ".VnArial", CharacterEncodingType.Tcvn3Abc, true, "SelfTest CAD TCVN3");
                cadSim.SimulateWindowFocusForTest("acad.exe", "Drawing1.dwg - AutoCAD", "AfxMDIFrame140u");
                IntPtr cadHwnd = cadSim.ActiveWindowHandle;
                cadSim.SimulateWindowFocusForTest("WINWORD.EXE", "Document1 - Word", "OpusApp");
                CheckBool("CadToWord_StaleCadResultRejected", false, cadSim.ApplyCadDetectionForTest(cadHwnd, "acad.exe", tcvnDet));
                CheckBool("CadToWord_WordKeepsUnicode", true, cadSim.EffectiveEncoding == CharacterEncodingType.Unicode);

                cadSim.SimulateWindowFocusForTest("acad.exe", "Drawing1.dwg - AutoCAD", "AfxMDIFrame140u");
                CheckBool("CadActive_DetectionApplied", true,
                    cadSim.ApplyCadDetectionForTest(cadSim.ActiveWindowHandle, "acad.exe", tcvnDet) &&
                    cadSim.EffectiveEncoding == CharacterEncodingType.Tcvn3Abc);
            }
            using (var cadSim2 = new KeyboardHookService(cadSwCfg))
            {
                var tcvnDet2 = new CadDetectionResult(true, "acad.exe", ".VnArial", CharacterEncodingType.Tcvn3Abc, true, "SelfTest CAD TCVN3 #2");
                IntPtr fakeCad = (IntPtr)0x1111, fakeCad2 = (IntPtr)0x2222, fakeWord = (IntPtr)0x3333;
                cadSim2.SimulateWindowFocusForTest(fakeCad, "acad.exe", "Drawing1.dwg - AutoCAD", "AfxMDIFrame140u");
                cadSim2.SimulateWindowFocusForTest(fakeWord, "WINWORD.EXE", "Document1 - Word", "OpusApp");
                CheckBool("CadToWord_FakeHwnd_StaleRejected", false, cadSim2.ApplyCadDetectionForTest(fakeCad, "acad.exe", tcvnDet2));
                CheckBool("CadToWord_FakeHwnd_WordKeepsUnicode", true, cadSim2.EffectiveEncoding == CharacterEncodingType.Unicode);

                // Same process, different window (second AutoCAD window): stale result of the first window rejected
                cadSim2.SimulateWindowFocusForTest(fakeCad2, "acad.exe", "Drawing2.dwg - AutoCAD", "AfxMDIFrame140u");
                CheckBool("CadSameProcOtherHwnd_StaleRejected", false, cadSim2.ApplyCadDetectionForTest(fakeCad, "acad.exe", tcvnDet2));

                // Unreadable process name (elevated/transient window) must invalidate in-flight background probes
                long genBefore = cadSim2.WindowRefreshGenerationForTest;
                cadSim2.SimulateWindowFocusForTest((IntPtr)0x4444, string.Empty, "Administrator", "ConsoleWindowClass");
                CheckBool("EmptyProcSwitch_InvalidatesBackgroundProbes", true, cadSim2.WindowRefreshGenerationForTest != genBefore);
            }

            // 22a-3. v2.11.0: Lock-free app-switch Vie/Eng detection while SettingsService.StateSyncRoot is held (e.g. during JSON save)
            {
                var lockFreeCfg = new AppSettings
                {
                    VietnameseEnabled = true,
                    AutoRememberPerAppState = true,
                    SpecialAppRulesEnabled = true,
                    PlaySwitchSound = false
                };
                lockFreeCfg.RememberedAppStates["WINWORD.EXE"] = true;
                lockFreeCfg.RememberedAppStates["Code.exe"] = false;
                lockFreeCfg.AppRules.Clear();
                lockFreeCfg.AppRules.Add(new AppRule { ProcessName = "Zalo.exe", Action = AppRuleAction.ForceVietnamese, Enabled = true });
                lockFreeCfg.AppRules.Add(new AppRule { ProcessName = "cmd.exe", Action = AppRuleAction.ExcludeVietnamese, Enabled = true });

                using var lfHook = new KeyboardHookService(lockFreeCfg);
                // Warm up JIT once before measuring contention latency
                lfHook.SimulateWindowFocusForTest((IntPtr)0x5101, "WINWORD.EXE", "Doc1 - Word", "OpusApp");
                lfHook.SetVietnameseEnabled(true, playSound: false, rememberForApp: true);

                using var lockHeld = new System.Threading.ManualResetEventSlim(false);
                using var releaseLock = new System.Threading.ManualResetEventSlim(false);
                var blocker = new System.Threading.Thread(() =>
                {
                    lock (Services.SettingsService.StateSyncRoot)
                    {
                        lockHeld.Set();
                        releaseLock.Wait(300);
                    }
                }) { IsBackground = true };
                blocker.Start();
                lockHeld.Wait(1000);

                double contendedSwitchMs;
                bool wordVie, codeEng, zaloForcedVie, cmdExcludedEng, newAppVie, wordToggledBounceEng;
                try
                {
                    var swContended = Stopwatch.StartNew();
                    lfHook.SimulateWindowFocusForTest((IntPtr)0x5102, "Code.exe", "Program.cs - VS Code", "Chrome_WidgetWin_1");
                    codeEng = !lfHook.IsEffectiveVietnamese;

                    lfHook.SimulateWindowFocusForTest((IntPtr)0x5101, "WINWORD.EXE", "Doc1 - Word", "OpusApp");
                    wordVie = lfHook.IsEffectiveVietnamese;

                    lfHook.SimulateWindowFocusForTest((IntPtr)0x5103, "Zalo.exe", "Zalo", "Chrome_WidgetWin_1");
                    zaloForcedVie = lfHook.IsEffectiveVietnamese;

                    lfHook.SimulateWindowFocusForTest((IntPtr)0x5104, "cmd.exe", "Command Prompt", "ConsoleWindowClass");
                    cmdExcludedEng = !lfHook.IsEffectiveVietnamese;

                    lfHook.SimulateWindowFocusForTest((IntPtr)0x5105, "notepad.exe", "Untitled - Notepad", "Notepad");
                    newAppVie = lfHook.IsEffectiveVietnamese;

                    // Instant V->E toggle on WINWORD while lock is STILL busy, bounce to Zalo and back -> must stay E!
                    lfHook.SimulateWindowFocusForTest((IntPtr)0x5101, "WINWORD.EXE", "Doc1 - Word", "OpusApp");
                    lfHook.SetVietnameseEnabled(false, playSound: false, rememberForApp: true);
                    lfHook.SimulateWindowFocusForTest((IntPtr)0x5103, "Zalo.exe", "Zalo", "Chrome_WidgetWin_1");
                    lfHook.SimulateWindowFocusForTest((IntPtr)0x5101, "WINWORD.EXE", "Doc1 - Word", "OpusApp");
                    wordToggledBounceEng = !lfHook.IsEffectiveVietnamese;
                    swContended.Stop();
                    contendedSwitchMs = swContended.Elapsed.TotalMilliseconds;
                }
                finally
                {
                    releaseLock.Set();
                    blocker.Join(1000);
                }

                CheckBool("AppSwitch_ContendedLock_CompletesUnder5ms", true, contendedSwitchMs < 5.0);
                CheckBool("AppSwitch_ContendedLock_RememberedStatesExact", true, wordVie && codeEng && newAppVie);
                CheckBool("AppSwitch_ContendedLock_ForceAndExcludeRulesExact", true, zaloForcedVie && cmdExcludedEng);
                CheckBool("AppSwitch_ContendedLock_InstantToggleBounceExact", true, wordToggledBounceEng);

                // Wait briefly for queued background sync to flush unseen app into RememberedAppStates
                bool persistedNewApp = false;
                for (int w = 0; w < 25; w++)
                {
                    lock (Services.SettingsService.StateSyncRoot)
                    {
                        if (lockFreeCfg.RememberedAppStates.ContainsKey("notepad.exe"))
                        {
                            persistedNewApp = true;
                            break;
                        }
                    }
                    System.Threading.Thread.Sleep(5);
                }
                CheckBool("AppSwitch_ContendedLock_AsyncPersistsNewApp", true, persistedNewApp);

                // 10,000 simulated rapid app switches benchmark
                var benchTargets = new (IntPtr Hwnd, string Proc, string Title, string Cls, bool ExpV)[]
                {
                    ((IntPtr)0x6101, "chrome.exe", "Google - Chrome", "Chrome_WidgetWin_1", true),
                    ((IntPtr)0x6102, "Code.exe", "App.cs - VS Code", "Chrome_WidgetWin_1", false),
                    ((IntPtr)0x6103, "Zalo.exe", "Zalo", "Chrome_WidgetWin_1", true),
                    ((IntPtr)0x6104, "cmd.exe", "cmd", "ConsoleWindowClass", false),
                    ((IntPtr)0x6105, "EXCEL.EXE", "Sheet1 - Excel", "XLMAIN", true)
                };
                lockFreeCfg.VietnameseEnabled = true;
                lockFreeCfg.RememberedAppStates["chrome.exe"] = true;
                lockFreeCfg.RememberedAppStates["EXCEL.EXE"] = true;
                lfHook.SyncFromSettings();

                var latenciesTicks = new long[10_000];
                bool all10kExact = true;
                for (int i = 0; i < 10_000; i++)
                {
                    var t = benchTargets[i % benchTargets.Length];
                    long t0 = Stopwatch.GetTimestamp();
                    lfHook.SimulateWindowFocusForTest(t.Hwnd, t.Proc, t.Title, t.Cls);
                    latenciesTicks[i] = Stopwatch.GetTimestamp() - t0;
                    if (lfHook.IsEffectiveVietnamese != t.ExpV) all10kExact = false;
                }
                Array.Sort(latenciesTicks);
                double tickToUs = 1_000_000.0 / Stopwatch.Frequency;
                long sumTicks = 0;
                for (int i = 0; i < latenciesTicks.Length; i++) sumTicks += latenciesTicks[i];
                double avgUs = (sumTicks / 10_000.0) * tickToUs;
                double p99Us = latenciesTicks[9_900] * tickToUs;
                sb.AppendLine($"[PERF] 10,000 App-Switch Vie/Eng Sync: avg={avgUs:F2} us, p99={p99Us:F2} us, contended8Switches={contendedSwitchMs:F3} ms");
                CheckBool("AppSwitch_10kRapidSwitches_100PctAccurateAndSubMillisecond", true, all10kExact && avgUs < 250.0);
            }

            // 22b. Custom Tray Context Menu Multi-Monitor & Multi-DPI Screen-Edge Overflow Clamping
            var wa1080 = new System.Windows.Rect(0, 0, 1920, 1040);
            var br = UI.TrayContextMenuWindow.CalculateMenuPlacement(1912, 1036, 274, 348, 225, wa1080);
            CheckBool("TrayMenuClamp_BottomRightNoOverflow", true,
                br.Left >= 6 && br.Left + 274 <= 1914 && br.Top >= 6 && br.Top + 348 <= 1034 && br.OpenSubmenuLeft);

            var tl = UI.TrayContextMenuWindow.CalculateMenuPlacement(2, 2, 274, 348, 225, wa1080);
            CheckBool("TrayMenuClamp_TopLeftOpensRight", true,
                tl.Left >= 6 && tl.Top >= 6 && !tl.OpenSubmenuLeft);

            var wa150Dpi = new System.Windows.Rect(0, 0, 1280, 693);
            var hiDpi = UI.TrayContextMenuWindow.CalculateMenuPlacement(1275, 690, 274, 348, 225, wa150Dpi);
            CheckBool("TrayMenuClamp_150DpiNoOverflow", true,
                hiDpi.Left + 274 <= 1274 && hiDpi.Top + 348 <= 687 && hiDpi.OpenSubmenuLeft);

            var waNegMon = new System.Windows.Rect(-1920, 0, 1920, 1040);
            var secMon = UI.TrayContextMenuWindow.CalculateMenuPlacement(-8, 1032, 274, 348, 225, waNegMon);
            CheckBool("TrayMenuClamp_NegativeMonitorBounds", true,
                secMon.Left >= -1914 && secMon.Left + 274 <= -6 && secMon.Top + 348 <= 1034 && secMon.OpenSubmenuLeft);

            // 23. v2.8.4: Free-style stroke-D for abbreviations (QĐ typed fast), undo, English protection & sync hardening
            var strokeCases = new (string In, string Out)[]
            {
                ("QDD", "QĐ"), ("qdd", "qđ"), ("QDDD", "QDD"), ("QdD", "QĐ"), ("Qdd", "Qđ"),
                ("BDDS", "BĐS"), ("HDDND", "HĐND"), ("PGDD", "PGĐ"), ("NDD", "NĐ"), ("CDDT", "CĐT"),
                ("DD", "Đ"), ("Dd", "Đ"), ("dd", "đ"), ("ddd", "dd"),
                ("add", "add"), ("odd", "odd"), ("reddit", "reddit"),
                ("hidden", "hidden"), ("middle", "middle"), ("buddy", "buddy"),
                ("duongfwd", "đường"), ("dduowngf", "đường"), ("ddi", "đi")
            };
            foreach (var (inp, exp) in strokeCases) Check($"StrokeD({inp})", exp, TypeWord(inp));
            Check("StrokeD_VNI(qd9)", "qđ", TypeWord("qd9", InputMethodType.Vni));
            Check("StrokeD_VNI(QD9)", "QĐ", TypeWord("QD9", InputMethodType.Vni));
            Check("StrokeD_VNI(bd9s)", "bđs", TypeWord("bd9s", InputMethodType.Vni));
            Check("StrokeD_VNI(qd99)", "qd9", TypeWord("qd99", InputMethodType.Vni));
            Check("StrokeD_VNI(bds9)", "bđs", TypeWord("bds9", InputMethodType.Vni));
            // đ only opens a syllable → never stroke a 'd' that follows a vowel (review fix)
            foreach (string w in new[] { "Model9", "iPad9", "Redmi9", "Android9" })
                CheckBool($"NoStrokeAfterVowel_VNI({w})", false, TypeWord(w, InputMethodType.Vni).Contains('đ', StringComparison.OrdinalIgnoreCase));
            foreach (string w in new[] { "wedding", "wedd", "padding", "address" })
                CheckBool($"NoStrokeAfterVowel_Telex({w})", false, TypeWord(w).Contains('đ', StringComparison.OrdinalIgnoreCase));

            // Abbreviations with đ are valid Vietnamese → never auto-restored on Space
            foreach (string abbr in new[] { "QDD", "BDDS", "HDDND", "PGDD", "qdd" })
                Check($"AbbrevNotRestored({abbr})", TypeWord(abbr), TypeWordAndRestoreIfInvalid(abbr));
            Check("EnglishStillRestored(window)", "window", TypeWordAndRestoreIfInvalid("window"));

            // Caret word reader: never rehydrate URLs/paths, only plain trailing words
            Check("CaretWord_PlainWord", "chao", Services.CaretWordReader.ExtractTrailingWord("xin chao") ?? "<null>");
            Check("CaretWord_UrlRejected", "<null>", Services.CaretWordReader.ExtractTrailingWord("google.com") ?? "<null>");

            // Browser detection by window class even when the process name is not yet resolvable (Chrome cold start)
            CheckBool("BrowserByClass_EmptyProc", true,
                CompatibilityEngine.ResolveStrategy(string.Empty, string.Empty, "Chrome_WidgetWin_1", defSettings) == InjectionStrategy.BrowserAddressBarSafe);
            CheckBool("BrowserByClass_Firefox", true, CompatibilityEngine.IsBrowserWindow(string.Empty, "MozillaWindowClass"));
            CheckBool("BrowserByProc_Chrome", true, CompatibilityEngine.IsBrowserWindow("chrome.exe", "Chrome_WidgetWin_1"));
            CheckBool("NotBrowser_Notepad", false, CompatibilityEngine.IsBrowserWindow("notepad.exe", "Notepad"));
            CheckBool("NotBrowser_CefApp_Spotify", false, CompatibilityEngine.IsBrowserWindow("Spotify.exe", "Chrome_WidgetWin_1"));

            // Clean copyright (personal author only)
            CheckBool("Copyright_AuthorOnly", true,
                Services.SystemService.CopyrightNotice.Contains("Tiến Phạm") && !Services.SystemService.CopyrightNotice.Contains("Ban Quản lý"));

            // 24. v2.8.5: Zalo/Messenger Contact-Name Guard, 0ms Omnibox vs Web Content, & CAD DWG/DXF Font Scanner + Auto-Installer
            // 24a. Cross-process UIA caret probe strictly skipped on Zalo, Messenger, Browsers, and Electron/WebView2 apps
            foreach (var (proc, cls) in new[]
            {
                ("Zalo.exe", "Chrome_WidgetWin_1"),
                ("ZaloCall.exe", "Chrome_WidgetWin_1"),
                ("Messenger.exe", "ApplicationFrameWindow"),
                ("Facebook.exe", "ApplicationFrameWindow"),
                ("WhatsApp.exe", "ApplicationFrameWindow"),
                ("Telegram.exe", "Qt51515QWindowIcon"),
                ("Discord.exe", "Chrome_WidgetWin_1"),
                ("Teams.exe", "Chrome_WidgetWin_1"),
                ("chrome.exe", "Chrome_WidgetWin_1"),
                ("msedge.exe", "Chrome_WidgetWin_1"),
                ("firefox.exe", "MozillaWindowClass"),
                ("Code.exe", "Chrome_WidgetWin_1"),
                (string.Empty, "Chrome_WidgetWin_1"),
                (string.Empty, "MozillaWindowClass")
            })
            {
                CheckBool($"SkipUiaProbe({proc}|{cls})", true, CompatibilityEngine.ShouldSkipCrossProcessUiaCaretProbe(proc, cls));
            }
            CheckBool("AllowUiaProbe_Word", false, CompatibilityEngine.ShouldSkipCrossProcessUiaCaretProbe("WINWORD.EXE", "OpusApp"));
            CheckBool("AllowUiaProbe_Notepad", false, CompatibilityEngine.ShouldSkipCrossProcessUiaCaretProbe("notepad.exe", "Notepad"));

            // 24b. CaretWordReader strict editable UIA allowlist & ValuePattern anti-walkout validation
            CheckBool("UiaGuard_RejectListItemContactRow", false,
                Services.CaretWordReader.IsSafeEditableUiaTarget(System.Windows.Automation.ControlType.ListItem, true, true, false, false, null));
            CheckBool("UiaGuard_RejectStaticTextHeader", false,
                Services.CaretWordReader.IsSafeEditableUiaTarget(System.Windows.Automation.ControlType.Text, true, true, false, false, null));
            CheckBool("UiaGuard_RejectButton", false,
                Services.CaretWordReader.IsSafeEditableUiaTarget(System.Windows.Automation.ControlType.Button, true, true, false, false, null));
            CheckBool("UiaGuard_RejectReadOnlyEdit", false,
                Services.CaretWordReader.IsSafeEditableUiaTarget(System.Windows.Automation.ControlType.Edit, true, true, true, isReadOnly: true, "Nguyễn Thảo"));
            CheckBool("UiaGuard_RejectEmptyChatBox", false,
                Services.CaretWordReader.IsSafeEditableUiaTarget(System.Windows.Automation.ControlType.Edit, true, true, true, isReadOnly: false, ""));
            CheckBool("UiaGuard_AcceptNonEmptyEdit", true,
                Services.CaretWordReader.IsSafeEditableUiaTarget(System.Windows.Automation.ControlType.Edit, true, true, true, isReadOnly: false, "xin chao"));
            Check("UiaGuard_RejectEscapedContactName", "<null>",
                Services.CaretWordReader.ValidateExtractedWordAgainstControlValue("Thảo", hasValuePattern: true, controlValue: "") ?? "<null>");
            Check("UiaGuard_RejectMismatchedHeaderWord", "<null>",
                Services.CaretWordReader.ValidateExtractedWordAgainstControlValue("Thảo", hasValuePattern: true, controlValue: "xin chao") ?? "<null>");
            Check("UiaGuard_AcceptGenuineWordInValue", "chao",
                Services.CaretWordReader.ValidateExtractedWordAgainstControlValue("chao", hasValuePattern: true, controlValue: "xin chao") ?? "<null>");

            // 24c. 0ms Browser Omnibox vs Web Page / Typing Test detection
            CheckBool("NewTabTitle_En", true, CompatibilityEngine.IsLikelyBrowserNewTabTitle("New Tab - Google Chrome"));
            CheckBool("NewTabTitle_Vi", true, CompatibilityEngine.IsLikelyBrowserNewTabTitle("Thẻ mới - Microsoft Edge"));
            CheckBool("WebTitle_Zalo", false, CompatibilityEngine.IsLikelyBrowserNewTabTitle("Zalo Web - Google Chrome"));
            CheckBool("WebTitle_Messenger", false, CompatibilityEngine.IsLikelyBrowserNewTabTitle("Messenger | Facebook - Google Chrome"));
            CheckBool("WebTitle_Monkeytype", false, CompatibilityEngine.IsLikelyBrowserNewTabTitle("Monkeytype | Typing Test - Google Chrome"));

            using (var webHookSim = new KeyboardHookService(new AppSettings { VietnameseEnabled = true }))
            {
                webHookSim.SimulateWindowFocusForTest("chrome.exe", "New Tab - Google Chrome", "Chrome_WidgetWin_1");
                CheckBool("OmniboxLikely_OnNewTab", true, webHookSim.IsBrowserOmniboxLikely && webHookSim.IsEffectiveVietnamese);

                webHookSim.SimulateWindowFocusForTest("chrome.exe", "Messenger - Google Chrome", "Chrome_WidgetWin_1");
                CheckBool("OmniboxFalse_OnMessengerWeb", false, webHookSim.IsBrowserOmniboxLikely);
                CheckBool("VieReady0ms_OnMessengerWeb", true, webHookSim.IsEffectiveVietnamese);

                webHookSim.SimulateWindowFocusForTest("chrome.exe", "10FastFingers.com - Typing Test - Google Chrome", "Chrome_WidgetWin_1");
                CheckBool("OmniboxFalse_OnTypingTestWeb", false, webHookSim.IsBrowserOmniboxLikely);

                webHookSim.SimulateWindowFocusForTest("Messenger.exe", "Messenger", "ApplicationFrameWindow");
                CheckBool("VieReady0ms_OnMessengerDesktop", true, webHookSim.IsEffectiveVietnamese);
            }

            // 24d. CAD Font Classification (8.3 DOS VNI, TCVN3 .Vn* / VH*, Bách Khoa HCM, Unicode) & .VnTime Leading-Dot Fix
            var cadCfg285 = new CadSettings();
            Check("StripExt_PreservesLeadingDotVnTime", ".VnTime", CadFontEngine.StripKnownFontFileExtension(".VnTime"));
            Check("StripExt_StripsRealFontExt", "vtimesn", CadFontEngine.StripKnownFontFileExtension(@"C:\Program Files\AutoCAD\Fonts\vtimesn.ttf"));
            Check("CadClassify_DosVni_vtimesn", CharacterEncodingType.VniWindows.ToString(), CadFontEngine.ClassifyFontName("vtimesn.ttf", cadCfg285)?.ToString() ?? "");
            Check("CadClassify_DosVni_VHELVEN", CharacterEncodingType.VniWindows.ToString(), CadFontEngine.ClassifyFontName("VHELVEN.TTF", cadCfg285)?.ToString() ?? "");
            Check("CadClassify_DosVni_VAVON", CharacterEncodingType.VniWindows.ToString(), CadFontEngine.ClassifyFontName("VAVON.TTF", cadCfg285)?.ToString() ?? "");
            Check("CadClassify_DosVni_VNAROUND", CharacterEncodingType.VniWindows.ToString(), CadFontEngine.ClassifyFontName("VNAROUND.TTF", cadCfg285)?.ToString() ?? "");
            Check("CadClassify_ShxVni_1vni", CharacterEncodingType.VniWindows.ToString(), CadFontEngine.ClassifyFontName("1vni.shx", cadCfg285)?.ToString() ?? "");
            Check("CadClassify_DosTcvn_VHTIME", CharacterEncodingType.Tcvn3Abc.ToString(), CadFontEngine.ClassifyFontName("VHTIME.TTF", cadCfg285)?.ToString() ?? "");
            Check("CadClassify_DosTcvn_VHHELS", CharacterEncodingType.Tcvn3Abc.ToString(), CadFontEngine.ClassifyFontName("VHHELS.TTF", cadCfg285)?.ToString() ?? "");
            Check("CadClassify_ShxTcvn_PECC3Vn", CharacterEncodingType.Tcvn3Abc.ToString(), CadFontEngine.ClassifyFontName("PECC3Vn.shx", cadCfg285)?.ToString() ?? "");
            Check("CadClassify_ShxTcvn_ABCROM", CharacterEncodingType.Tcvn3Abc.ToString(), CadFontEngine.ClassifyFontName("ABCROM.SHX", cadCfg285)?.ToString() ?? "");
            Check("CadClassify_ShxBkHcm1", CharacterEncodingType.BkHcm1.ToString(), CadFontEngine.ClassifyFontName("BK_HCM1Vntime.shx", cadCfg285)?.ToString() ?? "");
            Check("CadClassify_Unicode_Consola", CharacterEncodingType.Unicode.ToString(), CadFontEngine.ClassifyFontName("consola.ttf", cadCfg285)?.ToString() ?? "");
            Check("CadTitleExtract_BracketDwg", @"D:\DuAn\QH_GiaoThong.dwg",
                Services.CadDrawingFontScanner.ExtractDrawingTokenFromTitle(@"Autodesk AutoCAD 2025 - [D:\DuAn\QH_GiaoThong.dwg]"));

            // 24e. Binary OpenType / TrueType 'name' table parser (ensures vntime.TTF registers as ".VnTime", not "vntime")
            byte[] synthTtf = BuildMinimalTrueTypeNameTableBuffer(".VnTime", ".VnTime Bold");
            bool readTtfOk = Services.FontManagerService.TryReadTrueTypeFontNames(synthTtf, out string parsedFam, out string parsedFull);
            CheckBool("TrueTypeNameTable_Parsed", true, readTtfOk);
            Check("TrueTypeNameTable_Family", ".VnTime", parsedFam);
            Check("TrueTypeNameTable_FullName", ".VnTime Bold", parsedFull);

            // 24f. Real DXF + Binary AC1032 (AutoCAD 2018–2026) LZ77 + MSB 3-bit-shifted DWG Scanner & Missing Font Auto-Installer
            string cadTestDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"rinkey_cad_test_{Guid.NewGuid():N}");
            try
            {
                System.IO.Directory.CreateDirectory(cadTestDir);
                string supportDir = System.IO.Path.Combine(cadTestDir, "Support");
                System.IO.Directory.CreateDirectory(supportDir);

                // 1) DXF Scan test (STYLE + MTEXT inline font)
                string dxfPath = System.IO.Path.Combine(cadTestDir, "BanVeQuyHoach.dxf");
                string dxfContent = string.Join("\r\n",
                    "0", "SECTION", "2", "TABLES",
                    "0", "TABLE", "2", "STYLE",
                    "0", "STYLE", "2", "STANDARD", "3", "txt.shx", "4", "",
                    "0", "STYLE", "2", "VN_TCVN", "3", "vnsimli_testonly.shx", "4", "",
                    "0", "ENDTAB", "0", "ENDSEC",
                    "0", "SECTION", "2", "ENTITIES",
                    "0", "MTEXT", "1", @"{\f.VnTimeH|b1|i0;MÆt b»ng quy ho¹ch}",
                    "0", "ENDSEC", "0", "EOF");
                System.IO.File.WriteAllText(dxfPath, dxfContent, Encoding.UTF8);

                var dxfScan = Services.CadDrawingFontScanner.ScanDrawingFile(dxfPath, cadCfg285, extraCadSearchDirs: new[] { supportDir });
                Check("DxfScan_DominantTcvn3", CharacterEncodingType.Tcvn3Abc.ToString(), dxfScan.DominantEncoding?.ToString() ?? "");
                CheckBool("DxfScan_DetectsShxAndMtextFont", true,
                    dxfScan.Fonts.Exists(f => f.NormalizedName.Equals("vnsimli_testonly.shx", StringComparison.OrdinalIgnoreCase) && f.IsMissing) &&
                    dxfScan.Fonts.Exists(f => f.NormalizedName.Equals(".VnTimeH", StringComparison.OrdinalIgnoreCase)));
                CheckBool("DxfScan_StandardTxtShxNotFlaggedMissing", true,
                    dxfScan.Fonts.Exists(f => f.NormalizedName.Equals("txt.shx", StringComparison.OrdinalIgnoreCase) && !f.IsMissing));

                // 2) R18 LZ77 Decompressor back-reference + literal verification
                byte[] lzSample = { 0x02, (byte)'A', (byte)'B', (byte)'C', (byte)'D', (byte)'E', 0x60, 0x01, 0x11 }; // 5 literals "ABCDE" + copy 5 from offset 5 -> "ABCDEABCDE"
                Check("DwgLz77_LiteralAndBackRef", "ABCDEABCDE", Encoding.ASCII.GetString(Services.CadDrawingFontScanner.DecompressR18Lz77(lzSample, 10)));

                // 3) Synthesized Binary AC1032 DWG with encrypted header, LZ77 PageMap/SectionMap, & 3-bit MSB-shifted AcDb:AcDbObjects
                byte[] synthDwg = BuildSyntheticAc1032DwgWithShiftedFonts("vtimesn.ttf", "1vni_testonly.shx", bitShift: 3);
                var dwgScan = Services.CadDrawingFontScanner.ScanDwgBytesForTest(synthDwg, "GiaoThong_VNI.dwg", cadCfg285, extraCadSearchDirs: new[] { supportDir });
                Check("DwgAc1032Scan_DominantVni", CharacterEncodingType.VniWindows.ToString(), dwgScan.DominantEncoding?.ToString() ?? "");
                CheckBool("DwgAc1032Scan_UnshiftsAndResolvesVniTimes", true,
                    dwgScan.Fonts.Exists(f => f.NormalizedName.Equals("VNI-Times", StringComparison.OrdinalIgnoreCase)));
                CheckBool("DwgAc1032Scan_DetectsMissing1VniShx", true,
                    dwgScan.Fonts.Exists(f => f.NormalizedName.Equals("1vni_testonly.shx", StringComparison.OrdinalIgnoreCase) && f.IsMissing));

                // 4) Auto-install missing .SHX fonts from ZIP pack into CAD Support directory & verify missing -> installed!
                string packZipPath = System.IO.Path.Combine(cadTestDir, "MiniCadPack.zip");
                using (var zfs = new System.IO.FileStream(packZipPath, System.IO.FileMode.Create))
                using (var za = new System.IO.Compression.ZipArchive(zfs, System.IO.Compression.ZipArchiveMode.Create))
                {
                    foreach (string shxName in new[] { "1vni_testonly.shx", "vnsimli_testonly.shx" })
                    {
                        var ent = za.CreateEntry("SHX/" + shxName);
                        using var es = ent.Open();
                        es.Write(Encoding.ASCII.GetBytes("AutoCAD-86 shapes 1.0\r\n\x1A\0\0\0\0"));
                    }
                }

                var installRep = Services.CadFontPackService.InstallCadFontsFromArchiveOrFolder(
                    packZipPath,
                    dwgScan.MissingFonts,
                    installAllInSource: false,
                    targetShxDirs: new List<string> { supportDir },
                    installTtfToWindows: false);

                CheckBool("CadFontInstaller_InstallsMissingShx", true,
                    installRep.Success && installRep.InstalledShxCount == 1 &&
                    System.IO.File.Exists(System.IO.Path.Combine(supportDir, "1vni_testonly.shx")));

                var dwgRescan = Services.CadDrawingFontScanner.ScanDwgBytesForTest(synthDwg, "GiaoThong_VNI.dwg", cadCfg285, extraCadSearchDirs: new[] { supportDir });
                CheckBool("CadFontInstaller_ShxNoLongerMissingAfterInstall", true,
                    dwgRescan.Fonts.Exists(f => f.NormalizedName.Equals("1vni_testonly.shx", StringComparison.OrdinalIgnoreCase) && !f.IsMissing));

                // 5) Adversarial boundary & review regression assertions (truncated DWG, LZ77 zero-run overflow, .Vn* stem/dot lookup, UWP/WebView2 skip)
                byte[] truncatedAc1032 = new byte[260];
                Encoding.ASCII.GetBytes("AC1032").CopyTo(truncatedAc1032, 0);
                var truncScan = Services.CadDrawingFontScanner.ScanDwgBytesForTest(truncatedAc1032, "Truncated.dwg", cadCfg285);
                CheckBool("DwgAc1032_Truncated260BytesNoCrash", true, truncScan.Fonts.Count == 0);

                byte[] lzZeroRun = new byte[4096]; // op=0x00 followed by 4095 zero bytes -> ReadExtended must clamp safely without overflow
                byte[] lzZeroDec = Services.CadDrawingFontScanner.DecompressR18Lz77(lzZeroRun, 64);
                CheckBool("DwgLz77_ZeroRunClampedSafely", true, lzZeroDec.Length <= 64);

                Check("CadFontStem_PreservesLeadingDotVn", ".VnTimeH", CadFontEngine.StripKnownFontFileExtension(".VnTimeH"));
                Check("CadFontStem_StripsRealTtfExtension", ".VnTimeH", CadFontEngine.StripKnownFontFileExtension(".VnTimeH.TTF"));
                Check("CadFontKey_DotInsensitiveVnTimeH",
                    Services.CadFontPackService.NormalizeFontLookupKey(".VnTimeH"),
                    Services.CadFontPackService.NormalizeFontLookupKey("VnTimeH.ttf"));

                CheckBool("UiaSkip_UwpApplicationFrameHost", true,
                    CompatibilityEngine.ShouldSkipCrossProcessUiaCaretProbe("ApplicationFrameHost.exe", "ApplicationFrameWindow"));
                CheckBool("UiaSkip_EdgeWebView2", true,
                    CompatibilityEngine.ShouldSkipCrossProcessUiaCaretProbe("msedgewebview2.exe", "Chrome_WidgetWin_1"));

                IntPtr testIconV = Services.IconGeneratorService.CreateStatusTrayIconHandle(true, "#10B981");
                IntPtr testIconE = Services.IconGeneratorService.CreateStatusTrayIconHandle(false, "#EF4444");
                CheckBool("Win32TrayIcon_GeneratesValidArgbHandle", true, testIconV != IntPtr.Zero && testIconE != IntPtr.Zero);
                if (testIconV != IntPtr.Zero) Interop.NativeMethods.DestroyIcon(testIconV);
                if (testIconE != IntPtr.Zero) Interop.NativeMethods.DestroyIcon(testIconE);

                // 6) Pure Vietnamese 100% open diphthongs/triphthongs & false-Vietnamese English open-vowel restoration
                var pureOpt = new EngineOptions(InputMethodType.Telex, CharacterEncodingType.Unicode, true, true, true, false, new CustomKeyMap(), true);
                var pureVnCases = new (string Raw, string Expected)[]
                {
                    ("giuax", "giũa"), ("giuawx", "giữa"), ("giuwax", "giữa"), ("giuowngf", "giường"), ("gieengs", "giếng"),
                    ("ginf", "gìn"), ("giaos", "giáo"), ("giauf", "giàu"), ("giaays", "giấy"), ("giowis", "giới"),
                    ("quys", "quý"), ("quyuj", "quỵu"), ("quyeenf", "quyền"), ("quynhf", "quỳnh"), ("quoocs", "quốc"), ("quawng", "quăng"),
                    ("thuowr", "thuở"), ("huow", "huơ"), ("huowu", "hươu"), ("ruowuj", "rượu"), ("khuyur", "khuỷu"),
                    ("khuaays", "khuấy"), ("ngoais", "ngoái"), ("ngoays", "ngoáy"), ("khoeof", "khoèo"),
                    ("nhieeuf", "nhiều"), ("yeeus", "yếu"), ("chiuj", "chịu"), ("diuj", "dịu"), ("keeu", "kêu"),
                    ("neeus", "nếu"), ("cuws", "cứ"), ("cuwus", "cứu"), ("nguwir", "ngửi"), ("thuee", "thuê"),
                    ("QDD", "QĐ"), ("HDDND", "HĐND"), ("BDDS", "BĐS"), ("nguyeenx", "nguyễn"), ("tuyeets", "tuyết")
                };
                foreach (var (raw, exp) in pureVnCases)
                {
                    Check($"PureVN_{raw}", exp, VietnameseEngine.ReplayRawWord(raw, in pureOpt, autoRestoreInvalid: true));
                }

                // False-Vietnamese English open-vowel clusters & URLs MUST auto-restore cleanly to original English!
                var engRestoreCases = new string[]
                {
                    "dead", "near", "hear", "year", "bear", "tear", "gear",
                    "your", "hour", "tour", "pour", "sour",
                    "dies", "lies", "ties", "dues", "trues",
                    "boys", "toys", "keys", "heys", "bios", "duos",
                    "windows", "teams", "beans", "trains", "coins"
                };
                foreach (string engWord in engRestoreCases)
                {
                    Check($"EngOpenRestore_{engWord}", engWord, VietnameseEngine.ReplayRawWord(engWord, in pureOpt, autoRestoreInvalid: true));
                }

                Check("UrlSentenceRestore_WindowsCom", "windows.com teams.microsoft.com",
                    VietnameseEngine.ReplayRawSentence("windows.com teams.microsoft.com", in pureOpt, autoRestoreInvalid: true));
                Check("MixedSentence_PureVnAndUrl", "Truy cập windows.com để tải RinKey cho người Việt Nam!",
                    VietnameseEngine.ReplayRawSentence("Truy caapj windows.com ddeer tair RinKey cho nguowif Vieetj Nam!", in pureOpt, autoRestoreInvalid: true));

                // 7) Rapid multi-app & browser switching state synchronization (0ms Vie recognition across Chrome/Edge/Zalo/Word/Excel)
                var rapidCfg = new AppSettings { VietnameseEnabled = true, AutoRememberPerAppState = false, FixBrowserAutocomplete = true, FixExcelAndSheets = true };
                using (var rapidHook = new KeyboardHookService(rapidCfg))
                {
                    rapidHook.SimulateWindowFocusForTest("chrome.exe", "Facebook - Google Chrome", "Chrome_WidgetWin_1");
                    CheckBool("RapidSwitch_ChromeWeb_VieOnAndNotOmnibox", true, rapidHook.IsEffectiveVietnamese && !rapidHook.IsBrowserOmniboxLikely);

                    rapidHook.SimulateWindowFocusForTest("Zalo.exe", "Zalo", "Chrome_WidgetWin_1");
                    CheckBool("RapidSwitch_Zalo_VieOn", true, rapidHook.IsEffectiveVietnamese && !rapidHook.IsBrowserOmniboxLikely);

                    rapidHook.SimulateWindowFocusForTest("msedge.exe", "New Tab - Microsoft Edge", "Chrome_WidgetWin_1");
                    CheckBool("RapidSwitch_EdgeNewTab_VieOn", true, rapidHook.IsEffectiveVietnamese && rapidHook.IsBrowserOmniboxLikely);

                    rapidHook.SimulateWindowFocusForTest("WINWORD.EXE", "BaoCao.docx - Word", "OpusApp");
                    CheckBool("RapidSwitch_Word_VieOn", true, rapidHook.IsEffectiveVietnamese && !rapidHook.IsBrowserOmniboxLikely);

                    rapidHook.SimulateWindowFocusForTest("EXCEL.EXE", "DuToan.xlsx - Excel", "XLMAIN");
                    CheckBool("RapidSwitch_Excel_VieOn", true, rapidHook.IsEffectiveVietnamese);
                }

                // 8) v2.8.7: Auto-Update & HTTPS pipeline regression lock (proves Http3Support=false eliminates System.Net.Quic FileNotFoundException / IAsyncDisposable TypeLoadException)
                var httpProbe = Services.SystemService.SelfTestHttpPipelineCanExecuteWithoutQuicCrash();
                CheckBool("HttpClient_NoSystemNetQuicOrTypeLoadCrash", true, httpProbe.Ok);
                Check("UpdateRedirect_ParseTag_Standard", "2.8.7",
                    Services.SystemService.ParseLatestTagFromRedirectUrl("https://github.com/RinPT95/RinKey/releases/tag/v2.8.7"));
                Check("UpdateRedirect_ParseTag_WithQueryAndSlash", "2.9.0",
                    Services.SystemService.ParseLatestTagFromRedirectUrl("https://github.com/RinPT95/RinKey/releases/tag/V2.9.0/?utm=test"));
                Check("UpdateRedirect_ParseTag_InvalidReturnsEmpty", "",
                    Services.SystemService.ParseLatestTagFromRedirectUrl("https://github.com/RinPT95/RinKey/releases"));
                Check("UpdateSha256_ExtractExactAsset",
                    "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
                    Services.SystemService.ExtractExactSha256ForAsset(
                        "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  RinKey_Setup_2.8.7.exe\n",
                        "RinKey_Setup_2.8.7.exe") ?? "");
                Check("UpdateSha256_ExactAssetIgnoresSuffixCollision",
                    "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa",
                    Services.SystemService.ExtractExactSha256ForAsset(
                        "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb  RinKey_Setup_2.8.7.exe.sig\n" +
                        "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa  RinKey_Setup_2.8.7.exe\n",
                        "RinKey_Setup_2.8.7.exe") ?? "");

                // 9) v2.8.7 comprehensive audit regression locks (CAD scan cache, non-missing font skip, fresh-PC defaults)
                string cacheDxf = System.IO.Path.Combine(cadTestDir, "audit_cache_test.dxf");
                System.IO.File.WriteAllText(cacheDxf, "0\nSECTION\n2\nTABLES\n0\nSTYLE\n2\nVN_STYLE\n3\n.VnTime.shx\n0\nENDSEC\n0\nEOF\n");
                var cadScan1 = Services.CadDrawingFontScanner.ScanDrawingFile(cacheDxf, new CadSettings(), extraKnownFonts: null, activeStyleFont: null);
                var cadScan2 = Services.CadDrawingFontScanner.ScanDrawingFile(cacheDxf, new CadSettings(), extraKnownFonts: null, activeStyleFont: null);
                CheckBool("CadDrawingScanner_CacheHit_PreservesDetectedFonts", true,
                    cadScan1.Fonts.Count > 0 && cadScan2.Fonts.Count == cadScan1.Fonts.Count && cadScan2.DominantEncoding == cadScan1.DominantEncoding);

                var noopCadReport = Services.CadFontPackService.DownloadAndInstallCadFontsAsync(
                    new[] { new Services.CadDetectedFontInfo { RawReference = ".VnTime", NormalizedName = ".VnTime", IsMissing = false, DetectedEncoding = CharacterEncodingType.Tcvn3Abc } },
                    installFullPack: false).GetAwaiter().GetResult();
                CheckBool("CadFontPack_SkipsAlreadyInstalledFonts", true,
                    noopCadReport.Success && noopCadReport.InstalledTtfCount == 0 && noopCadReport.InstalledShxCount == 0 && noopCadReport.UnresolvedFonts.Count == 0);

                var freshDefaults = new AppSettings();
                CheckBool("AppSettings_FreshPcDefaultsValid", true,
                    freshDefaults.VietnameseEnabled && freshDefaults.FixBrowserAutocomplete && freshDefaults.Cad.AutoSyncDrawingEncoding);

                // 10) v2.9.0 Liquid Glass UI Design Tokens, 26-Icon Vector System & ARGB Squircle Tray Icon Verification
                string[] requiredGlassTokens =
                {
                    "WindowBgBrush", "SidebarBgBrush", "SurfaceBrush", "PopoverGlassBrush", "CardBrush",
                    "CardHoverBrush", "ActiveGlassPillBrush", "NavItemRestBrush", "NavItemRestRimBrush", "IridescentRimBrush",
                    "InputBgBrush", "SegmentBgBrush",
                    "BorderBrush", "BorderSubtleBrush", "GlassDividerBrush", "GlassInnerSheenBrush",
                    "WindowRimBorderBrush", "CardRimBorderBrush", "PopupRimBorderBrush", "ActivePillRimBrush",
                    "GlassAmbientGlowTopLeftBrush", "GlassAmbientGlowBottomRightBrush",
                    "TextPrimaryBrush", "TextSecondaryBrush", "TextMutedBrush",
                    "AccentBrush", "AccentPillBrush", "GreenVBrush", "GreenVPillBrush", "GreenVRimBrush",
                    "RedEBrush", "SlateEBrush", "HookPillBrush", "CadAccentBrush", "HeaderStripeBrush"
                };
                foreach (string themeUri in new[]
                {
                    "pack://application:,,,/UI/Themes/DarkTheme.xaml",
                    "pack://application:,,,/UI/Themes/LightTheme.xaml"
                })
                {
                    var themeDict = new System.Windows.ResourceDictionary { Source = new Uri(themeUri, UriKind.Absolute) };
                    bool allTokensValid = true;
                    foreach (string key in requiredGlassTokens)
                    {
                        if (themeDict[key] is not System.Windows.Media.Brush)
                        {
                            allTokensValid = false;
                            failures.Add($"[FAIL] Missing brush token '{key}' in {themeUri}");
                        }
                    }
                    CheckBool($"LiquidGlassTokens({System.IO.Path.GetFileNameWithoutExtension(themeUri)})", true, allTokensValid);
                }

                string[] required26Icons =
                {
                    "Icon3D_Typing", "Icon3D_Hotkeys", "Icon3D_Macros", "Icon3D_Apps", "Icon3D_Cad",
                    "Icon3D_Converter", "Icon3D_Fonts", "Icon3D_Phrases201", "Icon3D_System", "Icon3D_About",
                    "Icon3D_SpellCheck", "Icon3D_PerApp", "Icon3D_Hook", "Icon3D_Clipboard", "Icon3D_CleanC",
                    "Icon3D_Restart", "Icon3D_Admin", "Icon3D_Browser", "Icon3D_CloudUpdate", "Icon3D_Window",
                    "Icon3D_Brackets", "Icon3D_AutoCap", "Icon3D_BackspaceRestore", "Icon3D_TargetCrosshair",
                    "Icon3D_SparkleRestore", "Icon3D_Diagnostics"
                };
                var iconsDict = new System.Windows.ResourceDictionary { Source = new Uri("pack://application:,,,/UI/Themes/Icons3D.xaml", UriKind.Absolute) };
                bool allIconsValid = true;
                foreach (string iconKey in required26Icons)
                {
                    if (iconsDict[iconKey] is not System.Windows.Media.DrawingImage di || di.Drawing == null)
                    {
                        allIconsValid = false;
                        failures.Add($"[FAIL] Missing vector DrawingImage '{iconKey}' in Icons3D.xaml");
                    }
                }
                CheckBool("LiquidGlassIconography_All26VectorIcons", true, allIconsValid);

                var controlsDict = new System.Windows.ResourceDictionary { Source = new Uri("pack://application:,,,/UI/Themes/Controls.xaml", UriKind.Absolute) };
                CheckBool("LiquidGlassControls_StylesAndPopoverShadow", true,
                    controlsDict["PillButton"] is System.Windows.Style &&
                    controlsDict["AccentButton"] is System.Windows.Style &&
                    controlsDict["FluentToggleSwitch"] is System.Windows.Style &&
                    controlsDict["NavRadioButton"] is System.Windows.Style &&
                    controlsDict["SettingCard"] is System.Windows.Style &&
                    controlsDict["SettingIconBadge"] is System.Windows.Style &&
                    controlsDict["GlassClusterDivider"] is System.Windows.Style &&
                    controlsDict["PopoverAmbientShadow"] is System.Windows.Media.Effects.DropShadowEffect);

                IntPtr glassIconV = Services.IconGeneratorService.CreateStatusTrayIconHandle(true, "#10B981");
                IntPtr glassIconE = Services.IconGeneratorService.CreateStatusTrayIconHandle(false, "#EF4444");
                bool glassTrayIconsOk = glassIconV != IntPtr.Zero && glassIconE != IntPtr.Zero;
                if (glassIconV != IntPtr.Zero) Interop.NativeMethods.DestroyIcon(glassIconV);
                if (glassIconE != IntPtr.Zero) Interop.NativeMethods.DestroyIcon(glassIconE);
                CheckBool("LiquidGlassTrayIcon_LiveArgbSquircleHandles", true, glassTrayIconsOk);
            }
            finally
            {
                try { if (System.IO.Directory.Exists(cadTestDir)) System.IO.Directory.Delete(cadTestDir, recursive: true); } catch { }
            }
        }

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

    private static byte[] BuildMinimalTrueTypeNameTableBuffer(string family, string fullName)
    {
        byte[] famBytes = Encoding.BigEndianUnicode.GetBytes(family);
        byte[] fullBytes = Encoding.BigEndianUnicode.GetBytes(fullName);
        int nameTableLen = 6 + 2 * 12 + famBytes.Length + fullBytes.Length;
        byte[] buf = new byte[12 + 16 + nameTableLen];

        // Offset table: sfntVersion = 0x00010000, numTables = 1
        buf[0] = 0x00; buf[1] = 0x01; buf[2] = 0x00; buf[3] = 0x00;
        buf[4] = 0x00; buf[5] = 0x01;

        // Table directory record 0: tag = 'name', offset = 28, length = nameTableLen
        buf[12] = (byte)'n'; buf[13] = (byte)'a'; buf[14] = (byte)'m'; buf[15] = (byte)'e';
        WriteU32BE(buf, 20, 28u);
        WriteU32BE(buf, 24, (uint)nameTableLen);

        // 'name' header at 28: format = 0, count = 2, stringOffset = 30
        int nt = 28;
        WriteU16BE(buf, nt + 0, 0);
        WriteU16BE(buf, nt + 2, 2);
        WriteU16BE(buf, nt + 4, 30);

        // Record 0: Platform=3 (Windows), Enc=1, Lang=0x0409, NameID=1 (Family)
        WriteU16BE(buf, nt + 6, 3);
        WriteU16BE(buf, nt + 8, 1);
        WriteU16BE(buf, nt + 10, 0x0409);
        WriteU16BE(buf, nt + 12, 1);
        WriteU16BE(buf, nt + 14, (ushort)famBytes.Length);
        WriteU16BE(buf, nt + 16, 0);

        // Record 1: Platform=3 (Windows), Enc=1, Lang=0x0409, NameID=4 (Full)
        WriteU16BE(buf, nt + 18, 3);
        WriteU16BE(buf, nt + 20, 1);
        WriteU16BE(buf, nt + 22, 0x0409);
        WriteU16BE(buf, nt + 24, 4);
        WriteU16BE(buf, nt + 26, (ushort)fullBytes.Length);
        WriteU16BE(buf, nt + 28, (ushort)famBytes.Length);

        Buffer.BlockCopy(famBytes, 0, buf, nt + 30, famBytes.Length);
        Buffer.BlockCopy(fullBytes, 0, buf, nt + 30 + famBytes.Length, fullBytes.Length);
        return buf;
    }

    private static byte[] BuildSyntheticAc1032DwgWithShiftedFonts(string utf16TtfFont, string asciiShxFont, int bitShift)
    {
        // Build an AcDb:AcDbObjects uncompressed bitstream shifted right by `bitShift` bits (so MSB left-shift recovers it!)
        using var payloadMs = new System.IO.MemoryStream();
        payloadMs.Write(new byte[24]);
        payloadMs.Write(Encoding.Unicode.GetBytes(utf16TtfFont));
        payloadMs.Write(new byte[16]);
        payloadMs.Write(Encoding.ASCII.GetBytes(asciiShxFont));
        payloadMs.Write(new byte[24]);
        byte[] unshifted = payloadMs.ToArray();

        byte[] shifted = new byte[unshifted.Length + 1];
        for (int i = 0; i < unshifted.Length; i++)
        {
            shifted[i] |= (byte)(unshifted[i] >> bitShift);
            shifted[i + 1] |= (byte)((unshifted[i] << (8 - bitShift)) & 0xFF);
        }

        byte[] compObjects = WrapAsR18Lz77LiteralBlock(shifted);
        int page1Size = 32 + compObjects.Length;

        // Build Section Map (page 2): 1 descriptor for "AcDb:AcDbObjects" pointing to page 1
        byte[] smPlain = new byte[20 + 96 + 16];
        BitConverter.GetBytes(1u).CopyTo(smPlain, 0); // numDesc = 1
        BitConverter.GetBytes((ulong)shifted.Length).CopyTo(smPlain, 20); // dataSize
        BitConverter.GetBytes(1u).CopyTo(smPlain, 28); // pageCount = 1
        BitConverter.GetBytes((uint)shifted.Length).CopyTo(smPlain, 32); // maxPageSize
        BitConverter.GetBytes(1u).CopyTo(smPlain, 36);
        BitConverter.GetBytes(2u).CopyTo(smPlain, 40); // compCode = 2 (R18 LZ77)
        Encoding.ASCII.GetBytes("AcDb:AcDbObjects").CopyTo(smPlain, 52);
        BitConverter.GetBytes(1).CopyTo(smPlain, 116); // pageNum = 1
        BitConverter.GetBytes((uint)compObjects.Length).CopyTo(smPlain, 120); // compSize
        byte[] compSm = WrapAsR18Lz77LiteralBlock(smPlain);
        int page2Size = 20 + compSm.Length;

        // Build Page Map (page 3): records for page 1, page 2 (SectionMap), page 3 (PageMap)
        byte[] pmPlain = new byte[24];
        BitConverter.GetBytes(1).CopyTo(pmPlain, 0);
        BitConverter.GetBytes(page1Size).CopyTo(pmPlain, 4);
        BitConverter.GetBytes(2).CopyTo(pmPlain, 8);
        BitConverter.GetBytes(page2Size).CopyTo(pmPlain, 12);
        byte[] compPm = WrapAsR18Lz77LiteralBlock(pmPlain);
        int page3Size = 20 + compPm.Length;
        BitConverter.GetBytes(3).CopyTo(pmPlain, 16);
        BitConverter.GetBytes(page3Size).CopyTo(pmPlain, 20);
        compPm = WrapAsR18Lz77LiteralBlock(pmPlain);

        int page1Off = 0x100;
        int page2Off = page1Off + page1Size;
        int page3Off = page2Off + page2Size;
        byte[] dwg = new byte[page3Off + 20 + compPm.Length];

        Encoding.ASCII.GetBytes("AC1032").CopyTo(dwg, 0);

        // Encrypted 0x6C header at 0x80
        byte[] hdr = new byte[0x6C];
        Encoding.ASCII.GetBytes("AcFssFcAJMB").CopyTo(hdr, 0);
        BitConverter.GetBytes(3u).CopyTo(hdr, 0x50); // pageMapId = 3
        BitConverter.GetBytes((ulong)(page3Off - 0x100)).CopyTo(hdr, 0x54); // pageMapRelAddr
        BitConverter.GetBytes(2u).CopyTo(hdr, 0x5C); // sectionMapId = 2
        uint seed = 1;
        for (int i = 0; i < 0x6C; i++)
        {
            seed = seed * 0x343FDu + 0x269EC3u;
            hdr[i] ^= (byte)(seed >> 16);
        }
        Buffer.BlockCopy(hdr, 0, dwg, 0x80, 0x6C);

        // Page 1: 32-byte data page header + compObjects
        Buffer.BlockCopy(compObjects, 0, dwg, page1Off + 32, compObjects.Length);

        // Page 2: 20-byte system section map header + compSm
        BitConverter.GetBytes(0x4163003Bu).CopyTo(dwg, page2Off);
        BitConverter.GetBytes((uint)smPlain.Length).CopyTo(dwg, page2Off + 4);
        BitConverter.GetBytes((uint)compSm.Length).CopyTo(dwg, page2Off + 8);
        BitConverter.GetBytes(2u).CopyTo(dwg, page2Off + 12);
        Buffer.BlockCopy(compSm, 0, dwg, page2Off + 20, compSm.Length);

        // Page 3: 20-byte system page map header + compPm
        BitConverter.GetBytes(0x41630E3Bu).CopyTo(dwg, page3Off);
        BitConverter.GetBytes((uint)pmPlain.Length).CopyTo(dwg, page3Off + 4);
        BitConverter.GetBytes((uint)compPm.Length).CopyTo(dwg, page3Off + 8);
        BitConverter.GetBytes(2u).CopyTo(dwg, page3Off + 12);
        Buffer.BlockCopy(compPm, 0, dwg, page3Off + 20, compPm.Length);

        return dwg;
    }

    private static byte[] WrapAsR18Lz77LiteralBlock(byte[] plain)
    {
        // Requires plain.Length >= 19 and <= 272 so 2-byte extended literal header (0x00, len - 18) + plain + 0x11 EOF is exact
        byte[] outBuf = new byte[2 + plain.Length + 1];
        outBuf[0] = 0x00;
        outBuf[1] = (byte)(plain.Length - 18);
        Buffer.BlockCopy(plain, 0, outBuf, 2, plain.Length);
        outBuf[2 + plain.Length] = 0x11;
        return outBuf;
    }

    private static void WriteU16BE(byte[] b, int o, ushort v)
    {
        b[o] = (byte)(v >> 8);
        b[o + 1] = (byte)(v & 0xFF);
    }

    private static void WriteU32BE(byte[] b, int o, uint v)
    {
        b[o] = (byte)(v >> 24);
        b[o + 1] = (byte)((v >> 16) & 0xFF);
        b[o + 2] = (byte)((v >> 8) & 0xFF);
        b[o + 3] = (byte)(v & 0xFF);
    }
}
