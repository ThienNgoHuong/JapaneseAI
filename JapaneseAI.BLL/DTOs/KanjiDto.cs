using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.BLL.DTOs
{
    public class KanjiDto
    {
        public string Literal { get; set; } = string.Empty;
        public int StrokeCount
        {
            get; set;
        }
        public int? Grade
        {
            get; set;
        }
        public int? JlptLevel
        {
            get; set;
        }
        public int? Frequency
        {
            get; set;
        }
        public List<string> OnReadings { get; set; } = [];
        public List<string> KunReadings { get; set; } = [];
        public List<string> NanoriReadings { get; set; } = [];
        public List<string> EnglishMeanings { get; set; } = [];
        public List<string> VietnameseMeanings { get; set; } = [];
        public List<string> SinoVietnameseReadings { get; set; } = [];
    }
}
