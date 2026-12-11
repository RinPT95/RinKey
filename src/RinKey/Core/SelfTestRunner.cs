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
}
