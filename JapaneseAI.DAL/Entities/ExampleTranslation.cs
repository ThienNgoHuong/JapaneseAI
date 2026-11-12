using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class ExampleTranslation
    {
        public int Id { get; set; }

        public int ExampleSentenceId { get; set; }

        public int TatoebaId { get; set; }

        public string VietnameseText { get; set; } = string.Empty;

        public ExampleSentence ExampleSentence { get; set; } = null!;
    }
}
