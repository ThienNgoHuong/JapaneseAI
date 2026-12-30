using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class VocabularyReading
    {
        public int Id
        {
            get; set;
        }
        public int VocabularyId
        {
            get; set;
        }
        public string Reading { get; set; } = string.Empty;
        public bool IsPrimary
        {
            get; set;
        }
        public int SortOrder
        {
            get; set;
        }
        public Vocabulary Vocabulary { get; set; } = null!;
    }
}
