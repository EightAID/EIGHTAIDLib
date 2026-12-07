using System.Collections.Generic;
using TMPro;
using TMP_Ruby;

namespace EightAID.EIGHTAIDLib.UI
{
    /// <summary>
    /// TextMeshPro の可視文字数を使って会話テキストを段階表示します。
    /// </summary>
    public sealed class DialogueTextPresenter
    {
        private readonly TextMeshProUGUI _displayText;
        private readonly DialogueTypingTiming _typingTiming;
        private string _processedText = string.Empty;
        private int _preparedCharacterCount;

        /// <summary>
        /// 現在の会話表示状態です。
        /// </summary>
        public DialogueState CurrentState { get; private set; } = DialogueState.Idle;

        /// <summary>
        /// 現在保持している加工済みテキストです。
        /// </summary>
        public string CurrentText => _processedText;

        /// <summary>
        /// Prepare時に確定した総文字数です。
        /// </summary>
        public int TotalCharacterCount => _preparedCharacterCount;

        /// <summary>
        /// テキスト表示対象を初期化します。
        /// </summary>
        public DialogueTextPresenter(TextMeshProUGUI displayText, bool enableTypingTiming = false)
        {
            _displayText = displayText;
            if (enableTypingTiming) _typingTiming = new DialogueTypingTiming();
        }

        internal bool HasTypingTiming => _typingTiming != null;

        internal List<int> PrepareFastRevealSteps()
        {
            _displayText.ForceMeshUpdate(true);
            _preparedCharacterCount = _displayText.textInfo.characterCount;
            return BuildFastRevealSteps(_displayText.textInfo);
        }

        /// <summary>各表示ステップで TMP に設定する可視文字数を返します。先頭のステップは非表示です。</summary>
        public static List<int> BuildFastRevealSteps(TMP_TextInfo textInfo)
        {
            int count = textInfo.characterCount;
            var characters = textInfo.characterInfo;
            var steps = new List<int>(count + 1) { 0 };
            for (int index = 0; index < count;)
            {
                char current = characters[index++].character;
                if (IsEllipsis(current) && index < count && IsEllipsis(characters[index].character))
                    index++;
                if (!char.IsWhiteSpace(current) && index < count && characters[index].character == '、')
                    index++;
                steps.Add(index);
            }
            return steps;
        }

        private static bool IsEllipsis(char character) => character is '…' or '⋯';

        /// <summary>指定した表示文字（0始まり）の直前に待つ秒数を返します。</summary>
        public float GetWaitBeforeCharacter(int index, float standardSeconds)
        {
            return _typingTiming?.GetWaitBeforeCharacter(index, standardSeconds) ?? (index == 0 ? 0f : standardSeconds);
        }

        /// <summary>
        /// 表示テキストを初期化して 0 文字表示にします。
        /// </summary>
        public void Prepare(string text, IDialogueTextPreprocessor preprocessor)
        {
            if (_displayText == null)
            {
                return;
            }

            _processedText = (preprocessor ?? new DefaultDialogueTextPreprocessor()).Process(text);
            _processedText = _typingTiming != null
                ? _typingTiming.ExtractCues(_processedText)
                : DialogueTypingTiming.StripTags(_processedText);
            SetDisplayText(_processedText);
            _displayText.maxVisibleCharacters = 0;
            if (_typingTiming != null)
            {
                _displayText.ForceMeshUpdate(true);
                _preparedCharacterCount = _displayText.textInfo.characterCount;
                _typingTiming.MapToCharacters(_processedText, _displayText, _preparedCharacterCount);
            }
            else
            {
                _preparedCharacterCount = CountVisibleCharacters(TMProRubyUtil.GetExpandText(_processedText));
            }
            SetState(DialogueState.Typing);
        }

        /// <summary>
        /// 指定文字数まで表示します。
        /// </summary>
        public void RevealCharacters(int visibleCharacters)
        {
            if (_displayText == null)
            {
                return;
            }

            _displayText.maxVisibleCharacters = visibleCharacters;
        }

        /// <summary>
        /// 全文を一括表示します。
        /// </summary>
        public void RevealAll()
        {
            if (_displayText == null)
            {
                return;
            }

            SetDisplayText(_processedText);
            _displayText.maxVisibleCharacters = _preparedCharacterCount;
        }

        /// <summary>
        /// テキスト表示を即座にクリアします。
        /// </summary>
        public void ClearImmediate()
        {
            _processedText = string.Empty;
            _preparedCharacterCount = 0;
            if (_displayText != null)
            {
                SetDisplayText(string.Empty);
                _displayText.maxVisibleCharacters = 0;
            }

            SetState(DialogueState.Idle);
        }

        private void SetDisplayText(string text)
        {
            if (_displayText.TryGetComponent(out TextMeshProRuby rubyText))
            {
                rubyText.Text = text;
                return;
            }

            // 既存SceneのTMPにはTextMeshProRubyが付いていないものもあるため、
            // Presenter側でも同じ展開処理を通して会話表示経路を統一します。
            _displayText.text = TMProRubyUtil.GetExpandText(text);
        }

        private static int CountVisibleCharacters(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0;
            }

            int count = 0;
            bool inRichTextTag = false;
            foreach (char character in text)
            {
                if (character == '<')
                {
                    inRichTextTag = true;
                    continue;
                }

                if (inRichTextTag)
                {
                    if (character == '>')
                    {
                        inRichTextTag = false;
                    }

                    continue;
                }

                count++;
            }

            return count;
        }

        /// <summary>
        /// 表示状態を更新します。
        /// </summary>
        public void SetState(DialogueState state)
        {
            CurrentState = state;
        }
    }
}
