using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using TMP_Ruby;

namespace EightAID.EIGHTAIDLib.UI
{
    internal sealed class DialogueTypingTiming
    {
        private const int MaxMilliseconds = 60000;
        private const float PunctuationIntervalSeconds = 0.17f;
        private const float SentenceEndingIntervalSeconds = 0.2f;
        private const float FirstEllipsisIntervalSeconds = 0.09f;
        private const float SecondEllipsisIntervalSeconds = 0.12f;
        private const float InlineQuoteIntervalSeconds = 0.1f;
        private static readonly Regex Tags = new Regex(@"<[^<>]*>");
        private static readonly Regex TimingTag = new Regex(
            @"^<(?<close>/)?(?<name>speed|delay)(?=[=>])(?:=(?<value>[^>]*))?>$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex Ruby = new Regex(@"<r=""?(?<ruby>.*?)""?>(?<body>.*?)</r>", RegexOptions.IgnoreCase);
        private readonly List<Cue> _cues = new List<Cue>();
        private Step[] _steps;

        private struct Cue
        {
            public int Offset;
            public float Speed;
            public float Delay;
        }

        private struct Step
        {
            public float Speed;
            public float Delay;
            public float PunctuationInterval;
            public bool HasPreviousCharacter;
        }

        public string ExtractCues(string text)
        {
            _cues.Clear();
            var clean = new StringBuilder(text.Length);
            var speeds = new Stack<float>();
            float speed = -1f;
            bool literal = false;
            int offset = 0;
            foreach (Match tag in Tags.Matches(text))
            {
                if (tag.Value.Equals("<noparse>", System.StringComparison.OrdinalIgnoreCase)) literal = true;
                if (tag.Value.Equals("</noparse>", System.StringComparison.OrdinalIgnoreCase)) literal = false;
                if (literal) continue;
                Match timing = TimingTag.Match(tag.Value);
                if (!timing.Success) continue;

                clean.Append(text, offset, tag.Index - offset);
                offset = tag.Index + tag.Length;
                bool isSpeed = timing.Groups["name"].Value.Equals("speed", System.StringComparison.OrdinalIgnoreCase);
                if (timing.Groups["close"].Success)
                {
                    if (!isSpeed || timing.Groups["value"].Success || speeds.Count == 0) continue;
                    speed = speeds.Pop();
                }
                else
                {
                    if (!int.TryParse(timing.Groups["value"].Value, NumberStyles.None, CultureInfo.InvariantCulture,
                            out int milliseconds) || milliseconds > MaxMilliseconds) continue;
                    if (!isSpeed)
                    {
                        _cues.Add(new Cue { Offset = clean.Length, Speed = speed, Delay = milliseconds / 1000f });
                        continue;
                    }
                    speeds.Push(speed);
                    speed = milliseconds / 1000f;
                }
                _cues.Add(new Cue { Offset = clean.Length, Speed = speed });
            }
            clean.Append(text, offset, text.Length - offset);
            return clean.ToString();
        }

        public void MapToCharacters(string clean, TextMeshProUGUI display, int count)
        {
            _steps = new Step[count];
            // Ruby expands after the tags are removed. Convert cue offsets to TMP source indices
            // without inserting anything into the ruby body that would change its measured width.
            int prefixLength = _cues.Count == 0 ? 0 : display.text.Length - TMProRubyUtil.GetExpandText(clean).Length;
            int cueIndex = 0;
            int rubyOffset = 0;
            foreach (Match ruby in Ruby.Matches(clean))
            {
                if (cueIndex == _cues.Count) break;
                Group body = ruby.Groups["body"];
                string expanded = TMProRubyUtil.GetExpandText(ruby.Value);
                int rubyPrefix = expanded.StartsWith("<space=") ? expanded.IndexOf('>') + 1 : 0;
                while (cueIndex < _cues.Count && _cues[cueIndex].Offset < ruby.Index + ruby.Length)
                {
                    var cue = _cues[cueIndex];
                    cue.Offset = cue.Offset < ruby.Index
                        ? cue.Offset + rubyOffset
                        : ruby.Index + rubyOffset + rubyPrefix + System.Math.Clamp(cue.Offset - body.Index, 0, body.Length);
                    _cues[cueIndex++] = cue;
                }
                rubyOffset += expanded.Length - ruby.Length;
            }
            while (cueIndex < _cues.Count)
            {
                var cue = _cues[cueIndex];
                cue.Offset += rubyOffset;
                _cues[cueIndex++] = cue;
            }

            cueIndex = 0;
            float speed = -1f;
            int ellipsisCount = 0;
            char previousCharacter = '\0';
            float afterPunctuationInterval = 0f;
            bool hasPreviousCharacter = false;
            bool hasPreviousContent = false;
            float delay = 0f;
            for (int index = 0; index < count; index++)
            {
                var character = display.textInfo.characterInfo[index];
                while (cueIndex < _cues.Count && _cues[cueIndex].Offset + prefixLength <= character.index)
                {
                    Cue cue = _cues[cueIndex++];
                    speed = cue.Speed;
                    delay += cue.Delay;
                }
                if (character.character is '\r' or '\n' or '\u2028' or '\u2029')
                {
                    ellipsisCount = 0;
                    previousCharacter = '\0';
                    continue;
                }

                char nextCharacter = index + 1 < count ? display.textInfo.characterInfo[index + 1].character : '\0';
                ellipsisCount = character.character == '…' ? ellipsisCount + 1 : 0;
                float punctuationInterval = 0f;
                if (ellipsisCount != 0 && ellipsisCount % 2 == 0)
                    punctuationInterval = SecondEllipsisIntervalSeconds;
                else if (ellipsisCount != 0 && nextCharacter == '…')
                    punctuationInterval = FirstEllipsisIntervalSeconds;
                else if (afterPunctuationInterval > 0f && char.GetUnicodeCategory(character.character) != UnicodeCategory.ClosePunctuation)
                    punctuationInterval = afterPunctuationInterval;

                if (character.character == '「' && hasPreviousContent)
                    punctuationInterval = System.Math.Max(punctuationInterval, InlineQuoteIntervalSeconds);

                _steps[index] = new Step
                {
                    Speed = speed,
                    Delay = delay,
                    PunctuationInterval = punctuationInterval,
                    HasPreviousCharacter = hasPreviousCharacter
                };
                delay = 0f;
                hasPreviousCharacter = true;
                hasPreviousContent |= !char.IsWhiteSpace(character.character);
                afterPunctuationInterval = character.character switch
                {
                    '。' => SentenceEndingIntervalSeconds,
                    '！' or '？' when nextCharacter is not ('！' or '？') => SentenceEndingIntervalSeconds,
                    '、' => PunctuationIntervalSeconds,
                    '…' when ellipsisCount % 2 == 0 => PunctuationIntervalSeconds,
                    'ー' when previousCharacter == 'ー' && nextCharacter != 'ー' => PunctuationIntervalSeconds,
                    '」' => InlineQuoteIntervalSeconds,
                    _ => 0f
                };
                previousCharacter = character.character;
            }
        }

        public float GetWaitBeforeCharacter(int index, float standardSeconds)
        {
            Step step = _steps[index];
            if (step.PunctuationInterval > 0f) return step.PunctuationInterval + step.Delay;
            if (!step.HasPreviousCharacter) return step.Delay;
            return (step.Speed >= 0f ? step.Speed : standardSeconds) + step.Delay;
        }
    }
}
