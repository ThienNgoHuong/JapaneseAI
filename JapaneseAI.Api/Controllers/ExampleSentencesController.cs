using JapaneseAI.BLL.DTOs;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace JapaneseAI.Api.Controllers
{
    [Route("api/example-sentences")]
    [ApiController]
    public class ExampleSentencesController : ControllerBase
    {
        private readonly IExampleSentenceService _service;
        public ExampleSentencesController(IExampleSentenceService service)
        {
            _service = service;
        }

        [HttpGet("search")]
        public async Task<ActionResult<List<ExampleSentenceDto>>> Search(
            [FromQuery] string? q,
            [FromQuery] int limit = 5,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(q))
                return Ok(new List<ExampleSentenceDto>());
            var result = await _service.SearchAsync(q, limit, cancellationToken);
            return Ok(result);
        }
    }
}
