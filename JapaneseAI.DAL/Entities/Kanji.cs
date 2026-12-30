using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class Kanji
    {
        public int Id
        {
            get; set;
        }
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
        public ICollection<KanjiReading> Readings { get; set; } = new List<KanjiReading>();
        public ICollection<KanjiMeaning> Meanings { get; set; } = new List<KanjiMeaning>();
    }
}
