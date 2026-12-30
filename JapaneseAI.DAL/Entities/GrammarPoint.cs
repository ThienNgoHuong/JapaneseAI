using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class GrammarPoint
    {
        public int Id
        {
            get; set;
        }
        public string Title { get; set; } = string.Empty;
        public int JlptLevel
        {
            get; set;
        }
        public string ShortExplanation { get; set; } = string.Empty;
        public string LongExplanation { get; set; } = string.Empty;
        public string Formation { get; set; } = string.Empty;
        public string Language { get; set; } = "eng";
        public int SortOrder
        {
            get; set;
        }
        public string SourceName { get; set; } = "Hanabira";
        public string SourceKey { get; set; } = string.Empty;
        public string SourceRevision { get; set; } = string.Empty;
        public string SourceUrl { get; set; } = string.Empty;
        public ICollection<GrammarExample> Examples { get; set; } = new List<GrammarExample>();
    }
}
