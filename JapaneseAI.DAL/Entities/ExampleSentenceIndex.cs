using System;
using System.Collections.Generic;
using System.Text;

namespace JapaneseAI.DAL.Entities
{
    public class ExampleSentenceIndex
    {
        public int Id
        {
            get; set;
        }
        public int ExampleSentenceId
        {
            get; set;
        }
        public string BaseForm { get; set; } = string.Empty;
        public string? Reading
        {
            get; set;
        }
        public string? SurfaceForm
        {
            get; set;
        }
        public string? SenseNumber
        {
            get; set;
        }
        public string RawToken { get; set; } = string.Empty;
        public ExampleSentence ExampleSentence { get; set; } = null!;
    }
}
