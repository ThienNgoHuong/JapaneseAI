using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class VocabularySense
    {
        public int Id
        {
            get; set;
        }
        public int VocabularyId
        {
            get; set;
        }
        public string Meaning { get; set; } = string.Empty;
        public string Language { get; set; } = "eng";
        public int Order
        {
            get; set;
        }
        public Vocabulary Vocabulary { get; set; } = null!;
        public ICollection<VocabularyGloss> Glosses { get; set; } = new List<VocabularyGloss>();
    }
}
