using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class ExampleSentence
    {
        public int Id
        {
            get; set;
        }
        public int TatoebaId
        {
            get; set;
        }
        public string JapaneseText { get; set; } = string.Empty;
        public string? FuriganaJson
        {
            get; set;
        }
        public ICollection<ExampleTranslation> Translations { get; set; } = new List<ExampleTranslation>();
        public ICollection<ExampleSentenceIndex> Indices { get; set; } = new List<ExampleSentenceIndex>();
    }
}
