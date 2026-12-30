using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class VocabularyGloss
    {
        public int Id
        {
            get; set;
        }
        public int VocabularySenseId
        {
            get; set;
        }
        public string Language { get; set; } = "eng";
        public string Meaning { get; set; } = string.Empty;
        public int SortOrder
        {
            get; set;
        }
        public VocabularySense VocabularySense { get; set; } = null!;
    }
}
