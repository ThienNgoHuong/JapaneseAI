using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.DTOs
{
    public class ExampleSentenceDto
    {
        public int TatoebaId
        {
            get; set;
        }
        public string JapaneseText { get; set; } = string.Empty;
        public List<string> VietnameseTranslations { get; set; } = new();
        public List<string> EnglishTranslations { get; set; } = new();
        public string? MatchedText
        {
            get; set;
        }
        public List<FuriganaPartDto>? Furigana
        {
            get; set;
        }
    }

    public class FuriganaPartDto
    {
        public string Text { get; set; } = string.Empty;
        public string? Reading
        {
            get; set;
        }
    }
}
