using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class GrammarExample
    {
        public int Id
        {
            get; set;
        }
        public int GrammarPointId
        {
            get; set;
        }
        public GrammarPoint GrammarPoint { get; set; } = null!;
        public string Japanese { get; set; } = string.Empty;
        public string Romaji { get; set; } = string.Empty;
        public string EnglishTranslation { get; set; } = string.Empty;
        public int SortOrder
        {
            get; set;
        }
    }
}
