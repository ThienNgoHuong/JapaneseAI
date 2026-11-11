using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DLL.Entities
{
    public class Vocabulary
    {
        public int id { get; set; }
        public string Word { get; set; } = string.Empty;
        public string Reading { get; set; } = string.Empty;
        public string Meaning { get; set; } = string.Empty;
        public int? JlptLevel { get; set; }

    }
}
