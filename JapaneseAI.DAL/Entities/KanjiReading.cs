using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class KanjiReading
    {
        public int Id
        {
            get; set;
        }
        public int KanjiId
        {
            get; set;
        }
        public string Type { get; set; } = string.Empty;
        public string Reading { get; set; } = string.Empty;
        public Kanji Kanji { get; set; } = null!;
    }
}
