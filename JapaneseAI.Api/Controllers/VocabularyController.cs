using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;

// For more information on enabling Web API for empty projects, visit https://go.microsoft.com/fwlink/?LinkID=397860

namespace JapaneseAI.Api.Controllers
{
    [Route("api/vocabularies")]
    [ApiController]
    public class VocabularyController : ControllerBase
    {
        private readonly IVocabularyService _service;

        public VocabularyController(IVocabularyService service)
        {
            _service = service;
        }

        // GET: api/search>
        [HttpGet("search")]
        public async Task<IActionResult> SearchAsync([FromQuery] string? q, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(q))
            {
                return BadRequest("Search Keyword is required");
            }

            if (q.Trim().Length > 100)
            {
                return BadRequest("Search Keyword is too long");
            }

            var result = await _service.SearchAsync(q, cancellationToken);
            return Ok(result);
        }

        // GET api/<VocabularyController>/5
        [HttpGet("{id}")]
        public string Get(int id)
        {
            return "value";
        }

        // POST api/<VocabularyController>
        [HttpPost]
        public void Post([FromBody] string value)
        {
        }

        // PUT api/<VocabularyController>/5
        [HttpPut("{id}")]
        public void Put(int id, [FromBody] string value)
        {
        }

        // DELETE api/<VocabularyController>/5
        [HttpDelete("{id}")]
        public void Delete(int id)
        {
        }
    }
}
