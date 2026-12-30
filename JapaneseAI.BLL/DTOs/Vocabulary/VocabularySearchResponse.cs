using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.DTOs.Vocabulary
{
    public class VocabularySearchResponse
    {
        public int Id
        {
            get; set;
        }
        public string Word { get; set; } = string.Empty;
        public List<string> KanjiForms { get; set; } = [];
        public List<string> Readings { get; set; } = [];
        public List<VocabularySenseResponse> Senses { get; set; } = [];
        public int? JlptLevel
        {
            get; set;
        }
    }
}
