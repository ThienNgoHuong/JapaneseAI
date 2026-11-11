using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class Vocabulary
    {
        public int Id{ get; set; }
        public string Word { get; set; } = string.Empty;
        public string Reading { get; set; } = string.Empty;
        public string Meaning { get; set; } = string.Empty;
        public int? JlptLevel { get; set; }

    }
}
