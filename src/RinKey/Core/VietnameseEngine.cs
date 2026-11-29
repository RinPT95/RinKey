using System;
using System.Collections.Generic;
using System.Text;
using RinKey.Models;

namespace RinKey.Core;

public enum VowelShape : byte
{
    None = 0,       // a, e, i, o, u, y
    Circumflex = 1, // â, ê, ô
    Breve = 2,      // ă
    Horn = 3        // ơ, ư
}

public enum ToneMark : byte
{
    None = 0,
    Acute = 1,      // sắc
    Grave = 2,      // huyền
    HookAbove = 3,  // hỏi
    Tilde = 4,      // ngã
    DotBelow = 5    // nặng
}

public enum SlotOrigin : byte
{
    Normal = 0,
    StandaloneW = 1,        // Telex standalone 'w' -> 'ư' (so 'ww' -> 'w', NOT 'uw'!)
    StandaloneLBracket = 2, // Telex '[' -> 'ơ' (so '[[' -> '[')
    StandaloneRBracket = 3  // Telex ']' -> 'ư' (so ']]' -> ']')
}

/// <summary>Zero-allocation value type passed on every keystroke.</summary>
public readonly struct EngineOptions
{
    public readonly InputMethodType InputMethod;
    public readonly CharacterEncodingType Encoding;
    public readonly bool ModernTonePlacement;
    public readonly bool FreeTonePlacement;
    public readonly bool SpellCheck;
    public readonly bool AutoCapitalizeSentence;
    public readonly CustomKeyMap CustomKeys;

    public EngineOptions(
        InputMethodType inputMethod,
        CharacterEncodingType encoding,
        bool modernTonePlacement,
        bool freeTonePlacement,
        bool spellCheck,
        bool autoCapitalizeSentence,
        CustomKeyMap customKeys)
    {
        InputMethod = inputMethod;
        Encoding = encoding;
        ModernTonePlacement = modernTonePlacement;
        FreeTonePlacement = freeTonePlacement;
        SpellCheck = spellCheck;
        AutoCapitalizeSentence = autoCapitalizeSentence;
        CustomKeys = customKeys;
    }
}

public readonly struct ProcessKeyResult
{
    public readonly bool Handled;
    public readonly int BackspaceCount;
    public readonly string ReplacementText;
    public readonly string CurrentWordUnicode;

    public ProcessKeyResult(bool handled, int backspaceCount = 0, string? replacementText = null, string? currentWordUnicode = null)
    {
        Handled = handled;
        BackspaceCount = backspaceCount;
        ReplacementText = replacementText ?? string.Empty;
        CurrentWordUnicode = currentWordUnicode ?? string.Empty;
    }
}

public sealed class VietnameseEngine
{
    // Bit flags for zero-allocation per-word undo locks (prevents triple-key re-triggering!)
    private const uint UNDO_TONE_ACUTE = 1u << 0;
    private const uint UNDO_TONE_GRAVE = 1u << 1;
    private const uint UNDO_TONE_HOOK  = 1u << 2;
    private const uint UNDO_TONE_TILDE = 1u << 3;
    private const uint UNDO_TONE_DOT   = 1u << 4;
    private const uint UNDO_STROKE_D   = 1u << 5;
    private const uint UNDO_CIRC_A     = 1u << 6;
    private const uint UNDO_CIRC_E     = 1u << 7;
    private const uint UNDO_CIRC_O     = 1u << 8;
    private const uint UNDO_BREVE_HORN = 1u << 9;
    private const uint UNDO_LBRACKET   = 1u << 10;
    private const uint UNDO_RBRACKET   = 1u << 11;

    private readonly List<CharSlot> _slots = new(24);
    private readonly StringBuilder _rawKeys = new(32);
    private readonly StringBuilder _renderBuf = new(32);
    private readonly List<int> _vowelIndicesScratch = new(8);

    private string _lastRenderedUnicode = string.Empty;
    private uint _undoneMask;
    private bool _wordRestoredToRaw;
    private bool _expectSentenceCap;
    private bool _isRehydrated;
    private bool _rehydratedModified;

    private struct CharSlot
    {
        public char BaseLower;
        public bool IsUpper;
        public VowelShape Shape;
        public ToneMark Tone;
        public bool IsStrokedD;
        public SlotOrigin Origin;

        public readonly char RenderUnicode()
        {
            if (BaseLower == 'd' && IsStrokedD)
                return IsUpper ? 'Đ' : 'đ';

            char res = ComposeVowel(BaseLower, Shape, Tone);
            return IsUpper ? char.ToUpperInvariant(res) : res;
        }
    }

    private static readonly Dictionary<(char Base, VowelShape Shape, ToneMark Tone), char> VowelTable = BuildVowelTable();
    private static readonly Dictionary<char, CharSlot> ReverseUnicodeTable = BuildReverseUnicodeTable();

    private static readonly HashSet<string> ValidInitials = new(StringComparer.Ordinal)
    {
        "", "b","c","ch","d","đ","g","gh","gi","h","k","kh","l","m","n","ng","ngh","nh",
        "p","ph","q","qu","r","s","t","th","tr","v","x"
    };

    private static readonly HashSet<string> ValidFinals = new(StringComparer.Ordinal)
    {
        "", "c","ch","m","n","ng","nh","p","t"
    };

    private static readonly HashSet<string> StopFinals = new(StringComparer.Ordinal)
    {
        "c","ch","p","t"
    };

    public string CurrentRawWord => _rawKeys.ToString();
    public string CurrentUnicodeWord => _lastRenderedUnicode;
    public bool HasActiveWord => _slots.Count > 0;
    public bool IsRehydratedUnmodified => _isRehydrated && !_rehydratedModified;

    public void ResetWord(bool resetAutoCap = false)
    {
        _slots.Clear();
        _rawKeys.Clear();
        _lastRenderedUnicode = string.Empty;
        _undoneMask = 0;
        _wordRestoredToRaw = false;
        _isRehydrated = false;
        _rehydratedModified = false;
        if (resetAutoCap) _expectSentenceCap = false;
    }

    /// <summary>
    /// Retroactive Accenting: Loads an already-typed word from behind the caret (either unaccented
    /// like "sua"/"duong" OR already accented like "bán"/"Sưa") into active slots so the user can
    /// immediately add, modify, or remove Vietnamese diacritics!
    /// </summary>
    public void LoadExistingWord(string unicodeWord)
    {
        ResetWord(resetAutoCap: true);
        if (string.IsNullOrEmpty(unicodeWord)) return;

        string nfc = unicodeWord.Normalize(NormalizationForm.FormC);
        for (int i = 0; i < nfc.Length; i++)
        {
            char c = nfc[i];
            if (ReverseUnicodeTable.TryGetValue(c, out var slot))
            {
                _slots.Add(slot);
            }
            else
            {
                _slots.Add(new CharSlot
                {
                    BaseLower = char.ToLowerInvariant(c),
                    IsUpper = char.IsUpper(c),
                    Shape = VowelShape.None,
                    Tone = ToneMark.None,
                    IsStrokedD = false,
                    Origin = SlotOrigin.Normal
                });
            }
        }
        _rawKeys.Append(nfc);
        _lastRenderedUnicode = RenderCurrentUnicode();
        _isRehydrated = true;
        _rehydratedModified = false;
    }

    public void NotifySentenceBoundary(char delimiter)
    {
        if (delimiter == '.' || delimiter == '!' || delimiter == '?' || delimiter == '\n')
            _expectSentenceCap = true;
    }

    public void AppendRawForMacro(char ch)
    {
        _rawKeys.Append(ch);
        _slots.Add(new CharSlot { BaseLower = char.ToLowerInvariant(ch), IsUpper = char.IsUpper(ch) });
        _lastRenderedUnicode = _rawKeys.ToString();
    }

    public ProcessKeyResult ProcessBackspace()
    {
        if (_slots.Count == 0) return default;
        _slots.RemoveAt(_slots.Count - 1);
        if (_rawKeys.Length > 0) _rawKeys.Length--;
        _lastRenderedUnicode = RenderCurrentUnicode();
        if (_slots.Count == 0)
        {
            _undoneMask = 0;
            _isRehydrated = false;
            _rehydratedModified = false;
        }
        return new ProcessKeyResult(false, 0, null, _lastRenderedUnicode);
    }

    public ProcessKeyResult RestoreCurrentWordToRaw(CharacterEncodingType encoding)
    {
        if (_slots.Count == 0 || _wordRestoredToRaw || IsRehydratedUnmodified) return default;
        string currentEncoded = FastEncode(_lastRenderedUnicode, encoding);
        string raw = _rawKeys.ToString();
        if (raw == currentEncoded) return default;

        _wordRestoredToRaw = true;
        _lastRenderedUnicode = raw;
        return new ProcessKeyResult(true, currentEncoded.Length, raw, raw);
    }

    public bool IsCurrentWordValidVietnamese()
    {
        int count = _slots.Count;
        if (count == 0) return true;

        bool hasDiacritic = false;
        for (int i = 0; i < count; i++)
        {
            var s = _slots[i];
            if (s.Shape != VowelShape.None || s.Tone != ToneMark.None || s.IsStrokedD)
            {
                hasDiacritic = true;
                break;
            }
        }
        if (!hasDiacritic) return true;

        int firstVowel = -1;
        int lastVowel = -1;
        for (int i = 0; i < count; i++)
        {
            bool isV = IsVowel(_slots[i].BaseLower);
            if (isV && i == 1 && _slots[0].BaseLower == 'q' && _slots[1].BaseLower == 'u' &&
                count > 2 && IsVowel(_slots[2].BaseLower))
                continue;
            if (isV && i == 1 && _slots[0].BaseLower == 'g' && _slots[1].BaseLower == 'i' &&
                count > 2 && IsVowel(_slots[2].BaseLower))
                continue;

            if (isV)
            {
                if (firstVowel == -1) firstVowel = i;
                lastVowel = i;
            }
            else if (firstVowel != -1)
            {
                for (int j = i + 1; j < count; j++)
                {
                    if (IsVowel(_slots[j].BaseLower)) return false;
                }
                break;
            }
        }

        if (firstVowel == -1 || lastVowel - firstVowel + 1 > 3) return false;

        _renderBuf.Clear();
        for (int i = 0; i < firstVowel; i++)
            _renderBuf.Append(_slots[i].IsStrokedD ? 'đ' : _slots[i].BaseLower);
        if (!ValidInitials.Contains(_renderBuf.ToString())) return false;

        _renderBuf.Clear();
        for (int i = lastVowel + 1; i < count; i++)
            _renderBuf.Append(_slots[i].IsStrokedD ? 'đ' : _slots[i].BaseLower);
        string fin = _renderBuf.ToString();
        if (!ValidFinals.Contains(fin)) return false;

        if (StopFinals.Contains(fin))
        {
            for (int i = 0; i < count; i++)
            {
                var t = _slots[i].Tone;
                if (t != ToneMark.None && t != ToneMark.Acute && t != ToneMark.DotBelow)
                    return false;
            }
        }

        return true;
    }

    public ProcessKeyResult ProcessChar(char inputChar, in EngineOptions opt)
    {
        if (_wordRestoredToRaw)
        {
            _rawKeys.Append(inputChar);
            return default;
        }

        bool autoCapTriggered = false;
        if (opt.AutoCapitalizeSentence && _expectSentenceCap && _slots.Count == 0 && char.IsLetter(inputChar))
        {
            if (char.IsLower(inputChar))
            {
                inputChar = char.ToUpperInvariant(inputChar);
                autoCapTriggered = true;
            }
            _expectSentenceCap = false;
        }
        else if (char.IsLetterOrDigit(inputChar))
        {
            _expectSentenceCap = false;
        }

        char lower = char.ToLowerInvariant(inputChar);
        bool isUpper = char.IsUpper(inputChar);
        string prevEncoded = FastEncode(_lastRenderedUnicode, opt.Encoding);

        // 0. Telex Bracket Shorthands: '[' -> 'ơ', '[[' -> '['; ']' -> 'ư', ']]' -> ']'
        if (opt.InputMethod is InputMethodType.Telex or InputMethodType.TelexVni && (lower == '[' || lower == ']'))
        {
            uint bFlag = lower == '[' ? UNDO_LBRACKET : UNDO_RBRACKET;
            SlotOrigin expectedOrigin = lower == '[' ? SlotOrigin.StandaloneLBracket : SlotOrigin.StandaloneRBracket;

            if (_slots.Count > 0 && _slots[^1].Origin == expectedOrigin)
            {
                // Undo '[' -> '[' or ']' -> ']' cleanly!
                _slots[^1] = new CharSlot { BaseLower = lower, IsUpper = isUpper, Origin = SlotOrigin.Normal };
                _undoneMask |= bFlag;
                _rawKeys.Append(inputChar);
                _rehydratedModified = true;
                return BuildDiffResult(prevEncoded, opt.Encoding);
            }
            if ((_undoneMask & bFlag) == 0)
            {
                _slots.Add(new CharSlot
                {
                    BaseLower = lower == '[' ? 'o' : 'u',
                    IsUpper = isUpper,
                    Shape = VowelShape.Horn,
                    Origin = expectedOrigin
                });
                _rawKeys.Append(inputChar);
                _rehydratedModified = true;
                return BuildDiffResult(prevEncoded, opt.Encoding);
            }
            // Already undone in this word -> output literal bracket
            _slots.Add(new CharSlot { BaseLower = lower, IsUpper = isUpper });
            _rawKeys.Append(inputChar);
            _lastRenderedUnicode = RenderCurrentUnicode();
            return new ProcessKeyResult(false, 0, null, _lastRenderedUnicode);
        }

        // 1. Tone Marks (Sắc, Huyền, Hỏi, Ngã, Nặng, Xóa dấu)
        ToneMark? requestedTone = GetToneForChar(lower, opt);
        if (requestedTone.HasValue && _slots.Count > 0)
        {
            uint toneFlag = ToneToUndoFlag(requestedTone.Value);
            if ((_undoneMask & toneFlag) == 0 &&
                TryApplyTone(requestedTone.Value, opt.ModernTonePlacement, opt.SpellCheck, out bool toggledOff))
            {
                _rawKeys.Append(inputChar);
                _rehydratedModified = true;
                if (toggledOff)
                {
                    _undoneMask |= toneFlag;
                    _slots.Add(new CharSlot { BaseLower = lower, IsUpper = isUpper });
                }
                return BuildDiffResult(prevEncoded, opt.Encoding);
            }
        }

        // 2. Stroke 'đ' (word-initial only, with undo lock so ddd -> dd, dddd -> ddd)
        if (IsStrokeDTrigger(lower, opt) && _slots.Count > 0 && (_undoneMask & UNDO_STROKE_D) == 0)
        {
            if (TryApplyStrokeD(out bool undone))
            {
                _rawKeys.Append(inputChar);
                _rehydratedModified = true;
                if (undone)
                {
                    _undoneMask |= UNDO_STROKE_D;
                    _slots.Add(new CharSlot { BaseLower = lower, IsUpper = isUpper });
                }
                return BuildDiffResult(prevEncoded, opt.Encoding);
            }
        }

        // 3. Circumflex (â, ê, ô) — phonologically validated + undo lock (aaa -> aa, aaaa -> aaa)
        if (TryApplyCircumflex(lower, opt, out bool circumUndone, out uint circumUndoFlag))
        {
            _rawKeys.Append(inputChar);
            _rehydratedModified = true;
            if (circumUndone)
            {
                _undoneMask |= circumUndoFlag;
                _slots.Add(new CharSlot { BaseLower = lower, IsUpper = isUpper });
            }
            RebalanceTonePosition(opt.ModernTonePlacement, opt.SpellCheck);
            return BuildDiffResult(prevEncoded, opt.Encoding);
        }

        // 4. Breve / Horn (ă, ơ, ư, ươ) — FIXED: ww -> w, WW -> W, www -> ww, uww -> uw, aww -> aw!
        if (TryApplyBreveHorn(lower, isUpper, opt, out bool hornUndone, out bool replacedStandaloneInPlace))
        {
            _rawKeys.Append(inputChar);
            _rehydratedModified = true;
            if (hornUndone)
            {
                _undoneMask |= UNDO_BREVE_HORN;
                if (!replacedStandaloneInPlace)
                {
                    _slots.Add(new CharSlot { BaseLower = lower, IsUpper = isUpper });
                }
            }
            RebalanceTonePosition(opt.ModernTonePlacement, opt.SpellCheck);
            return BuildDiffResult(prevEncoded, opt.Encoding);
        }

        // 5. Regular letter append + Smart "uơ" + coda -> "ươ" + Dynamic Tone Rebalancing
        if (char.IsLetter(inputChar))
        {
            _rawKeys.Append(inputChar);
            _slots.Add(new CharSlot { BaseLower = lower, IsUpper = isUpper });

            bool smartUowPromoted = TryPromoteUoHornOnCoda();
            bool toneMoved = RebalanceTonePosition(opt.ModernTonePlacement, opt.SpellCheck);

            if (smartUowPromoted || toneMoved || autoCapTriggered || opt.Encoding != CharacterEncodingType.Unicode)
            {
                _rehydratedModified = true;
                return BuildDiffResult(prevEncoded, opt.Encoding);
            }

            _lastRenderedUnicode = RenderCurrentUnicode();
            return new ProcessKeyResult(false, 0, null, _lastRenderedUnicode);
        }

        ResetWord();
        return default;
    }

    private static uint ToneToUndoFlag(ToneMark t) => t switch
    {
        ToneMark.Acute => UNDO_TONE_ACUTE,
        ToneMark.Grave => UNDO_TONE_GRAVE,
        ToneMark.HookAbove => UNDO_TONE_HOOK,
        ToneMark.Tilde => UNDO_TONE_TILDE,
        ToneMark.DotBelow => UNDO_TONE_DOT,
        _ => 0u
    };

    private static string FastEncode(string unicodeWord, CharacterEncodingType encoding)
    {
        if (encoding == CharacterEncodingType.Unicode || unicodeWord.Length == 0)
            return unicodeWord;
        return EncodingConverter.FromUnicode(unicodeWord, encoding);
    }

    private void PopulateVowelNucleusIndices()
    {
        _vowelIndicesScratch.Clear();
        int count = _slots.Count;
        for (int i = 0; i < count; i++)
        {
            char b = _slots[i].BaseLower;
            if (!IsVowel(b)) continue;
            if (i == 1 && _slots[0].BaseLower == 'q' && b == 'u' && count > 2 && IsVowel(_slots[2].BaseLower)) continue;
            if (i == 1 && _slots[0].BaseLower == 'g' && b == 'i' && count > 2 && IsVowel(_slots[2].BaseLower)) continue;
            _vowelIndicesScratch.Add(i);
        }
    }

    private bool HasValidInitialBefore(int firstVowelIdx, bool enforceSpellCheck)
    {
        if (!enforceSpellCheck) return true;
        _renderBuf.Clear();
        for (int i = 0; i < firstVowelIdx; i++)
            _renderBuf.Append(_slots[i].IsStrokedD ? 'đ' : _slots[i].BaseLower);
        return ValidInitials.Contains(_renderBuf.ToString());
    }

    private bool HasValidTrailingCoda(int lastVowelIdx)
    {
        int rem = _slots.Count - 1 - lastVowelIdx;
        if (rem <= 0) return true;
        if (rem > 2) return false;
        char c1 = _slots[lastVowelIdx + 1].BaseLower;
        if (rem == 1) return c1 is 'c' or 'm' or 'n' or 'p' or 't';
        char c2 = _slots[lastVowelIdx + 2].BaseLower;
        return (c1 == 'c' && c2 == 'h') || (c1 == 'n' && (c2 == 'g' || c2 == 'h'));
    }

    private string GetNucleusString()
    {
        _renderBuf.Clear();
        for (int i = 0; i < _vowelIndicesScratch.Count; i++)
            _renderBuf.Append(_slots[_vowelIndicesScratch[i]].BaseLower);
        return _renderBuf.ToString();
    }

    private bool IsNucleusContiguous()
    {
        int vc = _vowelIndicesScratch.Count;
        for (int i = 1; i < vc; i++)
        {
            if (_vowelIndicesScratch[i] != _vowelIndicesScratch[i - 1] + 1)
                return false;
        }
        return true;
    }

    private bool TryPromoteUoHornOnCoda()
    {
        if (_slots.Count < 3) return false;
        for (int i = 0; i < _slots.Count - 2; i++)
        {
            var s0 = _slots[i];
            var s1 = _slots[i + 1];
            if (s0.BaseLower == 'u' && s0.Shape == VowelShape.None &&
                s1.BaseLower == 'o' && s1.Shape == VowelShape.Horn)
            {
                bool isQu = i == 1 && _slots[0].BaseLower == 'q';
                if (!isQu)
                {
                    s0.Shape = VowelShape.Horn;
                    _slots[i] = s0;
                    return true;
                }
            }
        }
        return false;
    }

    private ProcessKeyResult BuildDiffResult(string prevEncoded, CharacterEncodingType encoding)
    {
        string newUnicode = RenderCurrentUnicode();
        _lastRenderedUnicode = newUnicode;
        string newEncoded = FastEncode(newUnicode, encoding);

        int common = 0;
        int minLen = Math.Min(prevEncoded.Length, newEncoded.Length);
        while (common < minLen && prevEncoded[common] == newEncoded[common]) common++;

        return new ProcessKeyResult(true, prevEncoded.Length - common, newEncoded.Substring(common), newUnicode);
    }

    private static ToneMark? GetToneForChar(char lower, in EngineOptions opt) => opt.InputMethod switch
    {
        InputMethodType.Telex or InputMethodType.SimpleTelex1 or InputMethodType.SimpleTelex2 => lower switch
        {
            's' => ToneMark.Acute,
            'f' => ToneMark.Grave,
            'r' => ToneMark.HookAbove,
            'x' => ToneMark.Tilde,
            'j' => ToneMark.DotBelow,
            'z' => ToneMark.None,
            _ => null
        },
        InputMethodType.Vni => lower switch
        {
            '1' => ToneMark.Acute,
            '2' => ToneMark.Grave,
            '3' => ToneMark.HookAbove,
            '4' => ToneMark.Tilde,
            '5' => ToneMark.DotBelow,
            '0' => ToneMark.None,
            _ => null
        },
        InputMethodType.Viqr => lower switch
        {
            '\'' => ToneMark.Acute,
            '`' => ToneMark.Grave,
            '?' => ToneMark.HookAbove,
            '~' => ToneMark.Tilde,
            '.' => ToneMark.DotBelow,
            _ => null
        },
        InputMethodType.TelexVni => lower switch
        {
            's' or '1' => ToneMark.Acute,
            'f' or '2' => ToneMark.Grave,
            'r' or '3' => ToneMark.HookAbove,
            'x' or '4' => ToneMark.Tilde,
            'j' or '5' => ToneMark.DotBelow,
            'z' or '0' => ToneMark.None,
            _ => null
        },
        InputMethodType.Custom => GetCustomTone(lower, opt.CustomKeys),
        _ => null
    };

    private static ToneMark? GetCustomTone(char lower, CustomKeyMap ck)
    {
        if (lower == char.ToLowerInvariant(ck.Acute)) return ToneMark.Acute;
        if (lower == char.ToLowerInvariant(ck.Grave)) return ToneMark.Grave;
        if (lower == char.ToLowerInvariant(ck.HookAbove)) return ToneMark.HookAbove;
        if (lower == char.ToLowerInvariant(ck.Tilde)) return ToneMark.Tilde;
        if (lower == char.ToLowerInvariant(ck.DotBelow)) return ToneMark.DotBelow;
        if (lower == char.ToLowerInvariant(ck.RemoveTone)) return ToneMark.None;
        return null;
    }

    private static bool IsStrokeDTrigger(char lower, in EngineOptions opt) => opt.InputMethod switch
    {
        InputMethodType.Telex or InputMethodType.SimpleTelex1 or InputMethodType.SimpleTelex2 or InputMethodType.Viqr => lower == 'd',
        InputMethodType.Vni => lower == '9',
        InputMethodType.TelexVni => lower == 'd' || lower == '9',
        InputMethodType.Custom => lower == char.ToLowerInvariant(opt.CustomKeys.StrokeD),
        _ => false
    };

    private bool TryApplyStrokeD(out bool undone)
    {
        undone = false;
        if (_slots.Count > 0 && _slots.Count <= 7 && _slots[0].BaseLower == 'd')
        {
            var s0 = _slots[0];
            if (s0.IsStrokedD) { s0.IsStrokedD = false; undone = true; }
            else s0.IsStrokedD = true;
            _slots[0] = s0;
            return true;
        }
        return false;
    }

    private bool CanApplyCircumflexAt(int slotIdx, string vstr, int posInNucleus)
    {
        char b = _slots[slotIdx].BaseLower;
        return b switch
        {
            'a' => vstr == "a" || ((vstr == "au" || vstr == "ay") && posInNucleus == 0) || ((vstr == "ua" || vstr == "uay") && posInNucleus == 1),
            'e' => vstr == "e" || (vstr == "eu" && posInNucleus == 0) ||
                   ((vstr == "ie" || vstr == "ye" || vstr == "ue" || vstr == "ieu" || vstr == "yeu") && posInNucleus == 1) ||
                   (vstr == "uye" && posInNucleus == 2),
            'o' => vstr == "o" || (vstr == "oi" && posInNucleus == 0) ||
                   ((vstr == "uo" || vstr == "uoi") && posInNucleus == 1),
            _ => false
        };
    }

    private bool TryApplyCircumflex(char lower, in EngineOptions opt, out bool undone, out uint undoFlag)
    {
        undone = false;
        undoFlag = 0;

        bool isTelexLike = opt.InputMethod is InputMethodType.Telex or InputMethodType.SimpleTelex1
            or InputMethodType.SimpleTelex2 or InputMethodType.TelexVni;
        bool isVniLike = opt.InputMethod is InputMethodType.Vni or InputMethodType.TelexVni;
        bool isViqr = opt.InputMethod == InputMethodType.Viqr;
        bool isCustom = opt.InputMethod == InputMethodType.Custom;

        bool isGenericCircumflexKey = (isVniLike && lower == '6') || (isViqr && lower == '^');
        char? targetBase = null;

        if (!isGenericCircumflexKey)
        {
            if (isTelexLike && (lower is 'a' or 'e' or 'o')) targetBase = lower;
            else if (isCustom)
            {
                if (lower == char.ToLowerInvariant(opt.CustomKeys.CircumflexA)) targetBase = 'a';
                else if (lower == char.ToLowerInvariant(opt.CustomKeys.CircumflexE)) targetBase = 'e';
                else if (lower == char.ToLowerInvariant(opt.CustomKeys.CircumflexO)) targetBase = 'o';
            }
        }

        if (!isGenericCircumflexKey && !targetBase.HasValue) return false;

        PopulateVowelNucleusIndices();
        int vc = _vowelIndicesScratch.Count;
        if (vc == 0 || !IsNucleusContiguous()) return false;
        if (!HasValidInitialBefore(_vowelIndicesScratch[0], opt.SpellCheck)) return false;
        if (!HasValidTrailingCoda(_vowelIndicesScratch[vc - 1])) return false;

        string vstr = GetNucleusString();

        for (int p = vc - 1; p >= 0; p--)
        {
            int idx = _vowelIndicesScratch[p];
            char b = _slots[idx].BaseLower;
            bool match = isGenericCircumflexKey ? (b is 'a' or 'e' or 'o') : (b == targetBase!.Value);
            if (!match) continue;

            uint flag = b switch { 'a' => UNDO_CIRC_A, 'e' => UNDO_CIRC_E, _ => UNDO_CIRC_O };
            if ((_undoneMask & flag) != 0) continue;
            if (!CanApplyCircumflexAt(idx, vstr, p)) continue;

            var s = _slots[idx];
            if (s.Shape == VowelShape.Circumflex)
            {
                s.Shape = VowelShape.None;
                undone = true;
                undoFlag = flag;
            }
            else
            {
                s.Shape = VowelShape.Circumflex;
            }
            _slots[idx] = s;
            return true;
        }
        return false;
    }

    private bool TryApplyBreveHorn(char lower, bool isUpper, in EngineOptions opt, out bool undone, out bool replacedStandaloneInPlace)
    {
        undone = false;
        replacedStandaloneInPlace = false;

        if ((_undoneMask & UNDO_BREVE_HORN) != 0) return false;

        bool isTelex = opt.InputMethod is InputMethodType.Telex or InputMethodType.TelexVni;
        bool isSimple1 = opt.InputMethod == InputMethodType.SimpleTelex1;
        bool isSimple2 = opt.InputMethod == InputMethodType.SimpleTelex2;
        bool isVni = opt.InputMethod is InputMethodType.Vni or InputMethodType.TelexVni;
        bool isViqr = opt.InputMethod == InputMethodType.Viqr;
        bool isCustom = opt.InputMethod == InputMethodType.Custom;

        bool isHornKey = (isVni && lower == '7') || (isViqr && lower == '+');
        bool isBreveKey = (isVni && lower == '8') || (isViqr && lower == '(');
        bool isWKey = ((isTelex || isSimple1 || isSimple2) && lower == 'w') ||
                      (isCustom && lower == char.ToLowerInvariant(opt.CustomKeys.BreveHorn));

        if (!isHornKey && !isBreveKey && !isWKey) return false;

        // === CRITICAL FIX: Standalone 'w' -> 'ư', pressing 'w' again replaces 'ư' with literal 'w' (WW -> W, ww -> w, tww -> tw)! ===
        if (isWKey && _slots.Count > 0 && _slots[^1].Origin == SlotOrigin.StandaloneW)
        {
            bool origUpper = _slots[^1].IsUpper;
            _slots[^1] = new CharSlot
            {
                BaseLower = 'w',
                IsUpper = origUpper,
                Shape = VowelShape.None,
                Tone = ToneMark.None,
                IsStrokedD = false,
                Origin = SlotOrigin.Normal
            };
            undone = true;
            replacedStandaloneInPlace = true;
            return true;
        }

        PopulateVowelNucleusIndices();
        int vc = _vowelIndicesScratch.Count;

        if (vc > 0 && IsNucleusContiguous() &&
            HasValidInitialBefore(_vowelIndicesScratch[0], opt.SpellCheck) &&
            HasValidTrailingCoda(_vowelIndicesScratch[vc - 1]))
        {
            string vstr = GetNucleusString();

            // 1. Compound "uo" / "uoi" / "uou"
            if ((isWKey || isHornKey) && (vstr == "uo" || vstr == "uoi" || vstr == "uou"))
            {
                int i0 = _vowelIndicesScratch[0];
                int i1 = _vowelIndicesScratch[1];
                bool hasAfter = (i1 + 1) < _slots.Count;
                var s0 = _slots[i0];
                var s1 = _slots[i1];

                if (hasAfter)
                {
                    if (s0.Shape == VowelShape.Horn && s1.Shape == VowelShape.Horn)
                    {
                        s0.Shape = VowelShape.None;
                        s1.Shape = VowelShape.None;
                        undone = true;
                    }
                    else
                    {
                        s0.Shape = VowelShape.Horn;
                        s1.Shape = VowelShape.Horn;
                    }
                }
                else
                {
                    if (s1.Shape == VowelShape.Horn)
                    {
                        s0.Shape = VowelShape.None;
                        s1.Shape = VowelShape.None;
                        undone = true;
                    }
                    else
                    {
                        s1.Shape = VowelShape.Horn;
                    }
                }
                _slots[i0] = s0;
                _slots[i1] = s1;
                return true;
            }

            // 2. Compound "ua" (non-qu) -> "ưa" (sửa, mưa, chưa, lừa, cửa, đưa)
            if ((isWKey || isHornKey) && vstr == "ua")
                return ToggleSlotShape(_vowelIndicesScratch[0], VowelShape.Horn, isWKey, out undone, out replacedStandaloneInPlace);

            // 3. Compound "uu" -> "ưu" (lưu, hưu, mưu, tửu, cửu, hữu)
            if ((isWKey || isHornKey) && vstr == "uu")
                return ToggleSlotShape(_vowelIndicesScratch[0], VowelShape.Horn, isWKey, out undone, out replacedStandaloneInPlace);

            // 4. Compound "oa" -> "oă" (hoặc, xoắn, ngoặt, khoắn, thoắt)
            if ((isWKey || isBreveKey) && vstr == "oa")
                return ToggleSlotShape(_vowelIndicesScratch[1], VowelShape.Breve, isWKey, out undone, out replacedStandaloneInPlace);

            // 5. Compound "oi" -> "ơi" (chơi, mới, đời, tới)
            if ((isWKey || isHornKey) && vstr == "oi")
                return ToggleSlotShape(_vowelIndicesScratch[0], VowelShape.Horn, isWKey, out undone, out replacedStandaloneInPlace);

            // 6. Compound "ui" -> "ưi" (ngửi, gửi, chửi, cửi)
            if ((isWKey || isHornKey) && vstr == "ui")
                return ToggleSlotShape(_vowelIndicesScratch[0], VowelShape.Horn, isWKey, out undone, out replacedStandaloneInPlace);

            // 7. Single 'a' (including qu+a -> quăng, gi+a -> giặt)
            if ((isWKey || isBreveKey) && vstr == "a")
                return ToggleSlotShape(_vowelIndicesScratch[0], VowelShape.Breve, isWKey, out undone, out replacedStandaloneInPlace);

            // 8. Single 'o' or 'u' (including qu+o -> quơ, gi+o -> giờ, gi+u -> giữ)
            if ((isWKey || isHornKey) && (vstr == "o" || vstr == "u"))
                return ToggleSlotShape(_vowelIndicesScratch[0], VowelShape.Horn, isWKey, out undone, out replacedStandaloneInPlace);
        }

        // 9. Standalone 'w' -> 'ư' ONLY at start of word (if not SimpleTelex1) OR right after a VALID Vietnamese initial consonant!
        //    NEVER after 'w', 'f', 'j', 'z' -> so "www" -> "ww", "fw" -> "fw", "jw" -> "jw"!
        // Standalone 'w' -> 'ư' enabled in full Telex & Telex+VNI (disabled in SimpleTelex1 & SimpleTelex2 so 'w' stays literal!)
        if (isWKey && isTelex && vc == 0)
        {
            if (_slots.Count == 0)
            {
                _slots.Add(new CharSlot { BaseLower = 'u', IsUpper = isUpper, Shape = VowelShape.Horn, Origin = SlotOrigin.StandaloneW });
                return true;
            }
            if (_slots.Count > 0 && HasValidInitialBefore(_slots.Count, enforceSpellCheck: true))
            {
                _slots.Add(new CharSlot { BaseLower = 'u', IsUpper = isUpper, Shape = VowelShape.Horn, Origin = SlotOrigin.StandaloneW });
                return true;
            }
        }

        return false;
    }

    private bool ToggleSlotShape(int idx, VowelShape shape, bool isWKey, out bool undone, out bool replacedStandaloneInPlace)
    {
        undone = false;
        replacedStandaloneInPlace = false;
        var s = _slots[idx];
        if (s.Shape == shape)
        {
            if (isWKey && s.Origin == SlotOrigin.StandaloneW && _slots.Count == 1)
            {
                // e.g. 'w' -> 'ư', 's' -> 'ứ', 'w' -> 'w'
                _slots[idx] = new CharSlot { BaseLower = 'w', IsUpper = s.IsUpper, Origin = SlotOrigin.Normal };
                undone = true;
                replacedStandaloneInPlace = true;
                return true;
            }
            s.Shape = VowelShape.None;
            s.Origin = SlotOrigin.Normal;
            undone = true;
        }
        else
        {
            s.Shape = shape;
        }
        _slots[idx] = s;
        return true;
    }

    private bool TryApplyTone(ToneMark newTone, bool modernPlacement, bool spellCheck, out bool toggledOff)
    {
        toggledOff = false;
        int targetIdx = FindToneTargetIndex(modernPlacement, spellCheck);
        if (targetIdx < 0) return false;

        ToneMark existingTone = ToneMark.None;
        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i].Tone != ToneMark.None)
            {
                existingTone = _slots[i].Tone;
                var tmp = _slots[i];
                tmp.Tone = ToneMark.None;
                _slots[i] = tmp;
            }
        }

        if (newTone == ToneMark.None) return existingTone != ToneMark.None;

        if (existingTone == newTone)
        {
            toggledOff = true;
            return true;
        }

        var tSlot = _slots[targetIdx];
        tSlot.Tone = newTone;
        _slots[targetIdx] = tSlot;
        return true;
    }

    private bool RebalanceTonePosition(bool modernPlacement, bool spellCheck)
    {
        ToneMark currentTone = ToneMark.None;
        int oldIdx = -1;
        for (int i = 0; i < _slots.Count; i++)
        {
            if (_slots[i].Tone != ToneMark.None)
            {
                currentTone = _slots[i].Tone;
                oldIdx = i;
                break;
            }
        }
        if (currentTone == ToneMark.None) return false;

        int newIdx = FindToneTargetIndex(modernPlacement, spellCheck);
        if (newIdx < 0 || newIdx == oldIdx) return false;

        var oldS = _slots[oldIdx];
        oldS.Tone = ToneMark.None;
        _slots[oldIdx] = oldS;

        var newS = _slots[newIdx];
        newS.Tone = currentTone;
        _slots[newIdx] = newS;
        return true;
    }

    private int FindToneTargetIndex(bool modernPlacement, bool spellCheck)
    {
        PopulateVowelNucleusIndices();
        int vc = _vowelIndicesScratch.Count;
        int count = _slots.Count;

        if (vc == 0 || !IsNucleusContiguous()) return -1;
        if (!HasValidInitialBefore(_vowelIndicesScratch[0], spellCheck)) return -1;
        if (!HasValidTrailingCoda(_vowelIndicesScratch[vc - 1])) return -1;

        if (vc == 1) return _vowelIndicesScratch[0];

        int shapedIdx = -1;
        for (int i = 0; i < vc; i++)
        {
            int idx = _vowelIndicesScratch[i];
            if (_slots[idx].Shape != VowelShape.None) shapedIdx = idx;
        }
        if (shapedIdx >= 0) return shapedIdx;

        if (vc >= 3) return _vowelIndicesScratch[1];

        int v0 = _vowelIndicesScratch[0];
        int v1 = _vowelIndicesScratch[1];
        if (v1 < count - 1) return v1;

        char c0 = _slots[v0].BaseLower;
        char c1 = _slots[v1].BaseLower;
        if ((c0 == 'o' && (c1 == 'a' || c1 == 'e')) || (c0 == 'u' && c1 == 'y'))
            return modernPlacement ? v1 : v0;

        return v0;
    }

    private string RenderCurrentUnicode()
    {
        int count = _slots.Count;
        if (count == 0) return string.Empty;
        _renderBuf.Clear();
        for (int i = 0; i < count; i++) _renderBuf.Append(_slots[i].RenderUnicode());
        return _renderBuf.ToString();
    }

    private static bool IsVowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u' or 'y';

    private static char ComposeVowel(char baseLower, VowelShape shape, ToneMark tone)
    {
        return VowelTable.TryGetValue((baseLower, shape, tone), out char ch) ? ch : baseLower;
    }

    private static Dictionary<(char, VowelShape, ToneMark), char> BuildVowelTable()
    {
        var d = new Dictionary<(char, VowelShape, ToneMark), char>(72);
        void AddRow(char b, VowelShape s, string tones)
        {
            d[(b, s, ToneMark.None)] = tones[0];
            d[(b, s, ToneMark.Acute)] = tones[1];
            d[(b, s, ToneMark.Grave)] = tones[2];
            d[(b, s, ToneMark.HookAbove)] = tones[3];
            d[(b, s, ToneMark.Tilde)] = tones[4];
            d[(b, s, ToneMark.DotBelow)] = tones[5];
        }
        AddRow('a', VowelShape.None, "aáàảãạ");
        AddRow('a', VowelShape.Breve, "ăắằẳẵặ");
        AddRow('a', VowelShape.Circumflex, "âấầẩẫậ");
        AddRow('e', VowelShape.None, "eéèẻẽẹ");
        AddRow('e', VowelShape.Circumflex, "êếềểễệ");
        AddRow('i', VowelShape.None, "iíìỉĩị");
        AddRow('o', VowelShape.None, "oóòỏõọ");
        AddRow('o', VowelShape.Circumflex, "ôốồổỗộ");
        AddRow('o', VowelShape.Horn, "ơớờởỡợ");
        AddRow('u', VowelShape.None, "uúùủũụ");
        AddRow('u', VowelShape.Horn, "ưứừửữự");
        AddRow('y', VowelShape.None, "yýỳỷỹỵ");
        return d;
    }

    private static Dictionary<char, CharSlot> BuildReverseUnicodeTable()
    {
        var map = new Dictionary<char, CharSlot>(160);
        foreach (var kv in VowelTable)
        {
            char lo = kv.Value;
            char hi = char.ToUpperInvariant(lo);
            map[lo] = new CharSlot { BaseLower = kv.Key.Base, IsUpper = false, Shape = kv.Key.Shape, Tone = kv.Key.Tone };
            map[hi] = new CharSlot { BaseLower = kv.Key.Base, IsUpper = true, Shape = kv.Key.Shape, Tone = kv.Key.Tone };
        }
        map['đ'] = new CharSlot { BaseLower = 'd', IsUpper = false, IsStrokedD = true };
        map['Đ'] = new CharSlot { BaseLower = 'd', IsUpper = true, IsStrokedD = true };
        return map;
    }
}
