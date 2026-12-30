using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.DTOs.Vocabulary
{
    public class VocabularySenseResponse
    {
        public int Order
        {
            get; set;
        }
        public List<string> EnglishMeanings { get; set; } = [];
        public List<string> VietnameseMeanings { get; set; } = [];
    }
}
