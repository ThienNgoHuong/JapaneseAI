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

        // GET api/{id}
        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetAsync(int id, CancellationToken cancellationToken)
        {
            var result = await _service.GetByIdAsync(id, cancellationToken);
            if (result == null)
            {
                return NotFound(
                    new
                    {
                        message = "Vocabulary not found"
                    }
                    );
            }
            return Ok(result);
        }
    }
}
