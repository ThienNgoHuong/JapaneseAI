using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class ExampleTranslation
    {
        public int Id
        {
            get; set;
        }
        public int ExampleSentenceId
        {
            get; set;
        }
        public int TatoebaId
        {
            get; set;
        }
        public string Text { get; set; } = string.Empty;
        public string Language { get; set; } = "vie";
        public ExampleSentence ExampleSentence { get; set; } = null!;
    }
}
