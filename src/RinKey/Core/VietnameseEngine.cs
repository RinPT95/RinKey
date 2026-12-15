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
    public readonly bool EnableBracketShortcut;

    public EngineOptions(
        InputMethodType inputMethod,
        CharacterEncodingType encoding,
        bool modernTonePlacement,
        bool freeTonePlacement,
        bool spellCheck,
        bool autoCapitalizeSentence,
        CustomKeyMap customKeys,
        bool enableBracketShortcut = true)
    {
        InputMethod = inputMethod;
        Encoding = encoding;
        ModernTonePlacement = modernTonePlacement;
        FreeTonePlacement = freeTonePlacement;
        SpellCheck = spellCheck;
        AutoCapitalizeSentence = autoCapitalizeSentence;
        CustomKeys = customKeys;
        EnableBracketShortcut = enableBracketShortcut;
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
        public bool OrigIsUpper;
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

    // Fast flat lookup array for ComposeVowel: [vowelIdx * 24 + shape * 6 + tone] -> O(1) array indexing, zero dictionary hashing!
    private static readonly char[] FastComposeTable = BuildFastComposeTable();
    private static readonly Dictionary<char, CharSlot> ReverseUnicodeTable = BuildReverseUnicodeTable();

    public string CurrentRawWord => _rawKeys.ToString();
    public string CurrentUnicodeWord => _lastRenderedUnicode;
    public bool HasActiveWord => _slots.Count > 0 || (_wordRestoredToRaw && _rawKeys.Length > 0);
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
    /// immediately add, modify, or remove Vietnamese diacritics.
    /// </summary>
    public void LoadExistingWord(string unicodeWord)
    {
        ResetWord(resetAutoCap: true);
        if (string.IsNullOrEmpty(unicodeWord)) return;

        string nfc = unicodeWord.IsNormalized(NormalizationForm.FormC)
            ? unicodeWord
            : unicodeWord.Normalize(NormalizationForm.FormC);

        for (int i = 0; i < nfc.Length; i++)
        {
            char c = nfc[i];
            if (ReverseUnicodeTable.TryGetValue(c, out var slot))
            {
                _slots.Add(slot);
            }
            else
            {
                bool up = char.IsUpper(c);
                _slots.Add(new CharSlot
                {
                    BaseLower = char.ToLowerInvariant(c),
                    IsUpper = up,
                    OrigIsUpper = up,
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
        if (delimiter is '.' or '!' or '?' or '\n')
            _expectSentenceCap = true;
    }

    public void AppendRawForMacro(char ch)
    {
        _rawKeys.Append(ch);
        bool up = char.IsUpper(ch);
        _slots.Add(new CharSlot { BaseLower = char.ToLowerInvariant(ch), IsUpper = up, OrigIsUpper = up });
        _lastRenderedUnicode = _rawKeys.ToString();
    }

    public ProcessKeyResult ProcessBackspace()
    {
        if (_wordRestoredToRaw)
        {
            if (_rawKeys.Length > 0) _rawKeys.Length--;
            if (_slots.Count > 0) _slots.RemoveAt(_slots.Count - 1);
            if (_rawKeys.Length == 0)
            {
                ResetWord();
                return default;
            }
            _lastRenderedUnicode = _rawKeys.ToString();
            return new ProcessKeyResult(false, 0, null, _lastRenderedUnicode);
        }

        if (_slots.Count == 0)
        {
            if (_rawKeys.Length > 0) ResetWord();
            return default;
        }

        _slots.RemoveAt(_slots.Count - 1);
        if (_slots.Count == 0)
        {
            ResetWord();
            return default;
        }

        if (_rawKeys.Length > 0) _rawKeys.Length--;
        _lastRenderedUnicode = RenderCurrentUnicode();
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

        PopulateVowelNucleusIndices();
        int vc = _vowelIndicesScratch.Count;
        if (vc == 0)
        {
            // Valid Vietnamese consonant-only abbreviations containing đ/Đ (e.g. Đ, QĐ, qđ, NĐ, HĐ, BĐS, HĐND, CĐT, PGĐ)
            if (count > 8) return false;
            bool hasStrokedD = false;
            for (int i = 0; i < count; i++)
            {
                var s = _slots[i];
                if (s.Shape != VowelShape.None || s.Tone != ToneMark.None || !char.IsLetter(s.BaseLower))
                    return false;
                if (s.IsStrokedD) hasStrokedD = true;
            }
            return hasStrokedD;
        }
        if (vc > 3 || !IsNucleusContiguous()) return false;

        int firstVowel = _vowelIndicesScratch[0];
        int lastVowel = _vowelIndicesScratch[vc - 1];

        // Ensure no stray vowels appear after a final consonant
        for (int i = lastVowel + 1; i < count; i++)
        {
            if (IsVowel(_slots[i].BaseLower)) return false;
        }

        if (!IsValidInitialFromSlots(0, firstVowel)) return false;
        if (!IsValidFinalFromSlots(lastVowel + 1, count, out bool isStopFinal)) return false;

        int finLen = count - 1 - lastVowel;

        // Stop-final phonotactics: c, ch, p, t ONLY allow Acute (sắc) or DotBelow (nặng)
        if (isStopFinal)
        {
            for (int i = 0; i < count; i++)
            {
                var t = _slots[i].Tone;
                if (t is not (ToneMark.None or ToneMark.Acute or ToneMark.DotBelow))
                    return false;
            }
        }

        // Vietnamese vowel-rhyme phonotactics:
        // 1. 'ă' (Breve) NEVER stands at the end of an open syllable (fixes "law", "raw", "saw", "paw", "caw")
        for (int i = 0; i < vc; i++)
        {
            var s = _slots[_vowelIndicesScratch[i]];
            if (s.Shape == VowelShape.Breve && finLen == 0)
                return false;
        }

        // 2. Single 'â' NEVER stands alone in an open syllable (must have glide â+u/y or final consonant)
        if (vc == 1 && finLen == 0)
        {
            var s0 = _slots[firstVowel];
            if (s0.BaseLower == 'a' && s0.Shape == VowelShape.Circumflex)
                return false;
        }

        // 3. Closed multi-vowel syllables (finLen > 0) ONLY occur with valid Vietnamese medial/diphthong nuclei
        //    (fixes "win" -> "ưin", "wit" -> "ưit", "teams" -> "teám", "beans" -> "beáns", "trains" -> "tráins", "coins" -> "coíns")
        if (vc >= 2 && finLen > 0 && !IsValidClosedMultiVowelNucleus())
        {
            return false;
        }

        // 4. Open multi-vowel syllables (finLen == 0) ONLY occur with valid Vietnamese diphthongs/triphthongs
        //    (fixes "dead" -> "đea", "near" -> "neả", "your" -> "yỏu", "dies" -> "díe", "boys" -> "bóy", "keys" -> "kéy", "dues" -> "dúe", "duos" -> "dúo")
        if (vc >= 2 && finLen == 0 && !IsValidOpenMultiVowelNucleus())
        {
            return false;
        }

        return true;
    }

    private bool IsValidOpenMultiVowelNucleus()
    {
        int vc = _vowelIndicesScratch.Count;
        if (vc == 2)
        {
            var s0 = _slots[_vowelIndicesScratch[0]];
            var s1 = _slots[_vowelIndicesScratch[1]];
            char b0 = s0.BaseLower, b1 = s1.BaseLower;
            VowelShape sh0 = s0.Shape, sh1 = s1.Shape;

            // ai (bài, cái), ao (báo, chào)
            if (b0 == 'a' && sh0 == VowelShape.None && (b1 == 'i' || b1 == 'o') && sh1 == VowelShape.None) return true;
            // au / âu (đau, đâu), ay / ây (bay, cây)
            if (b0 == 'a' && sh0 is VowelShape.None or VowelShape.Circumflex && (b1 == 'u' || b1 == 'y') && sh1 == VowelShape.None) return true;
            // eo (kéo, mèo)
            if (b0 == 'e' && sh0 == VowelShape.None && b1 == 'o' && sh1 == VowelShape.None) return true;
            // êu (kêu, nếu, đều)
            if (b0 == 'e' && sh0 == VowelShape.Circumflex && b1 == 'u' && sh1 == VowelShape.None) return true;
            // ia (kia, mía, nghĩa), iu (dịu, chịu, rìu)
            if (b0 == 'i' && sh0 == VowelShape.None && (b1 == 'a' || b1 == 'u') && sh1 == VowelShape.None) return true;
            // oa (hoa, xóa), oe (khỏe, xòe)
            if (b0 == 'o' && sh0 == VowelShape.None && (b1 == 'a' || b1 == 'e') && sh1 == VowelShape.None) return true;
            // oi / ôi / ơi (nói, tôi, mới)
            if (b0 == 'o' && sh0 is VowelShape.None or VowelShape.Circumflex or VowelShape.Horn && b1 == 'i' && sh1 == VowelShape.None) return true;
            // ua / ưa (mua, mưa, sửa, giữa), ui / ưi (vui, gửi, ngửi)
            if (b0 == 'u' && sh0 is VowelShape.None or VowelShape.Horn && (b1 == 'a' || b1 == 'i') && sh1 == VowelShape.None) return true;
            // uê (thuê, huệ, tuệ)
            if (b0 == 'u' && sh0 == VowelShape.None && b1 == 'e' && sh1 == VowelShape.Circumflex) return true;
            // uơ (thuở, huơ, khuơ) & ươ
            if (b0 == 'u' && sh0 is VowelShape.None or VowelShape.Horn && b1 == 'o' && sh1 == VowelShape.Horn) return true;
            // ưu (lưu, hưu, cứu, hữu)
            if (b0 == 'u' && sh0 == VowelShape.Horn && b1 == 'u' && sh1 == VowelShape.None) return true;
            // uy (tuy, hủy, thúy, duy)
            if (b0 == 'u' && sh0 == VowelShape.None && b1 == 'y' && sh1 == VowelShape.None) return true;
            // qu + yu -> quỵu ("ngã quỵu", "quỵu xuống" where 'u' of 'qu' was skipped as initial)
            if (b0 == 'y' && sh0 == VowelShape.None && b1 == 'u' && sh1 == VowelShape.None &&
                _vowelIndicesScratch[0] == 2 && _slots[0].BaseLower == 'q' && _slots[1].BaseLower == 'u') return true;
            return false;
        }

        if (vc == 3)
        {
            var s0 = _slots[_vowelIndicesScratch[0]];
            var s1 = _slots[_vowelIndicesScratch[1]];
            var s2 = _slots[_vowelIndicesScratch[2]];
            char b0 = s0.BaseLower, b1 = s1.BaseLower, b2 = s2.BaseLower;
            VowelShape sh0 = s0.Shape, sh1 = s1.Shape, sh2 = s2.Shape;

            // iêu / yêu (nhiều, hiểu, yêu, yếu)
            if (b0 is 'i' or 'y' && sh0 == VowelShape.None && b1 == 'e' && sh1 == VowelShape.Circumflex && b2 == 'u' && sh2 == VowelShape.None) return true;
            // oai (ngoài, xoài), oao (ngoáo), oay (xoay, ngoáy)
            if (b0 == 'o' && sh0 == VowelShape.None && b1 == 'a' && sh1 == VowelShape.None && b2 is 'i' or 'o' or 'y' && sh2 == VowelShape.None) return true;
            // oeo (ngoéo, khoèo)
            if (b0 == 'o' && sh0 == VowelShape.None && b1 == 'e' && sh1 == VowelShape.None && b2 == 'o' && sh2 == VowelShape.None) return true;
            // uây (khuấy, nguẩy)
            if (b0 == 'u' && sh0 == VowelShape.None && b1 == 'a' && sh1 == VowelShape.Circumflex && b2 == 'y' && sh2 == VowelShape.None) return true;
            // uôi (cuối, tuổi, buổi)
            if (b0 == 'u' && sh0 == VowelShape.None && b1 == 'o' && sh1 == VowelShape.Circumflex && b2 == 'i' && sh2 == VowelShape.None) return true;
            // ươi (người, cười, dưới), ươu (hươu, rượu)
            if (b0 == 'u' && sh0 == VowelShape.Horn && b1 == 'o' && sh1 == VowelShape.Horn && b2 is 'i' or 'u' && sh2 == VowelShape.None) return true;
            // uya (khuya), uyu (khuỷu)
            if (b0 == 'u' && sh0 == VowelShape.None && b1 == 'y' && sh1 == VowelShape.None && b2 is 'a' or 'u' && sh2 == VowelShape.None) return true;
            return false;
        }

        return false;
    }

    private bool IsValidClosedMultiVowelNucleus()
    {
        int vc = _vowelIndicesScratch.Count;
        if (vc == 2)
        {
            var s0 = _slots[_vowelIndicesScratch[0]];
            var s1 = _slots[_vowelIndicesScratch[1]];
            char b0 = s0.BaseLower, b1 = s1.BaseLower;
            VowelShape sh0 = s0.Shape, sh1 = s1.Shape;

            // oa (hoàng, toán), oă (hoặc, xoắn)
            if (b0 == 'o' && sh0 == VowelShape.None && b1 == 'a' && sh1 is VowelShape.None or VowelShape.Breve) return true;
            // oe (khoét, hoen)
            if (b0 == 'o' && sh0 == VowelShape.None && b1 == 'e' && sh1 == VowelShape.None) return true;
            // oo (xoong, boóng)
            if (b0 == 'o' && sh0 == VowelShape.None && b1 == 'o' && sh1 == VowelShape.None) return true;
            // uâ (tuần, xuân, luật)
            if (b0 == 'u' && sh0 == VowelShape.None && b1 == 'a' && sh1 == VowelShape.Circumflex) return true;
            // uê (khuếch, tuềnh)
            if (b0 == 'u' && sh0 == VowelShape.None && b1 == 'e' && sh1 == VowelShape.Circumflex) return true;
            // uy (huỳnh, tuýt, quýt, suýt)
            if (b0 == 'u' && sh0 == VowelShape.None && b1 == 'y' && sh1 == VowelShape.None) return true;
            // iê / yê (tiếng, việt, yến)
            if (b0 is 'i' or 'y' && sh0 == VowelShape.None && b1 == 'e' && sh1 == VowelShape.Circumflex) return true;
            // uô (muốn, cuộc, buồn)
            if (b0 == 'u' && sh0 == VowelShape.None && b1 == 'o' && sh1 == VowelShape.Circumflex) return true;
            // ươ (đường, được, nước, mượn)
            if (b0 == 'u' && sh0 == VowelShape.Horn && b1 == 'o' && sh1 == VowelShape.Horn) return true;
            return false;
        }

        if (vc == 3)
        {
            var s0 = _slots[_vowelIndicesScratch[0]];
            var s1 = _slots[_vowelIndicesScratch[1]];
            var s2 = _slots[_vowelIndicesScratch[2]];
            // uyê (nguyễn, khuyến, chuyện, tuyết, duyệt)
            return s0.BaseLower == 'u' && s0.Shape == VowelShape.None &&
                   s1.BaseLower == 'y' && s1.Shape == VowelShape.None &&
                   s2.BaseLower == 'e' && s2.Shape == VowelShape.Circumflex;
        }

        return false;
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
        //    Protected against corrupting code/array expressions like arr[0], list[i], a[1]!
        if (opt.EnableBracketShortcut &&
            opt.InputMethod is InputMethodType.Telex or InputMethodType.TelexVni or InputMethodType.Custom &&
            (lower == '[' || lower == ']'))
        {
            uint bFlag = lower == '[' ? UNDO_LBRACKET : UNDO_RBRACKET;
            SlotOrigin expectedOrigin = lower == '[' ? SlotOrigin.StandaloneLBracket : SlotOrigin.StandaloneRBracket;

            if (_slots.Count > 0 && _slots[^1].Origin == expectedOrigin)
            {
                // Double bracket '[[' -> '[' or ']]' -> ']' cleanly!
                _slots[^1] = new CharSlot { BaseLower = lower, IsUpper = isUpper, Origin = SlotOrigin.Normal };
                _undoneMask |= bFlag;
                _rawKeys.Append(inputChar);
                _rehydratedModified = true;
                return BuildDiffResult(prevEncoded, opt.Encoding);
            }

            if ((_undoneMask & bFlag) == 0 && CanApplyBracketShorthand(lower))
            {
                _slots.Add(new CharSlot
                {
                    BaseLower = lower == '[' ? 'o' : 'u',
                    IsUpper = isUpper,
                    Shape = VowelShape.Horn,
                    Origin = expectedOrigin
                });
                if (lower == '[' && _slots.Count >= 2)
                {
                    int prevIdx = _slots.Count - 2;
                    var prevSlot = _slots[prevIdx];
                    bool isQu = prevIdx == 1 && _slots[0].BaseLower == 'q';
                    if (!isQu && prevSlot.BaseLower == 'u' && prevSlot.Shape == VowelShape.None)
                    {
                        prevSlot.Shape = VowelShape.Horn;
                        _slots[prevIdx] = prevSlot;
                    }
                }
                _rawKeys.Append(inputChar);
                _rehydratedModified = true;
                RebalanceTonePosition(opt.ModernTonePlacement, opt.SpellCheck);
                return BuildDiffResult(prevEncoded, opt.Encoding);
            }

            // Code expression like arr[0] or already-undone bracket -> pass through untouched!
            if (_slots.Count > 0 && (_undoneMask & bFlag) == 0)
            {
                ResetWord();
                return default;
            }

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
                TryApplyTone(requestedTone.Value, opt.ModernTonePlacement, opt.FreeTonePlacement, opt.SpellCheck, out bool toggledOff))
            {
                _rawKeys.Append(inputChar);
                _rehydratedModified = true;
                if (toggledOff)
                {
                    _undoneMask |= toneFlag;
                    _slots.Add(new CharSlot { BaseLower = lower, IsUpper = isUpper, OrigIsUpper = isUpper });
                }
                return BuildDiffResult(prevEncoded, opt.Encoding);
            }
        }

        // 2. Stroke 'đ/Đ' (word-initial & free-style Vietnamese abbreviations like QĐ, NĐ, HĐ, BĐS, HĐND with full undo QDDD -> QDD)
        if (IsStrokeDTrigger(lower, opt) && _slots.Count > 0 && (_undoneMask & UNDO_STROKE_D) == 0)
        {
            if (TryApplyStrokeD(lower, isUpper, opt.FreeTonePlacement, out bool undone))
            {
                _rawKeys.Append(inputChar);
                _rehydratedModified = true;
                if (undone)
                {
                    _undoneMask |= UNDO_STROKE_D;
                    _slots.Add(new CharSlot { BaseLower = lower, IsUpper = isUpper, OrigIsUpper = isUpper });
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
                _slots.Add(new CharSlot { BaseLower = lower, IsUpper = isUpper, OrigIsUpper = isUpper });
            }
            RebalanceTonePosition(opt.ModernTonePlacement, opt.SpellCheck);
            return BuildDiffResult(prevEncoded, opt.Encoding);
        }

        // 4. Breve / Horn (ă, ơ, ư, ươ) — ww -> w, WW -> W, www -> ww, uww -> uw, aww -> aw, giw -> giư!
        if (TryApplyBreveHorn(lower, isUpper, opt, out bool hornUndone, out bool replacedStandaloneInPlace))
        {
            _rawKeys.Append(inputChar);
            _rehydratedModified = true;
            if (hornUndone)
            {
                _undoneMask |= UNDO_BREVE_HORN;
                if (!replacedStandaloneInPlace)
                {
                    _slots.Add(new CharSlot { BaseLower = lower, IsUpper = isUpper, OrigIsUpper = isUpper });
                }
            }
            RebalanceTonePosition(opt.ModernTonePlacement, opt.SpellCheck);
            return BuildDiffResult(prevEncoded, opt.Encoding);
        }

        // 5. Regular letter append + Bidirectional "ưo"/"uơ" + continuation -> "ươ" + Dynamic Tone Rebalancing
        if (char.IsLetter(inputChar))
        {
            _rawKeys.Append(inputChar);
            _slots.Add(new CharSlot { BaseLower = lower, IsUpper = isUpper, OrigIsUpper = isUpper });

            bool smartUowPromoted = TryPromoteUoHornOnContinuation();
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

    private bool CanApplyBracketShorthand(char bracketLower)
    {
        if (_slots.Count == 0) return true;

        // Allow right after initial "gi" (gi[ -> giơ, gi] -> giư) or "qu" for '[' (qu[ -> quơ)
        if (_slots.Count == 2 && _slots[0].BaseLower == 'g' && !_slots[0].IsStrokedD &&
            _slots[1].BaseLower == 'i' && _slots[1].Shape == VowelShape.None && _slots[1].Tone == ToneMark.None)
        {
            return true;
        }
        if (bracketLower == '[' && _slots.Count == 2 && _slots[0].BaseLower == 'q' &&
            _slots[1].BaseLower == 'u' && _slots[1].Shape == VowelShape.None && _slots[1].Tone == ToneMark.None)
        {
            return true;
        }

        PopulateVowelNucleusIndices();
        int vc = _vowelIndicesScratch.Count;

        if (vc == 0)
        {
            return IsValidInitialFromSlots(0, _slots.Count);
        }

        // Allow 'u[' or '][' -> 'ươ' when the immediately preceding slot is 'u'/'ư' after a valid initial
        if (bracketLower == '[' && vc == 1 && _vowelIndicesScratch[0] == _slots.Count - 1 &&
            _slots[^1].BaseLower == 'u' && IsValidInitialFromSlots(0, _vowelIndicesScratch[0]))
        {
            return true;
        }

        return false;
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
            if (i == 1 && _slots[0].BaseLower == 'g' && !_slots[0].IsStrokedD && b == 'i' && count > 2 && IsVowel(_slots[2].BaseLower)) continue;
            _vowelIndicesScratch.Add(i);
        }
    }

    /// <summary>Zero-allocation initial consonant check directly on _slots[start..end).</summary>
    private bool IsValidInitialFromSlots(int start, int end)
    {
        int len = end - start;
        if (len <= 0) return true;
        if (len > 3) return false;

        char c0 = _slots[start].IsStrokedD ? 'đ' : _slots[start].BaseLower;
        if (len == 1)
        {
            return c0 is 'b' or 'c' or 'd' or 'đ' or 'g' or 'h' or 'k' or 'l' or 'm'
                      or 'n' or 'p' or 'q' or 'r' or 's' or 't' or 'v' or 'x';
        }

        char c1 = _slots[start + 1].IsStrokedD ? 'đ' : _slots[start + 1].BaseLower;
        if (len == 2)
        {
            return (c0 == 'c' && c1 == 'h') ||
                   (c0 == 'g' && (c1 == 'h' || c1 == 'i')) ||
                   (c0 == 'k' && c1 == 'h') ||
                   (c0 == 'n' && (c1 == 'g' || c1 == 'h')) ||
                   (c0 == 'p' && c1 == 'h') ||
                   (c0 == 'q' && c1 == 'u') ||
                   (c0 == 't' && (c1 == 'h' || c1 == 'r'));
        }

        char c2 = _slots[start + 2].IsStrokedD ? 'đ' : _slots[start + 2].BaseLower;
        return c0 == 'n' && c1 == 'g' && c2 == 'h';
    }

    /// <summary>Zero-allocation final consonant check directly on _slots[start..end).</summary>
    private bool IsValidFinalFromSlots(int start, int end, out bool isStopFinal)
    {
        isStopFinal = false;
        int len = end - start;
        if (len <= 0) return true;
        if (len > 2) return false;

        if (_slots[start].IsStrokedD) return false;
        char c0 = _slots[start].BaseLower;
        if (len == 1)
        {
            if (c0 is 'c' or 'p' or 't') { isStopFinal = true; return true; }
            return c0 is 'm' or 'n';
        }

        if (_slots[start + 1].IsStrokedD) return false;
        char c1 = _slots[start + 1].BaseLower;
        if (c0 == 'c' && c1 == 'h') { isStopFinal = true; return true; }
        return c0 == 'n' && (c1 == 'g' || c1 == 'h');
    }

    private bool HasValidInitialBefore(int firstVowelIdx, bool enforceSpellCheck)
    {
        if (!enforceSpellCheck) return true;
        return IsValidInitialFromSlots(0, firstVowelIdx);
    }

    private bool HasValidTrailingCoda(int lastVowelIdx)
    {
        return IsValidFinalFromSlots(lastVowelIdx + 1, _slots.Count, out _);
    }

    /// <summary>Zero-allocation comparison of vowel nucleus against expected ASCII pattern.</summary>
    private bool NucleusEquals(string pattern)
    {
        int vc = _vowelIndicesScratch.Count;
        if (vc != pattern.Length) return false;
        for (int i = 0; i < vc; i++)
        {
            if (_slots[_vowelIndicesScratch[i]].BaseLower != pattern[i])
                return false;
        }
        return true;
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

    /// <summary>
    /// Promotes both "uơ + coda/glide" AND "ưo + coda/glide" (e.g. nuwocs -> nước, duwocj -> được,
    /// nguwoif -> người, trwongf -> trường, huwou -> hươu) into canonical "ươ"!
    /// </summary>
    private bool TryPromoteUoHornOnContinuation()
    {
        if (_slots.Count < 3 || (_undoneMask & UNDO_BREVE_HORN) != 0) return false;
        for (int i = 0; i < _slots.Count - 2; i++)
        {
            var s0 = _slots[i];
            var s1 = _slots[i + 1];
            if (s0.BaseLower == 'u' && s1.BaseLower == 'o')
            {
                bool isQu = i == 1 && _slots[0].BaseLower == 'q';
                if (isQu) continue;

                bool uHornOnly = s0.Shape == VowelShape.Horn && s1.Shape == VowelShape.None;
                bool oHornOnly = s0.Shape == VowelShape.None && s1.Shape == VowelShape.Horn;
                if (!uHornOnly && !oHornOnly) continue;

                // Check that what follows (i+2..end) is either 'i'/'u' glide (ươi/ươu) or a valid coda
                int afterIdx = i + 2;
                int rem = _slots.Count - afterIdx;
                bool validContinuation =
                    (rem == 1 && _slots[afterIdx].BaseLower is 'i' or 'u') ||
                    IsValidFinalFromSlots(afterIdx, _slots.Count, out _);

                if (validContinuation)
                {
                    s0.Shape = VowelShape.Horn;
                    s1.Shape = VowelShape.Horn;
                    _slots[i] = s0;
                    _slots[i + 1] = s1;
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

        int backspaces = prevEncoded.Length - common;
        string replacement = common == 0 ? newEncoded : newEncoded.Substring(common);
        return new ProcessKeyResult(true, backspaces, replacement, newUnicode);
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

    private bool HasAnyVowelInSlots()
    {
        for (int i = 0; i < _slots.Count; i++)
        {
            if (IsVowel(_slots[i].BaseLower))
                return true;
        }
        return false;
    }

    private bool NoVowelBefore(int index)
    {
        for (int i = 0; i < index && i < _slots.Count; i++)
        {
            if (IsVowel(_slots[i].BaseLower))
                return false;
        }
        return true;
    }

    private bool TryApplyStrokeD(char triggerLower, bool isInputUpper, bool freePlacement, out bool undone)
    {
        undone = false;
        int count = _slots.Count;
        if (count == 0 || count > 8) return false;

        bool isExplicitNonDKey = triggerLower != 'd';

        // 1. Immediate adjacent stroke-D / undo on the trailing 'd' slot:
        //    Supports dd -> đ, DD -> Đ, ddd -> dd, QDD -> QĐ, qdd -> qđ, QDDD -> QDD, QdD -> QĐ, BDDS -> BĐS, HDDND -> HĐND!
        //    Protects English double-d words after plain ASCII vowels (add, odd, reddit, middle, hidden, padding, address)!
        int lastIdx = count - 1;
        if (_slots[lastIdx].BaseLower == 'd')
        {
            var sLast = _slots[lastIdx];
            if (sLast.IsStrokedD)
            {
                sLast.IsStrokedD = false;
                sLast.IsUpper = sLast.OrigIsUpper;
                _slots[lastIdx] = sLast;
                undone = true;
                return true;
            }

            // đ only ever opens a syllable: stroke only when no vowel precedes this 'd'
            // (QĐ, BĐS, HĐND, PGĐ, dd, qd9 OK; add, odd, wedding, VNI Model9/iPad9 protected).
            bool canStrokeTrailingD = NoVowelBefore(lastIdx);

            if (canStrokeTrailingD)
            {
                sLast.IsStrokedD = true;
                if (isInputUpper && !sLast.IsUpper) sLast.IsUpper = true;
                _slots[lastIdx] = sLast;
                return true;
            }
            return false;
        }

        // 2. Non-adjacent free-placement stroke-D (e.g. duongfwd -> đường, duocjwd -> được, di+d -> đi, or VNI qd9 / bds9 -> BĐS):
        if (!freePlacement) return false;

        if (isExplicitNonDKey)
        {
            for (int i = lastIdx; i >= 0; i--)
            {
                if (_slots[i].BaseLower == 'd' && (_slots[i].IsStrokedD || NoVowelBefore(i)))
                {
                    var si = _slots[i];
                    if (si.IsStrokedD)
                    {
                        si.IsStrokedD = false;
                        si.IsUpper = si.OrigIsUpper;
                        undone = true;
                    }
                    else
                    {
                        si.IsStrokedD = true;
                    }
                    _slots[i] = si;
                    return true;
                }
            }
            return false;
        }

        if (count <= 7 && _slots[0].BaseLower == 'd' && HasAnyVowelInSlots())
        {
            var s0 = _slots[0];
            if (s0.IsStrokedD)
            {
                s0.IsStrokedD = false;
                s0.IsUpper = s0.OrigIsUpper;
                undone = true;
            }
            else
            {
                s0.IsStrokedD = true;
                if (isInputUpper && !s0.IsUpper) s0.IsUpper = true;
            }
            _slots[0] = s0;
            return true;
        }

        return false;
    }

    private bool CanApplyCircumflexAt(int slotIdx, int posInNucleus)
    {
        char b = _slots[slotIdx].BaseLower;
        return b switch
        {
            'a' => NucleusEquals("a") ||
                   ((NucleusEquals("au") || NucleusEquals("ay")) && posInNucleus == 0) ||
                   ((NucleusEquals("ua") || NucleusEquals("uay")) && posInNucleus == 1),
            'e' => NucleusEquals("e") ||
                   (NucleusEquals("eu") && posInNucleus == 0) ||
                   ((NucleusEquals("ie") || NucleusEquals("ye") || NucleusEquals("ue") || NucleusEquals("ieu") || NucleusEquals("yeu")) && posInNucleus == 1) ||
                   (NucleusEquals("uye") && posInNucleus == 2),
            'o' => NucleusEquals("o") ||
                   (NucleusEquals("oi") && posInNucleus == 0) ||
                   ((NucleusEquals("uo") || NucleusEquals("uoi")) && posInNucleus == 1),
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

        for (int p = vc - 1; p >= 0; p--)
        {
            int idx = _vowelIndicesScratch[p];
            if (!opt.FreeTonePlacement && idx != _slots.Count - 1) continue;

            char b = _slots[idx].BaseLower;
            bool match = isGenericCircumflexKey ? (b is 'a' or 'e' or 'o') : (b == targetBase!.Value);
            if (!match) continue;

            uint flag = b switch { 'a' => UNDO_CIRC_A, 'e' => UNDO_CIRC_E, _ => UNDO_CIRC_O };
            if ((_undoneMask & flag) != 0) continue;
            if (!CanApplyCircumflexAt(idx, p)) continue;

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
                // Prevent Frankenstein "ưô": switching "ươ" -> "uô" clears Horn on preceding 'u'
                if (b == 'o' && p == 1 && (NucleusEquals("uo") || NucleusEquals("uoi")))
                {
                    int uIdx = _vowelIndicesScratch[0];
                    var uSlot = _slots[uIdx];
                    if (uSlot.Shape == VowelShape.Horn)
                    {
                        uSlot.Shape = VowelShape.None;
                        uSlot.Origin = SlotOrigin.Normal;
                        _slots[uIdx] = uSlot;
                    }
                }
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

        char ckHorn = char.ToLowerInvariant(opt.CustomKeys.Horn);
        char ckBreve = char.ToLowerInvariant(opt.CustomKeys.Breve);
        bool customSplit = isCustom && ckHorn != ckBreve;

        bool isHornKey = (isVni && lower == '7') || (isViqr && lower == '+') || (customSplit && lower == ckHorn);
        bool isBreveKey = (isVni && lower == '8') || (isViqr && lower == '(') || (customSplit && lower == ckBreve);
        bool isWKey = ((isTelex || isSimple1 || isSimple2) && lower == 'w') ||
                      (isCustom && !customSplit && lower == ckHorn);

        if (!isHornKey && !isBreveKey && !isWKey) return false;

        // Standalone 'w' -> 'ư': pressing the same key again replaces 'ư' with the literal key (WW -> W, ww -> w, tww -> tw, giww -> giw)!
        if (isWKey && _slots.Count > 0 && _slots[^1].Origin == SlotOrigin.StandaloneW)
        {
            bool origUpper = _slots[^1].IsUpper;
            _slots[^1] = new CharSlot
            {
                BaseLower = lower,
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

        // Special case: "gi" + 'w' in Telex -> "giư" (so "giwx" -> "giữ", "giwongf" -> "giường", "giww" -> "giw")!
        if (isWKey && isTelex && _slots.Count == 2 &&
            _slots[0].BaseLower == 'g' && !_slots[0].IsStrokedD &&
            _slots[1].BaseLower == 'i' && _slots[1].Shape == VowelShape.None && _slots[1].Tone == ToneMark.None)
        {
            _slots.Add(new CharSlot { BaseLower = 'u', IsUpper = isUpper, Shape = VowelShape.Horn, Origin = SlotOrigin.StandaloneW });
            return true;
        }

        PopulateVowelNucleusIndices();
        int vc = _vowelIndicesScratch.Count;

        if (vc > 0 && IsNucleusContiguous() &&
            HasValidInitialBefore(_vowelIndicesScratch[0], opt.SpellCheck) &&
            HasValidTrailingCoda(_vowelIndicesScratch[vc - 1]))
        {
            // 1. Compound "uo" / "uoi" / "uou"
            if ((isWKey || isHornKey) && (NucleusEquals("uo") || NucleusEquals("uoi") || NucleusEquals("uou")))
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
                    if (s0.Shape == VowelShape.Horn && s1.Shape == VowelShape.None)
                    {
                        // User typed "nuwo" -> promote to "nươ"
                        s1.Shape = VowelShape.Horn;
                    }
                    else if (s1.Shape == VowelShape.Horn)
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
            if ((isWKey || isHornKey) && NucleusEquals("ua"))
                return ToggleSlotShape(_vowelIndicesScratch[0], VowelShape.Horn, isWKey, out undone, out replacedStandaloneInPlace);

            // 3. Compound "uu" -> "ưu" (lưu, hưu, mưu, tửu, cửu, hữu)
            if ((isWKey || isHornKey) && NucleusEquals("uu"))
                return ToggleSlotShape(_vowelIndicesScratch[0], VowelShape.Horn, isWKey, out undone, out replacedStandaloneInPlace);

            // 4. Compound "oa" -> "oă" (hoặc, xoắn, ngoặt, khoắn, thoắt)
            if ((isWKey || isBreveKey) && NucleusEquals("oa"))
                return ToggleSlotShape(_vowelIndicesScratch[1], VowelShape.Breve, isWKey, out undone, out replacedStandaloneInPlace);

            // 5. Compound "oi" -> "ơi" (chơi, mới, đời, tới)
            if ((isWKey || isHornKey) && NucleusEquals("oi"))
                return ToggleSlotShape(_vowelIndicesScratch[0], VowelShape.Horn, isWKey, out undone, out replacedStandaloneInPlace);

            // 6. Compound "ui" -> "ưi" (ngửi, gửi, chửi, cửi)
            if ((isWKey || isHornKey) && NucleusEquals("ui"))
                return ToggleSlotShape(_vowelIndicesScratch[0], VowelShape.Horn, isWKey, out undone, out replacedStandaloneInPlace);

            // 7. Single 'a' (including qu+a -> quăng, gi+a -> giặt)
            if ((isWKey || isBreveKey) && NucleusEquals("a"))
                return ToggleSlotShape(_vowelIndicesScratch[0], VowelShape.Breve, isWKey, out undone, out replacedStandaloneInPlace);

            // 8. Single 'o' or 'u' (including qu+o -> quơ, gi+o -> giờ, gi+u -> giữ)
            if ((isWKey || isHornKey) && (NucleusEquals("o") || NucleusEquals("u")))
                return ToggleSlotShape(_vowelIndicesScratch[0], VowelShape.Horn, isWKey, out undone, out replacedStandaloneInPlace);
        }

        // 9. Standalone 'w' -> 'ư' ONLY at start of word OR right after a VALID Vietnamese initial consonant!
        //    NEVER after 'w', 'f', 'j', 'z' -> so "www" -> "ww", "fw" -> "fw", "jw" -> "jw"!
        if (isWKey && isTelex && vc == 0)
        {
            if (_slots.Count == 0 || IsValidInitialFromSlots(0, _slots.Count))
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

    private bool TryApplyTone(ToneMark newTone, bool modernPlacement, bool freePlacement, bool spellCheck, out bool toggledOff)
    {
        toggledOff = false;
        int targetIdx = FindToneTargetIndex(modernPlacement, spellCheck);
        if (targetIdx < 0) return false;

        if (!freePlacement && _vowelIndicesScratch.Count > 0)
        {
            int lastVowel = _vowelIndicesScratch[^1];
            if (lastVowel < _slots.Count - 1 && (_slots.Count - 1 - lastVowel) > 2)
                return false;
        }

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

    private static int VowelBaseIndex(char c) => c switch
    {
        'a' => 0,
        'e' => 1,
        'i' => 2,
        'o' => 3,
        'u' => 4,
        'y' => 5,
        _ => -1
    };

    private static char ComposeVowel(char baseLower, VowelShape shape, ToneMark tone)
    {
        int vi = VowelBaseIndex(baseLower);
        if (vi < 0) return baseLower;
        char ch = FastComposeTable[vi * 24 + (int)shape * 6 + (int)tone];
        return ch != '\0' ? ch : baseLower;
    }

    private static char[] BuildFastComposeTable()
    {
        var table = new char[6 * 24];
        void AddRow(char b, VowelShape s, string tones)
        {
            int baseOffset = VowelBaseIndex(b) * 24 + (int)s * 6;
            for (int t = 0; t < 6; t++) table[baseOffset + t] = tones[t];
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
        return table;
    }

    private static Dictionary<char, CharSlot> BuildReverseUnicodeTable()
    {
        var map = new Dictionary<char, CharSlot>(160);
        char[] bases = { 'a', 'e', 'i', 'o', 'u', 'y' };
        for (int bi = 0; bi < bases.Length; bi++)
        {
            char b = bases[bi];
            for (int si = 0; si < 4; si++)
            {
                var s = (VowelShape)si;
                for (int ti = 0; ti < 6; ti++)
                {
                    var t = (ToneMark)ti;
                    char lo = FastComposeTable[bi * 24 + si * 6 + ti];
                    if (lo == '\0') continue;
                    char hi = char.ToUpperInvariant(lo);
                    map[lo] = new CharSlot { BaseLower = b, IsUpper = false, OrigIsUpper = false, Shape = s, Tone = t };
                    map[hi] = new CharSlot { BaseLower = b, IsUpper = true, OrigIsUpper = true, Shape = s, Tone = t };
                }
            }
        }
        map['đ'] = new CharSlot { BaseLower = 'd', IsUpper = false, OrigIsUpper = false, IsStrokedD = true };
        map['Đ'] = new CharSlot { BaseLower = 'd', IsUpper = true, OrigIsUpper = true, IsStrokedD = true };
        return map;
    }

    public static bool IsInRestoreExceptions(string rawWord, string? exceptionsCsv)
    {
        if (string.IsNullOrEmpty(rawWord) || string.IsNullOrWhiteSpace(exceptionsCsv)) return false;
        foreach (string part in exceptionsCsv.Split(new[] { ',', ';', '\n', '\r', ' ' }, StringSplitOptions.RemoveEmptyEntries))
            if (string.Equals(rawWord, part.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    public static string ReplayRawWord(string rawWord, in EngineOptions opt, bool autoRestoreInvalid = true, string? restoreExceptions = null)
    {
        if (string.IsNullOrEmpty(rawWord)) return rawWord;
        var eng = new VietnameseEngine();
        for (int i = 0; i < rawWord.Length; i++) eng.ProcessChar(rawWord[i], in opt);
        if (autoRestoreInvalid && !eng.IsCurrentWordValidVietnamese() && !IsInRestoreExceptions(rawWord, restoreExceptions))
            return rawWord;
        return string.IsNullOrEmpty(eng.CurrentUnicodeWord) ? rawWord : eng.CurrentUnicodeWord;
    }

    public static bool IsModifierSymbolForOptions(char c, in EngineOptions opt)
    {
        if (opt.InputMethod == InputMethodType.Viqr && c is '\'' or '`' or '?' or '~' or '.' or '^' or '+' or '(')
            return true;
        if (opt.EnableBracketShortcut &&
            opt.InputMethod is InputMethodType.Telex or InputMethodType.TelexVni or InputMethodType.Custom &&
            c is '[' or ']')
        {
            return true;
        }
        if (opt.InputMethod == InputMethodType.Custom && !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c))
        {
            char lo = char.ToLowerInvariant(c);
            var ck = opt.CustomKeys;
            return lo == char.ToLowerInvariant(ck.Acute) ||
                   lo == char.ToLowerInvariant(ck.Grave) ||
                   lo == char.ToLowerInvariant(ck.HookAbove) ||
                   lo == char.ToLowerInvariant(ck.Tilde) ||
                   lo == char.ToLowerInvariant(ck.DotBelow) ||
                   lo == char.ToLowerInvariant(ck.RemoveTone) ||
                   lo == char.ToLowerInvariant(ck.Horn) ||
                   lo == char.ToLowerInvariant(ck.Breve) ||
                   lo == char.ToLowerInvariant(ck.StrokeD) ||
                   lo == char.ToLowerInvariant(ck.CircumflexA) ||
                   lo == char.ToLowerInvariant(ck.CircumflexE) ||
                   lo == char.ToLowerInvariant(ck.CircumflexO);
        }
        return false;
    }

    public static string ReplayRawSentence(string rawSentence, in EngineOptions opt, bool autoRestoreInvalid = true, string? restoreExceptions = null)
    {
        if (string.IsNullOrEmpty(rawSentence)) return rawSentence;
        var sb = new StringBuilder(rawSentence.Length);
        var token = new StringBuilder(24);
        for (int i = 0; i < rawSentence.Length; i++)
        {
            char c = rawSentence[i];
            bool isWordChar = char.IsLetterOrDigit(c) || IsModifierSymbolForOptions(c, in opt);
            if (isWordChar) token.Append(c);
            else
            {
                if (token.Length > 0) { sb.Append(ReplayRawWord(token.ToString(), in opt, autoRestoreInvalid, restoreExceptions)); token.Clear(); }
                sb.Append(c);
            }
        }
        if (token.Length > 0) sb.Append(ReplayRawWord(token.ToString(), in opt, autoRestoreInvalid, restoreExceptions));
        return sb.ToString();
    }
}
