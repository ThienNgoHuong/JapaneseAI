using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.DTOs
{
    public class ExampleSentenceDto
    {
        public int TatoebaId { get; set; }

        public string JapaneseText { get; set; } = string.Empty;

        public List<string> VietnameseTranslations { get; set; } = new();
        public string? MatchedText { get; set; }
    }
}
