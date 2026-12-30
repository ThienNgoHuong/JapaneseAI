using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class KanjiMeaning
    {
        public int Id
        {
            get; set;
        }
        public int KanjiId
        {
            get; set;
        }
        public string Language { get; set; } = "eng";
        public string Meaning { get; set; } = string.Empty;
        public Kanji Kanji { get; set; } = null!;
    }
}
