using Microsoft.AspNetCore.Authorization;
using JapaneseAI.BLL.DTOs;
using JapaneseAI.BLL.Interfaces;
using Microsoft.AspNetCore.Mvc;

// For more information on enabling Web API for empty projects, visit https://go.microsoft.com/fwlink/?LinkID=397860
namespace JapaneseAI.Api.Controllers
{
    [Route("api/kanji")]
    [ApiController]
    public class KanjiController : ControllerBase
    {
        private readonly IKanjiService _service;
        public KanjiController(IKanjiService service)
        {
            _service = service;
        }

        // GET: api/search
        [HttpGet("search")]
        public async Task<ActionResult<List<KanjiDto>>> Search(
            [FromQuery] string? q,
            [FromQuery] int limit = 20,
            CancellationToken cancellationToken = default,
            int offset = 0)
        {
            if (string.IsNullOrWhiteSpace(q))
            {
                return Ok(new List<KanjiDto>());
            }

            var results = await _service.SearchAsync(q, limit, cancellationToken, Math.Max(0, offset));
            return Ok(results);
        }

        // GET api/literal
        [HttpGet("{literal}")]
        public async Task<ActionResult<KanjiDto>> GetByLiteral(string literal, CancellationToken cancellationToken)
        {
            var kanji = await _service.GetByLiteralAsync(literal, cancellationToken);
            if (kanji == null)
            {
                return NotFound(new
                {
                    messagge = "Kanji not found."
                });
            }

            return Ok(kanji);
        }

        // POST api/<KanjiController>
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public void Post([FromBody] string value)
        {
        }

        // PUT api/<KanjiController>/5
        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public void Put(int id, [FromBody] string value)
        {
        }

        // DELETE api/<KanjiController>/5
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public void Delete(int id)
        {
        }
    }
}
