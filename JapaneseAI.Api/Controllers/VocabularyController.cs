using JapaneseAI.BLL.Interfaces;
using JapaneseAI.BLL.Services;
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
        public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
        {
            if (id <= 0)
            {
                return BadRequest(new
                {
                    message = "Invalid vocabulary ID"
                });
            }

            var result = await _service.GetDetailedByIdAsync(id, cancellationToken);
            if (result == null)
            {
                return NotFound(new
                {
                    message = "Vocabulary not found"
                });
            }

            return Ok(result);
        }

        [HttpGet("{id:int}/related")]
        public async Task<IActionResult> Related(
            int id,
            [FromQuery] int limit = 11,
            [FromQuery] int offset = 0,
            CancellationToken cancellationToken = default)
        {
            if (id <= 0 || limit < 1 || limit > 50 || offset < 0)
                return BadRequest(new
                {
                    message = "Invalid ID, limit (1-50) or offset."
                });
            return Ok(await _service.GetRelatedAsync(id, limit, offset, cancellationToken));
        }

        [HttpGet("search/v2")]
        public async Task<IActionResult> SearchV2(
            [FromQuery] string? q,
            [FromQuery] int limit = 20,
            CancellationToken cancellationToken = default,
            int offset = 0)
        {
            if (string.IsNullOrWhiteSpace(q))
                return BadRequest(new
                {
                    message = "Search keyword is required."
                });
            if (q.Trim().Length > 100)
                return BadRequest(new
                {
                    message = "Search Keyword is too long"
                });
            if (limit < 1 || limit > 50)
                return BadRequest(new
                {
                    message = "Limit must be between 1 and 50."
                });
            try
            {
                var results = await _service.SearchDetailedAsync(q, limit, cancellationToken, Math.Max(0, offset));
                return Ok(results);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Client đã ngắt kết nối hoặc hủy request.
                // Không có response nào cần gửi nữa.
                return new EmptyResult();
            }
        }
    }
}
